using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Sends events to the ConnectedSpaces player page (window.ConnectedSpacesBridge), which relays
/// them to the ConnectedSpaces portal. Event types the page accepts: task_complete, task_data,
/// trial, trial_event, task_progress, task_error, task_status.
/// Outside a WebGL build, or when the page has no bridge, events are only logged.
/// </summary>
public static class ConnectedSpacesBridge
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void CS_Emit(string eventType, string jsonPayload);
#endif

    public static void Emit(string eventType, Dictionary<string, object> payload)
    {
        string json = MiniJSON.Json.Serialize(payload ?? new Dictionary<string, object>());
#if UNITY_WEBGL && !UNITY_EDITOR
        try { CS_Emit(eventType, json); }
        catch (Exception e) { Debug.LogWarning($"[ConnectedSpaces] Could not emit {eventType}: {e.Message}"); }
#else
        Debug.Log($"[ConnectedSpaces] {eventType} {json}");
#endif
    }
}
