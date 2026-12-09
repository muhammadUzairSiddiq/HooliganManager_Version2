#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Records one real Police Mode career as a review video (MP4, captions burned in):
/// shift 1 (SEND, ARREST, escort + booking, patrol, a late-risk call, END SHIFT grade), then
/// shift 2 (build the station: garage 2 / medical / CCTV, barrier down, a marching firm turned
/// back at the cordon, the stadium clash in the MATCH phase). Everything on screen is the live
/// game; the script only plays the player's taps. Isolated firm + police saves.
/// Trigger: write "police-video" to .utmp/police-command.txt (polled by PoliceCorePlaytest).
/// </summary>
[InitializeOnLoad]
public static class PoliceShowcaseVideo
{
    const string Key="HM.PoliceShowcaseVideo",Folder="Artifacts/Recovery/PoliceVideo/",SavePath=Folder+"police-video-firm.json",
        Video=Folder+"police-mode.mp4",Beats=Folder+"beats.txt",Report=Folder+"police-video-report.txt";
    static readonly List<string> log=new List<string>();
    static bool running,finished;
    static double deadline;
    static bool menuLoadIssued;
    const string GameViewSize="1920x1080";
    static PoliceShowcaseVideo()
    {
        if(SessionState.GetBool(Key,false))SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(SavePath);
        EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;
    }
    [MenuItem("Hooligan/Recovery/Record Police Mode video")]
    public static void Begin()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Start from edit mode.");
        Directory.CreateDirectory(Folder);if(File.Exists(Beats))File.Delete(Beats);
        SessionState.SetString(Key+".previous",SaveDataInLocal.EditorSaveOverride??"");
        SessionState.SetInt(Key+".marker",PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey,-1));
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey,1);SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(SavePath);
        var firm=new PlayerData{PlayerName="Police Video Firm",Money=2500,CurrentLevel=2,RecoveryVersion=RecoveryProgression.Version};
        firm.RecruitedAgents.Add(new AgentData("Firm Reserve"));SaveDataInLocal.DataSave(firm);
        if(File.Exists(SavePath+".police.json"))File.Delete(SavePath+".police.json");
        SessionState.SetBool(Key,true);File.WriteAllText(Report,"RUNNING "+DateTime.UtcNow.ToString("O"));
        EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {log.Clear();running=finished=false;deadline=EditorApplication.timeSinceStartup+150;LandscapeSceneBuilder.SetGameViewSize("1920x1080");SceneManager.LoadScene("MainMenu");}
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key,false);SaveDataInLocal.EditorSaveOverride=SessionState.GetString(Key+".previous","");
            int marker=SessionState.GetInt(Key+".marker",-1);if(marker<0)PlayerPrefs.DeleteKey(GameCacheBootstrap.InstallMarkerKey);else PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey,marker);
        }
    }
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||finished)return;
        // Play-mode domain reload resets statics; re-arm the watchdog instead of expiring at once.
        if(deadline<=0)deadline=EditorApplication.timeSinceStartup+150;
        // EnteredPlayMode can fire before this domain exists; issue the menu load here once if needed.
        if(!menuLoadIssued&&!GameManager.instance&&SceneManager.GetActiveScene().name!="MainMenu"){menuLoadIssued=true;LandscapeSceneBuilder.SetGameViewSize(GameViewSize);SceneManager.LoadScene("MainMenu");}
        if(EditorApplication.timeSinceStartup>deadline){Finish("Police video watchdog expired.");return;}
        if(running||!GameManager.instance||!GameData.instance)return;
        running=true;deadline=EditorApplication.timeSinceStartup+1200;
        var host=new GameObject("Police Video Runner");UnityEngine.Object.DontDestroyOnLoad(host);host.AddComponent<PoliceCareerTestRunner>().StartCoroutine(Observe(Run()));
    }
    static IEnumerator Observe(IEnumerator routine)
    {
        while(true)
        {
            bool more=false;object current=null;
            try{more=routine.MoveNext();if(more)current=routine.Current;}
            catch(Exception error){Finish(error.ToString());yield break;}
            if(!more){Finish(null);yield break;}yield return current;
        }
    }
    static float VideoTime=>GameplayVideoRecorder.Active?GameplayVideoRecorder.Active.Frames/30f:0;
    static string beatName;static float beatStart;
    static void Beat(string name,string caption){EndBeat();beatName=name;beatStart=VideoTime;GameplayVideoRecorder.Caption=caption;Log($"{VideoTime:0.0}s {name}");}
    static void EndBeat(){if(beatName==null)return;File.AppendAllText(Beats,$"{beatStart:0.00}\t{VideoTime:0.00}\t{beatName}\n");beatName=null;}
    static void Log(string line){log.Add(line);File.WriteAllLines(Report,log);}
    static void Finish(string error)
    {
        if(finished)return;finished=true;EndBeat();
        if(error!=null)log.Add("ERROR "+error);
        if(GameplayVideoRecorder.Active){log.Add($"VIDEO {Video} {GameplayVideoRecorder.Active.Frames/30f:0.0}s");GameplayVideoRecorder.Active.Finish();}
        log.Add("Editor Play mode recording at 1920x1080 (encoded 1280x720). Not a device recording.");
        log.Add("UTC "+DateTime.UtcNow.ToString("O"));File.WriteAllLines(Report,log);Time.timeScale=1;
        if(PoliceCityMode.Active)PoliceCityMode.ExitToMenu();EditorApplication.isPlaying=false;
    }
    static IEnumerator Until(Func<bool> done,float seconds){float end=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<end)yield return null;}
    /// <summary>Waits while the camera follows a moving point (an officer, a suspect).</summary>
    static IEnumerator Follow(Func<Vector3> point,Func<bool> done,float seconds)
    {
        float end=Time.realtimeSinceStartup+seconds,next=0;
        while(!done()&&Time.realtimeSinceStartup<end){if(Time.realtimeSinceStartup>=next){next=Time.realtimeSinceStartup+.6f;CameraPanTouchOnly.Instance?.FocusOn(point());}yield return null;}
    }
    static IEnumerator Hold(float seconds){yield return new WaitForSecondsRealtime(seconds);}
    static Button Find(string name)=>UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(b=>b.name==name&&b.GetComponentInParent<Canvas>()?.name=="PoliceCommandCanvas");
    static void Tap(string name){var b=Find(name);if(b)b.onClick.Invoke();else Log("missing button "+name);}

    static IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(2);
        PoliceCityMode.Launch(true);
        // The video shows the core loop; the guided tutorial has its own check (guided-tutorial suite).
        if(PoliceCityMode.Career!=null)PoliceCityMode.Career.PoliceTutorialRequired=false;
        yield return Until(()=>PoliceCityMode.Instance&&PoliceCityMode.Instance.Ready,90);
        var mode=PoliceCityMode.Instance;if(!mode||!mode.Ready){Log("Police mode did not load");yield break;}
        if(GuidedCityTutorial.Instance)GuidedCityTutorial.Instance.gameObject.SetActive(false);
        var career=PoliceCityMode.Career;var select=AgentSelectionManager.instance;
        if(mode.CrowdOperations)mode.CrowdOperations.enabled=false;
        foreach(var m in BattleManager.instance.PlayerAgents)m.Data.Speed=9;
        yield return new WaitForSecondsRealtime(1);
        GameplayVideoRecorder.Begin(Video);

        Beat("intro","POLICE MODE · keep law and order. Your officers report at the station.");
        CameraPanTouchOnly.Instance?.FocusOn(mode.Station);yield return Hold(5);

        var shop=career.calls[0];var route=career.calls[1];
        Beat("call","A call comes in. The coach names it, the place and the time left.");
        yield return Hold(4);
        Beat("send","SEND: the nearest free officer takes the call. No menus.");
        Tap("Send");
        var responder=BattleManager.instance.PlayerAgents.FirstOrDefault(a=>a&&Vector3.Distance(a.CommandDestination,shop.suspectPosition)<3)??BattleManager.instance.PlayerAgents[0];
        Time.timeScale=2.5f;
        yield return Follow(()=>responder.transform.position,()=>shop.state>=1,60);
        Time.timeScale=1;
        Beat("found","Suspect identified. Select an officer, ARREST, tap the suspect.");
        var suspect=mode.GetSuspect(shop);CameraPanTouchOnly.Instance?.FocusOn(suspect.transform.position);yield return Hold(2);
        select.DeselectAll();select.ToggleSelect(responder);yield return Hold(1);
        select.CommandSelectedAttack();yield return Hold(1);select.CommandSelectedAttackTarget(suspect);
        yield return Follow(()=>suspect.transform.position,()=>shop.state>=3,40);
        Beat("escort","Detained. The same officer walks the suspect to the station.");
        Time.timeScale=2.5f;
        yield return Follow(()=>suspect?suspect.transform.position:mode.Station,()=>shop.state==4,90);
        Time.timeScale=1;
        Beat("booked","Booked at the station. Integrity and morale rise.");
        CameraPanTouchOnly.Instance?.FocusOn(mode.Station);yield return Hold(4);

        Beat("patrol","PATROL: one officer walks the beat, A to B, until you change it.");
        var walker=BattleManager.instance.PlayerAgents.First(a=>a&&a.IsAlive&&a!=responder);
        select.DeselectAll();select.ToggleSelect(walker);yield return Hold(1);
        Time.timeScale=3;
        for(int i=0;i<3;i++)
        {
            int k=i;walker.CommandGuard(new Bounds(mode.PatrolPoints[i],new Vector3(14,8,14)));
            yield return Follow(()=>walker.transform.position,()=>career.patrolChecks.Contains(k),50);
        }
        select.DeselectAll();
        if(career.shiftClock<route.appearAt-14){career.shiftClock=route.appearAt-14;}
        Time.timeScale=1;
        Beat("warning","Dispatch warns before a call arrives. Keep an officer free.");
        yield return Until(()=>career.shiftClock>=route.appearAt,20);
        Beat("route","KEEP THE STATION ROUTE OPEN · SEND, then hold the street 15 seconds.");
        Tap("Send");CameraPanTouchOnly.Instance?.FocusOn(route.suspectPosition);
        Time.timeScale=3;
        yield return Follow(()=>route.suspectPosition,()=>route.state==4,90);
        Time.timeScale=1;
        Beat("endshift","Every call closed. END SHIFT: graded A-D on response time and bookings.");
        yield return Hold(2);Tap("Send");yield return Hold(5);
        Log($"Shift 1 grade {career.lastGrade} trust {career.trust} money {career.officers.Money}");

        Beat("nextshift","NEXT SHIFT: same career, new calls.");
        Tap("Send");yield return new WaitForSecondsRealtime(2);
        yield return Until(()=>PoliceCityMode.Instance&&PoliceCityMode.Instance.Ready,90);
        mode=PoliceCityMode.Instance;career=PoliceCityMode.Career;select=AgentSelectionManager.instance;
        if(GuidedCityTutorial.Instance)GuidedCityTutorial.Instance.gameObject.SetActive(false);
        foreach(var m in BattleManager.instance.PlayerAgents)m.Data.Speed=9;
        CameraPanTouchOnly.Instance?.FocusOn(mode.Station);yield return Hold(3);

        Beat("station","Run the station: GARAGE 2 adds a second patrol car, MEDICAL heals, CCTV warns early.");
        career.officers.Money=Mathf.Max(career.officers.Money,3400);
        mode.OpenDispatch();yield return Hold(3);
        Tap("Buygarage");yield return Hold(1.5f);Tap("Buymedical");yield return Hold(1.5f);Tap("Buycctv");yield return Hold(2.5f);
        mode.CloseDispatch();CameraPanTouchOnly.Instance?.FocusOn(mode.Station);yield return Hold(4);

        foreach(var c in career.calls)if(c.kind!=4&&c.state<4){c.state=4;c.resolution="BOOKED";}
        var barrier=career.calls.FirstOrDefault(c=>c.kind==4);
        if(barrier!=null)
        {
            career.shiftClock=barrier.appearAt-28;
            Beat("cctv","PREPARATION · CCTV spots trouble 30 seconds ahead.");
            yield return Until(()=>career.shiftClock>=barrier.appearAt,40);
            Beat("barrier","ARRIVALS · a crowd barrier is down on the walk to the ground.");
            CameraPanTouchOnly.Instance?.FocusOn(barrier.suspectPosition);yield return Hold(3);
            Tap("Send");Time.timeScale=3;
            yield return Follow(()=>barrier.suspectPosition,()=>barrier.state==4,90);
            Time.timeScale=1;Beat("barrierup","Barrier back up. The route is safe.");yield return Hold(3);
        }

        var city=CityGameplay.Instance;
        var march=new PoliceCallData{id="S"+career.shift+":march",title="FIRM MARCHING ON THE GROUND",detail="An away firm is marching along the waterfront toward the ground. Put 2 officers on the cordon and hold it 12 seconds.",kind=3,location=8,appearAt=career.shiftClock+1,responseWindow=60,positioned=true,suspectPosition=CityGameplay.ReachableApproach(mode.Station,city.Locations[8])};
        career.calls.Add(march);
        Beat("march","An away firm is marching. SEND 2 officers to the cordon before they arrive.");
        yield return Hold(1.5f);CameraPanTouchOnly.Instance?.FocusOn(march.suspectPosition);yield return Hold(3);
        Tap("Send");Time.timeScale=2.5f;
        yield return Follow(()=>march.suspectPosition,()=>march.state==4,100);
        Time.timeScale=1;Beat("turned","Cordon held. The firm turns back.");yield return Hold(4);

        if(mode.CrowdOperations)
        {
            // The clash builds for 45s from shift start; this career had it paused during the earlier beats.
            if(career.crowdOperation!=null)career.crowdOperation.elapsed=Mathf.Max(career.crowdOperation.elapsed,44);
            mode.CrowdOperations.enabled=true;career.shiftClock=Mathf.Max(career.shiftClock,PoliceCityMode.MatchPhaseStart+1);
            Beat("clash","MATCH · rival groups clash at the stadium. SEND 2 to separate them.");
            CameraPanTouchOnly.Instance?.FocusOn(mode.CrowdOperations.Location);
            yield return Until(()=>mode.CrowdOperations.CurrentState>=1,120);yield return Hold(3);
            Log("clash state "+mode.CrowdOperations.CurrentState+" coach "+mode.CoachButton);
            Tap("Send");Time.timeScale=2.5f;
            yield return Follow(()=>mode.CrowdOperations.Location,()=>mode.CrowdOperations.CurrentState>=2,90);
            Time.timeScale=1;Beat("separated","Groups separated. Suspects can be arrested or bribe offers refused.");yield return Hold(4);
        }
        Beat("outro","POLICE MODE · patrol, respond, arrest, run the station. Same RTS controls.");
        CameraPanTouchOnly.Instance?.FocusOn(mode.Station);yield return Hold(5);
        Log($"Shift 2 phase {mode.Phase} trust {career.trust} garage2 {career.garage2} cars {PolicePatrolVehicle.All.Count(v=>v)}");
    }
}
#endif
