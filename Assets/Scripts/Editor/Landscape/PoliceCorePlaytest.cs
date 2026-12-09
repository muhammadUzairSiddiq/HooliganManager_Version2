#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// M3 Police core (Docs/Recovery/Police_Mode_Design.md §3 step 1) on a disposable career and firm save:
/// M2-layout HUD with ARREST, timed dispatch calls (warning, arrival, late), coach SEND n,
/// ARREST walks -> detains -> escorts -> books, shift grade A-D, next shift, firm save untouched.
/// Trigger: write "police-core-playtest" to .utmp/police-command.txt (own bridge, so the shared
/// LandscapeEditorBridge file is not touched) or use the menu item.
/// </summary>
[InitializeOnLoad]
public static class PoliceCorePlaytest
{
    const string Key="HM.PoliceCorePlaytest",SavePath="Artifacts/Recovery/police-core-fixture-firm.json",Report="Artifacts/Recovery/police-core-playtest.txt",Command=".utmp/police-command.txt";
    static readonly List<string> rows=new List<string>();
    static bool running,finished;
    static double deadline;
    static bool menuLoadIssued;
    const string GameViewSize="1280x720";
    static double nextWaitLog;
    static PoliceCorePlaytest()
    {
        if(SessionState.GetBool(Key,false))SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(SavePath);
        EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;EditorApplication.update+=Poll;
    }
    static void Poll()
    {
        if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlaying||!File.Exists(Command))return;
        string text=File.ReadAllText(Command).Trim();File.Delete(Command);
        if(text=="police-core-playtest")Begin();
        else if(text=="police-video")PoliceShowcaseVideo.Begin();
    }
    [MenuItem("Hooligan/Recovery/Run M3 police core check")]
    public static void Begin()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Start from edit mode.");
        Directory.CreateDirectory("Artifacts/Recovery");
        SessionState.SetString(Key+".previous",SaveDataInLocal.EditorSaveOverride??"");
        SessionState.SetInt(Key+".marker",PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey,-1));
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey,1);SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(SavePath);
        var firm=new PlayerData{PlayerName="Police Core Test Firm",Money=4321,CurrentLevel=2,RecoveryVersion=RecoveryProgression.Version};
        firm.RecruitedAgents.Add(new AgentData("Firm Reserve"));SaveDataInLocal.DataSave(firm);
        if(File.Exists(SavePath+".police.json"))File.Delete(SavePath+".police.json");
        SessionState.SetBool(Key,true);File.WriteAllText(Report,"RUNNING "+DateTime.UtcNow.ToString("O"));
        EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {rows.Clear();running=finished=false;deadline=EditorApplication.timeSinceStartup+240;LandscapeSceneBuilder.SetGameViewSize("1280x720");SceneManager.LoadScene("MainMenu");}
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
        if(deadline<=0)deadline=EditorApplication.timeSinceStartup+240;
        // EnteredPlayMode can fire before this domain exists; issue the menu load here once if needed.
        if(!menuLoadIssued&&!GameManager.instance&&SceneManager.GetActiveScene().name!="MainMenu"){menuLoadIssued=true;LandscapeSceneBuilder.SetGameViewSize(GameViewSize);SceneManager.LoadScene("MainMenu");}
        if(EditorApplication.timeSinceStartup>deadline){Finish("Police core playtest watchdog expired.");return;}
        if(!running&&EditorApplication.timeSinceStartup>=nextWaitLog){nextWaitLog=EditorApplication.timeSinceStartup+10;Debug.Log($"[PoliceCore] waiting scene={SceneManager.GetActiveScene().name} gm={(bool)GameManager.instance} gd={(bool)GameData.instance} left={deadline-EditorApplication.timeSinceStartup:0}");}
        if(running||!GameManager.instance||!GameData.instance)return;
        running=true;deadline=EditorApplication.timeSinceStartup+480;
        var host=new GameObject("Police Core Test Runner");UnityEngine.Object.DontDestroyOnLoad(host);host.AddComponent<PoliceCareerTestRunner>().StartCoroutine(Observe(Run()));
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
    static void Check(bool value,string label){rows.Add((value?"PASS ":"FAIL ")+label);File.WriteAllLines(Report,rows);}
    static void Note(string text){rows.Add("NOTE "+text);File.WriteAllLines(Report,rows);}
    static void Finish(string error)
    {
        if(finished)return;finished=true;if(error!=null)rows.Add("FAIL "+error);
        rows.Add($"RESULT {rows.Count(r=>r.StartsWith("PASS "))} passed, {rows.Count(r=>r.StartsWith("FAIL "))} failed");
        rows.Add("Editor Play mode, isolated firm + police files, officer speed 18, time x4. Not a device test.");
        rows.Add("UTC "+DateTime.UtcNow.ToString("O"));File.WriteAllLines(Report,rows);Time.timeScale=1;
        if(PoliceCityMode.Active)PoliceCityMode.ExitToMenu();EditorApplication.isPlaying=false;
    }
    static IEnumerator Until(Func<bool> done,float seconds){float end=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<end)yield return null;}
    // Holds the shift clock so the timed route call does not arrive while the shop arrest is being checked.
    static IEnumerator UntilPinned(Func<bool> done,float seconds,float clock){float end=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<end){if(PoliceCityMode.Career!=null)PoliceCityMode.Career.shiftClock=Mathf.Min(PoliceCityMode.Career.shiftClock,clock);yield return null;}}
    static Button Find(string name)=>UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(b=>b.name==name&&b.GetComponentInParent<Canvas>()?.name=="PoliceCommandCanvas");

    static IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(2);
        var firm=GameData.instance.PlayerData;int firmMoney=firm.Money;var original=File.ReadAllText(SavePath);
        PoliceCityMode.Launch(true);yield return null;
        yield return Until(()=>PoliceCityMode.Instance&&PoliceCityMode.Instance.Ready,90);
        var mode=PoliceCityMode.Instance;
        Check(mode&&mode.Ready,"Police career loads in the city");if(!mode||!mode.Ready)yield break;
        var career=PoliceCityMode.Career;var select=AgentSelectionManager.instance;
        // Shift 1 is the basics; the stadium clash is exercised in shift 2 (MATCH phase).
        if(mode.CrowdOperations)mode.CrowdOperations.enabled=false;
        yield return new WaitForSecondsRealtime(.5f);

        // HUD: same hierarchy as the approved M2 HUD, ARREST replaces ATTACK.
        var labels=Enumerable.Range(0,6).Select(i=>Find("Command"+i)?.transform.Find("Label")?.GetComponent<TextMeshProUGUI>()?.text).ToArray();
        Check(string.Join(",",labels)=="MOVE,ARREST,GUARD,PATROL,RETREAT,STOP","Command bar reads MOVE ARREST GUARD PATROL RETREAT STOP ("+string.Join(",",labels)+")");
        var canvas=GameObject.Find("PoliceCommandCanvas");
        Check(canvas&&canvas.transform.Find("Safe/Frame/ShiftTasks")&&canvas.transform.Find("Safe/Frame/Officers")&&canvas.transform.Find("Safe/Frame/Coach")&&canvas.transform.Find("Safe/Frame/DispatchLog"),
            "HUD has shift tasks + dispatch log (top-left), coach strip, officers card (bottom-left)");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/police-core-hud.png");yield return null;

        var blocked=career.calls.Where(c=>!PoliceCityMode.CameraClear(c.suspectPosition)).Select(c=>c.title).Concat(mode.PatrolPoints.Where(p=>!PoliceCityMode.CameraClear(p)).Select(p=>"patrol "+p)).ToList();
        if(!PoliceCityMode.CameraClear(mode.Station))blocked.Add("station");
        Check(blocked.Count==0,"Top view: station, patrol checks and call points have no roof, canopy or wall between them and the camera ("+string.Join(", ",blocked)+")");
        // Owner rule 08 Dec: no unit is ever hidden under a roof (any unit, selected or not).
        {
            var under=BattleManager.instance.PlayerAgents.First(a=>a&&a.IsAlive);select.DeselectAll();CameraPanTouchOnly.Instance.FocusOn(under.transform.position);yield return new WaitForSecondsRealtime(.6f);
            var roof=GameObject.CreatePrimitive(PrimitiveType.Cube);roof.name="QA roof";roof.transform.position=under.transform.position+Vector3.up*4.5f;roof.transform.localScale=new Vector3(10,.5f,10);
            var slab=GameObject.CreatePrimitive(PrimitiveType.Cube);slab.name="QA deck";slab.transform.position=under.transform.position+Vector3.down*.3f;slab.transform.localScale=new Vector3(10,.4f,10);
            UnityEngine.Object.Destroy(slab.GetComponent<Collider>());
            RtsBuildingVisibility.RegisterOccluder(roof);RtsBuildingVisibility.RegisterOccluder(slab);yield return new WaitForSecondsRealtime(.4f);
            var roofRenderer=roof.GetComponent<Renderer>();var slabRenderer=slab.GetComponent<Renderer>();
            Check(roofRenderer.forceRenderingOff,"A roof over an unselected officer hides automatically (top view keeps every unit visible)");
            Check(!slabRenderer.forceRenderingOff,"The surface the officer stands on stays visible");
            UnityEngine.Object.Destroy(roof);yield return new WaitForSecondsRealtime(.2f);UnityEngine.Object.Destroy(slab);
            Note("Unit occluders registered in the city: "+RtsBuildingVisibility.Instance.OccluderCount);
        }
        // Timeline: call 0 is in, call 1 is still to come.
        var shop=career.calls[0];var route=career.calls[1];
        Check(career.calls.Count==2&&shop.appearAt==0&&route.appearAt==40,"Shift 1 has a shoplifting call now and a route call at 0:40");
        select.DeselectAll();select.ToggleSelect(BattleManager.instance.PlayerAgents[0]);
        Check(!mode.Respond(1),"A call that has not come in cannot be answered yet");
        select.DeselectAll();
        foreach(var member in BattleManager.instance.PlayerAgents)member.Data.Speed=18;
        Time.timeScale=4;
        Check(mode.CoachButton=="SEND 1"&&mode.CoachHeadline.Contains(shop.title),"Coach names the open call and offers SEND 1 ("+mode.CoachHeadline+" | "+mode.CoachButton+")");

        // SEND: the nearest free officer takes the call without any selection.
        Find("Send").onClick.Invoke();
        int responders=BattleManager.instance.PlayerAgents.Count(a=>a&&Vector3.Distance(a.CommandDestination,shop.suspectPosition)<2);
        Check(responders==1&&select.SelectedAgents.Count==0,"SEND dispatches exactly one free officer and leaves selection alone");
        yield return UntilPinned(()=>shop.state>=1,90,20);
        Check(shop.state==1,"Officer reaches the call and identifies the suspect");
        yield return new WaitForSecondsRealtime(.3f);
        Check(mode.CoachButton=="ARREST","Coach switches to ARREST once the suspect is found");

        // ARREST through the real selection command, from an officer standing at the station.
        var suspect=mode.GetSuspect(shop);
        var far=BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive).OrderByDescending(a=>(a.transform.position-suspect.transform.position).sqrMagnitude).First();
        select.DeselectAll();select.ToggleSelect(far);
        select.CommandSelectedAttack();select.CommandSelectedAttackTarget(suspect);
        Check(shop.state==1&&Vector3.Distance(far.CommandDestination,suspect.transform.position)<2.5f,"ARREST (command bar target) walks the selected officer to the suspect");
        yield return UntilPinned(()=>shop.state>=3,90,20);
        Check(shop.state>=3&&shop.assignedOfficerId==far.Data.AgentId&&career.arrests==1,"The arriving officer detains the suspect once");
        yield return null;
        Check(Vector3.Distance(far.CommandDestination,mode.Station)<3,"After detention the same order escorts the suspect toward the station");
        CameraPanTouchOnly.Instance.FocusOn(mode.Station);
        yield return UntilPinned(()=>shop.state==4,150,20);
        Check(shop.state==4&&shop.resolution=="BOOKED"&&career.booked==1,"ARREST ends with the suspect physically booked at the station");
        Note($"after booking: {far.Data.AgentName} at {far.transform.position} ({Vector3.Distance(far.transform.position,mode.Station):0} m from the station), suspect was at {suspect.transform.position}");

        // Dispatch warning, arrival and a late response.
        career.shiftClock=26;yield return Until(()=>mode.CoachHeadline.Length>0,2);yield return new WaitForSecondsRealtime(.4f);
        Check(route.state==0&&mode.CoachHeadline.Contains("NEXT CALL"),"Before 0:40 the route call is announced as upcoming only ("+mode.CoachHeadline+")");
        career.shiftClock=40.5f;yield return new WaitForSecondsRealtime(.4f);
        Check(mode.CoachHeadline.Contains(route.title)&&mode.CoachButton=="SEND 1","At 0:40 the route call arrives with SEND 1");
        int trust=career.trust;career.shiftClock=route.appearAt+route.responseWindow+1;yield return new WaitForSecondsRealtime(.4f);
        Note($"route late={route.late} state={route.state} trust {trust}->{career.trust} clock={career.shiftClock:0} report={mode.LastReport}");
        Check(route.late&&career.trust==trust-5,"An unanswered call turns LATE once and costs 5 trust");
        yield return new WaitForSecondsRealtime(.4f);
        Check(career.trust==trust-5,"The late penalty is not repeated");
        Find("Send").onClick.Invoke();
        yield return Until(()=>route.state==4,120);
        if(route.state!=4){var pp=new UnityEngine.AI.NavMeshPath();Note("route diag2: station "+mode.Station+" point "+route.suspectPosition+" from-station "+(UnityEngine.AI.NavMesh.CalculatePath(mode.Station,route.suspectPosition,-1,pp)?pp.status.ToString():"fail")+" officers at "+string.Join(",",BattleManager.instance.PlayerAgents.Where(a=>a).Select(a=>a.transform.position.ToString()+" onMesh="+a.GetComponent<UnityEngine.AI.NavMeshAgent>().isOnNavMesh+" path="+(UnityEngine.AI.NavMesh.CalculatePath(a.transform.position,route.suspectPosition,-1,pp)?pp.status.ToString():"fail"))));}
        if(route.state!=4)Note($"route diag: state={route.state} progress={route.progress:0.0} report={mode.LastReport} officers="+string.Join("; ",BattleManager.instance.PlayerAgents.Where(a=>a).Select(a=>$"{a.Data.AgentName} {Vector3.Distance(a.transform.position,route.suspectPosition):0}m {a.CurrentState} locked={a.IsActivityLocked} mounted={PolicePatrolVehicle.IsMounted(a)}"))+$" car={(PolicePatrolVehicle.All.FirstOrDefault()?Vector3.Distance(PolicePatrolVehicle.All.First().transform.position,route.suspectPosition):-1):0}m");
        Check(route.state==4,"A late call can still be answered and resolved by holding the route");

        // Patrol checks, then END SHIFT from the coach.
        var walker=BattleManager.instance.PlayerAgents.First(a=>a&&a.IsAlive);
        for(int i=0;i<3;i++)
        {
            select.DeselectAll();select.ToggleSelect(walker);walker.CommandGuard(new Bounds(mode.PatrolPoints[i],new Vector3(14,8,14)));
            yield return Until(()=>career.patrolChecks.Contains(i),60);
        }
        Check(career.patrolChecks.Count==3,"Three patrol checks held by an officer");
        yield return new WaitForSecondsRealtime(.4f);
        Check(mode.CoachButton=="END SHIFT","Coach offers END SHIFT when every call is closed");
        int budget=career.officers.Money;trust=career.trust;
        Find("Send").onClick.Invoke();yield return new WaitForSecondsRealtime(.4f);
        Check(career.lastGrade=="B"&&career.officers.Money==budget+750,"Shift graded B (one late call, one booking) and £750 granted ("+career.lastGrade+")");
        Check(career.trust==Mathf.Clamp(trust+5+2,0,100),"Grade B adds its trust on top of the shift result");
        Check(mode.CoachButton=="NEXT SHIFT"&&mode.CoachHeadline.Contains("GRADE B"),"Coach shows the grade and NEXT SHIFT");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/police-core-shift-end.png");yield return null;

        Time.timeScale=1;Find("Send").onClick.Invoke();yield return new WaitForSecondsRealtime(2);
        yield return Until(()=>PoliceCityMode.Instance&&PoliceCityMode.Instance.Ready,90);
        career=PoliceCityMode.Career;
        Check(career.shift==2&&career.shiftClock<5&&career.calls.Count==4&&career.calls.Any(c=>c.id.EndsWith(":pub"))&&career.calls.Any(c=>c.kind==4),"Shift 2 starts at 0:00 with four calls: shop, route, pub fight, barrier down");
        mode=PoliceCityMode.Instance;select=AgentSelectionManager.instance;yield return new WaitForSecondsRealtime(.5f);
        if(mode.CrowdOperations)mode.CrowdOperations.enabled=true;
        foreach(var member in BattleManager.instance.PlayerAgents)member.Data.Speed=18;
        var shiftTitle=GameObject.Find("PoliceCommandCanvas").GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t=>t.text.StartsWith("SHIFT 2"));
        Check(mode.Phase=="PREPARATION"&&shiftTitle&&shiftTitle.text.Contains("PREPARATION"),"Shift title shows the Matchday phase PREPARATION ("+shiftTitle?.text+")");

        // Station: build from the shift grant through the real DISPATCH buttons.
        career.officers.Money=5000;mode.OpenDispatch();yield return null;
        Find("Buygarage").onClick.Invoke();yield return null;
        Check(career.garage2&&PolicePatrolVehicle.All.Count(v=>v)==2&&career.officers.Money==5000-PoliceCampaignStore.GarageCost,"GARAGE 2 (£1500) puts a second patrol car at the station");
        Find("Buymedical").onClick.Invoke();yield return null;Find("Buycctv").onClick.Invoke();yield return null;
        Check(career.medicalRoom&&career.cctvRoom&&career.officers.Money==5000-PoliceCampaignStore.GarageCost-PoliceCampaignStore.MedicalCost-PoliceCampaignStore.CctvCost,"MEDICAL and CCTV rooms built once and paid");
        Check(!mode.BuyStation("garage"),"A station room cannot be bought twice");
        mode.CloseDispatch();
        var hurt=BattleManager.instance.PlayerAgents.First(a=>a&&a.IsAlive);float hp=hurt.Data.MaxHp*.5f;hurt.HealAmount(-hurt.CurrentHp+hp);
        var nav=hurt.GetComponent<UnityEngine.AI.NavMeshAgent>();if(nav&&nav.isOnNavMesh)nav.Warp(mode.Station);
        Time.timeScale=4;yield return new WaitForSecondsRealtime(1.5f);
        Check(hurt.CurrentHp>hp+1,"Medical room heals an officer standing at the station ("+hp.ToString("0")+" -> "+hurt.CurrentHp.ToString("0")+")");
        var barrier=career.calls.First(c=>c.kind==4);
        career.shiftClock=barrier.appearAt-25;yield return new WaitForSecondsRealtime(.3f);
        Check(mode.LastReport!=null&&mode.LastReport.StartsWith("CCTV:")&&mode.LastReport.Contains(barrier.title),"CCTV warns 30s ahead ("+mode.LastReport+")");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/police-core-station.png");yield return null;

        // Barrier down: visible toppled barrier, one officer on site 6s sets it back up.
        foreach(var c in career.calls)if(c!=barrier&&c.state<4){c.state=4;c.resolution="TEST";}
        career.shiftClock=barrier.appearAt+1;yield return new WaitForSecondsRealtime(.4f);
        var prop=mode.BarrierOf(barrier.id);
        Check(prop&&Quaternion.Angle(prop.localRotation,Quaternion.identity)>60&&mode.Phase=="ARRIVALS","Barrier call arrives in ARRIVALS with a fallen barrier in the street");
        Check(mode.CoachButton=="SEND 1","Coach offers SEND 1 for the barrier");
        Find("Send").onClick.Invoke();
        yield return Until(()=>barrier.state==4,90);
        Check(barrier.state==4&&prop&&Quaternion.Angle(prop.localRotation,Quaternion.identity)<1,"Officer holds 6s and the barrier stands again");

        // Firm march: a visible group walks on the cordon; two officers turn it back.
        var city=CityGameplay.Instance;
        var march=new PoliceCallData{id="S2:march",title="FIRM MARCHING ON THE GROUND",detail="test",kind=3,location=8,appearAt=career.shiftClock+1,responseWindow=60,positioned=true,suspectPosition=CityGameplay.ReachableApproach(mode.Station,city.Locations[8])};
        career.calls.Add(march);yield return new WaitForSecondsRealtime(1);
        Check(mode.MarchersActive(march.id)>=4&&mode.CoachButton=="SEND 2","A marching firm appears and the coach asks for SEND 2 ("+mode.MarchersActive(march.id)+" marchers)");
        int trustBefore=career.trust;Find("Send").onClick.Invoke();
        int cordon=BattleManager.instance.PlayerAgents.Count(a=>a&&Vector3.Distance(a.CommandDestination,march.suspectPosition)<3);
        Check(cordon==2,"SEND 2 puts two officers on the cordon ("+cordon+")");
        yield return Until(()=>march.state==4,120);
        Check(march.state==4&&career.trust>trustBefore,"Cordon held 12s: the march is turned back, trust rises");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/police-core-march.png");yield return null;

        Check(PoliceCityMode.CameraClear(barrier.suspectPosition)&&PoliceCityMode.CameraClear(march.suspectPosition)&&PoliceCityMode.CameraClear(mode.CrowdOperations.Location),"Top view: barrier, march cordon and stadium clash points are visible from the camera");
        // Stadium clash in the MATCH phase is in the coach.
        career.shiftClock=Mathf.Max(career.shiftClock,PoliceCityMode.MatchPhaseStart+1);CameraPanTouchOnly.Instance.FocusOn(mode.CrowdOperations.Location);
        yield return Until(()=>mode.CrowdOperations.CurrentState>=1,60);
        yield return new WaitForSecondsRealtime(.4f);
        Check(mode.Phase=="MATCH"&&mode.CoachButton=="SEND 2"&&mode.CoachHeadline.Contains("CLASH"),"MATCH phase: the stadium clash shows in the coach with SEND 2 ("+mode.CoachHeadline+")");
        Find("Send").onClick.Invoke();yield return null;
        Check(career.crowdOperation.officerIds.Count==2,"SEND 2 assigns a two-officer crowd team");
        Time.timeScale=1;
        GameManager.Save();var loaded=PoliceCampaignStore.LoadOrCreate();
        Check(loaded.lastGrade=="B"&&loaded.completedShifts==1,"Grade and shift count survive the real police save");
        Check(loaded.garage2&&loaded.medicalRoom&&loaded.cctvRoom&&loaded.vehicle2!=null,"Station rooms and the second car survive the save");
        PoliceCityMode.ExitToMenu();yield return new WaitForSecondsRealtime(2);
        Check(!PoliceCityMode.Active&&GameData.instance.PlayerData==firm&&GameManager.Data.Money==firmMoney,"Leaving police restores the firm campaign");
        Check(File.ReadAllText(SavePath)==original,"Firm save is byte-identical after the police shift");
    }
}
#endif
