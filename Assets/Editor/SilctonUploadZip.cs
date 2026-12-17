using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// After every WebGL build, writes &lt;build folder&gt;.zip next to the build folder, ready to upload to
/// ConnectedSpaces. The ZIP holds the folder's contents at its top level (Build/, StreamingAssets/,
/// index.html, ...), which is where ConnectedSpaces looks for StreamingAssets: zipping the folder
/// itself puts them one level down, and the task then runs without its settings and language files.
///
/// For an existing build: Silcton > Build > Make upload ZIP from a WebGL build folder...
/// </summary>
public class SilctonUploadZip : IPostprocessBuildWithReport
{
    public int callbackOrder => 100;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.WebGL) return;
        if (report.summary.result == BuildResult.Failed || report.summary.result == BuildResult.Cancelled) return;
        string zip = Make(report.summary.outputPath, out string problem);
        if (zip != null) Debug.Log("[SilctonUploadZip] Upload ZIP for ConnectedSpaces: " + zip);
        else Debug.LogWarning("[SilctonUploadZip] No upload ZIP made: " + problem);
    }

    [MenuItem("Silcton/Build/Make upload ZIP from a WebGL build folder...")]
    static void Menu()
    {
        string folder = EditorUtility.OpenFolderPanel("WebGL build folder (contains Build and StreamingAssets)", "", "");
        if (string.IsNullOrEmpty(folder)) return;
        string zip = Make(folder, out string problem);
        EditorUtility.DisplayDialog("Upload ZIP", zip != null ? "Made " + zip : "No ZIP made: " + problem, "OK");
        if (zip != null) EditorUtility.RevealInFinder(zip);
    }

    /// <summary>Zips the contents of a WebGL build folder. Returns the ZIP's path, or null with a reason.</summary>
    public static string Make(string buildFolder, out string problem)
    {
        problem = null;
        buildFolder = Path.GetFullPath(buildFolder).TrimEnd('\\', '/');
        if (!Directory.Exists(Path.Combine(buildFolder, "Build")) ||
            !Directory.GetFiles(Path.Combine(buildFolder, "Build"), "*.loader.js").Any())
        { problem = "not a WebGL build folder (no Build/*.loader.js) " + buildFolder; return null; }
        if (!Directory.Exists(Path.Combine(buildFolder, "StreamingAssets")))
        { problem = "the build has no StreamingAssets folder " + buildFolder; return null; }

        string zip = buildFolder + ".zip";
        string temp = zip + ".tmp";
        try
        {
            if (File.Exists(temp)) File.Delete(temp);
            string[] files = Directory.GetFiles(buildFolder, "*", SearchOption.AllDirectories);
            using (FileStream stream = File.Create(temp))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string name = files[i].Substring(buildFolder.Length + 1).Replace('\\', '/');
                    if (name.EndsWith(".meta") || Path.GetFileName(name) == "desktop.ini") continue;
                    EditorUtility.DisplayProgressBar("Upload ZIP", name, (float)i / files.Length);
                    // Already-compressed Unity files gain nothing from deflate.
                    bool packed = name.EndsWith(".br") || name.EndsWith(".gz") || name.EndsWith(".unityweb");
                    ZipArchiveEntry entry = archive.CreateEntry(name, packed ? System.IO.Compression.CompressionLevel.NoCompression
                                                                             : System.IO.Compression.CompressionLevel.Optimal);
                    using (Stream to = entry.Open())
                    using (FileStream from = File.OpenRead(files[i]))
                        from.CopyTo(to);
                }
            }
            if (File.Exists(zip)) File.Delete(zip);
            File.Move(temp, zip);
            return zip;
        }
        catch (System.Exception e)
        {
            problem = e.Message;
            try { if (File.Exists(temp)) File.Delete(temp); } catch (System.Exception) { }
            return null;
        }
        finally { EditorUtility.ClearProgressBar(); }
    }
}
