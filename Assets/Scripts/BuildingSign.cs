using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// A building-name sign whose text follows the researcher-set language (SilctonStrings).
///
/// The original Silcton signs are 3D letters inside the town model, so they cannot change
/// language. Place one of these over each original sign (menu Silcton > Signs), drag the original
/// letter objects into Hide Originals, and they are hidden while the task runs. If the letters
/// are part of a larger mesh and cannot be hidden on their own, turn on the sign's Backing child
/// to cover them instead.
///
/// The originals stay visible in the editor so the new text can be lined up over them.
/// </summary>
[RequireComponent(typeof(TextMeshPro))]
public class BuildingSign : MonoBehaviour
{
    [Tooltip("One of SilctonStrings.BuildingIds, e.g. snow_church.")]
    public string buildingId = "snow_church";

    [Tooltip("Original 3D-letter objects to hide at run time (their renderers and their children's).")]
    public GameObject[] hideOriginals = new GameObject[0];

    // Scene-hierarchy paths of hideOriginals, so the sign can be copied to the other route scenes
    // (each scene has its own copy of the town). Filled in automatically in the editor.
    [HideInInspector] public string[] hideOriginalPaths = new string[0];

    [Tooltip("Depth of the raised letters in metres (the originals are 0.06). 0 = flat text.")]
    public float depth = 0.06f;

    [Tooltip("Colour of the letters' sides, behind the face.")]
    public Color sideColor = new Color(0.28f, 0.28f, 0.28f, 1f);

    const int DepthLayers = 10; // copies of the text stacked behind the face to give it depth

    TextMeshPro text;
    TMP_FontAsset sceneFont;
    readonly List<TextMeshPro> layers = new List<TextMeshPro>();

    void OnEnable()
    {
        text = GetComponent<TextMeshPro>();
        SilctonStrings.Changed += Refresh;
        Refresh();
        if (Application.isPlaying) HideOriginals();
    }

    void OnDisable()
    {
        SilctonStrings.Changed -= Refresh;
        foreach (TextMeshPro layer in layers) if (layer != null) Destroy(layer.gameObject);
        layers.Clear();
    }

    void Refresh()
    {
        if (text == null) return;
        if (Application.isPlaying)
        {
            // Chinese and Japanese need another font; the scene's font covers the other languages.
            if (sceneFont == null) sceneFont = text.font;
            TMP_FontAsset font = SilctonStrings.TmpFontOverride ?? sceneFont;
            if (text.font != font) text.font = font;
        }
        text.text = SilctonStrings.SignText(buildingId);
        if (Application.isPlaying) UpdateDepth();
    }

    /// <summary>
    /// Raised letters: copies of the text, in the side colour, stacked behind the face up to the
    /// letters' depth (into the board). Made at run time only, so they are never saved in the scene.
    /// </summary>
    public void UpdateDepth()
    {
        if (text == null) text = GetComponent<TextMeshPro>();
        if (depth <= 0f) return;
        text.ForceMeshUpdate(); // fixes the auto-sized font size the copies use
        for (int i = 1; i <= DepthLayers; i++)
        {
            if (layers.Count < i)
            {
                var go = new GameObject("Depth " + i) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                layers.Add(go.AddComponent<TextMeshPro>());
            }
            TextMeshPro layer = layers[i - 1];
            layer.transform.localPosition = new Vector3(0f, 0f, depth * i / DepthLayers); // +z is into the sign
            layer.transform.localRotation = Quaternion.identity;
            layer.transform.localScale = Vector3.one;
            layer.rectTransform.sizeDelta = text.rectTransform.sizeDelta;
            layer.font = text.font;
            layer.fontStyle = text.fontStyle;
            layer.alignment = text.alignment;
            layer.enableWordWrapping = false;
            layer.overflowMode = TextOverflowModes.Overflow;
            layer.margin = text.margin;
            layer.enableAutoSizing = false;
            layer.fontSize = text.fontSize;
            layer.color = sideColor;
            layer.text = text.text;
        }
    }

    void HideOriginals()
    {
        foreach (GameObject original in hideOriginals)
        {
            if (original == null) continue;
            foreach (Renderer r in original.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }
    }

    /// <summary>Path such as "Town#0/Buildings#12/Sign#3" (name and sibling index at each level).</summary>
    public static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Insert(0, t.name + "#" + t.GetSiblingIndex());
        return string.Join("/", parts);
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (System.Array.IndexOf(SilctonStrings.BuildingIds, buildingId) < 0)
            Debug.LogWarning($"[BuildingSign] {name}: unknown building id '{buildingId}'. " +
                             "Use one of: " + string.Join(", ", SilctonStrings.BuildingIds), this);
        var paths = new List<string>();
        foreach (GameObject original in hideOriginals)
            if (original != null) paths.Add(PathOf(original.transform));
        hideOriginalPaths = paths.ToArray();
        // Show the English name in the editor (deferred: TextMeshPro must not be changed inside OnValidate).
        if (!Application.isPlaying)
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null) return;
                if (text == null) text = GetComponent<TextMeshPro>();
                if (text != null && text.text != SilctonStrings.SignText(buildingId))
                    text.text = SilctonStrings.SignText(buildingId);
            };
    }
#endif
}
