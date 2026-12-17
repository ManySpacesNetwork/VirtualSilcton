using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UXF;
using UnityEngine.SceneManagement;
using System.Linq;
using System;

public class GenerateSession : MonoBehaviour
{
    public int scene = 0;
    List<string> routeSequence;
    // Route configuration. Values in StreamingAssets/Silcton-Settings.json override these
    // (see SilctonSettings); these Inspector values are the fallback.
    public List<string> main_routes = new List<string>(){"Silcton_A_Arrows_Standalone","Silcton_B_Arrows_Standalone"};
    public List<string> connecting_route = new List<string>() {"Silcton_C1_Arrows_Standalone","Silcton_C2_Arrows_Standalone"};
    public string pointing_scene = "Silcton_Pointing_Standalone";
    public bool randomize_main_routes = true;
    public bool randomize_connecting_routes = true;
    public GameObject endUI;
    SilctonSettings.Resolved config;
    bool quitting = false;
    void Start()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public void GenerateExperiment(Session session)
    {
        config = SilctonSettings.GetOrResolveNow(ConnectedSpacesLauncher.Launch);
        ApplyRouteConfig(config);
        config.ApplyToSession(session);

        var main   = main_routes;
        var conn   = connecting_route;

        if (randomize_main_routes)
            main.ShuffleInPlace();
        if (randomize_connecting_routes)
            conn.ShuffleInPlace();

        routeSequence = new List<string>();
        routeSequence.AddRange(main);
        routeSequence.AddRange(conn);
        Debug.Log($"Route order → {string.Join(", ", routeSequence)}");

        /* 2 ─ create trials --------------------------------------- */
        Block pathArrows = session.CreateBlock(routeSequence.Count);
        for (int i = 0; i < routeSequence.Count; i++)
            pathArrows.trials[i].settings.SetValue("scene_name", routeSequence[i]);
        routeSequence.Add(pointing_scene);
        Block pointing = session.CreateBlock(1);

        // Launched from ConnectedSpaces: keep the participant UUID exactly as given, so
        // UXF data and ConnectedSpaces records match (each run has its own session_id).
        // Started from the UXF form (Editor / QA preview): append a timestamp so the same
        // typed ID entered twice (re-run, typo correction, two sites) is still unique.
        if (!ConnectedSpacesLauncher.IsHostedLaunch)
        {
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd-HH-mm-ss");
            session.ppid = $"{session.ppid}_{timestamp}";
        }
        Debug.Log(session.ppid);

        // Save participant details immediately (including ppid) so they're on
        // the server even if the participant doesn't complete the full session
        var detailKeys = session.participantDetails != null
            ? session.participantDetails.Keys.Prepend("ppid").ToArray()
            : new string[] { "ppid" };
        UXFDataTable ppDetailsTable = new UXFDataTable(detailKeys);
        var detailRow = new UXFDataRow();
        detailRow.Add(("ppid", session.ppid));
        if (session.participantDetails != null)
            foreach (var kvp in session.participantDetails) detailRow.Add((kvp.Key, kvp.Value));
        ppDetailsTable.AddCompleteRow(detailRow);
        session.SaveDataTable(ppDetailsTable, "participant_details", UXFDataType.ParticipantDetails);

        // Tell ConnectedSpaces which settings this run uses (recorded in its event log).
        var status = config.ToDictionary();
        status["event"] = "session_started";
        status["ppid"] = session.ppid;
        status["route_order"] = string.Join(",", routeSequence);
        ConnectedSpacesBridge.Emit("task_status", status);

        NextTrialScene();
        StartPlayer();
    }

    public void StartPlayer()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        player.GetComponent<FirstPersonController>().enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void NextTrialScene()
    {
        if (scene < Session.instance.Trials.Count())
            SceneManager.LoadScene(routeSequence[scene]);
        scene += 1;
    }


    /// <summary>Use the route configuration from the settings file where it is valid.</summary>
    void ApplyRouteConfig(SilctonSettings.Resolved cfg)
    {
        if (cfg.mainRoutes != null && ScenesInBuild(cfg.mainRoutes, "main_routes", cfg)) main_routes = cfg.mainRoutes;
        if (cfg.connectingRoutes != null && ScenesInBuild(cfg.connectingRoutes, "connecting_routes", cfg)) connecting_route = cfg.connectingRoutes;
        if (cfg.pointingScene != null && ScenesInBuild(new List<string> { cfg.pointingScene }, "pointing_scene", cfg)) pointing_scene = cfg.pointingScene;
        if (cfg.randomizeMainRoutes.HasValue) randomize_main_routes = cfg.randomizeMainRoutes.Value;
        if (cfg.randomizeConnectingRoutes.HasValue) randomize_connecting_routes = cfg.randomizeConnectingRoutes.Value;
    }

    static bool ScenesInBuild(List<string> scenes, string key, SilctonSettings.Resolved cfg)
    {
        foreach (string s in scenes)
        {
            if (!Application.CanStreamedLevelBeLoaded(s))
            {
                string warning = $"settings file {key}: scene '{s}' is not in the build; using the Inspector value";
                cfg.warnings.Add(warning);
                Debug.LogWarning("[SilctonSettings] " + warning);
                return false;
            }
        }
        return true;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (config != null) config.ApplyToPlayer(player);
        AddPlayerTracking();
        Session.instance.NextTrial.Begin();
        Debug.Log("OnSceneLoaded: " + scene.name);
        Debug.Log(mode);
    }

    public void AddPlayerTracking()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        Session.instance.trackedObjects.Clear();

        player.AddComponent<PositionRotationTracker>();
        player.GetComponent<PositionRotationTracker>().objectName = $"player_{Session.instance.currentTrialNum}";
        Session.instance.trackedObjects.Add(player.GetComponent<PositionRotationTracker>());

        // Identify the pointing task by its scene, not by trial number, so sites can
        // configure a different number of routes. (Tracker names keep the old numbering:
        // currentTrialNum here is still the previous trial, so the pointing trial after
        // four routes writes player_4_... as before.)
        if (player.scene.name == pointing_scene)
        {
            player.AddComponent<PointingTracker>();
            player.GetComponent<PointingTracker>().objectName = $"player_{Session.instance.currentTrialNum}";
            player.GetComponent<PointingTracker>().updateType = TrackerUpdateType.Manual;
            Session.instance.trackedObjects.Add(player.GetComponent<PointingTracker>());
        }
    }
    

    public void Quit()
    {
        if (quitting) return; // Quit may be bound to onSessionEnd more than once
        quitting = true;

        // Programmatic end of the task. ConnectedSpaces still asks the participant to
        // confirm, but its portal can use this event once it listens for it.
        ConnectedSpacesBridge.Emit("task_complete", new Dictionary<string, object>
        {
            { "ppid", Session.instance != null ? Session.instance.ppid : string.Empty },
            { "totalTrials", Session.instance != null ? Session.instance.Trials.Count() : 0 },
        });

        Instantiate(endUI);
        #if UNITY_STANDALONE
        Application.Quit();
        #endif
        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
        #endif
    }
}
static class ListShuffleExtension
{
    public static void ShuffleInPlace<T>(this IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}