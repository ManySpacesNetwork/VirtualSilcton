using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UXF;

/// <summary>
/// Model-building task (after pointing), as in the online Virtual Silcton: participants drag a
/// picture of each of the eight buildings into a blank square, to where it is in the town seen
/// from above, and can move them until they press Done. Clicking a building and then a spot in the
/// square also places it (for touchpads), and there is a keyboard alternative.
///
/// Data (this trial):
///  - trial_results.csv: mb_r_all, mb_r_route_a, mb_r_route_b, mb_r_within (mean of the two routes),
///    mb_scale, mb_rotation_deg, mb_duration_s, mb_input.
///    r is the Euclidean bidimensional regression coefficient (Friedman and Kohler 2003) between
///    the placed and the true positions: 1 = the same layout up to position, size and rotation.
///  - trialresults/model_building_T###.csv: one row per building, with its placed position
///    (0-1 in the square, x right, y up), its true position and how it was placed.
/// The whole UI is built here, so the scene needs only a camera and this component.
///
/// Testing: press Play in this scene on its own. Without a UXF session nothing is saved; after
/// Done the scores are shown, with a button to try again. The language is testLanguage, or the
/// settings file's.
/// </summary>
public class ModelBuildingTask : MonoBehaviour
{
    /// <summary>
    /// True positions (x, z in metres) of the eight buildings: their pointing-task diamonds in the
    /// route and pointing scenes, in SilctonStrings.BuildingIds order. Route A is buildings 0-3,
    /// route B 4-7.
    /// </summary>
    public static readonly Vector2[] TruePositions =
    {
        new Vector2(301.748f, -90.341f),   // batty_house
        new Vector2(222.319f, -196.051f),  // lynch_station
        new Vector2(72.029f, -161.784f),   // harris_hall
        new Vector2(44.078f, 118.909f),    // harvey_house
        new Vector2(-346.384f, -153.062f), // golledge_hall
        new Vector2(-423.493f, -153.082f), // snow_church
        new Vector2(-417.09f, -296.081f),  // sauer_center
        new Vector2(-233.736f, -227.458f), // tobler_museum
    };

    // Layout in reference pixels (1600 x 900 canvas).
    const float MapSize = 700f;
    static readonly Vector2 MapCentre = new Vector2(-380f, -50f);
    static readonly Vector2 CardPicture = new Vector2(150f, 112f);
    static readonly Vector2 TokenPicture = new Vector2(96f, 72f);

    static readonly Color Background = new Color(0.137f, 0.122f, 0.125f);
    static readonly Color Paper = new Color(0.93f, 0.92f, 0.88f);
    static readonly Color Frame = new Color(0.85f, 0.85f, 0.85f);
    static readonly Color Selected = new Color(1f, 0.74f, 0.35f);
    static readonly Color Muted = new Color(0.72f, 0.72f, 0.72f);

    [Tooltip("Standalone testing only (Play in this scene): language code, e.g. de. Empty = the settings file's language.")]
    public string testLanguage = "";

    RectTransform map, cardLayer;
    readonly List<Card> cards = new List<Card>();
    Text status;
    Button done;
    float startTime;
    int placedCount, placementOrder, selected = -1;
    bool finished, usedKeyboard, usedMouse;
    bool Standalone => Session.instance == null || !Session.instance.hasInitialised;

    class Card
    {
        public int index;
        public RectTransform rect, picture, label;
        public Image frame;
        public Text text;
        public Vector2 slot;           // tray position
        public bool placed;
        public Vector2 position;       // 0-1 in the square, when placed
        public int moves, order = -1;
        public float firstPlacedTime = -1f;
    }

    System.Collections.IEnumerator Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (Standalone)
        {
            // Played on its own in the editor: load the text the session would have loaded.
            yield return SilctonSettings.Load(ConnectedSpacesLauncher.Launch);
            string language = !string.IsNullOrWhiteSpace(testLanguage) ? testLanguage.Trim()
                : SilctonSettings.Current != null ? SilctonSettings.Current.language : SilctonStrings.DefaultLanguage;
            yield return SilctonStrings.Load(language);
        }
        BuildUi();
        startTime = Time.realtimeSinceStartup;
    }

    // ------------------------------------------------------------------ UI

    void BuildUi()
    {
        if (FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var canvasGo = new GameObject("Model building UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // everything stays on screen
        RectTransform root = canvasGo.GetComponent<RectTransform>();

        var bg = NewRect("Background", root, Vector2.zero, Vector2.zero);
        bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one;
        bg.gameObject.AddComponent<Image>().color = Background;

        Text instructions = NewText("Instructions", root, new Vector2(0f, 385f), new Vector2(1480f, 100f), 24, Color.white);
        instructions.text = SilctonStrings.Get("model_instructions");

        // The square (with a frame).
        var border = NewRect("Map frame", root, MapCentre, new Vector2(MapSize + 8f, MapSize + 8f));
        border.gameObject.AddComponent<Image>().color = Frame;
        map = NewRect("Map", root, MapCentre, new Vector2(MapSize, MapSize));
        map.gameObject.AddComponent<Image>().color = Paper;
        map.gameObject.AddComponent<MapClick>().task = this;

        status = NewText("Status", root, new Vector2(410f, -130f), new Vector2(700f, 40f), 22, Muted);
        Text keys = NewText("Keyboard help", root, new Vector2(410f, -185f), new Vector2(700f, 60f), 17, Muted);
        keys.text = SilctonStrings.Get("model_keys");

        // Done button.
        var doneRect = NewRect("Done", root, new Vector2(410f, -300f), new Vector2(240f, 64f));
        var doneImage = doneRect.gameObject.AddComponent<Image>();
        doneImage.color = Color.white;
        done = doneRect.gameObject.AddComponent<Button>();
        var colours = done.colors;
        colours.normalColor = new Color(0.45f, 0.78f, 0.62f);
        colours.highlightedColor = new Color(0.55f, 0.88f, 0.72f);
        colours.disabledColor = new Color(0.35f, 0.35f, 0.35f);
        done.colors = colours;
        done.onClick.AddListener(Finish);
        Text doneText = NewText("Label", doneRect, Vector2.zero, new Vector2(240f, 64f), 26, Background);
        doneText.text = SilctonStrings.Get("model_done");
        doneText.fontStyle = FontStyle.Bold;

        // Cards, above everything else so a dragged card is never hidden.
        cardLayer = NewRect("Cards", root, Vector2.zero, Vector2.zero);
        cardLayer.anchorMin = Vector2.zero; cardLayer.anchorMax = Vector2.one;

        // Tray: 4 columns x 2 rows, in a random order for each participant.
        var order = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 };
        for (int i = order.Count - 1; i > 0; i--) { int k = Random.Range(0, i + 1); (order[i], order[k]) = (order[k], order[i]); }
        for (int s = 0; s < order.Count; s++)
        {
            Vector2 slot = new Vector2(410f + (s % 4 - 1.5f) * 172f, 230f - (s / 4) * 175f);
            cards.Add(NewCard(order[s], slot));
        }
        cards.Sort((a, b) => a.index.CompareTo(b.index));
        UpdateStatus();
    }

    Card NewCard(int index, Vector2 slot)
    {
        string id = SilctonStrings.BuildingIds[index];
        var c = new Card { index = index, slot = slot };
        c.rect = NewRect("Card " + id, cardLayer, slot, CardPicture + new Vector2(8f, 8f));
        c.frame = c.rect.gameObject.AddComponent<Image>();
        c.frame.color = Frame;

        c.picture = NewRect("Picture", c.rect, Vector2.zero, CardPicture);
        var raw = c.picture.gameObject.AddComponent<RawImage>();
        raw.texture = Resources.Load<Texture2D>("ModelBuilding/" + id);
        if (raw.texture == null) raw.color = Muted;
        raw.raycastTarget = false;

        c.text = NewText("Name", c.rect, Vector2.zero, new Vector2(200f, 30f), 18, Color.white);
        c.text.text = SilctonStrings.BuildingName(index);
        c.label = c.text.rectTransform;

        var drag = c.rect.gameObject.AddComponent<CardDrag>();
        drag.task = this;
        drag.card = c;
        SetSize(c, false);
        return c;
    }

    // Big in the tray; smaller once in (or being dragged into) the square. The card's centre is
    // the centre of its picture, which is the position recorded.
    void SetSize(Card c, bool token)
    {
        Vector2 pic = token ? TokenPicture : CardPicture;
        c.rect.sizeDelta = pic + new Vector2(8f, 8f);
        c.picture.sizeDelta = pic;
        c.text.fontSize = token ? 15 : 18;
        c.label.sizeDelta = new Vector2(token ? 160f : 200f, token ? 24f : 30f);
        c.label.anchoredPosition = new Vector2(0f, -(pic.y / 2f + (token ? 14f : 18f)));
        c.text.color = token ? Background : Color.white;
        // Labels of buildings in the square sit on a light background.
        var labelBg = c.label.GetComponent<Outline>();
        if (token && labelBg == null) { labelBg = c.label.gameObject.AddComponent<Outline>(); labelBg.effectColor = Paper; }
        if (labelBg != null) labelBg.enabled = token;
    }

    RectTransform NewRect(string name, RectTransform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    Text NewText(string name, RectTransform parent, Vector2 position, Vector2 size, int fontSize, Color color)
    {
        var t = NewRect(name, parent, position, size).gameObject.AddComponent<Text>();
        t.font = SilctonStrings.UiFont != null ? SilctonStrings.UiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    void UpdateStatus()
    {
        status.text = SilctonStrings.Format("model_placed", placedCount, cards.Count);
        done.interactable = placedCount == cards.Count && !finished;
        for (int i = 0; i < cards.Count; i++) cards[i].frame.color = i == selected ? Selected : Frame;
    }

    // ------------------------------------------------------------------ placing

    /// <summary>Card position in the card layer -> 0-1 in the square (x right, y up), or null if outside.</summary>
    Vector2? ToSquare(Vector2 layerPosition)
    {
        Vector2 local = layerPosition - MapCentre;
        Vector2 p = local / MapSize + new Vector2(0.5f, 0.5f);
        if (p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) return null;
        return p;
    }

    Vector2 FromSquare(Vector2 p) => MapCentre + (p - new Vector2(0.5f, 0.5f)) * MapSize;

    void Place(Card c, Vector2 squarePosition)
    {
        squarePosition = new Vector2(Mathf.Clamp01(squarePosition.x), Mathf.Clamp01(squarePosition.y));
        if (!c.placed)
        {
            c.placed = true;
            placedCount++;
            if (c.order < 0) { c.order = placementOrder++; c.firstPlacedTime = Time.realtimeSinceStartup - startTime; }
        }
        c.position = squarePosition;
        c.moves++;
        SetSize(c, true);
        c.rect.anchoredPosition = FromSquare(squarePosition);
        c.rect.SetAsLastSibling();
        UpdateStatus();
    }

    void ReturnToTray(Card c)
    {
        if (c.placed) { c.placed = false; placedCount--; c.moves++; }
        SetSize(c, false);
        c.rect.anchoredPosition = c.slot;
        UpdateStatus();
    }

    // Called by CardDrag.
    void BeginDrag(Card c)
    {
        if (finished) return;
        usedMouse = true;
        selected = c.index;
        SetSize(c, true);
        c.rect.SetAsLastSibling();
        UpdateStatus();
    }

    void Drag(Card c, PointerEventData e)
    {
        if (finished) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cardLayer, e.position, e.pressEventCamera, out Vector2 local))
            c.rect.anchoredPosition = local;
    }

    void EndDrag(Card c)
    {
        if (finished) return;
        Vector2? p = ToSquare(c.rect.anchoredPosition);
        if (p.HasValue) Place(c, p.Value); else ReturnToTray(c);
    }

    void Select(Card c)
    {
        if (finished) return;
        usedMouse = true;
        selected = c.index;
        c.rect.SetAsLastSibling();
        UpdateStatus();
    }

    // Click a building, then click in the square: places (or moves) it there.
    void ClickMap(PointerEventData e)
    {
        if (finished || selected < 0) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(cardLayer, e.position, e.pressEventCamera, out Vector2 local)) return;
        Vector2? p = ToSquare(local);
        if (!p.HasValue) return;
        usedMouse = true;
        Place(cards[selected], p.Value);
    }

    // ------------------------------------------------------------------ keyboard

    // Keys are read from Unity's event queue (OnGUI), so quick presses are never missed and a held
    // arrow key repeats.
    void OnGUI()
    {
        Event e = Event.current;
        if (finished || cards.Count == 0 || e.type != EventType.KeyDown) return;

        if (e.keyCode == KeyCode.Tab)
        {
            e.Use();
            usedKeyboard = true;
            selected = selected < 0 ? 0 : (selected + (e.shift ? cards.Count - 1 : 1)) % cards.Count;
            cards[selected].rect.SetAsLastSibling();
            UpdateStatus();
            return;
        }

        Vector2 step = Vector2.zero;
        if (e.keyCode == KeyCode.LeftArrow) step = Vector2.left;
        else if (e.keyCode == KeyCode.RightArrow) step = Vector2.right;
        else if (e.keyCode == KeyCode.UpArrow) step = Vector2.up;
        else if (e.keyCode == KeyCode.DownArrow) step = Vector2.down;
        if (step != Vector2.zero && selected >= 0)
        {
            e.Use();
            usedKeyboard = true;
            Card c = cards[selected];
            Place(c, c.placed ? c.position + step * (e.shift ? 0.05f : 0.01f) : new Vector2(0.5f, 0.5f));
            return;
        }

        if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && placedCount == cards.Count)
        {
            e.Use();
            usedKeyboard = true;
            Finish();
        }
    }

    // ------------------------------------------------------------------ results

    void Finish()
    {
        if (finished || placedCount < cards.Count) return;
        finished = true;
        float duration = Time.realtimeSinceStartup - startTime;

        var placed = new Vector2[cards.Count];
        for (int i = 0; i < cards.Count; i++) placed[i] = cards[i].position;

        var all = BidimensionalRegression.Euclidean(TruePositions, placed);
        var routeA = BidimensionalRegression.Euclidean(Slice(TruePositions, 0, 4), Slice(placed, 0, 4));
        var routeB = BidimensionalRegression.Euclidean(Slice(TruePositions, 4, 4), Slice(placed, 4, 4));

        Trial trial = Session.instance != null ? Session.instance.CurrentTrial : null;
        if (trial != null)
        {
            trial.result["mb_r_all"] = all.r;
            trial.result["mb_r_route_a"] = routeA.r;
            trial.result["mb_r_route_b"] = routeB.r;
            trial.result["mb_r_within"] = (routeA.r + routeB.r) / 2f;
            trial.result["mb_scale"] = all.scale;
            trial.result["mb_rotation_deg"] = all.rotationDeg;
            trial.result["mb_duration_s"] = duration;
            trial.result["mb_input"] = usedMouse && usedKeyboard ? "mouse_and_keyboard" : usedKeyboard ? "keyboard" : "mouse";

            var table = new UXFDataTable("building_index", "building_id", "original_name", "name_shown", "route",
                "placed_x", "placed_y", "true_x", "true_z", "placement_order", "first_placed_s", "moves");
            foreach (Card c in cards)
            {
                string id = SilctonStrings.BuildingIds[c.index];
                var row = new UXFDataRow
                {
                    ("building_index", c.index), ("building_id", id),
                    ("original_name", SilctonStrings.OriginalNames[id]), ("name_shown", SilctonStrings.BuildingName(c.index)),
                    ("route", c.index < 4 ? "A" : "B"),
                    ("placed_x", c.position.x), ("placed_y", c.position.y),
                    ("true_x", TruePositions[c.index].x), ("true_z", TruePositions[c.index].y),
                    ("placement_order", c.order), ("first_placed_s", c.firstPlacedTime), ("moves", c.moves),
                };
                table.AddCompleteRow(row);
            }
            trial.SaveDataTable(table, "model_building");
        }
        Debug.Log($"[ModelBuilding] r all {all.r:0.###}, route A {routeA.r:0.###}, route B {routeB.r:0.###}, {duration:0.#} s");

        if (Standalone) { ShowTestResults(all, routeA, routeB, duration); return; }
        Destroy(cardLayer.root.gameObject); // the end screen follows
        if (trial != null) trial.End();
    }

    // Standalone testing: scores on screen (researcher-facing, English), nothing saved.
    void ShowTestResults(BidimensionalRegression.Fit all, BidimensionalRegression.Fit a, BidimensionalRegression.Fit b, float duration)
    {
        RectTransform root = (RectTransform)cardLayer.root;
        var panel = NewRect("Test results", root, new Vector2(410f, -240f), new Vector2(720f, 260f));
        panel.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.19f, 0.19f);
        Text t = NewText("Scores", panel, new Vector2(0f, 40f), new Vector2(680f, 170f), 20, Color.white);
        t.text = "TEST - not saved (no UXF session)\n" +
                 $"r all {all.r:0.000}    route A {a.r:0.000}    route B {b.r:0.000}    within {(a.r + b.r) / 2f:0.000}\n" +
                 $"rotation {all.rotationDeg:0.0}°    time {duration:0.0} s    input {(usedMouse && usedKeyboard ? "mouse and keyboard" : usedKeyboard ? "keyboard" : "mouse")}";
        var again = NewRect("Try again", panel, new Vector2(0f, -85f), new Vector2(220f, 50f));
        again.gameObject.AddComponent<Image>().color = new Color(0.45f, 0.78f, 0.62f);
        again.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name));
        Text label = NewText("Label", again, Vector2.zero, new Vector2(220f, 50f), 22, Background);
        label.text = "Try again";
        status.gameObject.SetActive(false);
        done.gameObject.SetActive(false);
    }

    static Vector2[] Slice(Vector2[] a, int start, int count)
    {
        var s = new Vector2[count];
        System.Array.Copy(a, start, s, 0, count);
        return s;
    }

    class MapClick : MonoBehaviour, IPointerClickHandler
    {
        public ModelBuildingTask task;
        public void OnPointerClick(PointerEventData e) { if (!e.dragging) task.ClickMap(e); }
    }

    /// <summary>Mouse dragging and clicking for one card.</summary>
    class CardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public ModelBuildingTask task;
        public Card card;
        public void OnBeginDrag(PointerEventData e) { task.BeginDrag(card); task.Drag(card, e); }
        public void OnDrag(PointerEventData e) => task.Drag(card, e);
        public void OnEndDrag(PointerEventData e) => task.EndDrag(card);
        public void OnPointerClick(PointerEventData e) { if (!e.dragging) task.Select(card); }
    }
}

/// <summary>Euclidean bidimensional regression (Tobler 1965; Friedman and Kohler 2003).</summary>
public static class BidimensionalRegression
{
    public struct Fit
    {
        /// <summary>Correlation between the layouts after the best shift, scaling and rotation (0-1).</summary>
        public float r;
        /// <summary>Dependent units per independent unit.</summary>
        public float scale;
        /// <summary>Counter-clockwise rotation from the independent to the dependent layout.</summary>
        public float rotationDeg;
    }

    /// <summary>Fits dependent = shift + scale x rotation x independent, treating points as complex numbers.</summary>
    public static Fit Euclidean(Vector2[] independent, Vector2[] dependent)
    {
        int n = independent.Length;
        Vector2 ma = Vector2.zero, mb = Vector2.zero;
        for (int i = 0; i < n; i++) { ma += independent[i]; mb += dependent[i]; }
        ma /= n; mb /= n;

        double sre = 0, sim = 0, saa = 0, sbb = 0;
        for (int i = 0; i < n; i++)
        {
            double ax = independent[i].x - ma.x, ay = independent[i].y - ma.y;
            double bx = dependent[i].x - mb.x, by = dependent[i].y - mb.y;
            // conj(a) * b
            sre += ax * bx + ay * by;
            sim += ax * by - ay * bx;
            saa += ax * ax + ay * ay;
            sbb += bx * bx + by * by;
        }
        var fit = new Fit();
        if (saa <= 0 || sbb <= 0) return fit;
        double cross = System.Math.Sqrt(sre * sre + sim * sim);
        fit.r = (float)(cross / System.Math.Sqrt(saa * sbb));
        fit.scale = (float)(cross / saa);
        fit.rotationDeg = (float)(System.Math.Atan2(sim, sre) * 180.0 / System.Math.PI);
        return fit;
    }
}
