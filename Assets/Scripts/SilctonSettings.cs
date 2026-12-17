using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UXF;
using ControlScheme = FirstPersonController.ControlScheme;

/// <summary>
/// Researcher-set settings for a Silcton session. Participants cannot change them.
///
/// Movement settings are resolved once per session, each value independently, from (highest first):
///   1. launch-URL parameters        controls, move_speed, turn_speed
///   2. StreamingAssets/Silcton-Settings.json  (per-build defaults; also route configuration)
///   3. built-in defaults            mouse_keyboard, 5, 0.1 (mouse) / 90 (keyboard)
///
///   language    language code (en, es, pt-BR, ...): launch URL lang, else the file's language, else en.
///               Text comes from StreamingAssets/Silcton-Strings/&lt;language&gt;.json (see SilctonStrings).
///   controls    "mouse_keyboard" (WASD + mouse look) or "keyboard" (arrows/WASD walk and turn, no mouse)
///   move_speed  walking speed, Unity units (~metres) per second, 0 &lt; x &lt;= 20
///   turn_speed  mouse_keyboard: mouse sensitivity, degrees per unit of pointer movement, 0 &lt; x &lt;= 2
///               keyboard:       turning speed, degrees per second, 0 &lt; x &lt;= 360
///
/// Invalid values are ignored with a warning and the next source is used. The resolved values and
/// where each came from are written to the UXF session settings (session_info/settings.json), and
/// control_scheme, move_speed and turn_speed are added as columns of trial_results.csv.
/// </summary>
public static class SilctonSettings
{
    public const string FileName = "Silcton-Settings.json";

    public const float DefaultMoveSpeed = 5f;
    public const float DefaultMouseSensitivity = 0.1f;
    public const float DefaultKeyboardTurnSpeed = 90f;
    const float MaxMoveSpeed = 20f;
    const float MaxMouseSensitivity = 2f;
    const float MaxKeyboardTurnSpeed = 360f;

    const string SourceDefault = "default";
    const string SourceFile = "settings_file";
    const string SourceUrl = "launch_url";

    /// <summary>Settings for this session; null until Load has finished.</summary>
    public static Resolved Current { get; private set; }
    public static bool IsLoaded => Current != null;

    public class Resolved
    {
        public ControlScheme controls = ControlScheme.MouseKeyboard;
        public float moveSpeed = DefaultMoveSpeed;
        public float turnSpeed = DefaultMouseSensitivity;
        public string controlsSource = SourceDefault;
        public string moveSpeedSource = SourceDefault;
        public string turnSpeedSource = SourceDefault;
        public string language = SilctonStrings.DefaultLanguage;
        public string languageSource = SourceDefault;

        // Route configuration from the settings file. Null = keep the Inspector values.
        public List<string> mainRoutes;
        public List<string> connectingRoutes;
        public string pointingScene;
        /// <summary>Model-building scene from the settings file: null = keep the Inspector value, "" = none.</summary>
        public string modelBuildingScene;
        public bool? randomizeMainRoutes;
        public bool? randomizeConnectingRoutes;

        public bool settingsFileLoaded;
        public readonly List<string> warnings = new List<string>();

        public bool IsKeyboard => controls == ControlScheme.Keyboard;
        public string ControlsName => IsKeyboard ? "keyboard" : "mouse_keyboard";
        public string TurnSpeedUnits => IsKeyboard ? "degrees_per_second" : "degrees_per_pointer_unit";

        /// <summary>Values written to the UXF session settings.</summary>
        public Dictionary<string, object> ToDictionary()
        {
            return new Dictionary<string, object>
            {
                { "control_scheme", ControlsName },
                { "move_speed", moveSpeed },
                { "turn_speed", turnSpeed },
                { "turn_speed_units", TurnSpeedUnits },
                { "control_scheme_source", controlsSource },
                { "move_speed_source", moveSpeedSource },
                { "turn_speed_source", turnSpeedSource },
                { "language", language },
                { "language_source", languageSource },
                { "settings_file_loaded", settingsFileLoaded },
                { "settings_warnings", string.Join(" | ", warnings) },
            };
        }

        /// <summary>Record the settings in the session; also adds per-trial columns to trial_results.csv.</summary>
        public void ApplyToSession(Session session)
        {
            foreach (var kvp in ToDictionary()) session.settings.SetValue(kvp.Key, kvp.Value);
            foreach (string key in new[] { "control_scheme", "move_speed", "turn_speed", "language" })
                if (!session.settingsToLog.Contains(key)) session.settingsToLog.Add(key);
        }

        /// <summary>Apply the movement settings to the player's controller in the current scene.</summary>
        public void ApplyToPlayer(GameObject player)
        {
            FirstPersonController fpc = player != null ? player.GetComponent<FirstPersonController>() : null;
            if (fpc == null) fpc = UnityEngine.Object.FindObjectOfType<FirstPersonController>(true);
            if (fpc == null)
            {
                Debug.LogWarning("[SilctonSettings] No FirstPersonController found; movement settings not applied.");
                return;
            }

            fpc.controlScheme = controls;
            fpc.moveSpeed = moveSpeed;
            if (IsKeyboard) fpc.keyboardTurnSpeed = turnSpeed;
            else fpc.mouseSensitivity = turnSpeed;
        }

        public override string ToString()
        {
            return $"controls={ControlsName} ({controlsSource}), move_speed={moveSpeed} ({moveSpeedSource}), " +
                   $"turn_speed={turnSpeed} {TurnSpeedUnits} ({turnSpeedSource}), language={language} ({languageSource})";
        }
    }

    /// <summary>Loads the settings file and resolves Current. Runs synchronously except on WebGL.</summary>
    public static IEnumerator Load(LaunchInfo launch)
    {
        string path = Application.streamingAssetsPath + "/" + FileName;
        string text = null;
        string readError = null;

        if (path.Contains("://"))
        {
            using (UnityWebRequest request = UnityWebRequest.Get(path))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) text = request.downloadHandler.text;
                else readError = $"could not download {path}: {request.error}";
            }
        }
        else if (File.Exists(path))
        {
            try { text = File.ReadAllText(path); }
            catch (Exception e) { readError = $"could not read {path}: {e.Message}"; }
        }
        else
        {
            readError = $"{path} not found";
        }

        Current = Resolve(text, launch);
        if (readError != null) Current.warnings.Insert(0, "settings file " + readError);
        Log(Current);
    }

    /// <summary>Current settings, or (if loading has not finished) defaults plus launch-URL values.</summary>
    public static Resolved GetOrResolveNow(LaunchInfo launch)
    {
        if (Current != null) return Current;
        Current = Resolve(null, launch);
        Current.warnings.Insert(0, "settings file not loaded before the session started; using defaults and launch URL only");
        Log(Current);
        return Current;
    }

    static void Log(Resolved r)
    {
        foreach (string w in r.warnings) Debug.LogWarning("[SilctonSettings] " + w);
        Debug.Log("[SilctonSettings] " + r);
    }

    static Resolved Resolve(string jsonText, LaunchInfo launch)
    {
        var r = new Resolved();
        Dictionary<string, object> json = null;

        if (!string.IsNullOrEmpty(jsonText))
        {
            try { json = MiniJSON.Json.Deserialize(jsonText) as Dictionary<string, object>; }
            catch (Exception) { json = null; }
            if (json == null) r.warnings.Add($"{FileName} is not a valid JSON object; ignored");
            else r.settingsFileLoaded = true;
        }

        // ---- Route configuration (settings file only) ----
        if (json != null)
        {
            r.mainRoutes = GetStringList(json, "main_routes", r);
            r.connectingRoutes = GetStringList(json, "connecting_routes", r);
            r.pointingScene = Raw(json, "pointing_scene") as string;
            if (r.pointingScene != null && r.pointingScene.Trim().Length == 0) r.pointingScene = null;
            r.modelBuildingScene = (Raw(json, "model_building_scene") as string)?.Trim();
            if (r.modelBuildingScene != null && r.modelBuildingScene.ToLowerInvariant() == "none") r.modelBuildingScene = "";
            r.randomizeMainRoutes = GetBool(json, "randomize_main_routes", r);
            r.randomizeConnectingRoutes = GetBool(json, "randomize_connecting_routes", r);
        }

        // ---- Language ----
        string fileLang = ParseLanguage(Raw(json, "language"), SourceFile, r);
        string urlLang = ParseLanguage(launch?.Get("lang") ?? launch?.Get("language"), SourceUrl, r);
        if (urlLang != null) { r.language = urlLang; r.languageSource = SourceUrl; }
        else if (fileLang != null) { r.language = fileLang; r.languageSource = SourceFile; }

        // ---- Control scheme ----
        ControlScheme? fileControls = ParseControls(Raw(json, "controls"), SourceFile, r);
        ControlScheme? urlControls = ParseControls(launch?.Get("controls"), SourceUrl, r);
        if (urlControls.HasValue) { r.controls = urlControls.Value; r.controlsSource = SourceUrl; }
        else if (fileControls.HasValue) { r.controls = fileControls.Value; r.controlsSource = SourceFile; }

        // ---- Walking speed ----
        float? fileMove = ParseFloat(Raw(json, "move_speed"), "move_speed", SourceFile, MaxMoveSpeed, r);
        float? urlMove = ParseFloat(launch?.Get("move_speed"), "move_speed", SourceUrl, MaxMoveSpeed, r);
        if (urlMove.HasValue) { r.moveSpeed = urlMove.Value; r.moveSpeedSource = SourceUrl; }
        else if (fileMove.HasValue) { r.moveSpeed = fileMove.Value; r.moveSpeedSource = SourceFile; }

        // ---- Turning speed ----
        // Its meaning depends on the control scheme, so a value is only used for the scheme it was
        // written for: a file turn_speed is ignored if the launch URL switches to the other scheme.
        ControlScheme fileScheme = fileControls ?? ControlScheme.MouseKeyboard;
        float? urlTurn = ParseFloat(launch?.Get("turn_speed"), "turn_speed", SourceUrl, MaxTurn(r.controls), r);
        object fileTurnRaw = Raw(json, "turn_speed");
        float? fileTurn = null;
        if (fileTurnRaw != null && fileScheme != r.controls)
        {
            if (!urlTurn.HasValue)
                r.warnings.Add($"{SourceFile} turn_speed is for '{Name(fileScheme)}' but the launch URL selected '{Name(r.controls)}'; using the default turn_speed");
        }
        else
            fileTurn = ParseFloat(fileTurnRaw, "turn_speed", SourceFile, MaxTurn(r.controls), r);

        r.turnSpeed = r.IsKeyboard ? DefaultKeyboardTurnSpeed : DefaultMouseSensitivity;
        if (urlTurn.HasValue) { r.turnSpeed = urlTurn.Value; r.turnSpeedSource = SourceUrl; }
        else if (fileTurn.HasValue) { r.turnSpeed = fileTurn.Value; r.turnSpeedSource = SourceFile; }

        return r;
    }

    static float MaxTurn(ControlScheme scheme) =>
        scheme == ControlScheme.Keyboard ? MaxKeyboardTurnSpeed : MaxMouseSensitivity;

    static string Name(ControlScheme scheme) =>
        scheme == ControlScheme.Keyboard ? "keyboard" : "mouse_keyboard";

    static object Raw(Dictionary<string, object> json, string key) =>
        json != null && json.TryGetValue(key, out object value) ? value : null;

    static ControlScheme? ParseControls(object raw, string source, Resolved r)
    {
        if (raw == null) return null;
        string s = raw.ToString().Trim().ToLowerInvariant().Replace('-', '_').Replace('+', '_').Replace(' ', '_');
        switch (s)
        {
            case "mouse_keyboard":
            case "keyboard_mouse":
            case "mouse":
                return ControlScheme.MouseKeyboard;
            case "keyboard":
            case "keyboard_only":
            case "keys":
                return ControlScheme.Keyboard;
            default:
                r.warnings.Add($"{source} controls '{raw}' not recognised (use mouse_keyboard or keyboard); ignored");
                return null;
        }
    }

    /// <summary>Language code such as en, es, pt-BR or zh-Hans; also the strings file name.</summary>
    static string ParseLanguage(object raw, string source, Resolved r)
    {
        if (raw == null) return null;
        string s = raw.ToString().Trim().Replace('_', '-');
        if (System.Text.RegularExpressions.Regex.IsMatch(s, "^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})?$")) return s;
        r.warnings.Add($"{source} language '{raw}' is not a language code (e.g. en, es, pt-BR); ignored");
        return null;
    }

    static float? ParseFloat(object raw, string key, string source, float max, Resolved r)
    {
        if (raw == null) return null;
        float value;
        switch (raw)
        {
            case double d: value = (float)d; break;
            case long l: value = l; break;
            case int i: value = i; break;
            case string str when float.TryParse(str.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed):
                value = parsed; break;
            default:
                r.warnings.Add($"{source} {key} '{raw}' is not a number; ignored");
                return null;
        }
        if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f || value > max)
        {
            r.warnings.Add($"{source} {key} {value.ToString(CultureInfo.InvariantCulture)} is outside 0 < x <= {max.ToString(CultureInfo.InvariantCulture)}; ignored");
            return null;
        }
        return value;
    }

    static bool? GetBool(Dictionary<string, object> json, string key, Resolved r)
    {
        object raw = Raw(json, key);
        if (raw == null) return null;
        if (raw is bool b) return b;
        r.warnings.Add($"{SourceFile} {key} '{raw}' is not true/false; ignored");
        return null;
    }

    static List<string> GetStringList(Dictionary<string, object> json, string key, Resolved r)
    {
        object raw = Raw(json, key);
        if (raw == null) return null;
        if (raw is List<object> items && items.Count > 0)
        {
            var list = new List<string>();
            foreach (object item in items)
            {
                if (item is string s && s.Trim().Length > 0) list.Add(s.Trim());
                else { r.warnings.Add($"{SourceFile} {key} contains a non-text entry; list ignored"); return null; }
            }
            return list;
        }
        r.warnings.Add($"{SourceFile} {key} must be a non-empty list of scene names; ignored");
        return null;
    }
}
