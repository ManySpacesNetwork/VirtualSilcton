using UnityEngine;
using System.Runtime.InteropServices;

/// <summary>
/// Injects a "Fullscreen" button into the browser page at startup.
/// Works regardless of what HTML wrapper the server uses.
/// Attach this to any persistent GameObject in your startup scene.
/// </summary>
public class FullscreenPrompt : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void InjectFullscreenButton();
#endif

    void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        InjectFullscreenButton();
#endif
    }
}
