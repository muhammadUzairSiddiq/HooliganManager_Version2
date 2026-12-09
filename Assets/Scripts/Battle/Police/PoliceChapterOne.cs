using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// <summary>
/// Police story Chapter 1 "FIRST SHIFT" (Docs/Recovery/Police_Mode_Story.md, scenes 1.1-1.7).
/// Runs inside the PoliceCityMode session and owns the shift's tasks, coach strip and radio.
/// Every task ends in an animated action the player caused (no "stand in a zone and wait"):
/// TALK calms amber lads, two officers cuff Specs, the escort walks or rides him to the desk,
/// officers carry barriers into a cordon, the line holds against a march, and the barriers go back.
/// Clips come from Assets/Generated/PoliceActions (Docs/Recovery/Police_Mode_Animations.md).
/// </summary>
public sealed class PoliceChapterOne : MonoBehaviour
{
    public static PoliceChapterOne Instance {get;private set;}
    /// <summary>Every action clip that actually started this session (playtest evidence).</summary>
    public static readonly List<string> Fired=new List<string>();
    public enum Step {Intro,RollOut,Calm,Arrest,Custody,Cordon,Hold,Return,Done}
    public Step Current {get;private set;}=Step.Intro;
    public bool Finished=>Current==Step.Done;
    public readonly bool[] TaskDone=new bool[7];
    public string Grade {get;private set;}

    // ── Cast ──────────────────────────────────────────────────────────────
    sealed class Lad
    {
        public EnemyController u;public string name;public int ring; // 0 white, 1 amber, 2 red
        public bool gone,detained,booked,talked,engaged,puller,marcher,leader;
        public UnitAffiliationMarker marker;public TextMeshPro label;public Transform prop;
        public Vector3 home;
    }
    sealed class Slot
    {
        public Vector3 pos;public Transform barrier;public bool set,toppled,car;public AgentController man,claimedBy;
        public bool Manned=>car||man&&man.IsAlive&&Flat(man.transform.position,pos)<3.2f&&!PolicePatrolVehicle.IsMounted(man);
        public bool Sealed=>car||set&&!toppled;
    }
    PoliceCityMode mode;
    PoliceCampaignData Career=>PoliceCityMode.Career;
    AgentController doyle,rowe,okoro;
    readonly List<Lad> lads=new List<Lad>();
    Lad specs;EnemyController clerk;
    readonly HashSet<AgentController> busy=new HashSet<AgentController>();
    AgentController escortA,escortB;int escortBRevision;
    Vector3 station,anchor,crown,marchOrigin,cordonCentre,cordonDir,frontPoint,stackPoint;
    readonly Slot[] slots=new Slot[3];
    GameObject root,stack;int stacked;
    readonly List<Lad> march=new List<Lad>();
    bool needThree,amberArrested,specsEscaped,specsInCar,specsBooked,specsTackled,breach,marchTurned,clashBroken,pullerArrested,pullerTalked,roweSent;
    PolicePatrolVehicle specsCar;
    float stepClock,calmClock,arrestedAt=-1,holdClock,gapClock,marchSpeed=1.6f,nextPush,nextPull,returnClock;
    int calmed,officersHurt,contactCount;
    bool contact,talkArmed;
    // ── Radio overlay ─────────────────────────────────────────────────────
    readonly Queue<(string who,string line)> radio=new Queue<(string,string)>();
    RectTransform radioCard;TextMeshProUGUI radioWho,radioLine;float radioUntil;

    public static PoliceChapterOne Begin(PoliceCityMode mode)
    {
        var story=mode.gameObject.GetComponent<PoliceChapterOne>();if(story)Destroy(story);
        story=mode.gameObject.AddComponent<PoliceChapterOne>();story.mode=mode;Instance=story;Fired.Clear();
        story.StartCoroutine(story.Run());return story;
    }
    void OnDestroy(){if(Instance==this)Instance=null;if(root)Destroy(root);if(radioCard)Destroy(radioCard.GetComponentInParent<Canvas>().gameObject);}

    // ── HUD contract used by PoliceCityMode ──────────────────────────────
    static readonly string[] TaskNames={"Roll out","Calm the loud ones","Arrest Specs (send two)","Get him to the custody desk","Build the cordon","Hold the line","Reopen and return"};
    public string Title=>$"CH 1 · FIRST SHIFT · {Mathf.Min(7,TaskDone.Count(d=>d)+(Finished?0:1))}/7";
    public void FillTasks(Action<int,string,string,bool,bool> set)
    {
        int first=Mathf.Clamp(Array.FindIndex(TaskDone,d=>!d)-1,0,3);if(Finished)first=3;
        for(int row=0;row<4;row++)
        {
            int t=first+row;string progress="";
            if(t==1)progress=$"{lads.Count(l=>l.talked)}/2";
            if(t==4)progress=$"{slots.Count(s=>s!=null&&s.Sealed)}/3";
            if(t==5&&contact&&!marchTurned&&!breach)progress=$"{Mathf.FloorToInt(holdClock)}/14s";
            if(t==6)progress=Current==Step.Return?$"{stacked}/{slots.Count(s=>s!=null&&(s.set||s.toppled||s.barrier))+stacked}":"";
            set(row,(t+1)+". "+TaskNames[t],TaskDone[t]?"":progress,TaskDone[t],(int)Current-1>=t);
        }
    }
    public string Goal=>Coach(out _);
    public string CoachText=>Coach(out _);
    public string CoachButton{get{Coach(out var b);return b;}}
    string Coach(out string button)
    {
        button=null;
        switch(Current)
        {
            case Step.Intro:return "<b>BRIEFING</b> · listen to Sgt Doyle";
            case Step.RollOut:button="ROLL OUT";return "<b>ROLL OUT</b> · press ROLL OUT, the whole team walks to the Anchor";
            case Step.Calm:
            {
                int left=Mathf.Max(0,Mathf.CeilToInt(40-calmClock));
                button="SEND TALK";return $"<b>CALM THE LOUD ONES</b> · tap a <color=#FFB830>LOUD</color> lad → TALK, or press SEND TALK · {(lads.Any(l=>l.ring==1&&!l.gone&&!l.detained)?left+"s":"")}";
            }
            case Step.Arrest:
                if(specsEscaped&&!specs.detained){button="SEND 2";return "<b>HE'S RUNNING</b> · send TWO officers after Specs";}
                button=needThree?"SEND 3":"SEND 2";return needThree?"<b>ARREST SPECS</b> · his mates are fired up: send THREE":"<b>ARREST SPECS</b> · tap Specs → ARREST, or press SEND 2";
            case Step.Custody:
                if(specsInCar)return "<b>CUSTODY</b> · drive the car back to the station";
                button="WALK HIM IN";return "<b>CUSTODY</b> · walk Specs to the desk, or bring the car to him";
            case Step.Cordon:
            {
                int t=MarchEta();button="BUILD CORDON";
                return $"<b>BUILD THE CORDON</b> · press BUILD CORDON, officers carry the barriers · {slots.Count(s=>s.Sealed)}/3 · <color=#FF6A5A>MARCH {t/60}:{t%60:00}</color>";
            }
            case Step.Hold:
                if(breach&&!clashBroken){button="SEND 2 · TALK";return "<b>CLASH AT THE CROWN</b> · send TWO officers to talk the march leader down";}
                var open=slots.FirstOrDefault(s=>!s.Sealed);
                if(open!=null){button="FIX GAP";return "<b>THE LINE HAS A GAP</b> · send an officer to raise the barrier";}
                return $"<b>HOLD THE LINE</b> · {Mathf.FloorToInt(holdClock)}/14s · tap the puller → TALK or ARREST";
            case Step.Return:button="CLEAR & RETURN";return "<b>REOPEN THE STREET</b> · barriers back on the stack, everyone to the station";
            default:button="NEXT SHIFT";return $"<b>CHAPTER 1 COMPLETE</b> · grade {Grade} · tip: FERRY ROAD";
        }
    }
    public void CoachAction()
    {
        var select=AgentSelectionManager.instance;
        switch(Current)
        {
            case Step.RollOut:
                if(!select)return;PolicePatrolVehicle.DeselectAll();select.DeselectAll();
                foreach(var a in Officers())select.ToggleSelect(a);
                {int n=0;var front=(station-anchor);front.y=0;front=front.sqrMagnitude>.1f?front.normalized:Vector3.back;
                 foreach(var a in Officers())a.TryCommandMoveTo(CityGameplay.ReachableApproach(a.transform.position,anchor+front*5f+Quaternion.Euler(0,n++*60,0)*Vector3.forward*2.2f));}
                mode.Report("Team rolling out to the Anchor.");CameraPanTouchOnly.Instance?.FocusOn(anchor);break;
            case Step.Calm:
            {
                var amber=lads.Where(l=>l.ring==1&&!l.gone&&!l.detained&&!l.engaged&&l.u).OrderBy(l=>Officers().Min(o=>Flat(o.transform.position,l.u.transform.position))).FirstOrDefault();
                if(amber!=null)OnTap(amber.u,true);else ArmTalk();break;
            }
            case Step.Arrest:
            {
                int need=needThree?3:2;var team=Free(specs.u.transform.position).Take(need).ToList();
                if(team.Count==0){mode.Report("Every officer is busy.");return;}
                StartCoroutine(Approach(team,specs,false));break;
            }
            case Step.Custody:
                if(escortA&&!specsInCar){escortA.TryCommandMoveTo(station);if(escortB&&escortB.TryCommandMoveTo(station+Vector3.right))escortBRevision=escortB.OrderRevision;mode.Report("Walking Specs in. Two officers off the street until he's booked.");}
                break;
            case Step.Cordon:BuildCordonWithFree();break;
            case Step.Hold:
                if(breach)SendTalkTeam();
                else{var open=slots.FirstOrDefault(s=>!s.Sealed);var officer=open!=null?Free(open.pos).FirstOrDefault():null;if(officer)StartCoroutine(RaiseJob(officer,open));else ArmTalk();}
                break;
            case Step.Return:returnOrdered=true;foreach(var a in Officers().Where(a=>!busy.Contains(a)).ToArray())StartReturn(a);break;
            case Step.Done:mode.BeginNextShift();break;
        }
    }
    PoliceGuideArrow guide;
    public PoliceGuideArrow Guide=>guide;
    /// <summary>The one thing to do now, shown in the world (arrow + words) over the person or place.</summary>
    void TickGuide()
    {
        if(!guide||Time.frameCount%15!=0)return;
        var amber=lads.FirstOrDefault(l=>l.ring==1&&!l.gone&&!l.detained&&!l.marcher&&l.u);
        var leader=march.FirstOrDefault(l=>l.leader&&l.u&&!l.gone);
        var puller=march.FirstOrDefault(l=>l.puller&&l.u&&!l.gone&&!l.detained);
        switch(Current)
        {
            case Step.RollOut:guide.Point(anchor,"MOVE HERE · THE ANCHOR");break;
            case Step.Calm:if(amber!=null)guide.Point(amber.u.transform,"TAP HIM · TALK");else guide.Hide();break;
            case Step.Arrest:if(specs?.u&&!specs.detained)guide.Point(specs.u.transform,"TAP SPECS · ARREST");else guide.Hide();break;
            case Step.Custody:if(specs?.u&&!specsInCar&&!specsBooked)guide.Point(station,"WALK SPECS IN HERE");else guide.Hide();break;
            case Step.Cordon:guide.Point(cordonCentre,cordonOrdered?"BUILDING THE LINE · "+SealedSlots+"/3":"BUILD THE CORDON HERE");break;
            case Step.Hold:
                if(breach&&!clashBroken&&leader!=null)guide.Point(leader.u.transform,"TAP THE LEADER · TALK");
                else if(puller!=null&&puller.ring>0)guide.Point(puller.u.transform,"PULLER · TAP HIM");
                else guide.Point(cordonCentre,"HOLD THE LINE");break;
            case Step.Return:guide.Point(homePoint,"BACK TO THE STATION");break;
            default:guide.Hide();break;
        }
    }
    public void Focus()
    {
        var cam=CameraPanTouchOnly.Instance;if(!cam)return;
        switch(Current)
        {
            case Step.RollOut:case Step.Calm:cam.FocusOn(anchor);break;
            case Step.Arrest:cam.FocusOn(specs.u?specs.u.transform.position:anchor);break;
            case Step.Custody:cam.FocusOn(specs.u&&specs.u.gameObject.activeInHierarchy?specs.u.transform.position:station);break;
            case Step.Cordon:case Step.Hold:case Step.Return:cam.FocusOn(breach&&!clashBroken?crown:cordonCentre);break;
            default:cam.FocusOn(station);break;
        }
    }
    public void ArmTalk()
    {
        if(mode.SelectedOfficerCount==0){mode.Report("Select an officer, then TALK.");return;}
        talkArmed=true;AgentSelectionManager.instance?.CommandSelectedAttack();mode.Report("TALK · tap the lad to talk to.");
    }
    public bool TalkArmed=>talkArmed;
    public Vector3 CrownPoint=>crown;public bool ClashBroken=>clashBroken;
    public string RouteInfo {get;private set;}=""; Vector3[] marchRoute;
    public string ReturnInfo {get;private set;}="";
    public string SlotInfo=>string.Join(" | ",slots.Where(s=>s!=null).Select(s=>$"{(s.Sealed?"sealed":s.toppled?"toppled":"open")}{(s.car?" car":"")} by {(s.claimedBy?s.claimedBy.Data.AgentName+" "+Flat(s.claimedBy.transform.position,s.pos).ToString("0.0")+"m":s.man?s.man.Data.AgentName:"-")}"))
        +" · free "+string.Join(",",Officers().Where(a=>!busy.Contains(a)).Select(a=>a.Data.AgentName+(a.IsActivityLocked?"(locked)":"")));
    readonly Dictionary<AgentController,(float t,Vector3 pos)> stall=new Dictionary<AgentController,(float,Vector3)>();
    /// <summary>Arrival with a snap: a walker stopped within 4.5 m of a prop spot (crowded or off-mesh corner) takes the last step.</summary>
    bool Arrived(AgentController a,Vector3 p,float tolerance)
    {
        float d=Flat(a.transform.position,p);if(d<=tolerance){stall.Remove(a);return true;}
        if(!stall.TryGetValue(a,out var s)||Flat(s.pos,a.transform.position)>.25f){stall[a]=(Time.time,a.transform.position);return false;}
        if(Time.time-s.t>1.5f&&d<4.5f){stall.Remove(a);Place(a,p);return true;}
        return false;
    }
    bool returnOrdered;
    const float HomeRadius=16f;
    /// <summary>The yard muster point (the officers' start), reachable on foot.</summary>
    Vector3 homePoint;
    /// <summary>A march walks (chanting) at a steady 1.7 m/s, slower than the shared rival march tuning.</summary>
    const float MarchPace=1.7f;
    static void MarchWalk(EnemyController e,Vector3 point)
    {
        if(!e||!e.TryBeginEscort(point,false))return;
        var nav=e.GetComponent<NavMeshAgent>();if(nav)nav.speed=MarchPace;
    }
    // Read-only probes for the Chapter 1 playtest and the QA notes.
    public Vector3 Anchor=>anchor;public Vector3 CordonCentre=>cordonCentre;public Vector3 StackPoint=>stackPoint;
    public EnemyController Specs=>specs?.u;public EnemyController Clerk=>clerk;
    public EnemyController[] AmberLads=>lads.Where(l=>l.ring==1&&!l.marcher&&l.u).Select(l=>l.u).ToArray();
    public EnemyController[] Marchers=>march.Where(l=>l.u).Select(l=>l.u).ToArray();
    public EnemyController Puller=>march.FirstOrDefault(l=>l.puller)?.u;
    public int Calmed=>calmed;public int SealedSlots=>slots.Count(s=>s!=null&&s.Sealed);public bool MarchContact=>contact;
    public bool MarchTurned=>marchTurned;public bool Breached=>breach;public bool SpecsBooked=>specsBooked;public bool SpecsDetained=>specs!=null&&specs.detained;
    public bool RoweLessonPlayed=>roweSent;public int StackedBarriers=>stacked;public float HoldSeconds=>holdClock;public int MarchEtaSeconds=>MarchEta();
    public AgentController Doyle=>doyle;public AgentController Rowe=>rowe;public AgentController Okoro=>okoro;
    public bool Owns(EnemyController e)=>e&&(e==clerk||lads.Any(l=>l.u==e));
    /// <summary>A tap on a story person with officers selected (ARREST/TALK targeting or a direct tap).</summary>
    public bool OnTap(EnemyController e)=>OnTap(e,null);
    /// <summary>
    /// Direct tap on a story person (client, 09 Dec: "gangs pe click nhi ho rha", too complicated).
    /// No selection needed: a big ARREST / TALK / LEAVE bar opens above the person with a one-line read of
    /// their mood, and the nearest free officers are sent automatically.
    /// </summary>
    public bool OnPersonTap(EnemyController e)
    {
        if(e==clerk){mode.Report("That's the custody desk. Bring Specs to him.");return true;}
        var lad=lads.FirstOrDefault(l=>l.u==e);if(lad==null)return false;
        if(breach&&!clashBroken&&lad.marcher){var lead=march.FirstOrDefault(l=>l.leader&&l.u&&!l.gone);if(lead!=null)lad=lead;}
        if(lad.gone||lad.detained){mode.Report(lad.name+" is already dealt with.");return true;}
        string read=lad.leader&&breach?"MARCH LEADER · TALK him down (sends 2)":
            lad==specs?"WANTED · ARREST him (sends "+(needThree?3:2)+")":
            lad.puller?"PULLING A BARRIER · TALK or ARREST":
            lad.marcher?"MARCHING · hold the line, leave him":
            lad.ring==2?"ANGRY · ARREST (sends 2)":
            lad.ring==1?"LOUD · TALK calms him down":"CALM · just having a drink";
        var target=lad.u;
        WorldChoiceBar.Present(target.transform,lad.name+" · "+read,
            ("ARREST",new Color(.78f,.16f,.14f),()=>OnTap(target,false)),
            ("TALK",new Color(.16f,.42f,.78f),()=>OnTap(target,true)),
            ("LEAVE",new Color(.3f,.32f,.36f),()=>mode.Report("Left alone.")));
        return true;
    }
    public bool OnTap(EnemyController e,bool? chooseTalk)
    {
        if(e==clerk){talkArmed=false;mode.Report("That's the custody desk. Bring Specs to him.");return true;}
        var lad=lads.FirstOrDefault(l=>l.u==e);if(lad==null)return false;
        if(breach&&!clashBroken&&lad.marcher){var lead=march.FirstOrDefault(l=>l.leader&&l.u&&!l.gone);if(lead!=null){lad=lead;if(chooseTalk==null)talkArmed=true;}}
        bool talk=chooseTalk??(talkArmed||lad.ring==1&&!lad.puller);talkArmed=false;
        if(lad.gone||lad.detained){mode.Report(lad.name+" is already dealt with.");return true;}
        // Selected officers go first; the rest of the team tops up automatically (selection is optional).
        var selected=AgentSelectionManager.instance?.SelectedAgents.Where(a=>a&&a.IsAlive&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)&&!busy.Contains(a)).OrderBy(a=>(a.transform.position-e.transform.position).sqrMagnitude).ToList()??new List<AgentController>();
        foreach(var extra in Free(e.transform.position).OrderBy(a=>(a.transform.position-e.transform.position).sqrMagnitude))if(!selected.Contains(extra))selected.Add(extra);
        if(selected.Count==0){mode.Report("No free officer on foot. EXIT the car or finish the current job.");return true;}
        if(lad.ring==0&&!lad.marcher){mode.Report(lad.name+" is just having a drink. Leave him be.");return true;}
        if(talk)
        {
            if(lad.marcher&&!lad.puller&&!(lad.leader&&breach)){mode.Report("Not mid-march: hold the line.");return true;}
            if(lad.leader&&breach&&selected.Count<2){mode.Report("NEED 2 free officers · the leader only listens to two of you.");return true;}
            StartCoroutine(Approach(lad.leader&&breach?selected.Take(2).ToList():selected.Take(1).ToList(),lad,true));return true;
        }
        int need=lad==specs?(needThree?3:2):lad.ring==2||lad.puller?2:1;
        if(lad.marcher&&!lad.puller){mode.Report("Not mid-march: hold the line. Only the barrier puller can be dealt with.");return true;}
        if(selected.Count<need)mode.Report($"Only {selected.Count} free. Doyle: \"Two, Silver. Always two.\"");
        StartCoroutine(Approach(selected.Take(need).ToList(),lad,false));return true;
    }

    // ── Flow ──────────────────────────────────────────────────────────────
    IEnumerator Run()
    {
        while(!mode.Ready)yield return null;
        station=mode.Station;
        var city=CityGameplay.Instance;
        // The Anchor sits on the first street out of the yard toward the pub district: a short
        // roll-out (about 60 m), not a cross-city walk (the city's LOCAL PUB can be 450 m away).
        var pubDir=city.Locations[Mathf.Min(1,city.Locations.Length-1)]-station;pubDir.y=0;pubDir=pubDir.sqrMagnitude>1?pubDir.normalized:Vector3.forward;
        anchor=mode.OpenPoint(station+pubDir*60);
        for(int tries=0;tries<6&&(Flat(anchor,station)<35||Flat(anchor,station)>95);tries++)anchor=mode.OpenPoint(station+Quaternion.Euler(0,(tries+1)*30*(tries%2==0?1:-1),0)*pubDir*60);
        root=new GameObject("Police Chapter 1");guide=PoliceGuideArrow.Create(root.transform);
        Career.positions.Clear();
        var team=Officers().ToList();
        doyle=team.FirstOrDefault(a=>a.Data.AgentName=="Sgt Doyle")??team.ElementAtOrDefault(0);
        rowe=team.FirstOrDefault(a=>a.Data.AgentName=="PC Rowe")??team.ElementAtOrDefault(1);
        okoro=team.FirstOrDefault(a=>a.Data.AgentName=="PC Okoro")??team.ElementAtOrDefault(2);
        homePoint=CityGameplay.ReachableApproach(station,station+Vector3.forward*2);
        for(int i=0;i<team.Count;i++)Place(team[i],CityGameplay.ReachableApproach(station,station+Vector3.right*(i-1)*1.8f+Vector3.forward*2));
        BuildRadio();
        SpawnAnchorScene();
        clerk=SpawnPerson(CityGameplay.ReachableApproach(station,station+Vector3.left*3.5f),"POLICE",new Color(.12f,.38f,.85f),MatchdayUnitRole.Police,"CUSTODY DESK");
        if(clerk){Gait(clerk,null,"Desk Write");Label(clerk.transform,"CUSTODY DESK",new Color(.5f,.75f,1f));}
        ComputeCordon();
        CameraPanTouchOnly.Instance?.FocusOn(station);

        // SCENE 1.1 – the yard. Opening beats, then the player has the officers.
        foreach(var a in team)a.SetActivityLocked(true,anchor);
        Play(doyle,"Police Radio");Play(rowe,"Police Cap");Play(okoro,"Police Cap",1.6f);
        Say("DOYLE","Evening, Silver. Three of us, one car, one friendly. Should be quiet.");
        yield return new WaitForSeconds(2.6f);
        Say("ROWE","Should be, Sarge.");Play(rowe,"Police Stand",1f);
        yield return new WaitForSeconds(1.8f);
        Say("DOYLE","That's what they said before Ferry Road.");Play(doyle,"Police Cap");
        yield return new WaitForSeconds(1.8f);
        foreach(var a in team)if(a)a.SetActivityLocked(false,anchor);
        Current=Step.RollOut;stepClock=0;
        mode.Report("ROLL OUT · press ROLL OUT: the team walks to the Anchor pub on Church Street.");
    }
    void Update()
    {
        if(!mode||!mode.Ready||Career==null)return;
        float dt=Time.deltaTime;stepClock+=dt;
        TickRadio();
        TickRings();
        TickGuide();
        if(escortA)TickEscort();
        switch(Current)
        {
            case Step.RollOut:
                if(Officers().Count(a=>Flat(a.transform.position,anchor)<18)>=Mathf.Min(2,Officers().Count()))StartCoroutine(SceneAnchor());
                break;
            case Step.Calm:
                calmClock+=dt;
                if(calmClock>=40)foreach(var lad in lads.Where(l=>l.ring==1&&!l.engaged&&!l.gone&&!l.detained).Take(1).ToArray())
                {
                    lad.ring=2;calmClock=-999;Play(lad.u,"Suspect Throw");
                    Say("DOYLE","He's thrown a glass! That one's red now, Silver. Two of you, or leave him.");
                }
                if(!lads.Any(l=>l.ring==1&&!l.gone&&!l.detained&&!l.puller)&&!busy.Any())BeginArrestStep();
                break;
            case Step.Arrest:
                if(stepClock>150&&!specs.detained&&!specs.engaged){specsEscaped=true;Say("DOYLE","He's gone. Forget him, Silver. Tel's lot are moving.");StartCordonStep();}
                break;
            case Step.Custody:
                if(arrestedAt>0&&Time.time-arrestedAt>60&&!TaskDone[4]&&Current==Step.Custody)StartCordonStep();
                break;
            case Step.Cordon:TickCordon();TickMarch(dt);break;
            case Step.Hold:TickCordon();TickMarch(dt);break;
            case Step.Return:TickReturn(dt);break;
        }
        if(Current>=Step.Cordon&&Current<Step.Done&&specs!=null&&specs.detained&&!specsBooked)TickCustodyLate();
    }
    IEnumerator SceneAnchor()
    {
        Current=Step.Calm;TaskDone[0]=true;stepClock=0;calmClock=0;
        GameFeedback.Emit(GameFeedbackEvent.TaskComplete,anchor);
        Say("DOYLE","Big Tel's lot. Specs is Tel's mouthpiece. The two shouting are just loud. Calm the loud ones first.");
        yield return new WaitForSeconds(3.2f);
        Say("DOYLE","An arrest in front of his mates lights the fuse.");
        mode.Report("TALK · select an officer, tap TALK, then tap an amber lad.");
    }
    void BeginArrestStep()
    {
        if(Current!=Step.Calm)return;
        Current=Step.Arrest;TaskDone[1]=true;stepClock=0;
        GameFeedback.Emit(GameFeedbackEvent.TaskComplete,anchor);
        if(!specs.detained&&!specs.engaged&&!Career.storyRoweLesson&&rowe&&rowe.IsAlive&&!busy.Contains(rowe)&&!PolicePatrolVehicle.IsMounted(rowe))StartCoroutine(RoweRunsIn());
        else Say("DOYLE",needThree?"You've lit his mates up. Three of us on Specs.":"Now Specs. Two on him, Silver.");
    }
    IEnumerator RoweRunsIn()
    {
        roweSent=true;busy.Add(rowe);Career.storyRoweLesson=true;
        Say("ROWE","I've got him, Sarge!");
        int rev=-1;float until=Time.time+20;
        while(rowe&&rowe.IsAlive&&specs.u&&Flat(rowe.transform.position,specs.u.transform.position)>2.2f&&Time.time<until)
        {
            if(rev!=rowe.OrderRevision&&Flat(rowe.CommandDestination,specs.u.transform.position)>1.5f){if(rowe.TryCommandMoveTo(specs.u.transform.position))rev=rowe.OrderRevision;}
            yield return new WaitForSeconds(.3f);
        }
        if(rowe&&rowe.IsAlive&&specs.u&&!specs.detained)
        {
            rowe.SetActivityLocked(true,specs.u.transform.position);Face(specs.u.transform,rowe.transform.position);
            specs.engaged=true;
            Play(specs.u,"Suspect Shove");yield return new WaitForSeconds(.35f);
            Play(rowe,"Police Shoved Fall");GameFeedback.Emit(GameFeedbackEvent.Warning,rowe.transform.position);
            foreach(var l in lads.Where(l=>l.ring==0&&!l.gone))Play(l.u,"Suspect Shout",2.4f);
            yield return new WaitForSeconds(1.4f);
            Play(rowe,"Police Get Up");yield return new WaitForSeconds(1.2f);
            rowe.SetActivityLocked(false,specs.u.transform.position);specs.engaged=false;
            Gait(specs.u,null,"Suspect Shout");
        }
        busy.Remove(rowe);
        Say("DOYLE","And that's why we go in pairs. Silver, give me two on him.");
    }

    // ── TALK and ARREST ───────────────────────────────────────────────────
    IEnumerator Approach(List<AgentController> team,Lad lad,bool talk)
    {
        team=team.Where(a=>a&&!busy.Contains(a)).ToList();if(team.Count==0||lad.u==null)yield break;
        foreach(var a in team)busy.Add(a);
        mode.Report(talk?$"{team[0].Data.AgentName} going to TALK to {lad.name}.":$"{string.Join(" + ",team.Select(a=>a.Data.AgentName))} moving to ARREST {lad.name}.");
        RtsOrderVisual.Attack(lad.u,team);
        var rev=new int[team.Count];for(int i=0;i<rev.Length;i++)rev[i]=-1;
        float until=Time.time+45,next=0;bool cancelled=false;
        while(true)
        {
            if(!lad.u||!lad.u.IsAlive||lad.gone||lad.detained&&lad!=specs){cancelled=true;break;}
            if(team.Any(a=>!a||!a.IsAlive)){cancelled=true;break;}
            if(Time.time>until){cancelled=true;mode.Report("Could not reach "+lad.name+".");break;}
            bool changed=false;for(int i=0;i<team.Count;i++)if(rev[i]>=0&&team[i].OrderRevision!=rev[i])changed=true;
            if(changed){cancelled=true;mode.Report("Order cancelled by a new command.");break;}
            var target=lad.u.transform.position;
            if(team.All(a=>Flat(a.transform.position,target)<2.6f))break;
            if(Time.time>=next)
            {
                next=Time.time+.4f;
                for(int i=0;i<team.Count;i++)
                {
                    var side=Quaternion.Euler(0,i*120-(team.Count-1)*60,0)*(team[i].transform.position-target).normalized;
                    var spot=target+side*1.2f;
                    if(Flat(team[i].CommandDestination,spot)>1.2f&&team[i].TryCommandMoveTo(spot))rev[i]=team[i].OrderRevision;
                }
            }
            yield return null;
        }
        if(cancelled){foreach(var a in team)busy.Remove(a);yield break;}
        if(talk)yield return TalkScene(team,lad);
        else if(lad==specs&&team.Count<(needThree?3:2)&&!specsTackled&&!specsEscaped)yield return LoneOfficerShoved(team[0]);
        else yield return ArrestScene(team,lad,lad==specs&&specsEscaped);
        foreach(var a in team)busy.Remove(a);
    }
    IEnumerator TalkScene(List<AgentController> team,Lad lad)
    {
        var o=team[0];var s=lad.u;lad.engaged=true;
        foreach(var a in team)a.SetActivityLocked(true,s.transform.position);
        s.SetCinematicIdle(true);Face(s.transform,o.transform.position);
        bool works=lad.ring==1||lad.puller||lad.leader&&breach&&team.Count>=2;
        if(!works)
        {
            // Red means ARREST: a red lad shoves the talker.
            Play(o,"Police Calm Palms",.6f);yield return new WaitForSeconds(.5f);
            Play(s,"Suspect Shove");yield return new WaitForSeconds(.3f);
            Play(o,"Police Shoved Fall");yield return new WaitForSeconds(1.4f);Play(o,"Police Get Up");yield return new WaitForSeconds(1.2f);
            Say("DOYLE","Red ring means he's past talking, Silver. That's an ARREST, two of you.");
            foreach(var a in team)a.SetActivityLocked(false,s.transform.position);lad.engaged=false;yield break;
        }
        Play(o,"Police Calm Palms");foreach(var a in team.Skip(1))Play(a,"Police Calm Palms");
        Play(s,"Suspect Shout",1.2f);yield return new WaitForSeconds(1.3f);
        Play(s,"Suspect Calm Down");yield return new WaitForSeconds(.7f);
        Play(o,"Police Talk",2.2f);yield return new WaitForSeconds(1.6f);
        Play(o,"Police Point Away");yield return new WaitForSeconds(.9f);
        foreach(var a in team)a.SetActivityLocked(false,s.transform.position);
        lad.engaged=false;lad.talked=true;
        if(lad.leader&&breach){clashBroken=true;yield return MarchLeaves("Leader Wave Off");Say("DOYLE","That's done. Should have been done at the line, mind.");TaskDone[5]=true;BeginReturn();yield break;}
        if(lad.puller){pullerTalked=true;lad.puller=false;lad.ring=0;Gait(s,"March Chant","Suspect Shout");s.SetCinematicIdle(false);MarchWalk(s,lad.home);mode.Report("The puller backs off into the march.");yield break;}
        calmed++;lad.ring=0;Gait(s,null,null);
        mode.Report($"{lad.name} calmed down and is walking home.");GameFeedback.Emit(GameFeedbackEvent.TaskComplete,s.transform.position);
        yield return WalkAway(lad);
    }
    IEnumerator WalkAway(Lad lad)
    {
        lad.gone=true;var s=lad.u;if(!s)yield break;
        if(lad.prop)Destroy(lad.prop.gameObject);
        var away=CityGameplay.ReachableApproach(s.transform.position,s.transform.position+(s.transform.position-anchor).normalized*28+Vector3.right*6);
        s.SetCinematicIdle(false);s.TryBeginEscort(away,false);
        float until=Time.time+16;
        while(s&&Time.time<until&&Flat(s.transform.position,away)>1.5f)yield return null;
        if(lad.marker)lad.marker.SetVisible(false);if(lad.label)lad.label.gameObject.SetActive(false);
        if(s)s.gameObject.SetActive(false);
    }
    IEnumerator LoneOfficerShoved(AgentController o)
    {
        var s=specs.u;specs.engaged=true;
        o.SetActivityLocked(true,s.transform.position);s.SetCinematicIdle(true);Face(s.transform,o.transform.position);
        Play(o,"Police Grab Arm");yield return new WaitForSeconds(.4f);
        Play(s,"Suspect Shove");yield return new WaitForSeconds(.3f);
        Play(o,"Police Shoved Fall");yield return new WaitForSeconds(1.4f);
        Play(o,"Police Get Up");
        // Specs runs: CHASE. Any two officers who catch him finish with a tackle.
        specsEscaped=true;specs.engaged=false;specs.ring=2;Gait(s,null,null);
        var run=CityGameplay.ReachableApproach(s.transform.position,s.transform.position+(s.transform.position-o.transform.position).normalized*32);
        s.SetCinematicIdle(false);s.TryBeginEscort(run,true);
        yield return new WaitForSeconds(1.2f);o.SetActivityLocked(false,s.transform.position);
        Say("DOYLE","One's not enough, he's off! Two after him, Silver, NOW.");
    }
    IEnumerator ArrestScene(List<AgentController> team,Lad lad,bool tackle)
    {
        var s=lad.u;var a=team[0];var b=team.Count>1?team[1]:null;lad.engaged=true;
        s.SetCinematicIdle(true);s.EndEscort();
        foreach(var o in team)o.SetActivityLocked(true,s.transform.position);
        var fwd=(s.transform.position-a.transform.position);fwd.y=0;if(fwd.sqrMagnitude<.01f)fwd=Vector3.forward;fwd.Normalize();
        Face(s.transform,s.transform.position+fwd);
        var right=Vector3.Cross(Vector3.up,fwd);
        Place(a,s.transform.position-fwd*.75f+right*.35f);Face(a.transform,s.transform.position);
        if(b){Place(b,s.transform.position-fwd*.45f-right*.85f);Face(b.transform,s.transform.position);}
        for(int i=2;i<team.Count;i++){Place(team[i],s.transform.position+fwd*1.2f);Face(team[i].transform,s.transform.position);}
        if(tackle)
        {
            specsTackled=true;
            Play(a,"Police Tackle");yield return new WaitForSeconds(.45f);
            Play(s,"Police Shoved Fall");yield return new WaitForSeconds(1.2f);
            Play(s,"Suspect Kneel Cuffed",8f);yield return new WaitForSeconds(.4f);
        }
        else
        {
            Play(a,"Police Grab Arm");if(b)Play(b,"Police Grab Arm");Play(s,"Suspect Seized");
            yield return new WaitForSeconds(.8f);
            Play(a,"Police Takedown");Play(s,"Suspect Kneel Cuffed",8f);
            yield return new WaitForSeconds(1.0f);
        }
        Play(a,"Police Cuff");if(b)Play(b,"Police Radio");
        yield return new WaitForSeconds(1.2f);
        AttachCuffs(s);GameFeedback.Emit(GameFeedbackEvent.Arrest,s.transform.position);
        yield return new WaitForSeconds(1.0f);
        Play(a,"Police Lift Up");yield return new WaitForSeconds(.5f);
        s.Anim?.EndAction();Gait(s,"Suspect Cuffed Walk","Suspect Cuffed Stand");
        foreach(var l in lads.Where(l=>l.ring==0&&!l.gone&&!l.marcher))Play(l.u,"Suspect Shout",1.6f);
        yield return new WaitForSeconds(.5f);
        foreach(var o in team)o.SetActivityLocked(false,s.transform.position);
        lad.engaged=false;lad.detained=true;lad.ring=0;Career.arrests++;
        if(lad==specs)
        {
            arrestedAt=Time.time;TaskDone[2]=true;escortA=a;escortB=b;escortBRevision=b?b.OrderRevision:0;
            Gait(a,"Police Escort Walk","Police Escort Stand");if(b)Gait(b,"Police Escort Walk","Police Escort Stand");
            if(team.Contains(rowe)&&roweSent)Say("DOYLE","Better, Rowe. Better.");
            else Say("DOYLE","He walks or he rides. Walking takes two of us off the street. The car's quicker.");
            if(Current<Step.Custody){Current=Step.Custody;stepClock=0;}
            if(Current==Step.Calm||Current==Step.Arrest){}
            mode.Report("ARRESTED · Specs Kowalski. Walk him in (WALK HIM IN) or bring the car to him.");
            yield break;
        }
        if(lad.puller){pullerArrested=true;lad.puller=false;Gait(s,null,"Suspect Kneel Cuffed");mode.Report("Puller arrested. He waits cuffed for the van.");yield break;}
        // An amber/red lad arrested at the pub: the fuse is lit.
        amberArrested=true;mode.Report(lad.name+" arrested. He's walked to the van by the custody team.");
        Career.trust=Mathf.Max(0,Career.trust-3);
        if(!specs.detained)
        {
            Play(specs.u,"Suspect Shout",1.6f);
            foreach(var l in lads.Where(l=>l.ring==1&&!l.gone&&!l.detained))l.ring=2;
            if(!needThree){needThree=true;Say("DOYLE","You've lit the fuse. Specs's mates are up for it now. Three on him.");}
        }
        StartCoroutine(WalkCuffedToStation(lad));
    }
    IEnumerator WalkCuffedToStation(Lad lad)
    {
        var s=lad.u;s.SetCinematicIdle(false);
        float until=Time.time+70,next=0;
        while(s&&Time.time<until&&Flat(s.transform.position,station)>4)
        {if(Time.time>=next){next=Time.time+3;s.TryBeginEscort(station,false);}yield return null;}
        lad.booked=true;Career.booked++;lad.gone=true;if(s)s.gameObject.SetActive(false);
        mode.Report("BOOKED · "+lad.name+".");
    }
    internal static void AttachCuffs(EnemyController s)
    {
        var animator=s.GetComponentInChildren<Animator>();
        var hand=animator&&animator.isHuman?animator.GetBoneTransform(HumanBodyBones.RightHand):null;
        var cuffs=GameObject.CreatePrimitive(PrimitiveType.Cylinder);cuffs.name="Cuffs";Destroy(cuffs.GetComponent<Collider>());
        cuffs.transform.SetParent(hand?hand:s.transform,false);cuffs.transform.localPosition=hand?Vector3.zero:new Vector3(0,.95f,-.25f);
        cuffs.transform.localRotation=Quaternion.Euler(0,0,90);cuffs.transform.localScale=hand?new Vector3(.07f,.09f,.07f)/Mathf.Max(.01f,hand.lossyScale.x):new Vector3(.07f,.09f,.07f);
        var r=cuffs.GetComponent<Renderer>();r.material.color=new Color(.75f,.78f,.82f);
    }

    // ── Custody (Task 4) ──────────────────────────────────────────────────
    void TickEscort()
    {
        if(specs==null||!specs.detained||specsBooked||specsInCar||!specs.u){return;}
        var s=specs.u;
        if(!escortA||!escortA.IsAlive)
        {
            // Escort down: the nearest free officer takes over automatically when close.
            var near=Officers().FirstOrDefault(o=>!busy.Contains(o)&&Flat(o.transform.position,s.transform.position)<3);
            if(near){escortA=near;Gait(near,"Police Escort Walk","Police Escort Stand");}else return;
        }
        if(Time.frameCount%12==0)
        {
            var behind=escortA.transform.position-escortA.transform.forward*1.3f;
            float d=Flat(s.transform.position,behind);
            if(d>1.4f)s.TryBeginEscort(behind,d>5f);
            if(escortB&&escortB.IsAlive)
            {
                if(escortB.OrderRevision!=escortBRevision&&Flat(escortB.CommandDestination,station+Vector3.right)>1.5f){Gait(escortB,null,null);escortB=null;}
                else if(Flat(escortB.transform.position,escortA.transform.position)>3f){var side=escortA.transform.position+escortA.transform.right*1.3f;if(escortB.TryCommandMoveTo(side))escortBRevision=escortB.OrderRevision;}
            }
        }
        // Ride: a parked car with a driver near Specs takes him aboard.
        foreach(var car in PolicePatrolVehicle.All)if(car&&!car.IsDriving&&car.PassengerCount>0&&Flat(car.transform.position,s.transform.position)<9f)
        {StartCoroutine(SeatInCar(car));break;}
        if(Flat(s.transform.position,station)<6f&&Flat(escortA.transform.position,station)<8f)StartCoroutine(BookSpecs(false));
    }
    IEnumerator SeatInCar(PolicePatrolVehicle car)
    {
        specsInCar=true;var s=specs.u;var a=escortA;
        var door=car.transform.position-car.transform.right*1.6f;
        a.SetActivityLocked(true,door);s.SetCinematicIdle(true);
        Place(s,door);Face(s.transform,car.transform.position);Place(a,door-car.transform.forward*.8f);Face(a.transform,door);
        Play(a,"Police Seat Suspect");Play(s,"Suspect Into Car");
        yield return new WaitForSeconds(1.4f);
        SetVisible(s,false);specsCar=car;
        a.SetActivityLocked(false,door);Gait(a,null,null);if(escortB)Gait(escortB,null,null);escortA=null;escortB=null;
        mode.Report("Specs is in the car. Drive back to the station to book him.");
        Say("DOYLE","Good. Car's quicker. Get him back.");
        while(car&&(car.IsDriving||Flat(car.transform.position,station)>16f))
        {if(s)s.transform.position=car.transform.position;yield return null;}
        if(!car){SetVisible(s,true);specsInCar=false;yield break;}
        var curb=CityGameplay.ReachableApproach(station,car.transform.position-car.transform.right*1.8f);
        var nav=s.GetComponent<NavMeshAgent>();if(nav&&nav.enabled)nav.Warp(curb);
        SetVisible(s,true);Play(s,"Police Exit Car",1f);yield return new WaitForSeconds(1f);
        yield return BookSpecs(true);
    }
    void TickCustodyLate(){}
    IEnumerator BookSpecs(bool fromCar)
    {
        if(specsBooked)yield break;specsBooked=true;var s=specs.u;
        if(escortA){Gait(escortA,null,null);Play(escortA,"Police Point Away");}if(escortB)Gait(escortB,null,null);
        var a=escortA;escortA=null;escortB=null;
        s.SetCinematicIdle(false);s.TryBeginEscort(clerk?clerk.transform.position+clerk.transform.forward*1.2f:station,false);
        float until=Time.time+12;while(s&&Time.time<until&&clerk&&Flat(s.transform.position,clerk.transform.position)>1.8f)yield return null;
        if(clerk){Face(clerk.transform,s.transform.position);Play(clerk,"Desk Write",2f);}
        s.SetCinematicIdle(true);Play(s,"Suspect Cuffed Stand",2f);
        yield return new WaitForSeconds(2f);
        SetVisible(s,false);
        specs.booked=true;Career.booked++;TaskDone[3]=true;
        mode.Report("BOOKED · Specs Kowalski.");GameFeedback.Emit(GameFeedbackEvent.TaskComplete,station);
        if(Current==Step.Custody)StartCordonStep();
    }

    // ── Cordon and march (Tasks 5 and 6) ─────────────────────────────────
    void ComputeCordon()
    {
        var city=CityGameplay.Instance;
        // The Crown is across the street from the Anchor; the DOCKERS march in from the far side
        // (away from the station), so the line is built between the march and both pubs.
        var outward=anchor-station;outward.y=0;outward=outward.sqrMagnitude>.1f?outward.normalized:Vector3.forward;
        crown=anchor;
        if(Street(anchor+Vector3.Cross(Vector3.up,outward)*9f,4f,anchor.y,out var crownHit)&&CameraOk(crownHit))crown=crownHit;
        var path=new NavMeshPath();Vector3[] corners=null;float total=0;
        foreach(float angle in new[]{0f,35f,-35f,70f,-70f,110f,-110f})
        foreach(float reach in new[]{115f,95f,80f})
        {
            if(corners!=null)break;
            var guess=crown+Quaternion.Euler(0,angle,0)*outward*reach;
            if(!Street(guess,8f,crown.y,out var hitPos,2.5f))continue;var hit=new NavMeshHit{position=hitPos};
            if(!NavMesh.CalculatePath(hit.position,crown,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete||path.corners.Length<2)continue;
            float length=0;for(int i=1;i<path.corners.Length;i++)length+=Vector3.Distance(path.corners[i-1],path.corners[i]);
            if(length<55||length>170)continue;
            if(path.corners.Any(c=>Flat(c,station)<Flat(crown,station)-8))continue; // never routed through the yard
            corners=path.corners;total=length;marchOrigin=hit.position;
        }
        if(corners==null){marchOrigin=mode.OpenPoint(crown+outward*80);NavMesh.CalculatePath(marchOrigin,crown,NavMesh.AllAreas,path);corners=path.corners.Length>1?path.corners:new[]{marchOrigin,crown};total=0;for(int i=1;i<corners.Length;i++)total+=Vector3.Distance(corners[i-1],corners[i]);}
        marchRoute=corners;
        // The line goes 16 m before the Crown, on a straight stretch of the march route.
        float want=Mathf.Max(total*.5f,total-16f);
        cordonCentre=Along(corners,want,out cordonDir);
        for(int tries=0;tries<6&&!CameraOk(cordonCentre);tries++){want=Mathf.Max(6,want-6);cordonCentre=Along(corners,want,out cordonDir);}
        if(cordonDir.sqrMagnitude<.01f)cordonDir=(crown-marchOrigin).normalized;
        cordonDir.y=0;cordonDir.Normalize();
        var across=Vector3.Cross(Vector3.up,cordonDir);
        for(int i=0;i<3;i++)
        {
            var p=cordonCentre+across*(i-1)*2.6f;
            if(Street(p,2f,cordonCentre.y,out var hitPos))p=hitPos;else p=new Vector3(p.x,cordonCentre.y,p.z);
            slots[i]=new Slot{pos=p};
        }
        frontPoint=cordonCentre-cordonDir*3.0f;
        // March spawns about 50 s of walking before the line.
        marchSpeed=MarchPace;
        float spawnAt=Mathf.Max(0,want-marchSpeed*55f);
        marchOrigin=Along(corners,spawnAt,out _);
        RouteInfo=$"march route {total:0} m ({corners.Length} corners), line at {want:0} m, spawn at {spawnAt:0} m, speed {marchSpeed:0.0} m/s, crown {Flat(crown,anchor):0} m from the Anchor";
        Debug.Log("[PoliceCh1] "+RouteInfo);
        stackPoint=CityGameplay.ReachableApproach(cordonCentre,cordonCentre+cordonDir*6f+across*4.5f);
        stack=CordonBarrier.CreateStack(root.transform,Vector3.zero);
        if(stack){stack.transform.position=stackPoint;stack.transform.rotation=Quaternion.LookRotation(across);}
        else for(int i=0;i<3;i++){var m=CordonBarrier.CreateModel(root.transform,CordonBarrier.Kind.Crowd);m.position=stackPoint+Vector3.up*(.05f+i*.12f);m.rotation=Quaternion.LookRotation(Vector3.up,across);}
        Label(stack?stack.transform:root.transform,"BARRIERS",new Color(1f,.8f,.3f),stack?2.4f:0);
    }
    static Vector3 Along(Vector3[] corners,float distance,out Vector3 dir)
    {
        dir=Vector3.forward;
        for(int i=1;i<corners.Length;i++)
        {
            float seg=Vector3.Distance(corners[i-1],corners[i]);dir=(corners[i]-corners[i-1]).normalized;
            if(distance<=seg)return Vector3.Lerp(corners[i-1],corners[i],seg>0?distance/seg:0);
            distance-=seg;
        }
        return corners[corners.Length-1];
    }
    void StartCordonStep()
    {
        if(Current>=Step.Cordon)return;
        if(!TaskDone[2]&&!specs.detained)specsEscaped=true;
        Current=Step.Cordon;stepClock=0;
        // The pub group leaves as the march starts.
        foreach(var l in lads.Where(l=>!l.gone&&!l.detained&&!l.marcher&&!l.engaged).ToArray())StartCoroutine(WalkAway(l));
        SpawnMarch();
        Say("DOYLE","Tel's answer to us lifting Specs. Six of them, heading for the Crown. Put a line across High Street before they get there. Barriers are on the corner.");
        mode.Report("BUILD THE CORDON · select officers, GUARD, drag across the street (or BUILD CORDON).");
        CameraPanTouchOnly.Instance?.FocusOn(cordonCentre);
    }
    void SpawnMarch()
    {
        var color=new Color(.95f,.78f,.2f);
        for(int i=0;i<6;i++)
        {
            var p=marchOrigin+Quaternion.LookRotation(cordonDir)*new Vector3((i%3-1)*1.3f,0,-(i/3)*1.6f);
            p=Street(p,3f,marchOrigin.y,out var hitPos)?hitPos:marchOrigin;
            var e=SpawnPerson(p,"DOCKERS",color,MatchdayUnitRole.RivalSupporter,"DOCKERS MARCH");
            if(!e){Debug.LogWarning("[PoliceCh1] march spawn failed at "+p);continue;}
            var lad=new Lad{u=e,name=i==0?"Big Tel's No.2":"Docker",ring=i==4?2:0,marcher=true,leader=i==0,puller=i==4,home=marchOrigin};
            lad.marker=Ring(e,lad.ring);lads.Add(lad);march.Add(lad);
            Gait(e,"March Chant","Suspect Shout");
            if(lad.leader)lad.label=Label(e.transform,"DOCKERS MARCH",new Color(1f,.85f,.3f));
            e.SetCinematicIdle(false);MarchWalk(e,MarchSpot(i));
        }
    }
    Vector3 MarchSpot(int i)
    {
        var across=Vector3.Cross(Vector3.up,cordonDir);
        var p=frontPoint+across*((i%3)-1)*2.1f-cordonDir*(i/3)*1.6f;
        return Street(p,2f,frontPoint.y,out var hitPos)?hitPos:frontPoint;
    }
    int MarchEta()
    {
        var leader=march.FirstOrDefault(l=>l.leader)?.u;if(!leader)return 0;
        var nav=leader.GetComponent<NavMeshAgent>();
        float remaining=nav&&nav.enabled&&nav.hasPath?nav.remainingDistance:Flat(leader.transform.position,frontPoint);
        if(float.IsInfinity(remaining))remaining=Flat(leader.transform.position,frontPoint);
        return Mathf.CeilToInt(remaining/Mathf.Max(.5f,marchSpeed));
    }
    /// <summary>Clash fail branch: the coach sends the two nearest free officers to talk the march leader down (no selection needed).</summary>
    void SendTalkTeam()
    {
        var lead=march.FirstOrDefault(l=>l.leader&&l.u&&!l.gone);
        if(lead==null||lead.engaged){mode.Report("Officers are already talking to the leader.");return;}
        var team=Free(lead.u.transform.position).Take(2).ToList();
        if(team.Count<2){mode.Report("NEED 2 free officers on foot. Exit the van or stop another job.");return;}
        StartCoroutine(Approach(team,lead,true));
    }
    bool cordonOrdered;
    void BuildCordonWithFree()
    {
        cordonOrdered=true;int sent=0;
        foreach(var slot in slots.Where(s=>!s.Sealed&&s.claimedBy==null))
        {
            var officer=Free(stackPoint).FirstOrDefault();if(!officer)break;
            StartCoroutine(BarrierJob(officer,slot));sent++;
        }
        mode.Report(sent>0?$"{sent} officer(s) carrying barriers to the line.":"No free officer. Park the car across the gap, or free someone up.");
    }
    void TickCordon()
    {
        // GUARD (or MOVE) onto the line = build: each officer takes the nearest open slot.
        foreach(var a in Officers())
        {
            if(busy.Contains(a)||slots.Any(s=>s.claimedBy==a||s.man==a))continue;
            bool guard=a.CurrentOrder==AgentController.StandingOrder.Guard&&(Flat(a.GuardRegion.center,cordonCentre)<14f||Flat(a.DutyEnd,cordonCentre)<14f);
            bool moved=Flat(a.CommandDestination,cordonCentre)<6f;
            if(!guard&&!moved)continue;
            var slot=slots.Where(s=>!s.Sealed&&s.claimedBy==null).OrderBy(s=>Flat(s.pos,a.transform.position)).FirstOrDefault();
            if(slot!=null)StartCoroutine(slot.toppled?RaiseJob(a,slot):BarrierJob(a,slot));
        }
        // A parked patrol car across a slot fills it.
        foreach(var slot in slots)
        {
            bool car=PolicePatrolVehicle.All.Any(v=>v&&!v.IsDriving&&Flat(v.transform.position,slot.pos)<3.6f);
            if(car&&!slot.car&&!slot.set){slot.car=true;mode.Report("The car is part of the wall.");SpawnCones(slot);}
            else if(!car&&slot.car)slot.car=false;
        }
        // BUILD CORDON is a standing order: an officer who frees up later (escort done) joins an open slot.
        if(cordonOrdered&&Current==Step.Cordon&&Time.frameCount%20==0)
        {
            var open=slots.FirstOrDefault(s=>!s.Sealed&&s.claimedBy==null);
            var officer=open!=null?Free(stackPoint).FirstOrDefault(a=>!slots.Any(s=>s.man==a)):null;
            if(officer)StartCoroutine(open.toppled?RaiseJob(officer,open):BarrierJob(officer,open));
        }
        if(Current==Step.Cordon&&slots.All(s=>s.Sealed)&&!TaskDone[4]){TaskDone[4]=true;Say("DOYLE","Line's sealed. Now we hold it.");GameFeedback.Emit(GameFeedbackEvent.TaskComplete,cordonCentre);}
    }
    IEnumerator BarrierJob(AgentController a,Slot slot)
    {
        slot.claimedBy=a;busy.Add(a);Transform carried=null;
        bool ok=false;
        try
        {
            if(!a.TryCommandMoveTo(stackPoint)){mode.Report(a.Data.AgentName+" has no route to the barriers.");yield break;}
            int rev=a.OrderRevision;
            while(a&&a.IsAlive&&a.OrderRevision==rev&&!Arrived(a,stackPoint,1.9f))yield return null;
            if(!a||!a.IsAlive||a.OrderRevision!=rev)yield break;
            a.SetActivityLocked(true,stackPoint);Play(a,"Police Lift Barrier");
            yield return new WaitForSeconds(.65f);
            carried=LineBarrier(a.transform,1.6f);carried.localPosition=new Vector3(0,.55f,.6f);carried.localRotation=Quaternion.identity;
            yield return new WaitForSeconds(.55f);
            a.SetActivityLocked(false,slot.pos);Gait(a,"Police Carry Walk",null);
            if(!a.TryCommandMoveTo(slot.pos))yield break;rev=a.OrderRevision;
            while(a&&a.IsAlive&&a.OrderRevision==rev&&!Arrived(a,slot.pos,1.2f))yield return null;
            if(!a||!a.IsAlive||a.OrderRevision!=rev)yield break;
            a.SetActivityLocked(true,slot.pos-cordonDir);Face(a.transform,a.transform.position-cordonDir);
            Place(a,slot.pos+cordonDir*1.5f);
            Play(a,"Police Set Barrier");yield return new WaitForSeconds(.65f);
            if(carried)Destroy(carried.gameObject);carried=null;
            PlaceBarrier(slot);
            yield return new WaitForSeconds(.45f);
            Gait(a,null,"Police Line Stance");slot.man=a;
            a.SetActivityLocked(false,slot.pos-cordonDir);Face(a.transform,a.transform.position-cordonDir);
            ok=true;
        }
        finally
        {
            if(carried){carried.SetParent(root.transform,true);carried.position=a?a.transform.position+Vector3.up*.1f:carried.position;carried.rotation=Quaternion.LookRotation(Vector3.up);}
            if(!ok&&a)Gait(a,null,null);
            slot.claimedBy=null;if(a)busy.Remove(a);
        }
    }
    /// <summary>
    /// Cordon barrier model: the solid water-filled Matchday barrier reads from the top-view camera
    /// (the thin crowd railing almost disappears). Normalised to <paramref name="length"/> metres long.
    /// </summary>
    static Transform LineBarrier(Transform parent,float length)
    {
        Transform model;
        var prefab=Resources.Load<GameObject>("HooliganProps/MatchdayWaterBarrier");
        if(prefab){model=Instantiate(prefab,parent,false).transform;CordonBarrier.Prepare(model.gameObject);}
        else model=CordonBarrier.CreateModel(parent,CordonBarrier.Kind.Crowd);
        model.localPosition=Vector3.zero;model.localRotation=Quaternion.identity;model.localScale=Vector3.one;
        var renderers=model.GetComponentsInChildren<Renderer>();
        if(renderers.Length>0)
        {
            var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
            float span=Mathf.Max(b.size.x,b.size.z);
            if(span>.05f)model.localScale=Vector3.one*(length/span)/Mathf.Max(.01f,parent?parent.lossyScale.x:1f);
            // Long side across the line (local X).
            if(b.size.z>b.size.x*1.2f)model.localRotation=Quaternion.Euler(0,90,0);
        }
        return model;
    }
    Transform LineSlot()
    {
        var slot=new GameObject("Cordon slot").transform;slot.SetParent(root.transform,false);
        var model=LineBarrier(slot,2.3f);model.name="Model";
        return slot;
    }
    void PlaceBarrier(Slot slot)
    {
        if(slot.barrier)Destroy(slot.barrier.gameObject);
        slot.barrier=LineSlot();
        slot.barrier.position=slot.pos;slot.barrier.rotation=Quaternion.LookRotation(cordonDir);
        slot.set=true;slot.toppled=false;GameFeedback.Emit(GameFeedbackEvent.TaskComplete,slot.pos);
    }
    IEnumerator RaiseJob(AgentController a,Slot slot)
    {
        if(busy.Contains(a)||slot.claimedBy!=null)yield break;
        slot.claimedBy=a;busy.Add(a);
        try
        {
            if(!a.TryCommandMoveTo(slot.pos))yield break;int rev=a.OrderRevision;
            while(a&&a.IsAlive&&a.OrderRevision==rev&&!Arrived(a,slot.pos,1.3f))yield return null;
            if(!a||!a.IsAlive||a.OrderRevision!=rev)yield break;
            a.SetActivityLocked(true,slot.pos-cordonDir);Face(a.transform,a.transform.position-cordonDir);
            Place(a,slot.pos+cordonDir*1.1f);Play(a,"Police Raise Barrier");yield return new WaitForSeconds(.9f);
            if(slot.barrier)slot.barrier.rotation=Quaternion.LookRotation(cordonDir);
            slot.toppled=false;slot.set=true;yield return new WaitForSeconds(.5f);
            Gait(a,null,"Police Line Stance");slot.man=a;a.SetActivityLocked(false,slot.pos-cordonDir);
            mode.Report("Barrier back up. Line sealed again.");
        }
        finally{slot.claimedBy=null;if(a)busy.Remove(a);}
    }
    void SpawnCones(Slot slot)
    {
        for(int i=0;i<2;i++)
        {
            var cone=GameObject.CreatePrimitive(PrimitiveType.Cylinder);cone.name="Cone";Destroy(cone.GetComponent<Collider>());
            cone.transform.SetParent(root.transform,false);cone.transform.position=slot.pos+Vector3.Cross(Vector3.up,cordonDir)*(i==0?-1.6f:1.6f)+Vector3.up*.3f;
            cone.transform.localScale=new Vector3(.32f,.3f,.32f);cone.GetComponent<Renderer>().material.color=new Color(1f,.45f,.08f);
        }
    }
    void TickMarch(float dt)
    {
        var leader=march.FirstOrDefault(l=>l.leader&&l.u);
        if(leader==null||marchTurned||clashBroken)return;
        if(!contact)
        {
            if(Flat(leader.u.transform.position,frontPoint)>3.2f)
            {
                // Keep the march walking (escort paths can end early on a busy street).
                if(Time.frameCount%60==0)for(int i=0;i<march.Count;i++)if(march[i].u&&!march[i].engaged&&!march[i].u.IsEscorting)MarchWalk(march[i].u,MarchSpot(i));
                return;
            }
            contact=true;contactCount++;
            if(Current==Step.Cordon){Current=Step.Hold;stepClock=0;}
            if(!slots.All(s=>s.Sealed)){StartCoroutine(Breach());return;}
            Say("DOYLE","Hold. Hold. Push them back if they lean on it.");
            for(int i=0;i<march.Count;i++){var u=march[i].u;if(!u)continue;u.SetCinematicIdle(true);Face(u.transform,u.transform.position+cordonDir);if(i<3)Gait(u,"March Chant","Supporter Push Barrier");}
            nextPush=Time.time+1.5f;nextPull=Time.time+3.5f;
            return;
        }
        if(breach)return;
        bool sealedNow=slots.All(s=>s.Sealed);
        if(sealedNow){holdClock+=dt;gapClock=0;}else{gapClock+=dt;if(gapClock>6f){StartCoroutine(Breach());return;}}
        if(Time.time>=nextPush)
        {
            nextPush=Time.time+Mathf.Lerp(2f,3.2f,UnityEngine.Random.value);
            var manned=slots.Where(s=>s.Manned&&!s.car&&s.man&&!busy.Contains(s.man)).ToList();
            if(manned.Count>0){var s=manned[UnityEngine.Random.Range(0,manned.Count)];Play(s.man,"Police Push Back");}
        }
        var puller=march.FirstOrDefault(l=>l.puller&&l.u&&!l.engaged&&!l.detained);
        if(puller!=null&&Time.time>=nextPull)StartCoroutine(Pull(puller));
        if(holdClock>=14f){StartCoroutine(Turned());}
    }
    IEnumerator Pull(Lad puller)
    {
        nextPull=Time.time+9f;puller.engaged=true;var u=puller.u;
        var slot=slots.Where(s=>s.set&&!s.toppled).OrderBy(s=>s.Manned?1:0).ThenBy(s=>Flat(s.pos,u.transform.position)).FirstOrDefault();
        if(slot==null){puller.engaged=false;yield break;}
        u.SetCinematicIdle(false);u.TryBeginEscort(slot.pos-cordonDir*.9f,false);
        float until=Time.time+6;while(u&&Time.time<until&&Flat(u.transform.position,slot.pos-cordonDir*.9f)>1f)yield return null;
        if(!u||puller.detained||!puller.puller){puller.engaged=false;yield break;}
        u.SetCinematicIdle(true);Face(u.transform,slot.pos);
        Play(u,"Supporter Pull Barrier");yield return new WaitForSeconds(.5f);
        if(slot.Manned&&slot.man&&!busy.Contains(slot.man))
        {
            Play(slot.man,"Police Push Back");yield return new WaitForSeconds(.4f);
            Play(u,"Police Shoved Fall",1.2f);yield return new WaitForSeconds(1.2f);
            mode.Report("Puller shoved back. The manned barrier holds.");
        }
        else
        {
            yield return new WaitForSeconds(.6f);
            if(slot.barrier)slot.barrier.rotation=Quaternion.LookRotation(cordonDir)*Quaternion.Euler(-88,0,0);
            slot.toppled=true;slot.set=false;GameFeedback.Emit(GameFeedbackEvent.Warning,slot.pos);
            Say("DOYLE","He's pulled one over! Get someone on that gap!");
        }
        if(u){u.SetCinematicIdle(false);MarchWalk(u,MarchSpot(4));}
        yield return new WaitForSeconds(1.5f);
        if(u)u.SetCinematicIdle(true);
        puller.engaged=false;
    }
    IEnumerator Turned()
    {
        if(marchTurned)yield break;marchTurned=true;TaskDone[5]=true;TaskDone[4]=true;
        Say("DOYLE","That's it. They've had enough.");
        yield return MarchLeaves("Leader Wave Off");
        mode.Report("MARCH TURNED · High Street.");GameFeedback.Emit(GameFeedbackEvent.TaskComplete,cordonCentre);
        BeginReturn();
    }
    IEnumerator MarchLeaves(string clip)
    {
        var leader=march.FirstOrDefault(l=>l.leader&&l.u);
        if(leader!=null){Play(leader.u,clip);yield return new WaitForSeconds(1.6f);}
        foreach(var l in march.Where(l=>l.u&&!l.detained).ToArray()){l.puller=false;l.ring=0;Gait(l.u,null,null);StartCoroutine(MarchHome(l));}
    }
    IEnumerator MarchHome(Lad l)
    {
        l.gone=true;var u=l.u;u.SetCinematicIdle(false);MarchWalk(u,l.home);
        float until=Time.time+25;while(u&&Time.time<until&&Flat(u.transform.position,l.home)>2f)yield return null;
        if(l.marker)l.marker.SetVisible(false);if(u)u.gameObject.SetActive(false);
    }
    IEnumerator Breach()
    {
        if(breach)yield break;breach=true;Career.storyMarchBonus=2;
        Say("DOYLE","They're through! Get to the Crown before it kicks off!");
        GameFeedback.Emit(GameFeedbackEvent.Warning,cordonCentre);
        foreach(var l in march.Where(l=>l.u)){l.ring=l.leader?2:0;l.puller=false;l.u.SetCinematicIdle(false);Gait(l.u,"March Chant","Suspect Shout");l.u.TryBeginEscort(Street(crown+Quaternion.Euler(0,UnityEngine.Random.Range(0,360f),0)*Vector3.forward*UnityEngine.Random.Range(1.2f,3f),2f,crown.y,out var spot)?spot:crown,true);}
        var leader=march.FirstOrDefault(l=>l.leader);if(leader!=null&&leader.label){leader.label.text="MARCH LEADER";leader.label.fontSize*=1.4f;leader.label.color=new Color(1f,.35f,.3f);}
        if(leader?.marker)leader.marker.Configure(RingColor(2),1.4f,false);
        if(leader?.u)CameraPanTouchOnly.Instance?.FocusOn(crown);
        mode.Report("CLASH AT THE CROWN · tap SEND 2 · TALK, or select two officers and tap any marcher.");
        if(Current<Step.Hold)Current=Step.Hold;
    }
    void BeginReturn()
    {
        Current=Step.Return;stepClock=0;returnClock=0;
        StartCoroutine(ReturnBeats());
    }
    IEnumerator ReturnBeats()
    {
        yield return new WaitForSeconds(1.2f);
        if(doyle&&doyle.IsAlive&&!busy.Contains(doyle)){doyle.SetActivityLocked(true,doyle.transform.position+doyle.transform.forward);Play(doyle,"Police Cap");yield return new WaitForSeconds(1f);Play(doyle,"Police Wipe Brow");yield return new WaitForSeconds(1.8f);doyle.SetActivityLocked(false,doyle.transform.position);}
        Say("DOYLE","Clear the street, Silver. Barriers back on the stack, everyone home.");
        mode.Report("REOPEN · RETREAT (or CLEAR & RETURN): officers stack the barriers on their way back.");
    }

    // ── Task 7 ────────────────────────────────────────────────────────────
    void TickReturn(float dt)
    {
        returnClock+=dt;
        foreach(var a in Officers())
        {
            if(busy.Contains(a))continue;
            bool heading=Flat(a.CommandDestination,station)<12f&&Flat(a.transform.position,station)>12f;
            if(heading&&slots.Any(s=>s.barrier&&s.claimedBy==null)&&Flat(a.transform.position,cordonCentre)<30f){returnOrdered=true;StartReturn(a);continue;}
            // Once the street is being cleared, an idle officer away from the yard heads home (or takes the next barrier).
            if(returnOrdered&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)&&Flat(a.transform.position,homePoint)>HomeRadius*.6f&&Flat(a.CommandDestination,homePoint)>3f&&Time.frameCount%30==0)StartReturn(a);
        }
        // Puller arrested at the line: the car crew collects him (bonus booking).
        foreach(var l in march.Where(l=>l.detained&&!l.booked).ToArray())if(Officers().Any(o=>Flat(o.transform.position,l.u.transform.position)<4f)){l.booked=true;StartCoroutine(WalkCuffedToStation(l));}
        bool clear=slots.All(s=>!s.barrier&&s.claimedBy==null);
        bool home=Officers().All(a=>Flat(a.transform.position,homePoint)<HomeRadius||PolicePatrolVehicle.IsMounted(a)&&PolicePatrolVehicle.CarOf(a)&&Flat(PolicePatrolVehicle.CarOf(a).transform.position,station)<HomeRadius+4);
        bool custody=specsBooked||specsEscaped;
        ReturnInfo=$"clear {clear} · home {home} ({string.Join(", ",Officers().Select(a=>a.Data.AgentName+" "+Flat(a.transform.position,homePoint).ToString("0")+"m"+(busy.Contains(a)?" busy":"")))}) · custody {custody}";
        if(clear&&home&&custody&&!busy.Any())StartCoroutine(Complete());
    }
    void StartReturn(AgentController a)
    {
        var slot=slots.Where(s=>s.barrier&&s.claimedBy==null).OrderBy(s=>Flat(s.pos,a.transform.position)).FirstOrDefault();
        if(slot!=null)StartCoroutine(StackJob(a,slot));else{Gait(a,null,null);a.TryCommandMoveTo(homePoint);}
    }
    IEnumerator StackJob(AgentController a,Slot slot)
    {
        slot.claimedBy=a;busy.Add(a);Transform carried=null;bool ok=false;
        try
        {
            Gait(a,null,null);
            if(!a.TryCommandMoveTo(slot.pos+cordonDir*.9f))yield break;int rev=a.OrderRevision;
            while(a&&a.IsAlive&&a.OrderRevision==rev&&!Arrived(a,slot.pos,1.6f))yield return null;
            if(!a||!a.IsAlive||a.OrderRevision!=rev)yield break;
            a.SetActivityLocked(true,slot.pos);Play(a,slot.toppled?"Police Raise Barrier":"Police Lift Barrier");
            yield return new WaitForSeconds(.65f);
            if(slot.barrier)Destroy(slot.barrier.gameObject);slot.barrier=null;slot.set=false;slot.toppled=false;if(slot.man==a)slot.man=null;
            carried=LineBarrier(a.transform,1.6f);carried.localPosition=new Vector3(0,.55f,.6f);
            yield return new WaitForSeconds(.55f);
            a.SetActivityLocked(false,stackPoint);Gait(a,"Police Carry Walk",null);
            if(!a.TryCommandMoveTo(stackPoint))yield break;rev=a.OrderRevision;
            while(a&&a.IsAlive&&a.OrderRevision==rev&&!Arrived(a,stackPoint,1.9f))yield return null;
            if(!a||!a.IsAlive||a.OrderRevision!=rev)yield break;
            a.SetActivityLocked(true,stackPoint);Play(a,"Police Set Barrier");yield return new WaitForSeconds(.65f);
            if(carried)Destroy(carried.gameObject);carried=null;stacked++;
            yield return new WaitForSeconds(.45f);
            a.SetActivityLocked(false,station);Gait(a,null,null);
            ok=true;
        }
        finally
        {
            if(carried&&a){carried.SetParent(root.transform,true);slot.barrier=LineSlot();slot.barrier.position=a.transform.position;slot.pos=a.transform.position;slot.set=true;Destroy(carried.gameObject);}
            slot.claimedBy=null;if(a){busy.Remove(a);Gait(a,null,null);}
        }
        if(ok&&a)
        {
            var next=slots.Where(s=>s.barrier&&s.claimedBy==null).OrderBy(s=>Flat(s.pos,a.transform.position)).FirstOrDefault();
            if(next!=null)StartCoroutine(StackJob(a,next));else a.TryCommandMoveTo(homePoint);
        }
    }
    IEnumerator Complete()
    {
        if(Current==Step.Done)yield break;
        TaskDone[6]=true;Current=Step.Done;
        foreach(var a in Officers())Gait(a,null,null);
        // Score: talk first, two on Specs, a held line, the puller handled, everyone home.
        float score=0;
        score+=calmed*1f;if(!amberArrested)score+=.5f;
        if(specsBooked)score+=1.5f;if(specsTackled)score-=.5f;if(specsEscaped&&!specsBooked)score-=1f;
        if(marchTurned)score+=2f;if(breach)score-=1f;
        if(pullerTalked||pullerArrested)score+=.5f;
        officersHurt=Career.officers.RecruitedAgents.Count(o=>o!=null&&o.MaxHp>0&&o.CurrentHp<o.MaxHp*.5f);score-=officersHurt*.5f;
        Grade=score>=5?"A":score>=3.5f?"B":score>=2?"C":"D";
        int pay=Grade=="A"?1200:Grade=="B"?950:Grade=="C"?750:500;
        Career.officers.Money+=pay;Career.lastGrade=Grade;Career.storyReport=$"{calmed} calmed · {Career.booked} booked · march {(marchTurned?"turned":"broke through")} · grade {Grade}";
        Career.trust=Mathf.Clamp(Career.trust+(Grade=="A"?6:Grade=="B"?3:Grade=="D"?-4:0),0,100);
        if(!Career.storyTips.Contains("FERRY ROAD"))Career.storyTips.Add("FERRY ROAD");
        if(pullerArrested&&!Career.storyTips.Contains("TEL'S LOCK-UP"))Career.storyTips.Add("TEL'S LOCK-UP");
        string key="shift-"+Career.shift;if(!Career.completedShiftKeys.Contains(key)){Career.completedShiftKeys.Add(key);Career.completedShifts++;}
        Career.storyChapter=2;mode.SaveCareerProgress();
        GameFeedback.Emit(GameFeedbackEvent.TaskComplete,station);
        // Tag: Specs on the custody bench.
        if(specs?.u&&specsBooked)
        {
            var bench=CityGameplay.ReachableApproach(station,station+Vector3.left*1.5f+Vector3.back*1.5f);
            SetVisible(specs.u,true);Place(specs.u,bench);specs.u.SetCinematicIdle(true);Gait(specs.u,null,"Suspect Bench Sit");Face(specs.u.transform,station+Vector3.right*4);
        }
        Say("SPECS","You think that was Tel? Tel wasn't even trying. Ask about the ferry.");
        CameraPanTouchOnly.Instance?.FocusOn(station);
        yield return new WaitForSeconds(3.5f);
        string body=$"Grade {Grade} · £{pay} budget\n"+
            $"People calmed: {calmed}\nArrests booked: {Career.booked}{(specsEscaped&&!specsBooked?" (Specs got away)":"")}\n"+
            $"March: {(marchTurned?"turned at the line":"broke through to the Crown")}\nOfficers hurt: {officersHurt}\n\n"+
            "New tip: FERRY ROAD. GARAGE 2 is ready to buy in DISPATCH.";
        if(GamePopup.Instance)GamePopup.Instance.Show("CHAPTER 1 · FIRST SHIFT",body,
            new GamePopup.Option("NEXT SHIFT",LandscapeUI.Green,()=>mode.BeginNextShift()),
            new GamePopup.Option("STAY",new Color(.3f,.35f,.4f),()=>{}));
    }

    // ── People ────────────────────────────────────────────────────────────
    void SpawnAnchorScene()
    {
        var color=new Color(.9f,.45f,.12f);
        var face=(station-anchor);face.y=0;face=face.sqrMagnitude>.1f?face.normalized:Vector3.forward;
        var side=Vector3.Cross(Vector3.up,face);
        specs=AddLad(anchor,"SPECS",2,color);
        AddLad(anchor+side*2.6f+face*1.2f,"Loud lad",1,color);
        AddLad(anchor-side*2.6f+face*1.0f,"Loud lad",1,color);
        AddLad(anchor+side*1.6f-face*2.4f,"Drinker",0,color);
        AddLad(anchor-side*1.8f-face*2.6f,"Drinker",0,color);
        foreach(var l in lads)if(l.u){Face(l.u.transform,l==specs?anchor+face:anchor);}
        if(specs?.u){Face(specs.u.transform,anchor+face*4);specs.label=Label(specs.u.transform,"SPECS",new Color(1f,.4f,.3f));}
    }
    Lad AddLad(Vector3 p,string name,int ring,Color color)
    {
        p=Street(p,3f,anchor.y,out var hitPos)&&Flat(hitPos,anchor)<=6f?hitPos:anchor+(p-anchor)*.5f;
        var e=SpawnPerson(p,"DOCKERS",color,MatchdayUnitRole.RivalSupporter,"THE ANCHOR");
        var lad=new Lad{u=e,name=name,ring=ring,home=p};lads.Add(lad);if(!e)return lad;
        e.SetCinematicIdle(true);lad.marker=Ring(e,ring);
        Gait(e,null,ring==0?"Suspect Drink":"Suspect Shout");
        if(ring==0)lad.prop=Pint(e);
        return lad;
    }
    EnemyController SpawnPerson(Vector3 p,string firm,Color color,MatchdayUnitRole role,string group)
    {
        var e=BattleManager.instance.SpawnMatchdayFighter(p,firm,color,100,0,role,group,true,true);
        if(!e)return null;
        e.HoldFire(true);e.isHostile=false;var m=e.GetComponent<MatchdayMarch>();if(m)m.enabled=false;
        return e;
    }
    internal static UnitAffiliationMarker Ring(EnemyController e,int ring)
    {
        var marker=UnitAffiliationMarker.Attach(e.transform,RingColor(ring),.9f,false);
        if(marker){marker.KeepVisibleWhenIdle=true;marker.SetVisible(true);}
        return marker;
    }
    static Color RingColor(int ring)=>ring==2?new Color(.95f,.22f,.15f):ring==1?new Color(1f,.72f,.15f):new Color(.92f,.92f,.92f);
    void TickRings()
    {
        if(Time.frameCount%15!=0)return;
        foreach(var l in lads)if(l.marker&&l.u&&l.u.gameObject.activeInHierarchy)
        {
            l.marker.ApplyColor(RingColor(l.ring));
            l.marker.SetVisible(!l.gone&&!l.booked&&(l.ring>0||!l.marcher));
        }
    }
    static Transform Pint(EnemyController e)
    {
        var animator=e.GetComponentInChildren<Animator>();
        var hand=animator&&animator.isHuman?animator.GetBoneTransform(HumanBodyBones.RightHand):null;if(!hand)return null;
        var pint=GameObject.CreatePrimitive(PrimitiveType.Cylinder);pint.name="Pint";Destroy(pint.GetComponent<Collider>());
        pint.transform.SetParent(hand,false);float k=1f/Mathf.Max(.01f,hand.lossyScale.x);
        pint.transform.localPosition=new Vector3(0,.08f,.03f)*k;pint.transform.localScale=new Vector3(.07f,.075f,.07f)*k;
        pint.GetComponent<Renderer>().material.color=new Color(.85f,.6f,.15f);
        return pint.transform;
    }
    internal static TextMeshPro Label(Transform t,string text,Color color,float height=2.6f)
    {
        var label=ZoneLabelUtil.Create(t,text,height,3.2f);if(label)label.color=color;return label;
    }

    // ── Helpers ───────────────────────────────────────────────────────────
    IEnumerable<AgentController> Officers()=>BattleManager.instance?BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive&&a.gameObject.activeInHierarchy):Enumerable.Empty<AgentController>();
    IEnumerable<AgentController> Free(Vector3 near)=>Officers().Where(a=>!busy.Contains(a)&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)&&a!=escortA&&a!=escortB&&!slots.Any(s=>s!=null&&s.man==a&&Current==Step.Hold&&!breach))
        .OrderBy(a=>(a.transform.position-near).sqrMagnitude);
    static float Flat(Vector3 a,Vector3 b){a.y=0;b.y=0;return Vector3.Distance(a,b);}
    /// <summary>
    /// NavMesh point at street level only. Buildings have walkable terraces and roofs a few metres up;
    /// a plain SamplePosition near one can put a march on a balcony (seen in play, 09 Dec).
    /// </summary>
    static bool Street(Vector3 p,float radius,float streetY,out Vector3 result,float maxRise=.8f)
    {
        result=p;
        p.y=streetY;
        if(!NavMesh.SamplePosition(p,out var hit,radius,NavMesh.AllAreas)||Mathf.Abs(hit.position.y-streetY)>maxRise)return false;
        result=hit.position;return true;
    }
    static bool CameraOk(Vector3 p)=>PoliceCityMode.CameraClear(p);
    internal static void Face(Transform t,Vector3 p){var d=p-t.position;d.y=0;if(d.sqrMagnitude>.01f)t.rotation=Quaternion.LookRotation(d.normalized,Vector3.up);}
    internal static void Place(Component u,Vector3 p)
    {
        if(!u)return;var nav=u.GetComponent<NavMeshAgent>();
        if(nav&&nav.enabled&&NavMesh.SamplePosition(p,out var hit,1.5f,NavMesh.AllAreas))nav.Warp(hit.position);
    }
    static AgentAnimController AnimOf(Component u)=>u is AgentController a?a.Anim:u is EnemyController e?e.Anim:null;
    static readonly Dictionary<string,float> lengths=new Dictionary<string,float>
    {
        {"Police Radio",2.4f},{"Police Cap",1.6f},{"Police Wipe Brow",1.8f},{"Police Calm Palms",2f},{"Police Talk",2.4f},{"Police Point Away",1.6f},
        {"Police Grab Arm",.8f},{"Police Takedown",1f},{"Police Cuff",2.2f},{"Police Lift Up",1f},{"Police Tackle",.9f},{"Police Shoved Fall",1.4f},
        {"Police Get Up",1.2f},{"Police Lift Barrier",1.2f},{"Police Set Barrier",1.1f},{"Police Push Back",.9f},{"Police Raise Barrier",1.4f},
        {"Police Enter Car",1.2f},{"Police Exit Car",1f},{"Police Seat Suspect",1.4f},{"Desk Write",2f},{"Suspect Drink",3.2f},{"Suspect Shout",1.6f},
        {"Suspect Throw",1f},{"Suspect Calm Down",2f},{"Suspect Shove",.8f},{"Suspect Seized",.8f},{"Suspect Kneel Cuffed",2.4f},{"Suspect Into Car",1.4f},
        {"Suspect Bench Sit",4f},{"Supporter Push Barrier",1.4f},{"Supporter Pull Barrier",1.6f},{"Leader Wave Off",1.6f},{"Police Stand",1f},{"Suspect Cuffed Stand",2f}
    };
    internal static float Play(Component u,string clip,float seconds=-1)
    {
        var anim=AnimOf(u);if(anim==null)return 0;
        float s=anim.PlayAction(clip,seconds>0?seconds:lengths.TryGetValue(clip,out var l)?l:1.2f);
        if(s>0)Fired.Add(clip);else if(!anim.HasClip(clip))Debug.LogWarning("[PoliceCh1] missing clip "+clip+" on "+u.name);
        return s;
    }
    internal static void Gait(Component u,string walk,string idle)
    {
        var anim=AnimOf(u);if(anim==null)return;anim.WalkOverride=walk;anim.IdleOverride=idle;
        if(!string.IsNullOrEmpty(idle)&&anim.HasClip(idle))Fired.Add(idle);
        if(!string.IsNullOrEmpty(walk)&&anim.HasClip(walk))Fired.Add(walk);
    }
    internal static void SetVisible(Component u,bool visible)
    {
        if(!u)return;foreach(var r in u.GetComponentsInChildren<Renderer>(true))r.enabled=visible;
        var nav=u.GetComponent<NavMeshAgent>();if(nav&&nav.enabled&&nav.isOnNavMesh)nav.isStopped=!visible;
    }

    // ── Radio overlay (one line at a time, top centre) ────────────────────
    void Say(string who,string line){radio.Enqueue((who,line));mode.Report(who+": "+line);}
    void BuildRadio()
    {
        var canvas=new GameObject("PoliceRadioCanvas",typeof(Canvas),typeof(CanvasScaler));
        var c=canvas.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=19001;
        LandscapeUI.ConfigureLandscapeScaler(canvas.GetComponent<CanvasScaler>());
        var safe=LandscapeUI.Rect("Safe",canvas.transform,0,0,1600,900);LandscapeUI.Stretch(safe);
        var frame=LandscapeUI.Rect("Frame",safe,0,0,1600,900);var viewport=safe.gameObject.AddComponent<LandscapeViewport>();viewport.frame=frame;viewport.Fit();
        var card=LandscapeUI.Panel("Radio",frame,420,140,760,74,true);ReferenceHudSkin.Card(card);card.raycastTarget=false;
        radioCard=card.rectTransform;
        radioWho=LandscapeUI.Text("Who",radioCard,"",14,6,160,26,17,new Color(.45f,.78f,1f),true);radioWho.raycastTarget=false;
        radioLine=LandscapeUI.Text("Line",radioCard,"",14,28,732,44,18,LandscapeUI.White);radioLine.raycastTarget=false;radioLine.overflowMode=TextOverflowModes.Ellipsis;
        radioCard.gameObject.SetActive(false);
    }
    void TickRadio()
    {
        if(!radioCard)return;
        if(Time.unscaledTime<radioUntil)return;
        if(radio.Count==0){if(radioCard.gameObject.activeSelf)radioCard.gameObject.SetActive(false);return;}
        var (who,line)=radio.Dequeue();
        radioWho.text="RADIO · "+who;radioLine.text="\""+line+"\"";radioCard.gameObject.SetActive(true);
        radioUntil=Time.unscaledTime+Mathf.Clamp(1.6f+line.Length*.045f,2.5f,6f);
    }
}
