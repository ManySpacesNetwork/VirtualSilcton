using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Writes StreamingAssets/Silcton-Strings/languages.json, the list of languages offered on the splash
/// screen, from the strings files in that folder. Runs before every build (a WebGL build cannot list a
/// folder) and from the menu Silcton > Languages > Update language list. If you add a strings file to a
/// finished build, add it to languages.json there by hand.
/// </summary>
public class SilctonLanguageIndex : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report) => Write();

    [MenuItem("Silcton/Languages/Update language list")]
    public static void Write()
    {
        string folder = Path.Combine(Application.dataPath, "StreamingAssets", SilctonStrings.FolderName);
        if (!Directory.Exists(folder)) return;
        var entries = new List<string>();
        foreach (string file in Directory.GetFiles(folder, "*.json").OrderBy(f => f))
        {
            if (Path.GetFileName(file) == SilctonStrings.IndexFileName) continue;
            string code = Path.GetFileNameWithoutExtension(file);
            string name = SilctonStrings.NameIn(File.ReadAllText(file)) ?? code;
            entries.Add($"  {{ \"code\": \"{Escape(code)}\", \"name\": \"{Escape(name)}\" }}");
        }
        string json = "[\n" + string.Join(",\n", entries) + "\n]\n";
        string path = Path.Combine(folder, SilctonStrings.IndexFileName);
        if (!File.Exists(path) || File.ReadAllText(path) != json)
        {
            File.WriteAllText(path, json);
            AssetDatabase.Refresh();
        }
        Debug.Log($"[SilctonLanguageIndex] {entries.Count} language(s) in {SilctonStrings.IndexFileName}.");
    }

    static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
