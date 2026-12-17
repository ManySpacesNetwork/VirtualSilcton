using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu Silcton > Signs: set up translatable building-name signs.
///
///  1. Open one route scene (e.g. Silcton_A_Arrows_Standalone) and choose
///     "Add building signs to this scene". Eight signs appear above the building markers.
///  2. Move, rotate and size each sign over the original lettering, and drag the original
///     letter objects into the sign's Hide Originals list. Save the scene.
///  3. Choose "Copy building signs to the other Silcton scenes". The signs (and the objects
///     they hide) are copied to every other Silcton scene in the build, which share the same town.
/// </summary>
public static class SilctonSignTools
{
    public const string RootName = "Translated Building Signs";

    [MenuItem("Silcton/Signs/Add building signs to this scene")]
    static void AddSigns()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (FindRoot(scene) != null)
        {
            EditorUtility.DisplayDialog("Building signs", $"This scene already has '{RootName}'.", "OK");
            return;
        }

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Add building signs");
        SceneManager.MoveGameObjectToScene(root, scene);

        foreach (string id in SilctonStrings.BuildingIds)
        {
            string english = SilctonStrings.English["building." + id];
            var go = new GameObject($"Sign - {english} (originally {SilctonStrings.OriginalNames[id]})");
            go.transform.SetParent(root.transform, false);

            // Start above the building's pointing-task marker ("Snow diamond" etc.), if there is one.
            GameObject marker = GameObject.Find(SilctonStrings.OriginalNames[id].Split(' ')[0] + " diamond");
            if (marker != null) go.transform.position = marker.transform.position + Vector3.up * 4f;

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = SilctonStrings.SignText(id);
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.black; // the original lettering is black
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.enableAutoSizing = true; // longer translations shrink to fit the sign
            tmp.fontSizeMin = 0.5f;
            tmp.fontSizeMax = 12f;
            tmp.rectTransform.sizeDelta = new Vector2(6f, 1.2f);

            var sign = go.AddComponent<BuildingSign>();
            sign.buildingId = id;

            // Optional plate to cover original letters that cannot be hidden on their own.
            GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            backing.name = "Backing";
            Object.DestroyImmediate(backing.GetComponent<Collider>());
            backing.transform.SetParent(go.transform, false);
            backing.transform.localPosition = new Vector3(0f, 0f, 0.02f); // just behind the text
            backing.transform.localScale = new Vector3(6.4f, 1.6f, 1f);
            backing.SetActive(false);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Building signs",
            "Added 8 signs under '" + RootName + "'.\n\n" +
            "Line each one up over its original sign, drag the original letter objects into Hide Originals, " +
            "then save and use 'Copy building signs to the other Silcton scenes'.", "OK");
    }

    [MenuItem("Silcton/Signs/Copy building signs to the other Silcton scenes")]
    static void CopySigns()
    {
        Scene source = SceneManager.GetActiveScene();
        GameObject root = FindRoot(source);
        if (root == null)
        {
            EditorUtility.DisplayDialog("Building signs", $"This scene has no '{RootName}' to copy.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() || source.isDirty) return;

        List<string> targets = EditorBuildSettings.scenes
            .Where(s => s.enabled && s.path != source.path && Path.GetFileName(s.path).StartsWith("Silcton_"))
            .Select(s => s.path).ToList();
        if (targets.Count == 0)
        {
            EditorUtility.DisplayDialog("Building signs", "No other enabled Silcton scenes in the build settings.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Building signs",
                "Copy the signs from " + source.name + " to:\n\n" + string.Join("\n", targets.Select(Path.GetFileNameWithoutExtension)) +
                "\n\nAny signs already in those scenes are replaced.", "Copy", "Cancel"))
            return;

        // Record where each hidden original sits, so it can be found in the other scenes.
        foreach (BuildingSign sign in root.GetComponentsInChildren<BuildingSign>(true))
            sign.hideOriginalPaths = sign.hideOriginals.Where(g => g != null).Select(g => BuildingSign.PathOf(g.transform)).ToArray();

        var report = new StringBuilder();
        foreach (string path in targets)
        {
            Scene target = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            GameObject old = FindRoot(target);
            if (old != null) Object.DestroyImmediate(old);

            GameObject copy = Object.Instantiate(root);
            copy.name = RootName;
            SceneManager.MoveGameObjectToScene(copy, target);

            int found = 0;
            var missing = new List<string>();
            foreach (BuildingSign sign in copy.GetComponentsInChildren<BuildingSign>(true))
            {
                var resolved = new List<GameObject>();
                foreach (string p in sign.hideOriginalPaths)
                {
                    GameObject go = Resolve(target, p);
                    if (go != null) { resolved.Add(go); found++; }
                    else missing.Add(sign.name + ": " + p);
                }
                sign.hideOriginals = resolved.ToArray();
            }

            EditorSceneManager.MarkSceneDirty(target);
            EditorSceneManager.SaveScene(target);
            EditorSceneManager.CloseScene(target, true);
            report.AppendLine($"{target.name}: copied; {found} original object(s) to hide" +
                              (missing.Count > 0 ? $", {missing.Count} NOT FOUND:\n    " + string.Join("\n    ", missing) : "."));
        }

        Debug.Log("[SilctonSignTools] " + report);
        EditorUtility.DisplayDialog("Building signs", report.ToString(), "OK");
    }

    static GameObject FindRoot(Scene scene) =>
        scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);

    /// <summary>Finds an object from a BuildingSign.PathOf path ("Name#index/Child#index/...").</summary>
    static GameObject Resolve(Scene scene, string path)
    {
        Transform current = null;
        foreach (string part in path.Split('/'))
        {
            int hash = part.LastIndexOf('#');
            string name = hash >= 0 ? part.Substring(0, hash) : part;
            int index = hash >= 0 && int.TryParse(part.Substring(hash + 1), out int i) ? i : -1;

            List<Transform> siblings = current == null
                ? scene.GetRootGameObjects().Select(g => g.transform).ToList()
                : current.Cast<Transform>().ToList();

            Transform next = index >= 0 && index < siblings.Count && siblings[index].name == name ? siblings[index] : null;
            if (next == null)
            {
                var byName = siblings.Where(t => t.name == name).ToList();
                if (byName.Count == 1) next = byName[0];
            }
            if (next == null) return null;
            current = next;
        }
        return current != null ? current.gameObject : null;
    }
}
