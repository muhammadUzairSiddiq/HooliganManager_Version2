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
/// Police story Chapter 1 "FIRST SHIFT" end-to-end in editor Play mode on a disposable firm + police save.
/// Plays the chapter through the real HUD (coach button, TALK/ARREST targeting through
/// AgentSelectionManager, SELECT ALL), checks every task completes with its animated action
/// (PoliceChapterOne.Fired lists every clip that actually started), and captures screenshots.
/// Trigger: "ch1-playtest" in .utmp/police-story-command.txt (PoliceStoryEditorBridge) or the menu.
/// Report: Artifacts/Recovery/PoliceCh1/ch1-playtest.txt. Not a device test.
/// </summary>
[InitializeOnLoad]
public static class PoliceChapterOnePlaytest
{
    const string Key="HM.PoliceCh1Playtest",Folder="Artifacts/Recovery/PoliceCh1",SavePath=Folder+"/police-ch1-fixture-firm.json";
    static bool FeedbackMode=>SessionState.GetBool(Key+".feedback",false);
    static string Report=>Folder+(FeedbackMode?"/feedback-playtest.txt":SessionState.GetBool(Key+".breach",false)?"/ch1-breach-playtest.txt":"/ch1-playtest.txt");
    static string ShotPrefix=>FeedbackMode?"fb-":SessionState.GetBool(Key+".breach",false)?"ch1b-":"ch1-";
    static readonly List<string> rows=new List<string>();
    static bool running,finished,menuLoadIssued;
    static double deadline;
    static PoliceChapterOnePlaytest()
    {
        if(SessionState.GetBool(Key,false))SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(SavePath);
        EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;
    }
    static bool BreachMode=>SessionState.GetBool(Key+".breach",false);
    /// <summary>Same run, but nobody builds the cordon: exercises the march breakthrough and the clash talk-down.</summary>
    [MenuItem("Hooligan/Recovery/Run police Chapter 1 breach playtest")]
    public static void BeginBreach(){Begin(true);}
    [MenuItem("Hooligan/Recovery/Run police Chapter 1 playtest")]
    public static void Begin()=>Begin(false);
    public static void BeginFeedback(){SessionState.SetBool(Key+".feedback",true);Begin(false,true);}
    public static void Begin(bool breach)=>Begin(breach,false);
    static void Begin(bool breach,bool feedback)
    {
        SessionState.SetBool(Key+".breach",breach);SessionState.SetBool(Key+".feedback",feedback);
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Start from edit mode.");
        Directory.CreateDirectory(Folder);
        SessionState.SetString(Key+".previous",SaveDataInLocal.EditorSaveOverride??"");
        SessionState.SetInt(Key+".marker",PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey,-1));
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey,1);SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(SavePath);
        var firm=new PlayerData{PlayerName="Ch1 Test Firm",Money=4321,CurrentLevel=2,RecoveryVersion=RecoveryProgression.Version};
        firm.RecruitedAgents.Add(new AgentData("Firm Reserve"));SaveDataInLocal.DataSave(firm);
        if(File.Exists(SavePath+".police.json"))File.Delete(SavePath+".police.json");
        foreach(var old in Directory.GetFiles(Folder,ShotPrefix+"*.png"))File.Delete(old);
        SessionState.SetBool(Key,true);File.WriteAllText(Report,"RUNNING "+DateTime.UtcNow.ToString("O"));
        EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){rows.Clear();running=finished=false;deadline=EditorApplication.timeSinceStartup+240;LandscapeSceneBuilder.SetGameViewSize("1280x720");SceneManager.LoadScene("MainMenu");}
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key,false);SaveDataInLocal.EditorSaveOverride=SessionState.GetString(Key+".previous","");
            int marker=SessionState.GetInt(Key+".marker",-1);if(marker<0)PlayerPrefs.DeleteKey(GameCacheBootstrap.InstallMarkerKey);else PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey,marker);
        }
    }
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||finished)return;
        if(deadline<=0)deadline=EditorApplication.timeSinceStartup+240;
        if(!menuLoadIssued&&!GameManager.instance&&SceneManager.GetActiveScene().name!="MainMenu"){menuLoadIssued=true;LandscapeSceneBuilder.SetGameViewSize("1280x720");SceneManager.LoadScene("MainMenu");}
        if(EditorApplication.timeSinceStartup>deadline){Finish("Chapter 1 playtest watchdog expired.");return;}
        if(running||!GameManager.instance||!GameData.instance)return;
        running=true;deadline=EditorApplication.timeSinceStartup+2400;
        var host=new GameObject("Police Ch1 Test Runner");UnityEngine.Object.DontDestroyOnLoad(host);host.AddComponent<PoliceCareerTestRunner>().StartCoroutine(Observe(FeedbackMode?PoliceFeedbackChecks.Run(Check,Note,Shot):Run()));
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
    static bool Gate(bool value,string label){Check(value,label);return value;}
    static void Note(string text){rows.Add("NOTE "+text);File.WriteAllLines(Report,rows);}
    static void Finish(string error)
    {
        if(finished)return;finished=true;if(error!=null)rows.Add("FAIL "+error);
        rows.Add("CLIPS FIRED ("+PoliceChapterOne.Fired.Distinct().Count()+"): "+string.Join(", ",PoliceChapterOne.Fired.Distinct().OrderBy(s=>s)));
        rows.Add($"RESULT {rows.Count(r=>r.StartsWith("PASS "))} passed, {rows.Count(r=>r.StartsWith("FAIL "))} failed");
        rows.Add("Editor Play mode, isolated firm + police files (police-ch1 fixture), time x2. Officers driven through the HUD and the selection manager, not by touch. Not a device test.");
        rows.Add("UTC "+DateTime.UtcNow.ToString("O"));File.WriteAllLines(Report,rows);Time.timeScale=1;
        if(PoliceCityMode.Active)PoliceCityMode.ExitToMenu();EditorApplication.isPlaying=false;
    }
    static IEnumerator Until(Func<bool> done,float seconds){float end=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<end)yield return null;}
    static Button Find(string name)=>UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(b=>b.name==name&&b.GetComponentInParent<Canvas>()?.name=="PoliceCommandCanvas");
    static int shot;
    static IEnumerator Shot(string name,Vector3? focus=null)
    {
        if(focus.HasValue)CameraPanTouchOnly.Instance?.FocusOn(focus.Value);
        yield return new WaitForSecondsRealtime(.35f);
        ScreenCapture.CaptureScreenshot($"{Folder}/{ShotPrefix}{++shot:00}-{name}.png");yield return null;yield return null;
    }
    static bool Fired(params string[] clips)=>clips.All(c=>PoliceChapterOne.Fired.Contains(c));
    static void Coach(){var send=Find("Send");if(send&&send.gameObject.activeInHierarchy)send.onClick.Invoke();}
    static void SelectOnly(params AgentController[] team)
    {var s=AgentSelectionManager.instance;PolicePatrolVehicle.DeselectAll();s.DeselectAll();foreach(var a in team)if(a)s.ToggleSelect(a);}

    static IEnumerator Run()
    {
        shot=0;yield return new WaitForSecondsRealtime(2);
        PoliceChapterOne.Fired.Clear();
        PoliceCityMode.Launch(true);yield return null;
        yield return Until(()=>PoliceCityMode.Instance&&PoliceCityMode.Instance.Ready&&PoliceChapterOne.Instance,90);
        var mode=PoliceCityMode.Instance;var story=PoliceChapterOne.Instance;var career=PoliceCityMode.Career;var select=AgentSelectionManager.instance;
        Check(mode&&mode.Ready&&story,"A new police career starts Chapter 1 (story director running)");if(!story)yield break;
        Check(career.storyChapter==1&&career.calls.Count==0&&!career.PoliceTutorialRequired,"Chapter 1 replaces the legacy call loop and the old tutorial (calls "+career.calls.Count+")");
        var names=BattleManager.instance.PlayerAgents.Where(a=>a).Select(a=>a.Data.AgentName).ToArray();
        Check(names.Contains("Sgt Doyle")&&names.Contains("PC Rowe")&&names.Contains("PC Okoro"),"Cast: Sgt Doyle, PC Rowe, PC Okoro ("+string.Join(", ",names)+")");
        Check(!UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t=>t.name.StartsWith("Police PATROL CHECK")),"No patrol-check zones (no marker-wait tasks)");
        var labels=Enumerable.Range(0,7).Select(i=>Find("Command"+i)?.transform.Find("Label")?.GetComponent<TextMeshProUGUI>()?.text).Where(t=>t!=null).ToArray();
        Check(labels.Contains("TALK")&&labels.Contains("ARREST")&&labels.Length==7,"Command bar has TALK next to ARREST ("+string.Join(",",labels)+")");
        yield return Until(()=>story.Current==PoliceChapterOne.Step.Intro&&PoliceChapterOne.Fired.Contains("Police Radio"),5);
        yield return Shot("briefing",mode.Station);
        Check(Fired("Police Radio","Police Cap"),"Scene 1.1: Doyle radios, the officers put their caps on");
        Note("Specs at "+story.Specs?.transform.position+" · Anchor "+story.Anchor+" · station "+mode.Station+" · cordon "+story.CordonCentre);

        Time.timeScale=2;
        // TASK 1 – ROLL OUT: SELECT ALL (coach) then MOVE to the Anchor.
        yield return Until(()=>story.Current==PoliceChapterOne.Step.RollOut,90);
        { int f0=Time.frameCount;float t0=Time.realtimeSinceStartup,g0=Time.time;yield return new WaitForSecondsRealtime(4);Note($"Editor rate: {(Time.frameCount-f0)/(Time.realtimeSinceStartup-t0):0} fps, game time {(Time.time-g0)/(Time.realtimeSinceStartup-t0):0.00}x real (timeScale {Time.timeScale})"); }
        if(!Gate(mode.CoachButton=="ROLL OUT","Task 1 coach offers one-press ROLL OUT ("+mode.CoachHeadline+")"))yield break;
        Note("Anchor is "+Vector3.Distance(story.Anchor,mode.Station).ToString("0")+" m from the station");
        Coach();
        yield return new WaitForSecondsRealtime(.5f);
        Check(select.SelectedAgents.Count>=3&&BattleManager.instance.PlayerAgents.Count(a=>a&&a.CurrentState!=AgentController.State.Idle)>=3,"ROLL OUT selects the whole team and sends them ("+select.SelectedAgents.Count+" officers, "+BattleManager.instance.PlayerAgents.Count(a=>a&&a.CurrentState!=AgentController.State.Idle)+" moving)");

        yield return Until(()=>story.Current>=PoliceChapterOne.Step.Calm,200);
        if(!Gate(story.TaskDone[0],"Task 1 done: the squad reaches the Anchor"))yield break;
        yield return new WaitForSecondsRealtime(3);
        yield return Shot("anchor-pub",story.Anchor);

        // TASK 2 – CALM THE LOUD ONES: TALK through the command bar.
        var ambers=story.AmberLads;
        Check(ambers.Length==2,"Two amber lads at the Anchor ("+ambers.Length+")");
        var talkers=new[]{story.Doyle,story.Okoro};
        for(int i=0;i<ambers.Length&&i<2;i++)
        {
            if(i==1)
            {
                // The one-press path: nothing selected, the coach button sends the nearest free officer.
                select.DeselectAll();yield return new WaitForSecondsRealtime(.2f);
                Check(mode.CoachButton=="SEND TALK","Task 2 coach offers SEND TALK ("+mode.CoachButton+")");
                Coach();yield return new WaitForSecondsRealtime(.3f);continue;
            }
            SelectOnly(talkers[i]);
            Find("Command6")?.onClick.Invoke();
            Check(story.TalkArmed,"TALK arms the target gesture for "+talkers[i].Data.AgentName);
            select.CommandSelectedAttackTarget(ambers[i]);
            yield return new WaitForSecondsRealtime(.3f);
        }
        yield return Until(()=>PoliceChapterOne.Fired.Contains("Suspect Calm Down"),40);
        yield return Shot("talk",story.Anchor);
        yield return Until(()=>story.Calmed>=2,150);
        Check(story.Calmed==2&&Fired("Police Calm Palms","Police Talk","Suspect Calm Down","Police Point Away"),"Task 2: palms-down, talk, the lad calms and walks home (calmed "+story.Calmed+")");
        yield return Until(()=>story.Current>=PoliceChapterOne.Step.Arrest,40);
        if(!Gate(story.TaskDone[1],"Task 2 done"))yield break;

        // TASK 3 – Rowe runs in alone and is shoved over, then two officers arrest Specs.
        yield return Until(()=>PoliceChapterOne.Fired.Contains("Police Shoved Fall"),120);
        yield return Shot("rowe-shoved",story.Specs.transform.position);
        Check(story.RoweLessonPlayed&&Fired("Suspect Shove","Police Shoved Fall"),"Scene 1.3: Rowe goes in alone and Specs shoves him over");
        yield return Until(()=>PoliceChapterOne.Fired.Contains("Police Get Up"),30);yield return Until(()=>!story.Rowe||!story.Rowe.IsActivityLocked,30);
        yield return new WaitForSecondsRealtime(1.5f);
        SelectOnly(story.Doyle,story.Okoro);
        select.CommandSelectedAttack();select.CommandSelectedAttackTarget(story.Specs);
        yield return Until(()=>PoliceChapterOne.Fired.Contains("Police Cuff"),150);
        yield return Shot("cuffing",story.Specs.transform.position);
        yield return Until(()=>story.SpecsDetained,60);
        if(!Gate(story.SpecsDetained&&story.TaskDone[2]&&Fired("Police Grab Arm","Suspect Seized","Police Takedown","Suspect Kneel Cuffed","Police Cuff","Police Lift Up"),"Task 3: grab, takedown to a knee, cuff, stand him up"))yield break;
        Check(Fired("Suspect Cuffed Stand","Police Escort Stand")||Fired("Suspect Cuffed Walk"),"Escort gait: hands behind back, officer escort pose");

        // TASK 4 – walk him in (coach) and book him at the desk.
        yield return Until(()=>story.Current==PoliceChapterOne.Step.Custody,20);yield return new WaitForSecondsRealtime(.6f);
        Check(mode.CoachButton=="WALK HIM IN","Task 4 coach offers WALK HIM IN ("+mode.CoachButton+")");
        Coach();
        yield return new WaitForSecondsRealtime(6f);
        yield return Shot("escort",story.Specs.transform.position);
        yield return Until(()=>story.SpecsBooked&&story.TaskDone[3],240);
        yield return Shot("booked",mode.Station);
        Check(story.TaskDone[3]&&career.booked>=1&&Fired("Desk Write"),"Task 4: Specs walked to the custody desk and BOOKED (booked "+career.booked+")");

        // TASK 5 – BUILD THE CORDON through the coach (officers carry barriers from the stack).
        yield return Until(()=>story.Current>=PoliceChapterOne.Step.Cordon,150);
        if(!Gate(story.Current==PoliceChapterOne.Step.Cordon&&story.Marchers.Length==6,"Scene 1.5: a march of six spawns ("+story.Marchers.Length+"), countdown "+story.MarchEtaSeconds+"s"))yield break;
        Note("March ETA at start: "+story.MarchEtaSeconds+"s · "+story.RouteInfo);
        yield return Shot("march-coming",story.CordonCentre);
        if(BreachMode)
        {
            // Fail branch as the client played it (09 Dec): nobody builds the cordon, the march gets through.
            Note("BREACH MODE: no cordon is built (reproduces the 09 Dec client play).");
            yield return Until(()=>story.Breached,240);
            if(!Gate(story.Breached,"Fail branch: with no cordon the march breaks through to the Crown"))yield break;
            yield return new WaitForSecondsRealtime(6f);
            float crownY=story.CrownPoint.y,rise=story.Marchers.Length>0?story.Marchers.Max(m=>Mathf.Abs(m.transform.position.y-crownY)):0;
            Note($"Crown {story.CrownPoint} · {story.Marchers.Length} marchers · highest {rise:0.00} m off the street");
            Check(rise<1f,"Clash stays at street level (no march on a terrace or roof)");
            yield return Shot("breach-clash",story.CrownPoint);
            Check(mode.CoachButton=="SEND 2 · TALK","Clash coach offers SEND 2 · TALK ("+mode.CoachButton+")");
            select.DeselectAll();
            Coach();
            yield return Until(()=>PoliceChapterOne.Fired.Contains("Leader Wave Off"),150);
            yield return Shot("clash-talked-down",story.CrownPoint);
            yield return Until(()=>story.TaskDone[5],60);
            Check(story.TaskDone[5]&&story.ClashBroken&&Fired("Police Calm Palms","Leader Wave Off"),"Clash: the coach sends two officers with nothing selected, they talk the leader down and the march leaves");
        }
        else
        {
        Coach();
        yield return Until(()=>PoliceChapterOne.Fired.Contains("Police Carry Walk"),120);
        yield return Shot("carrying-barrier",story.StackPoint);
        yield return Until(()=>story.SealedSlots==3||story.MarchContact,240);
        Note("Slots: "+story.SlotInfo);
        Check(story.SealedSlots==3&&Fired("Police Lift Barrier","Police Carry Walk","Police Set Barrier","Police Line Stance"),"Task 5: officers lift, carry and set 3 barriers, then line stance ("+story.SealedSlots+"/3 before contact)");
        yield return Shot("cordon-sealed",story.CordonCentre);

        // TASK 6 – HOLD THE LINE until the march turns.
        yield return Until(()=>story.MarchContact,240);
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("march-at-line",story.CordonCentre);
        yield return Until(()=>story.MarchTurned||story.Breached,180);
        Check(story.MarchTurned&&!story.Breached&&story.TaskDone[5],"Task 6: the line holds "+story.HoldSeconds.ToString("0")+"s and the march turns back");
        Check(Fired("Supporter Push Barrier","Police Push Back","Leader Wave Off"),"Hold: supporters push, officers push back, leader waves them off");
        Note("Puller tried: "+PoliceChapterOne.Fired.Contains("Supporter Pull Barrier"));
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("march-turned",story.CordonCentre);
        }

        // TASK 7 – REOPEN AND RETURN.
        yield return Until(()=>story.Current==PoliceChapterOne.Step.Return,30);
        yield return Until(()=>PoliceChapterOne.Fired.Contains("Police Wipe Brow"),30);
        Coach();
        yield return Until(()=>story.StackedBarriers>0,150);
        yield return Shot("stacking",story.StackPoint);
        yield return Until(()=>story.Finished,400);
        Note("Return: "+story.ReturnInfo);
        if(BreachMode)Check(story.Finished&&story.TaskDone[6]&&!story.TaskDone[4]&&story.Grade!="A","Breach: chapter still completes, cordon task failed, lower grade ("+story.Grade+")");
        else Check(story.Finished&&story.TaskDone.All(d=>d),"Task 7: barriers back on the stack, everyone home, chapter complete (stacked "+story.StackedBarriers+")");
        yield return new WaitForSecondsRealtime(4.5f);
        yield return Shot("chapter-report",mode.Station);
        Check(GamePopup.AnyOpen,"Chapter report sheet opens");
        Check(career.storyChapter==2&&career.storyTips.Contains("FERRY ROAD")&&career.completedShiftKeys.Contains("shift-1")&&!string.IsNullOrEmpty(career.lastGrade),"Save: chapter 2 unlocked, tip FERRY ROAD, shift 1 complete, grade "+career.lastGrade);
        Check(Fired("Suspect Bench Sit"),"Tag: Specs on the custody bench");
        var saved=File.Exists(SavePath+".police.json")?File.ReadAllText(SavePath+".police.json"):"";
        Check(saved.Contains("\"storyChapter\":2")&&saved.Contains("FERRY ROAD"),"Isolated police save file holds the chapter result");
        Note("Report: "+career.storyReport+" · money "+career.officers.Money+" · trust "+career.trust);
        if(GamePopup.AnyOpen)GamePopup.Instance.Hide();
    }
}
#endif
