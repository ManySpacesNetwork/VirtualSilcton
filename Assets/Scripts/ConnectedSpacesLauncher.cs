using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UXF;
using UXF.UI;

/// <summary>
/// Starts the UXF session from the ConnectedSpaces (ManySpaces website) launch URL
/// instead of the UXF startup form.
///
/// ConnectedSpaces opens
///   player.html?module=..&amp;participant_id=..&amp;study_id=..&amp;site_id=..&amp;session_id=..&amp;task=..
/// and loads this WebGL build inside that page, so Application.absoluteURL carries those values.
///
///   participant_id present               -> hide the UXF form and begin the session automatically.
///   no participant_id, WebGL build       -> hide the form and tell the participant to launch from
///                                           ConnectedSpaces (qa=1 keeps the form for developer previews).
///   no participant_id, Editor or desktop -> keep the UXF form for local testing.
///
/// Created automatically after the first scene loads; no scene setup is needed.
/// </summary>
public class ConnectedSpacesLauncher : MonoBehaviour
{
    /// <summary>Launch parameters parsed from the page URL (never null once the first scene has loaded).</summary>
    public static LaunchInfo Launch { get; private set; } = LaunchInfo.FromUrl(string.Empty);

    /// <summary>True when the session was started by ConnectedSpaces with a participant ID.</summary>
    public static bool IsHostedLaunch => Launch.HasParticipant;

    Session session;
    UIController ui;
    bool showLaunchMessage;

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
        // Resolve researcher-set settings (launch URL > StreamingAssets JSON > defaults).
        // Synchronous in the Editor/desktop; a web request on WebGL.
        StartCoroutine(SilctonSettings.Load(Launch));

        if (Launch.HasParticipant)
        {
            HideStartupForm();
            StartCoroutine(BeginHostedSession());
        }
        else if (Application.platform == RuntimePlatform.WebGLPlayer && !Launch.IsQa)
        {
            HideStartupForm();
            showLaunchMessage = true;
            Debug.LogWarning("[ConnectedSpaces] No participant_id in the launch URL; not starting a session.");
        }
        else
        {
            Debug.Log("[ConnectedSpaces] No participant_id in the launch URL; using the UXF startup form.");
        }
    }

    void HideStartupForm()
    {
        if (ui == null) return;
        ui.startupMode = StartupMode.Manual;
        var canvas = ui.GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = false;
    }

    IEnumerator BeginHostedSession()
    {
        while (!SilctonSettings.IsLoaded) yield return null;
        yield return null; // let every Start() (including UXF's) run first

        string experiment = ui != null && !string.IsNullOrEmpty(ui.experimentName) ? ui.experimentName : "Silcton";

        var details = new Dictionary<string, object>
        {
            { "launch_source", "connectedspaces" },
            { "participant_id", Launch.ParticipantId },
            { "study_id", Launch.StudyId },
            { "site_id", Launch.SiteId },
            { "session_id", Launch.SessionId },
            { "task", Launch.Task },
            { "module", Launch.Module },
        };

        Debug.Log($"[ConnectedSpaces] Starting session for participant {Launch.ParticipantId} " +
                  $"(study {Launch.StudyId}, site {Launch.SiteId}, session {Launch.SessionId}).");
        session.Begin(experiment, Launch.SafeParticipantId, 1, details);
    }

    void OnGUI()
    {
        if (!showLaunchMessage) return;
        var style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 22,
            wordWrap = true,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(24, 24, 24, 24),
        };
        float w = Mathf.Min(720f, Screen.width - 40f);
        float h = 200f;
        GUI.Box(new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h),
            "This task must be started from the ManySpaces study website.\n\n" +
            "Please return to your study page and launch Silcton from there.", style);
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

    /// <summary>
    /// Participant ID safe to use as a UXF folder name. ConnectedSpaces UUIDs pass through unchanged.
    /// </summary>
    public string SafeParticipantId
    {
        get
        {
            string id = Regex.Replace(ParticipantId ?? string.Empty, "[^A-Za-z0-9_-]", "_");
            return id.Length > 100 ? id.Substring(0, 100) : id;
        }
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
