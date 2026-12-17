using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UXF;
using UXF.UI;

/// <summary>
/// Replaces the UXF startup form with a Silcton splash screen. Participant and site details come
/// from the ConnectedSpaces (ManySpaces website) launch URL; nothing is typed in Unity.
///
/// ConnectedSpaces opens
///   player.html?module=..&amp;participant_id=..&amp;participant_code=..&amp;run=..&amp;study_id=..&amp;site_id=..&amp;session_id=..&amp;task=..
/// and loads this WebGL build inside that page, so Application.absoluteURL carries those values.
/// (participant_code and run need the ConnectedSpaces change in docs/connectedspaces/.)
///
/// The splash screen shows the program name, whether the launch came from ConnectedSpaces,
/// the participant code, site and run, and the control scheme, and waits for Start (button, Enter or Space).
///
///   participant_id + participant_code -> UXF participant ID = experimenter-assigned code (e.g. UTA-017)
///   participant_id only               -> UXF participant ID = ConnectedSpaces UUID (flagged on the splash)
///   run                               -> UXF session number (S001, S002, ...); 1 if absent
///   no participant_id                 -> TESTING: participant ID "TESTING_&lt;timestamp&gt;" (Editor, local
///                                        builds, ConnectedSpaces QA preview).
/// The UUID, code, run, study, site and session are always saved in participant_details.
///
/// Created automatically after the first scene loads; no scene setup is needed.
/// </summary>
public class ConnectedSpacesLauncher : MonoBehaviour
{
    public const string TestingPrefix = "TESTING";

    /// <summary>Launch parameters parsed from the page URL.</summary>
    public static LaunchInfo Launch { get; private set; } = LaunchInfo.FromUrl(string.Empty);

    /// <summary>True when ConnectedSpaces launched the task with a participant ID.</summary>
    public static bool IsHostedLaunch => Launch.HasParticipant;

    Session session;
    UIController ui;
    bool showSplash;
    bool switchingLanguage;
    bool started;
    List<string> launchProblems = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        // AfterSceneLoad runs after the first scene's Awake calls but before any Start,
        // so the UXF UIController has not yet decided whether to show its form.
        Session session = FindObjectOfType<Session>();
        if (session == null) return; // scene without the UXF rig (e.g. a route opened directly in the Editor)

        Launch = LaunchInfo.FromUrl(Application.absoluteURL);

        var go = new GameObject("[ConnectedSpacesLauncher]");
        DontDestroyOnLoad(go);
        var launcher = go.AddComponent<ConnectedSpacesLauncher>();
        launcher.session = session;
        launcher.ui = session.GetComponentInChildren<UIController>(true);
        launcher.Begin();
    }

    void Begin()
    {
        HideUxfForm();

        if (IsHostedLaunch)
        {
            if (Launch.SiteId == null) launchProblems.Add("No site in the launch link.");
            if (Launch.StudyId == null) launchProblems.Add("No study in the launch link.");
            if (Launch.SessionId == null) launchProblems.Add("No session in the launch link.");
            if (Launch.ParticipantCode == null)
                launchProblems.Add("No participant code assigned by the experimenter; data will be saved under the ConnectedSpaces ID.");
            else if (Launch.SafeParticipantCode != Launch.ParticipantCode)
                launchProblems.Add("Participant code contains unusual characters; saved as " + Launch.SafeParticipantCode + ".");
            if (Launch.Get("run") != null && Launch.Run == null)
                launchProblems.Add("Run number '" + Launch.Get("run") + "' is not valid; saved as session 1.");
            Debug.Log($"[ConnectedSpaces] Launch: code {Launch.ParticipantCode}, participant {Launch.ParticipantId}, " +
                      $"study {Launch.StudyId}, site {Launch.SiteId}, session {Launch.SessionId}, run {Launch.Run}.");
        }
        else
        {
            Debug.Log("[ConnectedSpaces] No participant_id in the launch URL: TESTING mode.");
        }

        // Researcher-set settings (launch URL > StreamingAssets JSON > defaults).
        // Synchronous in the Editor/desktop; a web request on WebGL.
        StartCoroutine(SilctonSettings.Load(Launch));
        StartCoroutine(ShowSplashWhenReady());
    }

    void HideUxfForm()
    {
        if (ui == null) return;
        ui.startupMode = StartupMode.Manual;
        var canvas = ui.GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = false;
    }

    IEnumerator ShowSplashWhenReady()
    {
        while (!SilctonSettings.IsLoaded) yield return null;
        // Participant-facing text in the researcher-set language.
        yield return SilctonStrings.Load(SilctonSettings.Current.language);
        yield return SilctonStrings.LoadAvailable(); // languages offered on the splash screen
        yield return null; // let every Start() (including UXF's) run first
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        showSplash = true;
    }

    /// <summary>Language picked on the splash screen; recorded with language_source "splash".</summary>
    IEnumerator SelectLanguage(string code)
    {
        if (switchingLanguage || code == SilctonStrings.Language) yield break;
        switchingLanguage = true;
        yield return SilctonStrings.Load(code);
        SilctonSettings.Current.language = SilctonStrings.Language;
        SilctonSettings.Current.languageSource = "splash";
        switchingLanguage = false;
    }

    void StepLanguage(int step)
    {
        var langs = SilctonStrings.Available;
        if (langs.Count < 2) return;
        int i = langs.FindIndex(l => l.code == SilctonStrings.Language);
        StartCoroutine(SelectLanguage(langs[((i < 0 ? 0 : i) + step + langs.Count) % langs.Count].code));
    }

    void StartSession()
    {
        if (started || switchingLanguage) return;
        started = true;
        showSplash = false;

        string experiment = ui != null && !string.IsNullOrEmpty(ui.experimentName) ? ui.experimentName : "Silcton";
        string ppid;
        int sessionNumber = 1;
        var details = new Dictionary<string, object>();

        if (IsHostedLaunch)
        {
            // Experimenter-assigned code if ConnectedSpaces sent one, else its participant UUID.
            ppid = Launch.ParticipantCode != null ? Launch.SafeParticipantCode : Launch.SafeParticipantId;
            // ConnectedSpaces run number -> UXF session folder (S001, S002, ...), so repeat
            // runs of the same participant never share a folder.
            sessionNumber = Launch.Run ?? 1;
            details["launch_source"] = "connectedspaces";
        }
        else
        {
            ppid = $"{TestingPrefix}_{DateTime.Now:yyyy-MM-dd-HH-mm-ss}";
            details["launch_source"] = "testing";
        }
        details["participant_code"] = Launch.ParticipantCode ?? string.Empty;
        details["participant_uuid"] = Launch.ParticipantId ?? string.Empty;
        details["run"] = Launch.Run.HasValue ? Launch.Run.Value.ToString() : string.Empty;
        details["study_id"] = Launch.StudyId ?? string.Empty;
        details["site_id"] = Launch.SiteId ?? string.Empty;
        details["session_id"] = Launch.SessionId ?? string.Empty;
        details["task"] = Launch.Task ?? string.Empty;
        details["module"] = Launch.Module ?? string.Empty;
        details["launch_problems"] = string.Join(" | ", launchProblems);

        Debug.Log($"[ConnectedSpaces] Starting session {experiment}/{ppid}/S{sessionNumber:000}.");
        session.Begin(experiment, ppid, sessionNumber, details);
    }

    // ------------------------------------------------------------------ splash screen

    string styleLanguage;
    GUIStyle titleStyle, subtitleStyle, okStyle, warnStyle, labelStyle, valueStyle, noteStyle, buttonStyle, languageStyle, languageOnStyle;
    const float DesignHeight = 900f;
    static readonly Color Background = new Color(0.137f, 0.122f, 0.125f, 1f); // #231F20, as the WebGL template
    static readonly Color Ok = new Color(0.45f, 0.78f, 0.62f);
    static readonly Color Warn = new Color(1f, 0.74f, 0.35f);
    static readonly Color Muted = new Color(0.72f, 0.72f, 0.72f);

    void OnGUI()
    {
        if (!showSplash) return;

        Event e = Event.current;
        if (e.type == EventType.KeyDown &&
            (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Space))
        {
            e.Use();
            StartSession();
            return;
        }
        if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.RightArrow))
        {
            e.Use();
            StepLanguage(e.keyCode == KeyCode.RightArrow ? 1 : -1);
        }

        BuildStyles();

        float scale = Mathf.Clamp(Screen.height / DesignHeight, 0.6f, 2.5f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = Screen.height / scale;

        Color previous = GUI.color;
        GUI.color = Background;
        GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
        GUI.color = previous;

        float panelW = Mathf.Min(760f, w - 40f);
        GUILayout.BeginArea(new Rect((w - panelW) / 2f, Mathf.Max(20f, h * 0.12f), panelW, h - 40f));

        GUILayout.Label(Application.productName, titleStyle);
        GUILayout.Label($"ManySpaces · version {Application.version}", subtitleStyle);
        GUILayout.Space(28);

        if (IsHostedLaunch) GUILayout.Label("Launched from the ManySpaces study website", okStyle);
        else GUILayout.Label("TESTING: not launched from the ManySpaces study website.\nData will be saved under a TESTING participant ID.", warnStyle);
        GUILayout.Space(18);

        if (IsHostedLaunch)
        {
            Row("Participant", Launch.ParticipantCode ?? "(no code assigned)");
            GUILayout.Label("ConnectedSpaces ID " + Launch.ParticipantId, noteStyle);
        }
        else Row("Participant", TestingPrefix);
        Row("Site", Launch.SiteId ?? (IsHostedLaunch ? "(not provided)" : "-"));
        LanguageRow();
        if (IsHostedLaunch) Row("Run", (Launch.Run ?? 1).ToString());
        GUILayout.Space(18);

        SilctonSettings.Resolved s = SilctonSettings.Current;
        if (s.IsKeyboard)
        {
            Row(SilctonStrings.Get("splash_controls"), SilctonStrings.Get("controls_keyboard"));
            GUILayout.Label(SilctonStrings.Get("controls_keyboard_help"), noteStyle);
        }
        else
        {
            Row(SilctonStrings.Get("splash_controls"), SilctonStrings.Get("controls_mouse_keyboard"));
            GUILayout.Label(SilctonStrings.Get("controls_mouse_keyboard_help"), noteStyle);
        }
        GUILayout.Label($"Walking speed {s.moveSpeed:0.##}    Turning speed {s.turnSpeed:0.###} " +
                        (s.IsKeyboard ? "°/s" : "(mouse sensitivity)"), noteStyle);

        foreach (string problem in launchProblems) GUILayout.Label(problem, warnStyle);
        foreach (string problem in SilctonStrings.Warnings) GUILayout.Label("Text: " + problem, warnStyle);

        GUILayout.Space(30);
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button(SilctonStrings.Get("splash_start"), buttonStyle, GUILayout.Width(220), GUILayout.Height(56))) StartSession();
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.Label(SilctonStrings.Get("splash_press_enter"), subtitleStyle);

        GUILayout.EndArea();
        GUI.matrix = Matrix4x4.identity;
    }

    // Language picker: < name > (or just the name if only one language is available).
    void LanguageRow()
    {
        var langs = SilctonStrings.Available;
        GUILayout.BeginHorizontal();
        GUILayout.Label(SilctonStrings.Get("splash_language"), labelStyle, GUILayout.Width(190));
        if (langs.Count < 2) GUILayout.Label(SilctonStrings.LanguageName, valueStyle);
        else
        {
            if (GUILayout.Button("<", languageStyle, GUILayout.Width(44), GUILayout.Height(36))) StepLanguage(-1);
            GUILayout.Label(SilctonStrings.LanguageName, languageOnStyle, GUILayout.Width(260), GUILayout.Height(36));
            if (GUILayout.Button(">", languageStyle, GUILayout.Width(44), GUILayout.Height(36))) StepLanguage(1);
        }
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        if (langs.Count >= 2) GUILayout.Label(SilctonStrings.Get("splash_language_keys"), noteStyle);
    }

    void Row(string label, string value)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, labelStyle, GUILayout.Width(190));
        GUILayout.Label(value, valueStyle);
        GUILayout.EndHorizontal();
    }

    void BuildStyles()
    {
        if (titleStyle != null && styleLanguage == SilctonStrings.Language) return;
        styleLanguage = SilctonStrings.Language;
        Font uiFont = SilctonStrings.UiFont; // covers Cyrillic and Greek; null keeps Unity's font
        GUIStyle Label(int size, Color color, FontStyle font = FontStyle.Normal, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var st = new GUIStyle(GUI.skin.label) { font = uiFont, fontSize = size, fontStyle = font, alignment = anchor, wordWrap = true };
            st.normal.textColor = color;
            return st;
        }
        titleStyle = Label(44, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
        subtitleStyle = Label(16, Muted, FontStyle.Normal, TextAnchor.MiddleCenter);
        okStyle = Label(20, Ok, FontStyle.Bold, TextAnchor.MiddleCenter);
        warnStyle = Label(20, Warn, FontStyle.Bold, TextAnchor.MiddleCenter);
        labelStyle = Label(22, Muted);
        valueStyle = Label(22, Color.white, FontStyle.Bold);
        noteStyle = Label(18, Muted);
        noteStyle.padding.left = 190;
        buttonStyle = new GUIStyle(GUI.skin.button) { font = uiFont, fontSize = 24, fontStyle = FontStyle.Bold };
        languageStyle = new GUIStyle(GUI.skin.button) { font = uiFont, fontSize = 20, fontStyle = FontStyle.Bold };
        languageStyle.normal.textColor = Muted;
        languageOnStyle = Label(22, Ok, FontStyle.Bold, TextAnchor.MiddleCenter);
    }
}

/// <summary>Query-string parameters of the page that hosts the WebGL build.</summary>
public class LaunchInfo
{
    public readonly string Url;
    public readonly Dictionary<string, string> Params;

    public string ParticipantId => Get("participant_id");
    public string StudyId => Get("study_id");
    public string SiteId => Get("site_id");
    public string SessionId => Get("session_id");
    public string Task => Get("task");
    public string Module => Get("module");
    public bool IsQa => Get("qa") == "1";
    public bool HasParticipant => !string.IsNullOrEmpty(ParticipantId);

    /// <summary>Experimenter-assigned participant code (e.g. UTA-017), or null.</summary>
    public string ParticipantCode => Get("participant_code");

    /// <summary>ConnectedSpaces run number for this task (1, 2, ...), or null if absent/invalid.</summary>
    public int? Run =>
        int.TryParse(Get("run"), System.Globalization.NumberStyles.None,
                     System.Globalization.CultureInfo.InvariantCulture, out int n) && n >= 1 && n <= 999
            ? n : (int?)null;

    /// <summary>ConnectedSpaces participant UUID as a UXF folder name (UUIDs pass through unchanged).</summary>
    public string SafeParticipantId => Safe(ParticipantId);

    /// <summary>Participant code as a UXF folder name (letters, digits, - and _ pass through unchanged).</summary>
    public string SafeParticipantCode => Safe(ParticipantCode);

    static string Safe(string id)
    {
        id = Regex.Replace(id ?? string.Empty, "[^A-Za-z0-9_-]", "_");
        return id.Length > 100 ? id.Substring(0, 100) : id;
    }

    LaunchInfo(string url, Dictionary<string, string> parameters)
    {
        Url = url;
        Params = parameters;
    }

    /// <summary>Value of a query parameter (case-insensitive name), or null if absent or empty.</summary>
    public string Get(string key)
    {
        return Params.TryGetValue(key, out string value) && value.Length > 0 ? value : null;
    }

    public static LaunchInfo FromUrl(string url)
    {
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        url = url ?? string.Empty;

        int start = url.IndexOf('?');
        if (start >= 0)
        {
            string query = url.Substring(start + 1);
            int hash = query.IndexOf('#');
            if (hash >= 0) query = query.Substring(0, hash);

            foreach (string pair in query.Split('&'))
            {
                if (pair.Length == 0) continue;
                int eq = pair.IndexOf('=');
                string key = Decode(eq >= 0 ? pair.Substring(0, eq) : pair);
                string value = eq >= 0 ? Decode(pair.Substring(eq + 1)) : string.Empty;
                if (key.Length > 0 && !parameters.ContainsKey(key)) parameters[key] = value.Trim();
            }
        }
        return new LaunchInfo(url, parameters);
    }

    static string Decode(string s)
    {
        try { return Uri.UnescapeDataString(s.Replace('+', ' ')); }
        catch (Exception) { return s; }
    }
}
