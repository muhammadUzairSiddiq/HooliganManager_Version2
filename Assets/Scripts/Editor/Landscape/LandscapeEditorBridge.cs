#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>Project-local, opt-in commands for repeatable UI migration and visual validation.</summary>
[InitializeOnLoad]
public static class LandscapeEditorBridge
{
    const string CommandPath=".utmp/landscape-command.txt";
    const string OutputPath="Artifacts/LandscapeUI/editor-status.txt";
    static LandscapeEditorBridge() { EditorApplication.update += Tick; }
    static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(CommandPath)) return;
        string command=File.ReadAllText(CommandPath).Trim(); File.Delete(CommandPath);
        Directory.CreateDirectory("Artifacts/LandscapeUI");
        try
        {
            if (command=="inspect")
            {
                var lines=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(c=>c && c.gameObject.scene.IsValid()).Select(c=>c.GetType().Name+" @ "+PathOf(c.transform));
                File.WriteAllLines(OutputPath,lines); return;
            }
            if (command=="recovery-checks") RecoveryChecks.Run();
            else if(command=="ads-checks") AdsChecks.Run();
            else if(command=="redesign-playtest") RedesignPlaytest.Begin();
            else if(command=="reference-layout-check") ReferenceLayoutCheck.Begin();
            else if(command=="minimap-reference-check") MinimapReferenceCheck.Begin();
            else if(command=="city-look-check") MinimapReferenceCheck.Begin(true);
            else if(command=="replace-character-assets") NewCharacterPipeline.Build();
            else if(command=="activate-new-characters") NewCharacterPipeline.Activate();
            else if(command=="replace-crowd-assets") NewCharacterCrowdBuilder.Build();
            else if(command=="new-crowd-preview") NewCharacterCrowdBuilder.PreviewCurrent();
            else if(command=="character-faction-materials") NewCharacterKitBuilder.Build();
            else if(command=="new-character-checks") NewCharacterChecks.Begin();
            else if(command=="police-intervention-checks") NewCharacterChecks.BeginPolice();
            else if(command=="police-career-playtest") PoliceCityPlaytest.Begin();
            else if(command=="police-vehicle-playtest") PoliceVehiclePlaytest.Begin();
            else if(command=="commerce-playtest") CommercePlaytest.Begin();
            else if(command=="purchase-checks") PurchasesChecks.Run();
            else if(command=="production-strategy-playtest") ProductionStrategyPlaytest.Begin();
            else if(command=="guided-tutorial-playtest") GuidedTutorialPlaytest.Begin();
            else if(command=="mobile-tutorial-ui-playtest") GuidedTutorialPlaytest.BeginUiSmoke();
            else if(command=="mobile-tutorial-preview") GuidedTutorialPlaytest.BeginPreview();
            else if(command=="mode-world-matchday-playtest") ModeWorldMatchdayPlaytest.Begin();
            else if(command=="matchday-escort-playtest") ModeWorldMatchdayPlaytest.BeginEscort();
            else if(command=="automatic-matchday-playtest") ModeWorldMatchdayPlaytest.BeginAutomatic();
            else if(command=="away-matchday-playtest") ModeWorldMatchdayPlaytest.BeginAway();
            else if(command=="road-incident-playtest") RoadIncidentPlaytest.Begin();
            else if(command=="police-operations-playtest") PoliceOperationsPlaytest.Begin();
            else if(command=="tactical-map-playtest") TacticalMapPlaytest.Begin();
            else if(command=="crew-tracking-playtest") CrewTrackingPlaytest.Begin();
            else if(command=="home-visual-playtest") HomeVisualPlaytest.Begin();
            else if(command=="retire-legacy-police-van") RetireLegacyPoliceVan.Run();
            else if(command=="perf-probe") PerfProbe.Begin(false);
            else if(command=="perf-probe:wheel") PerfProbe.Begin(true);
            else if(command.StartsWith("perf-probe:label:")) PerfProbe.Begin(false,command.Substring(17));
            else if(command=="train-raid-playtest") TrainRaidPlaytest.Begin();
            else if(command=="presentation-feedback-playtest") PresentationFeedbackPlaytest.Begin();
            else if(command=="prepare-presentation-assets") RedesignAssets.Ensure();
            else if(command=="recovery-build-android") RecoveryBuild.Android();
            else if(command=="client-build-android") RecoveryBuild.AndroidClient();
            else if(command=="compact-build-android") RecoveryBuild.AndroidCompact();
            else if(command=="dirty-scene-copy"){var s=EditorSceneManager.GetActiveScene();Directory.CreateDirectory("Temp/SceneCopy");EditorSceneManager.SaveScene(s,"Temp/SceneCopy/"+s.name+".unity",true);File.WriteAllText(OutputPath,"COPIED "+s.path);return;}
            else if(command=="reload-active-scene"){var s=EditorSceneManager.GetActiveScene();if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop play first.");EditorSceneManager.OpenScene(s.path,OpenSceneMode.Single);File.WriteAllText(OutputPath,"RELOADED "+s.path);return;}
            else if(command=="crowd-coach-playtest") CrowdCoachPlaytest.Begin();
            else if(command=="showcase-video") ShowcaseVideo.Begin();
            else if(command=="line-walker-probe") LineWalkerProbe.Begin();
            else if(command.StartsWith("user-session:start")) UserSessionRecorder.Start(command.Length>19?command.Substring(19):null);
            else if(command.StartsWith("user-session:")) UserSessionRecorder.Command(command);
            else if(command=="editor-state")
            {
                var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                File.WriteAllText(OutputPath,$"Playing={EditorApplication.isPlaying}; Scene={scene.name}; Dirty={scene.isDirty}");return;
            }
            else if(command=="quit-editor")
            {
                if(EditorApplication.isPlaying||UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Quit refused: playing or unsaved scene.");
                EditorApplication.Exit(0);
            }
            else if (command=="enhancement-configure") EnhancementChecks.Configure();
            else if (command=="milestone-one-checks") MilestoneOneChecks.Run();
            else if (command=="milestone-one-play") MilestoneOnePlaytest.Begin();
            else if (command=="enhancement-play") EnhancementPlaytest.Begin();
            else if (command=="enhancement-checks") EnhancementChecks.Run();
            else if (command=="enhancement-build") EnhancementChecks.Build();
            else if (command=="refresh") AssetDatabase.Refresh();
            else if (command=="compile-scripts") UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
            else if (command=="refresh-theme") { AssetDatabase.Refresh(); LandscapeThemeImporter.Import(); }
            else if (command=="city-build") CityGameplayBuilder.Build();
            else if(command=="milestone-checks") MilestoneChecks.Run();
            else if(command=="rts-checks") CityRtsChecks.Run();
            else if(command=="rts-controls-playtest") RtsControlPlaytest.Begin();
            else if(command=="shops-preview")
            {
                var point=CityGameplay.Instance.Locations[2];CameraPanTouchOnly.Instance?.FocusOn(point);
                var replacement=CityLandmarks.ClearNearby(point);
                File.WriteAllText("Artifacts/CityQA/shops-placement.txt","Current "+point+" clear="+CityLandmarks.HasTacticalClearance(point)+" nearest clear="+replacement+" clear="+CityLandmarks.HasTacticalClearance(replacement));
                File.WriteAllLines("Artifacts/CityQA/shops-obstacles.txt",UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r&&r.bounds.SqrDistance(point)<10000&&!r.GetComponentInParent<Canvas>()).Select(r=>r.name+" "+r.bounds+" collider="+(r.GetComponent<Collider>()!=null)));
            }
            else if(command=="character-audit") CharacterProductionAudit.Run();
            else if(command=="character-build") CharacterProductionBuilder.Build();
            else if(command=="role-polish") MixamoRolePipeline.Polish();
            else if(command=="role-retire") RoleCharacterChecks.Retire();
            else if(command=="role-checks") RoleCharacterChecks.Run();
            else if(command=="character-leg-audit") CharacterLegAudit.Run();
            else if(command=="bake-stride-speeds") StrideSpeedBaker.Run();
            else if(command=="police-car-variant") PoliceVehicleArt.Publish();
            else if(command=="role-portraits") MixamoRolePipeline.Portraits();
            else if(command=="role-build") MixamoRolePipeline.Build();
            else if(command=="floreswa-audit") RoleCharacterChecks.Run();
            else if(command=="floreswa-build") MixamoRolePipeline.Build();
            else if(command=="floreswa-crowd") FloreswaCrowdBuilder.Build();
            else if(command=="character-animations") { CharacterProductionBuilder.BuildAnimations(); AssetDatabase.SaveAssets(); }
            else if(command=="character-preview") CharacterProductionAudit.Preview();
            else if(command=="character-gesture-preview") CharacterProductionAudit.Preview(true);
            else if(command=="character-checks") CharacterProductionChecks.Run();
            else if(command=="clothing-topology") ClothingTopologyAudit.Run();
            else if(command=="rts-streaming-probe") CityRtsChecks.BeginStreamingProbe();
            else if(command=="development-preview") CityDevelopmentSystem.Instance?.OpenBoard();
            else if(command=="milestone4-playtest")
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter play mode first.");
                var actions=UnityEngine.Object.FindFirstObjectByType<CityActionSystem>();
                if(!actions)throw new InvalidOperationException("City action system is unavailable.");
                actions.BeginAutomatedPlaytest("Artifacts/CityQA/milestone4-interactive-playtest.txt");
            }
            else if(command=="npc-preview")
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter play mode first.");
                var agent=BattleManager.instance?.PlayerAgents.FirstOrDefault(a=>a&&a.IsAlive);
                var npc=UnityEngine.Object.FindObjectsByType<SocialNpc>(FindObjectsSortMode.None).FirstOrDefault(n=>n&&!n.JoinedCrew);
                if(!agent||!npc)throw new InvalidOperationException("A living crew member and pedestrian are required.");
                Vector3 target=agent.transform.position+Vector3.right*3f;
                if(UnityEngine.AI.NavMesh.SamplePosition(target,out var hit,5f,UnityEngine.AI.NavMesh.AllAreas))
                {
                    var nav=npc.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if(nav&&nav.isOnNavMesh)nav.Warp(hit.position);else npc.transform.position=hit.position;
                }
                npc.Talk();
                if(!NpcConversationUI.Instance||!NpcConversationUI.Instance.IsConversationOpen)throw new InvalidOperationException("Conversation panel did not open.");
            }
            else if(command=="service-checks") CityServiceChecks.Run();
            else if(command=="stadium-preview")
            {
                var city=UnityEngine.Object.FindFirstObjectByType<CityGameplay>();
                if(!city || city.Locations==null || city.Locations.Length<=5)throw new InvalidOperationException("Live home stadium is unavailable.");
                if(GamePopup.AnyOpen)GamePopup.Instance.Hide();
                CameraPanTouchOnly.Instance?.FocusOn(city.Locations[5]);
            }
            else if(command=="operations-preview")
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter play mode first.");
                if(GamePopup.AnyOpen)GamePopup.Instance.Hide();
                var operations=UnityEngine.Object.FindFirstObjectByType<CityOperationsSystem>();
                if(!operations)throw new InvalidOperationException("City operations are unavailable.");
                operations.OpenBoard();
                if(!operations.IsBoardOpen)throw new InvalidOperationException("City operations board did not open.");
            }
            else if(command=="matchday-preview")
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter play mode first.");
                CityOperationsSystem.Instance?.CloseBoard();
                var matchday=UnityEngine.Object.FindFirstObjectByType<StadiumMatchdayActivity>();
                if(!matchday)throw new InvalidOperationException("Home matchday activity is unavailable.");
                CameraPanTouchOnly.Instance?.FocusOn(matchday.transform.position);
                matchday.OpenBriefing();
            }
            else if(command=="operations-debug")
            {
                var operations=UnityEngine.Object.FindFirstObjectByType<CityOperationsSystem>();
                if(!operations)throw new InvalidOperationException("City operations are unavailable.");
                var lines=operations.GetComponentsInChildren<Transform>(true).Select(t=>
                {
                    var rt=t as RectTransform;var canvas=t.GetComponent<Canvas>();var graphic=t.GetComponent<UnityEngine.UI.Graphic>();
                    return PathOf(t)+" | active="+t.gameObject.activeInHierarchy+
                        (rt?" rect="+rt.rect+" pos="+rt.anchoredPosition+" scale="+rt.lossyScale:"")+
                        (canvas?" canvas="+canvas.renderMode+" order="+canvas.sortingOrder+" enabled="+canvas.enabled:"")+
                        (graphic?" color="+graphic.color+" enabled="+graphic.enabled:"");
                });
                File.WriteAllLines(OutputPath,lines);return;
            }
            else if(command=="operations-playtest")
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter play mode first.");
                var operations=UnityEngine.Object.FindFirstObjectByType<CityOperationsSystem>();
                if(!operations)throw new InvalidOperationException("City operations are unavailable.");
                operations.CloseBoard();
                operations.BeginAutomatedPlaytest("Artifacts/CityQA/city-operations-playtest.txt");
            }
            else if(command.StartsWith("activity-preview:"))
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter play mode first.");
                string activityName=command.Substring("activity-preview:".Length);
                var activity=UnityEngine.Object.FindObjectsByType<CityLifeActivity>(FindObjectsSortMode.None)
                    .FirstOrDefault(a=>a.ActivityType.IndexOf(activityName,StringComparison.OrdinalIgnoreCase)>=0);
                if(!activity)throw new InvalidOperationException("Social activity not found: "+activityName);
                CameraPanTouchOnly.Instance?.FocusOn(activity.transform.position);
            }
            else if(command=="away-preview")
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter play mode first.");
                CityGameplay.HomeMode=false;
                if(GameManager.Data!=null)GameManager.Data.LastSelectedDestination="East Docks";
                UnityEngine.SceneManagement.SceneManager.LoadScene("Gameplay");
            }
            else if(command=="home-preview")
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter play mode first.");
                CityGameplay.HomeMode=true;
                UnityEngine.SceneManagement.SceneManager.LoadScene("Gameplay");
            }
            else if(command=="android-review-build" || command=="milestone-one-build")
            {
                if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop play mode before building.");
                Directory.CreateDirectory("Artifacts/Builds");
                File.WriteAllText("Artifacts/Builds/android-build.txt","BUILDING "+DateTime.Now.ToString("s"));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                    locationPathName=command=="milestone-one-build" ? "Artifacts/Builds/Hooligan-Milestone-01-Review.apk" : "Artifacts/Builds/Hooligan-Milestone-3-Campaign-Review.apk",target=BuildTarget.Android,options=BuildOptions.None
                });
                File.WriteAllText("Artifacts/Builds/android-build.txt",report.summary.result+"\nErrors: "+report.summary.totalErrors+"\nWarnings: "+report.summary.totalWarnings+"\nSize: "+report.summary.totalSize+"\nDuration: "+report.summary.totalTime);
                if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new InvalidOperationException("Android build did not succeed.");
            }
            else if(command=="city-report") CityGameplayBuilder.Report();
            else if (command=="city-inspect")
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                var rows = scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true))
                    .Select(r=>PathOf(r.transform)+" | center="+r.bounds.center.ToString("F2")+" size="+r.bounds.size.ToString("F2")+" collider="+(r.GetComponent<Collider>()!=null));
                File.WriteAllLines("Artifacts/LandscapeUI/city-geometry.txt",rows);
            }
            else if (command=="build") LandscapeSceneBuilder.ApplyAll();
            else if (command.StartsWith("size:")) LandscapeSceneBuilder.SetGameViewSize(command.Substring(5));
            else if (command=="play") EditorApplication.isPlaying=true;
            else if (command=="stop") { if(EditorApplication.isPlaying && BattleManager.instance) BattleManager.instance.PersistBattleProgress(); EditorApplication.isPlaying=false; }
            else if (command.StartsWith("page:")) UnityEngine.Object.FindFirstObjectByType<LandscapeFrontEnd>()?.Navigate(command.Substring(5));
            else if (command.StartsWith("scene:"))
            {
                string name=command.Substring(6);
                if (name!="MainMenu" && name!="DashboardScene" && name!="GameScene" && name!="Gameplay") throw new InvalidOperationException("Unknown UI scene");
                if (EditorApplication.isPlaying) UnityEngine.SceneManagement.SceneManager.LoadScene(name);
                else EditorSceneManager.OpenScene("Assets/Scenes/"+name+".unity");
            }
            else if (command=="capture-city") GameplaySnapshotCapture.StartFromCommandLine();
            else if (command=="apply-city-shots") GameplaySnapshotCapture.ApplySavedShots();
            else if (command.StartsWith("capture:"))
            {
                string name=command.Substring(8);
                if (name.IndexOfAny(Path.GetInvalidFileNameChars())>=0) throw new InvalidOperationException("Invalid capture name");
                ScreenCapture.CaptureScreenshot("Artifacts/LandscapeUI/"+name+".png");
            }
            else if (command=="validate") LandscapeSceneBuilder.Validate();
            else if (command=="smoke") LandscapeSceneBuilder.SmokeTest();
            else if (command=="result") LandscapeSceneBuilder.PreviewResult();
            File.WriteAllText(OutputPath, DateTime.Now.ToString("s")+" OK "+command);
        }
        catch(Exception e) { File.WriteAllText(OutputPath,e.ToString()); Debug.LogException(e); }
    }
    static string PathOf(Transform t) => t.parent ? PathOf(t.parent)+"/"+t.name : t.name;
}
#endif

#if UNITY_EDITOR
[InitializeOnLoad]
public static class ReferenceLayoutCheck
{
    const string Key="HM.ReferenceLayoutCheck",Report="Artifacts/Recovery/reference-layout-check.txt";
    static int stage,orderBeforeDrag;static double until,next;static Vector3 start;static UnityEngine.InputSystem.Mouse mouse;
    static readonly System.Collections.Generic.List<string> rows=new System.Collections.Generic.List<string>();
    static ReferenceLayoutCheck(){if(SessionState.GetBool(Key,false))SaveDataInLocal.EditorSaveOverride=Path.GetFullPath("Artifacts/Recovery/reference-layout-save.json");EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
    public static void Begin()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Start check from edit mode.");
        SessionState.SetString(Key+".old",SaveDataInLocal.EditorSaveOverride??"");SaveDataInLocal.EditorSaveOverride=Path.GetFullPath("Artifacts/Recovery/reference-layout-save.json");
        var d=new PlayerData{PlayerName="Reference layout check",RecoveryVersion=1,RecoveryGuidedStart=false,FirstSessionCoachHidden=true,Money=5000};
        foreach(var name in new[]{"Brick","Dex","Ash"})d.RecruitedAgents.Add(new AgentData(name));SaveDataInLocal.DataSave(d);
        File.WriteAllText(Report,"RUNNING");SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange s)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(s==PlayModeStateChange.EnteredPlayMode){stage=0;rows.Clear();until=EditorApplication.timeSinceStartup+180;CityGameplay.HomeMode=true;LandscapeSceneBuilder.SetGameViewSize("1280x720");UnityEngine.SceneManagement.SceneManager.LoadScene("Gameplay");}
        if(s==PlayModeStateChange.EnteredEditMode){SaveDataInLocal.EditorSaveOverride=SessionState.GetString(Key+".old","");SessionState.SetBool(Key,false);}
    }
    static void Check(bool ok,string s){rows.Add((ok?"PASS ":"FAIL ")+s);File.WriteAllLines(Report,rows);}
    static void Finish(){rows.Add($"RESULT {rows.Count(s=>s.StartsWith("PASS "))} passed, {rows.Count(s=>s.StartsWith("FAIL "))} failed");rows.Add("Isolated editor smoke check, injected mouse wheel and right-drag; not device or full campaign acceptance.");File.WriteAllLines(Report,rows);if(mouse!=null)UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState());EditorApplication.isPlaying=false;}
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
        if(EditorApplication.timeSinceStartup>until){Check(false,"Scene/input watchdog");Finish();return;}
        if(!ModernCityHud.Instance||!BattleManager.instance||!BattleManager.instance.BattleActive||!CameraPanTouchOnly.Instance)return;
        if(EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+1;
        try
        {
            var camera=Camera.main;var selection=AgentSelectionManager.instance;
            if(stage==0)
            {
                selection.SelectAll(false);RtsGestureController.Instance.Cancel();
                Check(GameObject.Find("SelectedMembers")&&GameObject.Find("CrewAccess"),"Portrait roster and crew access share the squad card");
                Check(LiveMiniMap.Instance && LiveMiniMap.Instance.MapCamera.cullingMask != 0,"Minimap camera renders city geometry");
                mouse=UnityEngine.InputSystem.Mouse.current;if(mouse==null){Check(false,"Mouse unavailable");Finish();return;}
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=new Vector2(Screen.width*.6f,Screen.height*.55f)});
            }
            else if(stage==1){start=camera.transform.position;UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=new Vector2(Screen.width*.6f,Screen.height*.55f),scroll=new Vector2(0,120)});}
            else if(stage==2){Check(Mathf.Abs(camera.transform.position.y-start.y)>.05f,"Mouse wheel changes actual camera height");start=camera.transform.position;UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=new Vector2(Screen.width*.6f,Screen.height*.55f),buttons=2});}
            else if(stage==3){UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=new Vector2(Screen.width*.6f+100,Screen.height*.55f),delta=new Vector2(100,0),buttons=2});}
            else if(stage==4){Check(Vector3.Distance(camera.transform.position,start)>.1f,"Right mouse drag pans actual camera");UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState());ScreenCapture.CaptureScreenshot("Artifacts/Recovery/reference-layout-world.png");}
            else if(stage==5){start=camera.transform.position;orderBeforeDrag=BattleManager.instance.PlayerAgents[0].OrderRevision;UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=new Vector2(Screen.width*.6f,Screen.height*.55f),buttons=1});next=EditorApplication.timeSinceStartup+.12;}
            else if(stage==6){UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=new Vector2(Screen.width*.6f+100,Screen.height*.55f),delta=new Vector2(100,0),buttons=1});next=EditorApplication.timeSinceStartup+.12;}
            else if(stage==7){UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=new Vector2(Screen.width*.6f+100,Screen.height*.55f)});}
            else if(stage==8){Check(Vector3.Distance(camera.transform.position,start)>.1f,"Left mouse drag pans actual camera");Check(BattleManager.instance.PlayerAgents[0].OrderRevision==orderBeforeDrag,"Releasing a camera drag does not order crew to move");ScreenCapture.CaptureScreenshot("Artifacts/Recovery/reference-layout-world.png");}
            else if(stage==9){Finish();return;}
            stage++;
        }
        catch(Exception e){Check(false,e.ToString());Finish();}
    }
}

[InitializeOnLoad]
public static class MinimapReferenceCheck
{
    const string Key = "HM.MinimapReferenceCheck";
    const string Folder = "Artifacts/Recovery/";
    static bool CityLook => SessionState.GetBool(Key + ".cityLook", false);
    static string Report => Folder + (CityLook ? "city-look-check.txt" : "reference-hud-alignment-check.txt");
    static string Save => Folder + (CityLook ? "city-look-save.json" : "reference-hud-alignment-save.json");
    static readonly System.Collections.Generic.List<string> Results = new();
    static double deadline, next;
    static int stage;
    static float initialZoom;
    static AgentController member;
    static Vector3 focusBeforeDrag;
    static int renderCountBeforeDrag;
    static int orderBeforeDrag;
    static int newsBeforeCommands;

    static MinimapReferenceCheck()
    {
        if (SessionState.GetBool(Key, false))
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    public static void Begin(bool cityLook = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Start the minimap check from edit mode.");
        Directory.CreateDirectory(Folder);
        SessionState.SetBool(Key + ".cityLook", cityLook);
        SessionState.SetString(Key + ".previousSave", SaveDataInLocal.EditorSaveOverride ?? "");
        SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        var data = new PlayerData
        {
            PlayerName = "Minimap reference check", RecoveryVersion = 1,
            RecoveryGuidedStart = false, FirstSessionCoachHidden = true, Money = 5000
        };
        data.RecruitedAgents.Add(new AgentData("Brick", 0));
        data.RecruitedAgents.Add(new AgentData("Dex", 1));
        data.RecruitedAgents.Add(new AgentData("Ash", 2));
        SaveDataInLocal.DataSave(data);
        File.WriteAllText(Report, "RUNNING");
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            Results.Clear();
            stage = 0;
            next = 0;
            deadline = EditorApplication.timeSinceStartup + 120;
            CityGameplay.HomeMode = true;
            LandscapeSceneBuilder.SetGameViewSize("960x540");
            UnityEngine.SceneManagement.SceneManager.LoadScene("Gameplay");
        }
        if (change == PlayModeStateChange.EnteredEditMode)
        {
            SaveDataInLocal.EditorSaveOverride = SessionState.GetString(Key + ".previousSave", "");
            SessionState.SetBool(Key, false);
            SessionState.SetBool(Key + ".cityLook", false);
        }
    }

    static void Check(bool passed, string description)
    {
        Results.Add((passed ? "PASS " : "FAIL ") + description);
        File.WriteAllLines(Report, Results);
    }

    static void Finish()
    {
        Results.Add($"RESULT {Results.Count(row => row.StartsWith("PASS "))} passed, {Results.Count(row => row.StartsWith("FAIL "))} failed");
        File.WriteAllLines(Report, Results);
        EditorApplication.isPlaying = false;
    }

    static void Tick()
    {
        if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        if (now > deadline)
        {
            Check(false, "Timed out waiting for Gameplay and its minimap");
            Finish();
            return;
        }
        var map = LiveMiniMap.Instance;
        var battle = BattleManager.instance;
        if (!map || !map.MapFrame || !map.MapCamera || !battle || !battle.BattleActive || now < next) return;
        next = now + 2;
        try
        {
            var camera = map.MapCamera;
            var controls = map.MapFrame.parent.Find("Border");
            switch (stage++)
            {
                case 0:
                    member = battle.PlayerAgents.First(actor => actor && actor.IsAlive);
                    AgentSelectionManager.instance.SelectAll(false);
                    break;
                case 1:
                    Check(map.MapFrame.gameObject.activeInHierarchy && !LiveMiniMap.IsExpanded,
                        "Compact minimap is visible");
                    Check(Vector3.Dot(camera.transform.forward, Vector3.down) is > .5f and < .99f && HasCityDetail(camera.targetTexture),
                        "Angled camera renders city detail into the minimap");
                    var groundPoint = new Vector3(member.transform.position.x, 0, member.transform.position.z);
                    Check(Vector3.Distance(groundPoint, map.MapToWorld(map.WorldToMap(groundPoint))) < .1f,
                        "Angled map projection round-trips the same ground position");
                    Check(map.GeneratedMarkersReady && map.CountedHomeMembers == battle.PlayerAgents.Count(actor => actor && actor.IsAlive),
                        "All four generated marker sprites are loaded and crew counts match the live roster");
                    Check(map.MapFrame.GetComponentsInChildren<UnityEngine.UI.Image>().Any(image =>
                        image.name == "Icon" && image.rectTransform.rect.width >= 50) &&
                        map.MapFrame.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Any(label => label.fontSize >= 22 && int.TryParse(label.text, out _)),
                        "Live map shows 50+ unit avatars and larger numeric badges");
                    Check(new[] { "ZoomIn", "ZoomOut", "LocateSelected" }.All(name => ControlReceivesPointer(controls.Find(name))),
                        "All three rail controls receive pointer input");
                    initialZoom = camera.orthographicSize;
                    controls.Find("ZoomIn").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    break;
                case 2:
                    Check(camera.orthographicSize < initialZoom, "Plus control zooms the live camera in");
                    controls.Find("ZoomOut").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    break;
                case 3:
                    Check(Mathf.Approximately(camera.orthographicSize, initialZoom), "Minus control restores the previous zoom");
                    controls.Find("LocateSelected").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    break;
                case 4:
                    var located = AgentSelectionManager.LastPicked;
                    Check(located && Vector2.Distance(map.WorldToMap(located.transform.position), Vector2.one * .5f) < .15f,
                        "Locate control centers the world and minimap on the selected crew");
                    var squad = GameObject.Find("SelectionCoach").transform;
                    var cards = squad.GetComponentsInChildren<UnityEngine.UI.RawImage>()
                        .Where(image => image.name == "MemberProfile" && image.enabled && image.texture).ToArray();
                    Check(cards.Length == 3 && cards.Select(card => (card.texture, card.uvRect)).Distinct().Count() == 3 &&
                        squad.Find("CrewAccess") && !GameObject.Find("MapDetails"),
                        "Three selected members show distinct profiles and Crew / Find is in the squad header");
                    Check(!squad.Find("Selection").GetComponent<TMPro.TextMeshProUGUI>().isTextTruncated &&
                        !squad.Find("CrewAccess/Label").GetComponent<TMPro.TextMeshProUGUI>().isTextTruncated,
                        "Squad title and Crew control fit without ellipses");
                    Check(FitsScreen((RectTransform)squad) && FitsScreen(CityNewsFeed.Instance.PanelBounds) &&
                        FitsScreen(map.MapFrame) && FitsScreen((RectTransform)GameObject.Find("ReferenceCommands").transform),
                        $"Squad, news, minimap and orders fit the {Screen.width}x{Screen.height} viewport");
                    var journey = GameObject.Find("Journey");
                    var objectives = journey.GetComponentsInChildren<TMPro.TextMeshProUGUI>()
                        .Where(label => label.name.StartsWith("ObjectiveTitle")).ToArray();
                    Check(objectives.Length == 4 && objectives.All(label => !label.isTextTruncated),
                        "Four objective titles fit at the small preview size");
                    var objectiveBounds = GuidedCityTutorial.ScreenRect((RectTransform)journey.transform);
                    var newsBounds = GuidedCityTutorial.ScreenRect(CityNewsFeed.Instance.PanelBounds);
                    var squadBounds = GuidedCityTutorial.ScreenRect((RectTransform)squad);
                    Check(Mathf.Abs(objectiveBounds.xMin - newsBounds.xMin) < 1 && Mathf.Abs(newsBounds.xMin - squadBounds.xMin) < 1 &&
                        squadBounds.width > newsBounds.width && squadBounds.height < 200 &&
                        Mathf.Abs(objectiveBounds.yMin - newsBounds.yMax) < 5 && Mathf.Abs(newsBounds.yMin - squadBounds.yMax) < 5,
                        "Expanded objectives and news share a left edge with the smaller, wider squad panel");
                    var topBar = GameObject.Find("CityTop").transform;
                    Check(new[] { "Cash", "Crew", "Reputation", "Morale", "PoliceHeat", "Matchday" }.All(name =>
                        topBar.Find("StatusFields/" + name + "/Icon")?.GetComponent<UnityEngine.UI.RawImage>().texture) &&
                        ControlReceivesPointer(topBar.Find("Manage")) && ControlReceivesPointer(topBar.Find("Base")),
                        "All six live top-bar fields have reference icons and both brand and menu are clickable");
                    CheckPortraitAtlas(squad);
                    CheckLongRoster(squad, battle.PlayerAgents.Where(actor => actor && actor.IsAlive).ToArray());
                    var main = Camera.main;
                    var mainData = main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                    var mapData = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                    Check(main.GetComponent<CityGameplayGrade>() && mainData.renderPostProcessing && !mapData.renderPostProcessing,
                        "The normal gameplay camera has its color grade and the minimap keeps its lightweight pass");
                    Check(Mathf.Abs(main.transform.eulerAngles.x - 42) < 1 && Mathf.Abs(main.fieldOfView - 42) < 1 &&
                        Mathf.Abs(main.transform.position.y - 32) < 2,
                        $"Closer main-camera profile is live at height {main.transform.position.y:0.0}, pitch {main.transform.eulerAngles.x:0.0}, FOV {main.fieldOfView:0.0}");
                    var homeMesh = HomeTerritorySystem.Instance.GetComponentInChildren<ReferenceTerritoryWash>();
                    var rivalMeshes = UnityEngine.Object.FindObjectsByType<GangArea>(FindObjectsSortMode.None);
                    Check(homeMesh && GeometryMatches(homeMesh, HomeTerritorySystem.Instance.WorldBounds) &&
                        rivalMeshes.Length > 0 && rivalMeshes.All(rival =>
                            GeometryMatches(rival.GetComponentInChildren<ReferenceTerritoryWash>(), rival.GroundBounds)),
                        "Home and rival ground fills share the live minimap footprint and have no raised walls");
                    ScreenCapture.CaptureScreenshot(Folder + (CityLook ? "city-look-home-960x540.png" : "reference-hud-live-960x540.png"));
                    if (CityLook)
                    {
                        var grade = main.GetComponent<CityGameplayGrade>();
                        var shader = Resources.Load<Shader>("CityTextures/CitySurfaceDetail");
                        var detailedFacade = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                            .Any(renderer => renderer.name.StartsWith("residental_building_") &&
                                renderer.sharedMaterials.Any(material => material && material.shader == shader));
                        Check(grade && grade.DetailedSurfaceCount > 200 && shader && shader.isSupported &&
                            !ShaderUtil.ShaderHasError(shader) && detailedFacade,
                            $"The detail shader renders ground and façades on {(grade ? grade.DetailedSurfaceCount : 0)} actual city meshes");
                        var volume = main.GetComponent<UnityEngine.Rendering.Volume>();
                        Check(volume && volume.profile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bloom) &&
                            bloom.IsActive() && bloom.maxIterations.value == 2 && main.allowHDR && !camera.allowHDR,
                            "Selective HDR bloom runs on the main camera while the minimap keeps its low-cost settings");
                    }
                    break;
                case 5:
                    var commandBar = GameObject.Find("ReferenceCommands").transform;
                    newsBeforeCommands = CityNewsFeed.Instance.EntryCount;
                    var attack = commandBar.Find("Command1");
                    Check(ControlReceivesPointer(attack), "Attack button is reachable in the small preview");
                    attack.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    var feedback = commandBar.Find("OrderFeedback/OrderInstruction").GetComponent<TMPro.TextMeshProUGUI>();
                    Check(feedback.text.Contains("Tap a rival group") && CityNewsFeed.Instance.EntryCount == newsBeforeCommands,
                        "Attack targeting guidance goes to the order strip without creating city news");
                    commandBar.Find("Command3").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Check(feedback.text.Contains("point A") && CityNewsFeed.Instance.EntryCount == newsBeforeCommands,
                        "Patrol point A guidance appears immediately above the buttons");
                    var pointA = member.transform.position;
                    RtsGestureController.Instance.AcceptTargetPoint(pointA);
                    Check(feedback.text.Contains("point B") && CityNewsFeed.Instance.EntryCount == newsBeforeCommands,
                        "Choosing the first patrol point changes the prompt to point B");
                    RtsGestureController.Instance.AcceptTargetPoint(pointA + Vector3.right * 8);
                    Check(feedback.text.Contains("Confirm the route") && CityNewsFeed.Instance.EntryCount == newsBeforeCommands,
                        "Choosing the second point requests confirmation in the order strip");
                    RtsGestureController.Instance.Cancel();
                    controls.Find("LocateSelected").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    next = now + .7;
                    break;
                case 6:
                    focusBeforeDrag = CityActivityStreaming.GroundFocus(Camera.main);
                    orderBeforeDrag = member.OrderRevision;
                    renderCountBeforeDrag = map.CompactTerrainRenderCount;
                    QueueMouse(.51f, 0, 2);
                    next = now + .09;
                    break;
                case 7:
                    QueueMouse(.61f, Screen.width * .10f, 2);
                    next = now + .09;
                    break;
                case 8:
                    QueueMouse(.61f, 0, 0);
                    next = now + .35;
                    break;
                case 9:
                    var focus = CityActivityStreaming.GroundFocus(Camera.main);
                    var uv = map.WorldToMap(focus);
                    Check(Vector3.Distance(focusBeforeDrag, focus) > 1 && Vector2.Distance(uv, Vector2.one * .5f) < .01f &&
                        member.OrderRevision == orderBeforeDrag,
                        "Right drag after recenter pans gameplay and minimap together without issuing a crew order");
                    Check(map.TryProjectDisplayedTerrain(focus, out var displayed) && Vector2.Distance(displayed, uv) < .01f &&
                        map.CompactTerrainRenderCount - renderCountBeforeDrag <= 1,
                        "Panning keeps terrain and markers aligned while reusing the terrain render");
                    break;
                case 10:
                    CameraPanTouchOnly.Instance.FocusOn(CityGameplay.Instance.Locations[5]);
                    break;
                case 11:
                    ScreenCapture.CaptureScreenshot(Folder + (CityLook ? "city-look-stadium-960x540.png" : "reference-hud-matchday-960x540.png"));
                    break;
                case 12:
                    var menu = GameObject.Find("CityTop").transform.Find("Manage").GetComponent<UnityEngine.UI.Button>();
                    menu.onClick.Invoke();
                    Check(ModernCityHud.Instance.SheetOpen && GameObject.Find("FocusedSheet").GetComponentsInChildren<TMPro.TextMeshProUGUI>()
                        .Any(label => label.text == "PAUSE GAME"), "Top-bar menu opens management and exposes Pause");
                    ModernCityHud.Instance.CloseSheet();
                    var access = GameObject.Find("SelectionCoach").transform.Find("CrewAccess").GetComponent<UnityEngine.UI.Button>();
                    access.onClick.Invoke();
                    Check(ModernCityHud.Instance.SheetOpen && GameObject.Find("FocusedSheet").GetComponentsInChildren<UnityEngine.UI.RawImage>()
                        .Count(image => image.name == "CrewFace" && image.texture) == battle.PlayerAgents.Count(agent => agent && agent.IsAlive),
                        "Crew opens the real roster with the same generated portraits");
                    ModernCityHud.Instance.CloseSheet();
                    break;
                case 13:
                    if (!CityLook)
                    {
                        Finish();
                        return;
                    }
                    LandscapeSceneBuilder.SetGameViewSize("1600x900");
                    // Residential block near the tram line, with walls, roofs, crossings and parked traffic in frame.
                    CameraPanTouchOnly.Instance.FocusOn(new Vector3(397.5f, 0, 57f));
                    break;
                case 14:
                    Check(Screen.width == 1600 && Screen.height == 900, "City detail is captured at 1600 × 900");
                    ScreenCapture.CaptureScreenshot(Folder + "city-look-district-1600x900.png");
                    break;
                default:
                    Finish();
                    break;
            }
        }
        catch (Exception error)
        {
            Check(false, error.ToString());
            Finish();
        }
    }

    static bool GeometryMatches(ReferenceTerritoryWash surface, Bounds expected)
    {
        if (!surface) return false;
        var rendered = surface.GetComponent<MeshRenderer>().bounds;
        return Mathf.Abs(rendered.size.x - expected.size.x) < .1f &&
            Mathf.Abs(rendered.size.z - expected.size.z) < .1f && rendered.size.y < .1f &&
            !surface.GetComponent<Collider>();
    }

    static void CheckPortraitAtlas(Transform squad)
    {
        var view = squad.GetComponentInParent<ReferenceM2Presentation>();
        var roster = GameManager.Data.RecruitedAgents;
        int before = roster.Count;
        var probe = new GameObject("Portrait verification").AddComponent<UnityEngine.UI.RawImage>();
        try
        {
            var snake = new AgentData("Snake", 0);
            roster.Add(snake);
            while (roster.Count < 16) roster.Add(new AgentData("Portrait " + roster.Count));
            view.UpdatePortraitAssignments();
            var crops = new System.Collections.Generic.HashSet<Rect>();
            foreach (var agent in roster.Take(16))
            {
                view.SetPortrait(probe, agent);
                crops.Add(probe.uvRect);
            }
            view.SetPortrait(probe, roster.First(agent => agent.AgentName == "Ash"));
            var ash = probe.uvRect;
            view.SetPortrait(probe, snake);
            Check(probe.texture && crops.Count == 16 && probe.uvRect != ash,
                "The loaded atlas assigns sixteen distinct portrait crops, including separate Ash and Snake faces");
        }
        finally
        {
            roster.RemoveRange(before, roster.Count - before);
            view.UpdatePortraitAssignments();
            UnityEngine.Object.Destroy(probe.gameObject);
        }
    }

    static void CheckLongRoster(Transform squad, AgentController[] realCrew)
    {
        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var selection = AgentSelectionManager.instance;
        var list = (System.Collections.Generic.List<AgentController>)typeof(AgentSelectionManager)
            .GetField("_selected", fields).GetValue(selection);
        var view = squad.GetComponentInParent<ReferenceM2Presentation>();
        var refresh = typeof(ReferenceM2Presentation).GetMethod("RefreshCrew", fields);
        var before = list.ToArray();
        var scroll = squad.Find("SelectedMembers").GetComponent<UnityEngine.UI.ScrollRect>();
        try
        {
            list.Clear();
            for (int i = 0; i < 119; i++) list.Add(realCrew[0]);
            list.Add(realCrew[^1]);
            refresh.Invoke(view, null);
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0;
            scroll.onValueChanged.Invoke(scroll.normalizedPosition);
            bool reachedEnd = squad.GetComponentsInChildren<TMPro.TextMeshProUGUI>()
                .Any(label => label.name == "MemberName" && label.text == realCrew[^1].Data.AgentName);
            Check(scroll.vertical && !scroll.horizontal && reachedEnd && scroll.content.childCount < 10,
                "A 120-row selection scrolls to its final member with fewer than ten instantiated cards");
        }
        finally
        {
            list.Clear();
            list.AddRange(before);
            refresh.Invoke(view, null);
            scroll.verticalNormalizedPosition = 1;
            scroll.onValueChanged.Invoke(scroll.normalizedPosition);
        }
    }

    static bool HasCityDetail(RenderTexture target)
    {
        if (!target) return false;
        var previous = RenderTexture.active;
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            return pixels.GetPixels32().Distinct().Take(21).Count() == 21;
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(pixels);
        }
    }

    static bool ControlReceivesPointer(Transform control)
    {
        var events = UnityEngine.EventSystems.EventSystem.current;
        if (!control || !events) return false;
        var pointer = new UnityEngine.EventSystems.PointerEventData(events)
        {
            position = GuidedCityTutorial.ScreenRect((RectTransform)control).center
        };
        var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        events.RaycastAll(pointer, hits);
        return hits.Count > 0 && hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>() == control.GetComponent<UnityEngine.UI.Button>();
    }

    static bool FitsScreen(RectTransform rect)
    {
        if (!rect) return false;
        var bounds = GuidedCityTutorial.ScreenRect(rect);
        return bounds.xMin >= -1 && bounds.yMin >= -1 && bounds.xMax <= Screen.width + 1 && bounds.yMax <= Screen.height + 1;
    }

    static void QueueMouse(float x, float delta, ushort buttons)
    {
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) throw new InvalidOperationException("Mouse input is unavailable.");
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState
        {
            position = new Vector2(Screen.width * x, Screen.height * .63f),
            delta = new Vector2(delta, 0), buttons = buttons
        });
    }
}
#endif






