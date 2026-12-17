using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UXF;

/// <summary>
/// Participant-facing text in the chosen language: building names (signs and pointing task),
/// on-screen messages and the participant parts of the splash screen.
///
/// The language is SilctonSettings.Current.language (launch URL lang, else the settings file's
/// language, else en). Text comes from StreamingAssets/Silcton-Strings/&lt;language&gt;.json, which
/// can be edited in a finished build without rebuilding:
///
///   {
///     "language_name": "Español",
///     "buildings": { "batty_house": "Casa Batty", ... },
///     "point_to": "Señala {0}",
///     ...
///   }
///
/// Any key missing from the file falls back to English (and is listed in the session's
/// strings_warnings). Building IDs never change, so data are comparable across languages.
/// </summary>
public static class SilctonStrings
{
    public const string DefaultLanguage = "en";
    public const string FolderName = "Silcton-Strings";

    /// <summary>
    /// Building IDs in pointing-task order (targetBuildingIndex 0-7 in the data). The IDs are the
    /// original Silcton names; the names shown are made-up names plus a building type
    /// (docs/building-names.md).
    /// </summary>
    public static readonly string[] BuildingIds =
    {
        "batty_house", "lynch_station", "harris_hall", "harvey_house",
        "golledge_hall", "snow_church", "sauer_center", "tobler_museum",
    };

    /// <summary>Original Silcton names, by building ID (scene objects such as "Batty diamond" still use them).</summary>
    public static readonly Dictionary<string, string> OriginalNames = new Dictionary<string, string>
    {
        { "batty_house", "Batty House" }, { "lynch_station", "Lynch Station" },
        { "harris_hall", "Harris Hall" }, { "harvey_house", "Harvey House" },
        { "golledge_hall", "Golledge Hall" }, { "snow_church", "Snow Church" },
        { "sauer_center", "Sauer Center" }, { "tobler_museum", "Tobler Museum" },
    };

    /// <summary>Built-in English. Also the source text matched in scenes and prefabs.</summary>
    public static readonly Dictionary<string, string> English = new Dictionary<string, string>
    {
        { "building.batty_house", "Bimo Farm" },
        { "building.lynch_station", "Dapu Gas Station" },
        { "building.harris_hall", "Kepa Factory" },
        { "building.harvey_house", "Monu House" },
        { "building.golledge_hall", "Nuto School" },
        { "building.snow_church", "Pami Church" },
        { "building.sauer_center", "Semo Town Hall" },
        { "building.tobler_museum", "Toba Museum" },

        { "point_to", "Point to {0}" },
        { "loading", "Please wait, loading..." },
        { "trial_complete", "You have completed this trial. \nYou will now move to the next route." },
        { "return_to_start", "You have reached the end of the path. \n\nPlease now return to the start." },
        { "experiment_complete", "Experiment Complete!\n\nPlease press the \"esc\" key and click \nexit experiment." },

        { "splash_language", "Language" },
        { "splash_language_keys", "Left / Right arrows: change language" },
        { "splash_controls", "Controls" },
        { "controls_keyboard", "Keyboard only" },
        { "controls_keyboard_help", "Up arrow or W: walk forward    Down arrow or S: walk back\nLeft / Right arrows or A / D: turn" },
        { "controls_mouse_keyboard", "Mouse and keyboard" },
        { "controls_mouse_keyboard_help", "W A S D: walk    Mouse: look around" },
        { "splash_start", "Start" },
        { "splash_press_enter", "or press Enter" },
        { "model_instructions", "Make a map of the town. Drag each building into the square, to where it is in the town as seen from above. You can move the buildings until you press Done." },
        { "model_placed", "Placed: {0} of {1}" },
        { "model_done", "Done" },
        { "model_keys", "Or click a building, then click where it goes. Keyboard: Tab selects a building, arrow keys move it (Shift for bigger steps), Enter finishes." },
    };

    // Scene/prefab text that is replaced wherever it appears (matched on its English wording).
    static readonly string[] SceneTextKeys = { "loading", "trial_complete", "return_to_start", "experiment_complete" };

    static Dictionary<string, string> table = new Dictionary<string, string>(English);

    public static string Language { get; private set; } = DefaultLanguage;
    public static string LanguageName { get; private set; } = "English";
    public static bool IsLoaded { get; private set; }
    public static bool FileLoaded { get; private set; }
    public static readonly List<string> Warnings = new List<string>();

    /// <summary>Raised whenever the text changes (signs refresh themselves).</summary>
    public static event Action Changed;

    public static string Get(string key)
    {
        if (table.TryGetValue(key, out string s)) return s;
        return English.TryGetValue(key, out s) ? s : key;
    }

    public static string Format(string key, params object[] args)
    {
        string pattern = Get(key);
        try { return string.Format(pattern, args); }
        catch (FormatException) { return string.Format(English[key], args); }
    }

    public static string BuildingName(string buildingId) => Get("building." + buildingId);

    /// <summary>
    /// A building name in capitals, as on the signs. Uses the language's rules where they differ
    /// from the default (Turkish and Azerbaijani i -> İ); scripts without case are unchanged.
    /// </summary>
    public static string SignText(string buildingId)
    {
        string name = BuildingName(buildingId);
        if (Language.StartsWith("tr") || Language.StartsWith("az")) name = name.Replace('i', 'İ');
        return name.ToUpperInvariant();
    }

    public static string BuildingName(int index) =>
        index >= 0 && index < BuildingIds.Length ? BuildingName(BuildingIds[index]) : "?";

    public const string IndexFileName = "languages.json";

    public struct LanguageOption { public string code; public string name; }

    /// <summary>Languages offered on the splash screen (always includes the current one).</summary>
    public static readonly List<LanguageOption> Available = new List<LanguageOption>();

    /// <summary>
    /// Finds the languages that can be chosen: every Silcton-Strings/*.json file when the folder can be
    /// listed (Editor, desktop), otherwise the index Silcton-Strings/languages.json, which is rewritten
    /// at every build and can be edited by hand: [{"code": "es", "name": "Español"}, ...].
    /// </summary>
    public static IEnumerator LoadAvailable()
    {
        Available.Clear();
        string folder = Application.streamingAssetsPath + "/" + FolderName;
        if (!folder.Contains("://") && Directory.Exists(folder))
        {
            foreach (string file in Directory.GetFiles(folder, "*.json"))
            {
                if (Path.GetFileName(file) == IndexFileName) continue;
                string text = null;
                try { text = File.ReadAllText(file); } catch (Exception) { }
                AddAvailable(Path.GetFileNameWithoutExtension(file), NameIn(text));
            }
        }
        else
        {
            using (UnityWebRequest request = UnityWebRequest.Get(folder + "/" + IndexFileName))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) ParseIndex(request.downloadHandler.text);
            }
        }
        AddAvailable(Language, LanguageName);
        Available.Sort((a, b) => a.code == b.code ? 0 : a.code == DefaultLanguage ? -1 : b.code == DefaultLanguage ? 1 : string.CompareOrdinal(a.code, b.code));
    }

    /// <summary>Reads a languages.json index into Available.</summary>
    public static void ParseIndex(string json)
    {
        List<object> items = null;
        try { items = MiniJSON.Json.Deserialize(json) as List<object>; } catch (Exception) { }
        if (items == null) return;
        foreach (object item in items)
        {
            if (item is string code) AddAvailable(code, null);
            else if (item is Dictionary<string, object> d && d.TryGetValue("code", out object c) && c is string cs)
                AddAvailable(cs, d.TryGetValue("name", out object n) ? n as string : null);
        }
    }

    /// <summary>The language_name in a strings file, or null.</summary>
    public static string NameIn(string json)
    {
        try
        {
            return MiniJSON.Json.Deserialize(json) is Dictionary<string, object> d &&
                   d.TryGetValue("language_name", out object n) && n is string s && s.Trim().Length > 0 ? s.Trim() : null;
        }
        catch (Exception) { return null; }
    }

    static void AddAvailable(string code, string name)
    {
        if (string.IsNullOrEmpty(code) || !Regex.IsMatch(code, "^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})?$")) return;
        if (Available.Exists(l => l.code == code)) return;
        Available.Add(new LanguageOption { code = code, name = string.IsNullOrEmpty(name) ? code : name });
    }

    /// <summary>Loads the strings file for a language. Synchronous except on WebGL.</summary>
    public static IEnumerator Load(string language)
    {
        language = string.IsNullOrEmpty(language) ? DefaultLanguage : language;
        string path = Application.streamingAssetsPath + "/" + FolderName + "/" + language + ".json";
        string text = null, readError = null;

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
        else readError = $"{path} not found";

        Apply(language, text, readError);
    }

    /// <summary>Sets the language from strings-file text (null = file unavailable).</summary>
    public static void Apply(string language, string jsonText, string readError = null, bool log = true)
    {
        Warnings.Clear();
        table = new Dictionary<string, string>(English);
        Language = string.IsNullOrEmpty(language) ? DefaultLanguage : language;
        LanguageName = Language == DefaultLanguage ? "English" : Language;
        FileLoaded = false;

        Dictionary<string, object> json = null;
        if (jsonText != null)
        {
            try { json = MiniJSON.Json.Deserialize(jsonText) as Dictionary<string, object>; }
            catch (Exception) { json = null; }
            if (json == null) Warnings.Add($"{FolderName}/{Language}.json is not a valid JSON object; using English");
        }
        else if (Language != DefaultLanguage)
            Warnings.Add($"strings file {readError}; using English");

        if (json != null)
        {
            FileLoaded = true;
            var found = new HashSet<string>();
            foreach (var kvp in json)
            {
                if (kvp.Key == "language_name") { if (kvp.Value is string n && n.Trim().Length > 0) LanguageName = n.Trim(); continue; }
                if (kvp.Key.StartsWith("_")) continue; // comments, e.g. "_note"
                if (kvp.Key == "buildings" && kvp.Value is Dictionary<string, object> buildings)
                {
                    foreach (var b in buildings) Set("building." + b.Key, b.Value, found);
                    continue;
                }
                Set(kvp.Key, kvp.Value, found);
            }

            var missing = new List<string>();
            foreach (string key in English.Keys) if (!found.Contains(key)) missing.Add(key);
            if (missing.Count > 0 && Language != DefaultLanguage)
                Warnings.Add($"{Language}.json has no text for {string.Join(", ", missing)}; using English for those");

            if (table.TryGetValue("point_to", out string pointTo) && !pointTo.Contains("{0}"))
            {
                Warnings.Add($"{Language}.json point_to must contain {{0}} where the building name goes; using English");
                table["point_to"] = English["point_to"];
            }
        }

        IsLoaded = true;
        if (log)
        {
            foreach (string w in Warnings) Debug.LogWarning("[SilctonStrings] " + w);
            Debug.Log($"[SilctonStrings] Language {Language} ({LanguageName}), file loaded: {FileLoaded}.");
        }
        Changed?.Invoke();
    }

    static void Set(string key, object value, HashSet<string> found)
    {
        if (!English.ContainsKey(key)) { Warnings.Add($"unknown key '{key}' ignored"); return; }
        if (!(value is string s) || s.Trim().Length == 0) { Warnings.Add($"'{key}' is empty or not text; using English"); return; }
        table[key] = s;
        found.Add(key);
    }

    /// <summary>Records the language in the UXF session settings.</summary>
    public static void ApplyToSession(Session session)
    {
        session.settings.SetValue("language_name", LanguageName);
        session.settings.SetValue("strings_file_loaded", FileLoaded);
        session.settings.SetValue("strings_warnings", string.Join(" | ", Warnings));
        // The names shown, by targetBuildingIndex, and the original Silcton names they stand for.
        var shown = new List<object>();
        var original = new List<object>();
        foreach (string id in BuildingIds) { shown.Add(BuildingName(id)); original.Add(OriginalNames[id]); }
        session.settings.SetValue("building_names", shown);
        session.settings.SetValue("building_original_names", original);
    }

    /// <summary>
    /// Replaces known English messages in every loaded scene (active or not) with the chosen
    /// language. Call after a scene loads or a UI prefab is instantiated.
    /// </summary>
    /// <summary>
    /// Font for on-screen UI text (splash, pointing prompt, messages) in the current language:
    /// Liberation Sans (same metrics as Arial, plus Cyrillic and Greek; Unity's built-in WebGL font
    /// has neither), or Noto Sans SC / JP for Chinese and Japanese. All are in Resources/Fonts.
    /// </summary>
    public static Font UiFont => LoadFont(UiFontName);

    /// <summary>A TextMeshPro font for the current language if the default one lacks its script, else null.</summary>
    public static TMP_FontAsset TmpFontOverride
    {
        get
        {
            if (UiFontName == "SilctonUI") return null;
            if (!tmpFonts.TryGetValue(UiFontName, out TMP_FontAsset asset))
            {
                Font source = LoadFont(UiFontName);
                // Dynamic: glyphs are added to the atlas as text needs them.
                asset = source == null ? null : TMP_FontAsset.CreateFontAsset(source, 90, 9,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                tmpFonts[UiFontName] = asset;
            }
            return asset;
        }
    }

    static string UiFontName =>
        Language.StartsWith("zh") ? "NotoSansSC" : Language.StartsWith("ja") ? "NotoSansJP" : "SilctonUI";

    static Font LoadFont(string name)
    {
        if (!uiFonts.TryGetValue(name, out Font f)) uiFonts[name] = f = Resources.Load<Font>("Fonts/" + name);
        return f;
    }
    static readonly Dictionary<string, Font> uiFonts = new Dictionary<string, Font>();
    static readonly Dictionary<string, TMP_FontAsset> tmpFonts = new Dictionary<string, TMP_FontAsset>();

    /// <summary>Puts a UI text in the current language's font (texts in another font are left alone).</summary>
    public static void ApplyUiFont(UnityEngine.UI.Text t)
    {
        Font f = UiFont;
        if (f != null && t.font != null && (IsBuiltInFont(t.font) || uiFonts.ContainsValue(t.font))) t.font = f;
    }

    public static void TranslateLoadedText()
    {
        foreach (TMP_Text t in UnityEngine.Object.FindObjectsOfType<TMP_Text>(true))
        {
            if (t.GetComponent<BuildingSign>() != null) continue;
            string translated = TranslateSourceText(t.text);
            if (translated != null)
            {
                t.text = translated;
                if (TmpFontOverride != null) t.font = TmpFontOverride;
            }
        }
        foreach (UnityEngine.UI.Text t in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Text>(true))
        {
            ApplyUiFont(t);
            string translated = TranslateSourceText(t.text);
            if (translated != null) t.text = translated;
        }
    }

    /// <summary>The translation of a known English message, or null if the text is not one.</summary>
    public static string TranslateSourceText(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        string normalized = Normalize(text);
        foreach (string key in SceneTextKeys)
            if (Normalize(English[key]) == normalized) return Get(key);
        return null;
    }

    static bool IsBuiltInFont(Font f) => f.name == "Arial" || f.name == "LegacyRuntime";

    static string Normalize(string s) => Regex.Replace(s, @"\s+", " ").Trim();
}
