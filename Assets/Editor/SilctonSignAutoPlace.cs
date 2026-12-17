using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu Silcton > Signs > Place building signs automatically (all scenes).
///
/// Each original sign (BATTY_HOUSE1, ...) is a black 3D-letter mesh in front of a sign board (the
/// board, with its direction arrow, is a separate object and stays). For every Silcton scene in the
/// build this tool places a BuildingSign (live text) over the letters: same position, facing and
/// tilt (the boards lean back about 31 degrees) and capital height, fitted to the original lettering's
/// width (longer translations shrink), with the letters' depth (BuildingSign stacks copies of the text
/// behind it at run time), and lists
/// the original letters under Hide Originals (hidden only while the task runs).
/// Running it again replaces the signs it made before.
/// </summary>
public static class SilctonSignAutoPlace
{
    // Original sign objects in the town model, in SilctonStrings.BuildingIds order.
    public static readonly string[] OriginalSignNames =
    {
        "BATTY_HOUSE1", "LYNCH_STATION_1_1", "HARRIS_HALL1", "HARVEY_HOUSE1",
        "GOLLEDGE_HALL1", "SNOW_CHURCH1", "SAUER_CENTER1", "TOBLER_MUSEUM1",
    };

    const float FrontGap = 0.006f;       // m in front of the original letter faces

    [MenuItem("Silcton/Signs/Place building signs automatically (all scenes)")]
    static void Menu()
    {
        if (!EditorUtility.DisplayDialog("Building signs",
                "Place translatable signs over the eight original building signs in every Silcton scene " +
                "in the build, replacing any made before? The scenes are saved.", "Place signs", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string report = PlaceAll();
        EditorUtility.DisplayDialog("Building signs", report, "OK");
    }

    /// <summary>Also callable in batch mode: -executeMethod SilctonSignAutoPlace.PlaceAllBatch</summary>
    public static void PlaceAllBatch() => Debug.Log("[SilctonSignAutoPlace]\n" + PlaceAll());

    public static string PlaceAll()
    {
        string previous = SceneManager.GetActiveScene().path;
        var report = new StringBuilder();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (!s.enabled || !System.IO.Path.GetFileName(s.path).StartsWith("Silcton_")) continue;
            Scene scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
            if (!HasOriginalSigns(scene)) { report.AppendLine(scene.name + ": no town signs; skipped."); continue; }
            report.AppendLine(scene.name + ": " + PlaceInScene(scene));
            EditorSceneManager.SaveScene(scene);
        }
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        return report.ToString();
    }

    // Scenes without the town (e.g. model building) have none of the original signs.
    static bool HasOriginalSigns(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
             .Any(t => OriginalSignNames.Contains(t.name));

    /// <summary>Places the signs in one open scene (not saved). Returns a one-line summary.</summary>
    public static string PlaceInScene(Scene scene)
    {
        GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == SilctonSignTools.RootName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(SilctonSignTools.RootName); // at the origin, unrotated
        SceneManager.MoveGameObjectToScene(root, scene);

        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        var placed = new List<string>();
        var problems = new List<string>();
        for (int i = 0; i < OriginalSignNames.Length; i++)
        {
            // Some names occur twice (an empty copy); use the one that holds the lettering mesh.
            var matches = all.Where(t => t.name == OriginalSignNames[i] &&
                                         t.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh != null)).ToList();
            if (matches.Count != 1) { problems.Add($"{OriginalSignNames[i]} found {matches.Count} times"); continue; }
            string problem = PlaceSign(root.transform, matches[0], SilctonStrings.BuildingIds[i]);
            if (problem != null) problems.Add(OriginalSignNames[i] + ": " + problem); else placed.Add(SilctonStrings.BuildingIds[i]);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        return $"{placed.Count} signs placed" + (problems.Count > 0 ? "; PROBLEMS: " + string.Join("; ", problems) : ".");
    }

    static string PlaceSign(Transform root, Transform original, string buildingId)
    {
        MeshFilter mf = original.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null);
        if (mf == null) return "no mesh";
        MeshRenderer mr = mf.GetComponent<MeshRenderer>();
        Mesh mesh = mf.sharedMesh;
        Vector3[] world = mesh.vertices.Select(v => mf.transform.TransformPoint(v)).ToArray();

        var letterVerts = world.ToList();

        // ---- sign frame: the plane of the letters (the boards lean back about 31 degrees). Its normal
        // is the direction in which the letter vertices vary least.
        Vector3 c = letterVerts.Aggregate(Vector3.zero, (s, v) => s + v) / letterVerts.Count;
        Vector3 normal = LeastVarianceAxis(letterVerts, c);

        // The original signs are one-sided; the readable side faces the building's pointing-task marker.
        GameObject marker = GameObject.Find(SilctonStrings.OriginalNames[buildingId].Split(' ')[0] + " diamond");
        if (marker == null) return "no pointing-task marker to tell the sign's front";
        Vector3 toMarker = marker.transform.position - c; toMarker.y = 0f;
        Vector3 normalFlat = normal; normalFlat.y = 0f;
        Vector3 front = Vector3.Dot(toMarker, normalFlat) >= 0 ? normal : -normal;
        Vector3 forward = -front;                                          // TextMeshPro is read looking along +forward
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, forward).normalized; // "up" on the sign, tilted with it
        Vector3 right = Vector3.Cross(up, forward);                         // reading direction as seen from the front

        float R(Vector3 p) => Vector3.Dot(p - c, right);
        float U(Vector3 p) => Vector3.Dot(p - c, up);
        float lMin = letterVerts.Min(R), lMax = letterVerts.Max(R);
        float yMin = letterVerts.Min(U), yMax = letterVerts.Max(U);
        float frontFace = letterVerts.Max(v => Vector3.Dot(v - c, front));
        float letterDepth = frontFace - letterVerts.Min(v => Vector3.Dot(v - c, front));

        // ---- text box: the original lettering's width (this font is wider, so it is fitted inside)
        float width = lMax - lMin;
        float boxMin = lMin + 0.015f * width, boxMax = lMax - 0.015f * width;

        // ---- the live-text sign
        string english = SilctonStrings.English["building." + buildingId];
        var go = new GameObject($"Sign - {english} (originally {SilctonStrings.OriginalNames[buildingId]})");
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(
            c + right * ((boxMin + boxMax) / 2f) + up * ((yMin + yMax) / 2f) + front * (frontFace + FrontGap),
            Quaternion.LookRotation(forward, up));

        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = SilctonStrings.SignText(buildingId);
        tmp.color = mr != null && mr.sharedMaterial != null && mr.sharedMaterial.HasProperty("_Color") ? mr.sharedMaterial.color : Color.black;
        tmp.fontStyle = FontStyles.Bold; // capitals come from SilctonStrings.SignText, as the originals
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.margin = Vector4.zero;

        // Font size whose capitals are as tall as the original letters; longer names shrink to the box.
        tmp.fontSize = 10f;
        tmp.text = "H";
        tmp.ForceMeshUpdate();
        TMP_CharacterInfo h = tmp.textInfo.characterInfo[0];
        float capPer10 = h.topLeft.y - h.bottomLeft.y; // glyph height of a capital at font size 10
        float fontSize = capPer10 > 0f ? 10f * (yMax - yMin) / capPer10 : 3f;
        tmp.text = SilctonStrings.SignText(buildingId);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = fontSize;
        tmp.fontSizeMin = fontSize * 0.35f;
        tmp.rectTransform.sizeDelta = new Vector2(boxMax - boxMin, (yMax - yMin) * 2.2f);

        var sign = go.AddComponent<BuildingSign>();
        Debug.Log($"[SilctonSignAutoPlace] {buildingId}: letters {lMin:0.00}..{lMax:0.00} x {yMax - yMin:0.000} m, " +
                  $"depth {letterDepth:0.000} m, tilt {90f - Vector3.Angle(front, Vector3.up):0.0} deg, " +
                  $"text box {boxMin:0.00}..{boxMax:0.00}, font size {fontSize:0.00}");
        sign.buildingId = buildingId;
        sign.depth = letterDepth + FrontGap;
        sign.hideOriginals = new[] { mf.gameObject };
        sign.hideOriginalPaths = new[] { BuildingSign.PathOf(mf.transform) };

        return null;
    }

    /// <summary>Unit axis along which the points vary least (eigenvector of the covariance).</summary>
    static Vector3 LeastVarianceAxis(List<Vector3> points, Vector3 c)
    {
        var a = new double[3, 3];
        foreach (Vector3 p in points)
        {
            Vector3 d = p - c;
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) a[i, j] += d[i] * d[j];
        }
        // Jacobi rotations
        var v = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
        for (int sweep = 0; sweep < 50; sweep++)
            for (int p = 0; p < 3; p++)
                for (int q = p + 1; q < 3; q++)
                {
                    if (System.Math.Abs(a[p, q]) < 1e-12) continue;
                    double th = 0.5 * System.Math.Atan2(2 * a[p, q], a[q, q] - a[p, p]);
                    double cs = System.Math.Cos(th), sn = System.Math.Sin(th);
                    for (int k = 0; k < 3; k++) { double kp = a[k, p], kq = a[k, q]; a[k, p] = cs * kp - sn * kq; a[k, q] = sn * kp + cs * kq; }
                    for (int k = 0; k < 3; k++) { double pk = a[p, k], qk = a[q, k]; a[p, k] = cs * pk - sn * qk; a[q, k] = sn * pk + cs * qk; }
                    for (int k = 0; k < 3; k++) { double kp = v[k, p], kq = v[k, q]; v[k, p] = cs * kp - sn * kq; v[k, q] = sn * kp + cs * kq; }
                }
        int m = 0;
        for (int i = 1; i < 3; i++) if (a[i, i] < a[m, m]) m = i;
        return new Vector3((float)v[0, m], (float)v[1, m], (float)v[2, m]).normalized;
    }
}
