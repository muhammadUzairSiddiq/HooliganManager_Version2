#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// New-city editor bridge (same pattern as LandscapeEditorBridge): write one command into
    /// .utmp/newcity-command.txt; the result goes to Artifacts/NewCity/editor-status.txt.
    /// Commands: build | build:A1..A4 | checks | camera-match | camera-match:&lt;distance&gt; |
    /// editor-state | open-persistent | refresh.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityEditorBridge
    {
        public const string CommandPath = ".utmp/newcity-command.txt";
        public const string StatusPath = "Artifacts/NewCity/editor-status.txt";

        static NewCityEditorBridge() { EditorApplication.update += Tick; }

        // 24 Dec: Temp/ paths are polled first (watchers/AV hold .utmp and Artifacts files, Win32 1224); every IO is guarded so a locked file never stops the bridge
        public const string CommandPath2 = "Temp/utmp-cmd.txt", StatusPath2 = "Temp/utmp-status.txt";
        static string lastDonePath; static System.DateTime lastDoneStamp;

        public static void WriteStatus(string text)
        {
            foreach (var p in new[] { StatusPath2, StatusPath })
            {
                try { Directory.CreateDirectory(Path.GetDirectoryName(p)); var tmp = p + ".tmp"; File.WriteAllText(tmp, text); if (File.Exists(p)) File.Delete(p); File.Move(tmp, p); }
                catch (Exception) { try { File.WriteAllText(p, text); } catch (Exception) { } }
            }
        }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string path = File.Exists(CommandPath2) ? CommandPath2 : File.Exists(CommandPath) ? CommandPath : null;
            if (path == null) return;
            string command;
            try
            {
                var stamp = File.GetLastWriteTimeUtc(path);
                if (path == lastDonePath && stamp == lastDoneStamp) return;   // already ran; the file could not be removed
                command = File.ReadAllText(path).Trim();
                bool gone = false;
                try { File.Delete(path); gone = !File.Exists(path); } catch (Exception) { }
                if (!gone) { try { File.Move(path, path + ".done"); gone = true; } catch (Exception) { } }
                if (!gone) { try { File.WriteAllText(path, ""); gone = true; } catch (Exception) { } }
                if (!gone) { lastDonePath = path; lastDoneStamp = stamp; }
                if (string.IsNullOrEmpty(command)) return;
            }
            catch (IOException) { return; }   // still being written; read it on a later tick
            Directory.CreateDirectory("Artifacts/NewCity");
            try
            {
                if (command == "build") NewCityBuilder.BuildAll();
                else if (command.StartsWith("build:"))
                {
                    if (!CityAreaCatalog.TryParse(command.Substring(6), out var id)) throw new ArgumentException("Unknown area " + command);
                    NewCityBuilder.BuildAll(id);
                }
                else if (command == "checks") NewCityChecks.Begin();
                else if (command == "wp9-home") NewCityHooliganPlaytest.Begin();
                else if (command == "wp9-oldcity") NewCityHooliganPlaytest.Begin(true);
                else if (command == "wp9-matchday") NewCityHooliganPlaytest.Begin(false, CityAreaId.A2_StadiumQuarter);
                else if (command == "wp9-away") NewCityHooliganPlaytest.Begin(false, CityAreaId.A4_RailwayStationYard);
                else if (command == "wp9-fight") NewCityHooliganPlaytest.BeginWp13("fight");   // 23 Dec: A1 Home crew attacks a rival corner, 3 captures, damage + rout asserted
                else if (command == "progression-police") NewCityPoliceProgressionPlaytest.Begin();   // 23 Dec: fresh isolated Police save, lessons 1-3
                else if (command.StartsWith("clip-sheet:")) { WriteStatus(DateTime.Now.ToString("s") + " OK " + NewCityClipSheet.Run(command.Substring(11))); return; }   // 25 Dec: contact sheet of the clips on a real character
                else if (command == "anim-shots") NewCityAnimShotsPlaytest.Begin();   // 24 Dec animation audit: each role idle / walk / run / actions at close zoom, foot slide + T-pose measured
                else if (command == "lessons-later") NewCityPoliceLaterPlaytest.Begin();   // 24 Dec: Police lessons L8-L10 smoke (skips areas that are not live)
                else if (command == "mounted-scale-check") NewCityHooliganPlaytest.BeginWp13("mounted-scale");   // 24 Dec: rider must scale with its horse at every zoom
                else if (command.StartsWith("wp13-")) NewCityHooliganPlaytest.BeginWp13(command.Substring(5));   // WP13 T5/T6/T8: matchday, away, rts
                else if (command == "prefab-library") NewCityPrefabLibrary.Rebuild();   // WP13 T12: Resources/NewCityPrefabLibrary.asset
                else if (command == "old-char-scan") NewCityOldCharacterScan.Run();   // 19 Dec: no old character in the new city (report Artifacts/NewCity/old-character-scan.txt)
                else if (command == "world-scan") NewCityWorldScan.RunNow("bridge");   // 22 Dec: world UI + old characters in the current Play state
                else if (NewCityNavEdge.Handles(command)) { NewCityNavEdge.Run(command); WriteStatus(DateTime.Now.ToString("s") + " OK " + command); return; }   // 25 Dec: does the walk mesh reach into a wall?
                else if (command == "natural-anims") { WriteStatus(DateTime.Now.ToString("s") + " OK " + NewCityNaturalAnims.Run()); return; }   // 25 Dec: idle and walk with hanging arms
                else if (command == "nav-walls") NewCityNavWallCheck.Run();   // 22 Dec: paths/NavMesh inside buildings, target 0 (Artifacts/NewCity/nav-walls.txt)
                else if (command == "wp6b-portraits") { WriteStatus(DateTime.Now.ToString("s") + " OK wp6b-portraits " + NewCityPortraits.Build()); return; }   // 22 Dec: squad-panel faces from the WP6b bodies
                else if (command == "zoom-limits") NewCityZoomLimits.Begin();
                else if (command == "wp10-stream") HooliganManager.NewCity.EditorTools.NewCityStreamDragCheck.Begin();
                else if (NewCitySeamClean.Handles(command)) NewCitySeamClean.Run(command);   // 25 Dec: fake backdrop houses inside the neighbour area
                else if (NewCityPoliceMissionBot.Handles(command)) NewCityPoliceMissionBot.Begin(command);   // 25 Dec: police-mission:1..8 (0 = endless shift)
                else if (command == "wp10-a1") NewCityPolicePlaytest.Begin(CityAreaId.A1_MarketStreet);
                else if (command == "wp10-a2") NewCityPolicePlaytest.Begin(CityAreaId.A2_StadiumQuarter);
                else if (command == "wp10-a3") NewCityPolicePlaytest.Begin(CityAreaId.A3_CivicSquare);
                else if (command == "wp10-a4") NewCityPolicePlaytest.Begin(CityAreaId.A4_RailwayStationYard);
                else if (command == "captures-a1") NewCityDressCaptures.Begin(CityAreaId.A1_MarketStreet);
                else if (command == "captures-a2") NewCityDressCaptures.Begin();
                else if (command == "captures-a3") NewCityDressCaptures.Begin(CityAreaId.A3_CivicSquare);
                else if (command == "captures-a4") NewCityDressCaptures.Begin(CityAreaId.A4_RailwayStationYard);
                else if (command == "captures-a5") NewCityDressCaptures.Begin(CityAreaId.A5_Seafront);   // 24 Dec: Artifacts/NewCity/Areas/A5..A8/ (after build:A#)
                else if (command == "captures-a6") NewCityDressCaptures.Begin(CityAreaId.A6_NorthEnd);
                else if (command == "captures-a7") NewCityDressCaptures.Begin(CityAreaId.A7_EastDocks);
                else if (command == "captures-a8") NewCityDressCaptures.Begin(CityAreaId.A8_OldTown);
                else if (command == "static-batching-android")
                {
                    // Player settings: static batching on for Android (manager decision, WP8). Public in Unity 6, internal before.
                    var t = typeof(PlayerSettings);
                    var pub = t.GetMethod("SetStaticBatchingForPlatform", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static, null, new[] { typeof(BuildTarget), typeof(bool) }, null);
                    if (pub != null) pub.Invoke(null, new object[] { BuildTarget.Android, true });
                    else t.GetMethod("SetBatchingForPlatform", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { BuildTarget.Android, 1, 0 });
                    AssetDatabase.SaveAssets();
                }
                else if (command.StartsWith("dump-kit:"))
                {
                    // dump-kit:<model name> ... world bounds of kit models placed at the origin, yaw 0 (pivot check)
                    var lines = new System.Collections.Generic.List<string>();
                    var preview = EditorSceneManager.NewPreviewScene();   // never touches the open scene
                    foreach (var name in command.Substring(9).Split(','))
                    {
                        string folder = name.StartsWith("Stadium") ? "Stadium" : name.StartsWith("Station_") ? "Station" : name.StartsWith("PoliceStation_") ? "PoliceStation" : name.StartsWith("Police") || name.StartsWith("Car_") ? "Vehicles" : (name.Contains("_") && !name.StartsWith("Barrier") && !name.StartsWith("Lamp") && !name.StartsWith("Fence") ? "Buildings" : "Props");
                        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Dresser.ArtRoot + "Models/" + folder + "/" + name + ".fbx");
                        if (!model) { lines.Add(name + ": not found in " + folder); continue; }
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, preview);
                        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        var b = new Bounds(); bool any = false;
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                        var lg = go.GetComponent<LODGroup>();
                        lines.Add($"{name} ({folder}): LODs {(lg ? string.Join("/", lg.GetLODs().Select(l => l.screenRelativeTransitionHeight.ToString("0.###"))) : "none")}, mats {string.Join(",", go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).Distinct())}; root rot {go.transform.rotation.eulerAngles}, children {string.Join(" ", go.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Door_Front") || r.name.StartsWith("Light_Head") || r.name.Contains("Panel") || r.name.Contains("Roof")).Take(4).Select(r => r.name + r.bounds.center))}; bounds min {b.min} max {b.max}");
                        UnityEngine.Object.DestroyImmediate(go);
                    }
                    EditorSceneManager.ClosePreviewScene(preview);
                    File.WriteAllLines("Artifacts/NewCity/kit-dump.txt", lines);
                }
                else if (command == "camera-match") NewCityCameraMatch.Begin(null);
                else if (command.StartsWith("camera-match:")) NewCityCameraMatch.Begin(command.Substring(13));
                else if (command == "revert-persistent")   // reopen NewCity_Persistent from disk (only that scene; discards its unsaved edits)
                {
                    if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
                    if (SceneManager.GetActiveScene().path != NewCityBuilder.PersistentPath) throw new InvalidOperationException("Active scene is not NewCity_Persistent.");
                    EditorSceneManager.OpenScene(NewCityBuilder.PersistentPath, OpenSceneMode.Single);
                }
                else if (command == "open-persistent")
                {
                    if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
                    if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Active scene has unsaved changes.");
                    EditorSceneManager.OpenScene(NewCityBuilder.PersistentPath, OpenSceneMode.Single);
                }
                else if (command.StartsWith("batch-report:"))
                {
                    // batch-report:A2 ... which renderers can static-batch, which cannot, and material counts
                    string area = command.Substring(13);
                    var scenePath = Directory.GetFiles(NewCityBuilder.ScenesFolder, "NewCity_" + area + "_*.unity").First().Replace(Path.DirectorySeparatorChar, '/');
                    var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    var lines = new System.Collections.Generic.List<string> { "batch report " + scenePath };
                    var rs = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
                    string Group(Transform t) { var parts = new System.Collections.Generic.List<string>(); for (var p = t; p != null; p = p.parent) parts.Insert(0, p.name); return string.Join("/", parts.Take(3)); }
                    bool St(Renderer r) => GameObjectUtility.AnyStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic);
                    var st = rs.Where(r => St(r) && r is MeshRenderer).ToList(); var dyn = rs.Except(st).ToList();
                    var lods = rs.Count(r => r.GetComponentInParent<LODGroup>());
                    lines.Add($"renderers {rs.Count}: static {st.Count} ({st.SelectMany(r => r.sharedMaterials).Distinct().Count()} materials, {st.Sum(r => r.sharedMaterials.Length)} submesh draws), non-static {dyn.Count}, under LODGroups {lods}");
                    lines.Add("static materials by use:");
                    foreach (var m in st.SelectMany(r => r.sharedMaterials).Where(m => m).GroupBy(m => m).OrderByDescending(x => x.Count()).Take(60)) lines.Add($"  {m.Count(),5} {m.Key.name} [{(m.Key.shader ? m.Key.shader.name : "-")}] {AssetDatabase.GetAssetPath(m.Key)}");
                    lines.Add("non-static by group:");
                    foreach (var grp in dyn.GroupBy(r => Group(r.transform)).OrderByDescending(x => x.Count()).Take(30)) lines.Add($"  {grp.Count(),5} {grp.Key} ({grp.First().GetType().Name})");
                    File.WriteAllLines("Artifacts/NewCity/batch-report-" + area + ".txt", lines);
                    EditorSceneManager.CloseScene(scene, true);
                }
                else if (NewCityMobilePerf.Handles(command)) NewCityMobilePerf.Run(command);   // 22 Dec perf-lane
                else if (NewCityMobileImport.Handles(command)) NewCityMobileImport.Run(command);   // 23 Dec mobile import audit/apply
                else if (HooliganManager.NewCity.EditorTools.NewCityBuildAudit.Handles(command)) HooliganManager.NewCity.EditorTools.NewCityBuildAudit.Run(command);   // 23 Dec build-audit / dev builds
                else if (HooliganManager.NewCity.EditorTools.NewCityTouchAudit.Handles(command)) HooliganManager.NewCity.EditorTools.NewCityTouchAudit.Run(command);   // 23 Dec 48dp tap-target audit
                else if (HooliganManager.NewCity.EditorTools.NewCitySizeAudit.Handles(command)) HooliganManager.NewCity.EditorTools.NewCitySizeAudit.Run(command);   // 23 Dec size-audit
                else if (HooliganManager.NewCity.EditorTools.NewCityBackCheck.Handles(command)) HooliganManager.NewCity.EditorTools.NewCityBackCheck.Run(command);   // 23 Dec back-button decision check
                else if (HooliganManager.NewCity.EditorTools.NewCityShaderWarmupBuild.Handles(command)) HooliganManager.NewCity.EditorTools.NewCityShaderWarmupBuild.Run(command);   // 23 Dec shader-warmup:build
                else if (HooliganManager.NewCity.EditorTools.NewCityStartupCheck.Handles(command)) HooliganManager.NewCity.EditorTools.NewCityStartupCheck.Run(command);   // 23 Dec startup-time
                else if (HooliganManager.NewCity.EditorTools.NewCityShaderWarmupRecord.Handles(command)) HooliganManager.NewCity.EditorTools.NewCityShaderWarmupRecord.Run(command);   // 23 Dec shader-warmup:record / :save
                else if (command == "economy-wp16") HooliganManager.Frontend.EditorTools.EconomyChecks.Begin();   // 22 Dec WP16
                else if (command == "shop-wp16") HooliganManager.Frontend.EditorTools.ShopChecks.Begin();   // 23 Dec WP16 shop/ads/IAP/login playtest
                else if (command == "progression-hooligan") HooliganManager.Frontend.EditorTools.ProgressionChecks.Begin();   // 24 Dec progression levels L1-L3 from a brand-new save
                else if (NewCityShowcase.Handles(command)) NewCityShowcase.Begin(command);   // 25 Dec: client pictures
                else if (NewCitySqaBot.Handles(command)) NewCitySqaBot.Begin(command);   // 25 Dec: a minute of free play per mode, everyone checked against the buildings
                else if (NewCityUiCrawler.Handles(command)) NewCityUiCrawler.Begin(command);   // 25 Dec: presses every button, names every old-looking graphic
                else if (NewCityCampaignBot.Handles(command)) NewCityCampaignBot.Begin(command);   // 25 Dec: plays missions L8-L12
                else if (NewCityTutorialBot.Handles(command)) NewCityTutorialBot.Begin(command);   // 25 Dec: plays the levels by tapping only what the hand points at
                else if (command == "progression-campaign") HooliganManager.Frontend.EditorTools.ProgressionChecks.CampaignDataCheck();   // 24 Dec campaign levels L8-L12 data check
                else if (command == "music-profile") WriteStatus(DateTime.Now.ToString("s") + " OK music-profile " + HooliganManager.Audio.EditorTools.MusicProfileSetup.Build());
                else if (command == "minimap-bake") WriteStatus(DateTime.Now.ToString("s") + " OK " + NewCityMinimapBake.Run());   // 25 Dec: the real city as one minimap picture
                else if (command == "reflection-clean") WriteStatus(DateTime.Now.ToString("s") + " OK " + NewCityReflectionClean.Run());   // 25 Dec: fireflies out of the reflection cubemaps
                else if (command == "car-audit") WriteStatus(DateTime.Now.ToString("s") + " OK " + NewCityCarAudit.Run());   // 25 Dec: do the wheels stand on the road?
                else if (command == "lad-bodies") WriteStatus(DateTime.Now.ToString("s") + " OK " + LadBodyShots.Run());   // 24 Dec: all 50 crew street bodies on one sheet
                else if (command == "portraits") WriteStatus(DateTime.Now.ToString("s") + " OK " + NewCityPortraitShots.Run());   // 24 Dec UI portraits from animation frames
                else if (command == "reimport-audio") { HooliganManager.Frontend.EditorTools.AudioImportRules.Reimport(); WriteStatus(DateTime.Now.ToString("s") + " OK reimport-audio"); }   // 24 Dec: forced reimport with the import rules, then MusicPlaylistImport.Rebuild
                else if (command.StartsWith("max-test:"))   // compile check of the MAX branch in the editor: max-test:on / max-test:off (Standalone only)
                {
                    var t = UnityEditor.Build.NamedBuildTarget.Standalone; var d = PlayerSettings.GetScriptingDefineSymbols(t).Split(';').Where(x => x != "" && x != "APPLOVIN_MAX").ToList();
                    if (command.EndsWith(":on")) d.Add("APPLOVIN_MAX");
                    PlayerSettings.SetScriptingDefineSymbols(t, string.Join(";", d));
                }
                else if (command == "streamer-setup")   // 23 Dec: CityAreaStreamer on the AreaLoader object of NewCity_Persistent
                {
                    var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/NewCity/Scenes/NewCity_Persistent.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
                    var al = UnityEngine.Object.FindFirstObjectByType<HooliganManager.NewCity.AreaLoader>();
                    if (al && !al.GetComponent<HooliganManager.NewCity.CityAreaStreamer>()) { al.gameObject.AddComponent<HooliganManager.NewCity.CityAreaStreamer>(); UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc); }
                    System.IO.File.WriteAllText("Artifacts/NewCity/streamer-setup.txt", al ? "AreaLoader found, streamer present: " + al.GetComponent<HooliganManager.NewCity.CityAreaStreamer>() : "NO AreaLoader in persistent scene");
                }
                else if (command == "wp15-theme") EditorApplication.ExecuteMenuItem("Hooligan/WP15/Create Theme Asset");
                else if (command == "max-define")   // 22 Dec WP14: AppLovin MAX on for Android + iOS
                {
                    foreach (var t in new[] { UnityEditor.Build.NamedBuildTarget.Android, UnityEditor.Build.NamedBuildTarget.iOS })
                    {
                        var d = PlayerSettings.GetScriptingDefineSymbols(t);
                        if (!d.Split(';').Contains("APPLOVIN_MAX")) PlayerSettings.SetScriptingDefineSymbols(t, string.IsNullOrEmpty(d) ? "APPLOVIN_MAX" : d + ";APPLOVIN_MAX");
                    }
                    AssetDatabase.SaveAssets();
                }
                else if (NewCityStreamingLayout.Handles(command)) NewCityStreamingLayout.Run(command);   // 23 Dec perf-lane
                else if (NewCityCrowdRelink.Handles(command)) NewCityCrowdRelink.Run(command);   // 23 Dec perf-lane: re-link lost crowd pose meshes
                else if (NewCityStreamSplit.Handles(command)) NewCityStreamSplit.Run(command);   // 23 Dec perf-lane: core + companion scenes per area
                else if (NewCityPerfBuild.Handles(command)) NewCityPerfBuild.Run(command);   // 23 Dec perf-lane: Windows dev build for perf-frames.txt
                else if (NewCityLightProbes.Handles(command)) NewCityLightProbes.Run(command);   // 23 Dec perf-lane: per-area light probe grid
                else if (NewCityBackdropKit.Handles(command)) NewCityBackdropKit.Run(command);   // 24 Dec perf-lane: kit-building backdrop ring
                else if (NewCityFoliageDiag.Handles(command)) NewCityFoliageDiag.Run(command);
                else if (NewCityRenderReport.Handles(command)) NewCityRenderReport.Run();
                else if (command.StartsWith("gp-shots:")) HooliganManager.Frontend.EditorTools.Wp15GameplayShots.Begin(command.Substring(9));
                else if (command == "wp15-shots") HooliganManager.Frontend.EditorTools.Wp15Shots.Run();
                else if (command.StartsWith("loading-art:capture")) HooliganManager.Frontend.EditorTools.Wp15LoadingArtCapture.Begin(command.Length > 20 ? command.Substring(20) : "");   // 24 Dec: loading backgrounds from the game (loading-art:capture[:home|:police])
                else if (command.StartsWith("motion-strip")) HooliganManager.Frontend.EditorTools.Wp15MotionStrip.Begin(command.Length > 13 ? command.Substring(13) : "");   // 24 Dec: 5-frame UI motion strip (motion-strip:menu / motion-strip:loading), Play mode
                else if (command == "ftue-hooligan") HooliganManager.Frontend.EditorTools.Wp15FtuePlaytest.Begin("hooligan");
                else if (command == "ftue-police") HooliganManager.Frontend.EditorTools.Wp15FtuePlaytest.Begin("police");
                else if (command == "hud-wp15") HooliganManager.Frontend.EditorTools.Wp15HudPlaytest.Begin();
                else if (command == "hud-progression") HooliganManager.Frontend.EditorTools.Wp15HudProgressionCheck.Run();   // 23 Dec: HUD grows by level (edit mode)
                else if (NewCityJourneyBot.Handles(command)) NewCityJourneyBot.Begin(command);   // 25 Dec: menu -> game -> menu like a player
                else if (command == "cafe-dress") NewCityStationCafe.Run();   // 25 Dec: A4 Station Cafe gets a building
                else if (command == "plain-boxes") NewCityPlainBoxes.Run();   // 25 Dec: unfinished looking blocks per area (edit mode)
                else if (command == "free-memory:restore") { EditorUserSettings.standbyImportWorkerCount = 2; EditorUserSettings.idleImportWorkerShutdownDelayMilliseconds = 60000; }   // Unity defaults, also after a script reload dropped the timer below
                else if (command == "free-memory")
                {   // 25 Dec: after hours of play tests the editor and its idle import workers fill the 8 GB PC and every number gets slow. The worker setting is put back.
                    int standby = EditorUserSettings.standbyImportWorkerCount, idle = EditorUserSettings.idleImportWorkerShutdownDelayMilliseconds; double back = EditorApplication.timeSinceStartup + 25;
                    EditorUserSettings.standbyImportWorkerCount = 0; EditorUserSettings.idleImportWorkerShutdownDelayMilliseconds = 1000;
                    void Restore() { if (EditorApplication.timeSinceStartup < back) return; EditorApplication.update -= Restore; EditorUserSettings.standbyImportWorkerCount = standby; EditorUserSettings.idleImportWorkerShutdownDelayMilliseconds = idle; }
                    EditorApplication.update += Restore;
                    EditorUtility.UnloadUnusedAssetsImmediate(true); GC.Collect();
                }
                else if (command == "ui-fit-audit") HooliganManager.Frontend.EditorTools.UiFitAudit.Run();   // 24 Dec: device matrix + notch, edit mode
                else if (command == "ui-gameview-169") HooliganManager.Frontend.EditorTools.UiFitAudit.GameView169();   // 24 Dec: Game view = Android landscape 16:9 reference
                else if (command.StartsWith("ui-fit-audit-live")) { var fitArgs = command.Split(':'); HooliganManager.Frontend.EditorTools.UiFitAudit.RunLive(fitArgs.Length > 1 ? fitArgs[1] : "live", fitArgs.Length > 2 && int.TryParse(fitArgs[2], out var fitLevel) ? fitLevel : 0); }   // Play mode: ui-fit-audit-live:police-L1:1
                else if (command == "refresh") AssetDatabase.Refresh();
                else if (command == "crowd-rebake") File.AppendAllText("Artifacts/NewCity/crowd-rebake.txt", DateTime.Now.ToString("s") + " " + NewCityCrowdPoses.Rebake() + "\n");   // 20 Dec: Mixamo crowd clips
                else if (command == "responsive-wp15") HooliganManager.Frontend.EditorTools.ResponsiveCheckWp15.Run();
                else if (command == "frontend-build") { HooliganManager.UIKit.EditorTools.UiKitGenerator.Generate(); HooliganManager.Frontend.EditorTools.FrontendSceneBuilder.BuildAll(); ShopSceneBuilder.Build(); HooliganManager.Frontend.EditorTools.ConsentSceneBuilder.BuildAll(); HooliganManager.Frontend.EditorTools.SettingsPopupBuilder.Build(); }   // WP14 (kit first: the theme is read by the screens): Login + MainMenu wiring + Shop scene + build order
                else if (command == "frontend-flow") HooliganManager.Frontend.EditorTools.FrontendFlowCheck.Begin();
                else if (command == "responsive-check") HooliganManager.Frontend.EditorTools.ResponsiveCheck.Run();   // WP14 responsive pass, edit mode, 4 resolutions
                else if (command == "frontend-entry") HooliganManager.Frontend.EditorTools.FrontendEntryCheck.Begin();   // WP14: GDPR/Splash hops + menu entry into the new city
                else if (command == "loading-check") HooliganManager.Frontend.EditorTools.LoadingScreenCheck.Begin();   // 24 Dec: paced loading bar, slides, tips
                else if (command == "gameplay-lite:build") GameplayLiteBuilder.Build();   // 24 Dec: Gameplay.unity without the old city
                else if (command == "editor-prefs") { EditorPrefs.SetInt("ScriptCompilationDuringPlay", 1); WriteStatus(DateTime.Now.ToString("s") + " OK editor-prefs ScriptCompilationDuringPlay=" + EditorPrefs.GetInt("ScriptCompilationDuringPlay", -1)); }   // 24 Dec: no mid-Play domain reloads from other lanes' saves
                else if (command == "stop-play")EditorApplication.isPlaying = false;   // recover a run stranded by sleep or a reload
                else if (command == "editor-state")
                {
                    var s = SceneManager.GetActiveScene();
                    WriteStatus($"{DateTime.Now:s} Playing={EditorApplication.isPlaying}; Scene={s.path}; Dirty={s.isDirty}; Areas loaded={AreaLoader.LoadedAreaSceneCount()}; " +
                        $"PlayStart={(UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene ? AssetDatabase.GetAssetPath(UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene) : "none")}; " +
                        $"InputInPlayMode={UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode}; Pipeline={(QualitySettings.renderPipeline ? QualitySettings.renderPipeline.name : "default")}");
                    return;
                }
                else throw new ArgumentException("Unknown new-city command: " + command);
                WriteStatus(DateTime.Now.ToString("s") + " OK " + command);
            }
            catch (Exception e)
            {
                WriteStatus(DateTime.Now.ToString("s") + " FAILED " + command + "\n" + e);
                Debug.LogException(e);
            }
        }
    }
}
#endif
