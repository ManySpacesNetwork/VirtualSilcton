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

    TextMeshPro text;
    TMP_FontAsset sceneFont;

    void OnEnable()
    {
        text = GetComponent<TextMeshPro>();
        SilctonStrings.Changed += Refresh;
        Refresh();
        if (Application.isPlaying) HideOriginals();
    }

    void OnDisable() => SilctonStrings.Changed -= Refresh;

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
