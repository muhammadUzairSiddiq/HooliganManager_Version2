using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class PoliceCampaignData
{
    public int version=1;
    public PlayerData officers;
    public int shift=1, arrests, booked, resolvedCalls, completedShifts, trust=70;
    public List<int> patrolChecks=new List<int>();
    public List<PoliceCallData> calls=new List<PoliceCallData>();
    public List<string> completedShiftKeys=new List<string>();
    public bool dispatchIntroduced;
    public List<PoliceOfficerSave> positions=new List<PoliceOfficerSave>();
    public PoliceVehicleSave vehicle;
    public int policingVersion,integrity=80,morale=75,acceptedBribes,disciplineDebt,lastDisciplineCost;
    public List<string> bribeReceipts=new List<string>(),reinforcementReceipts=new List<string>();
    public PoliceCrowdOperationSave crowdOperation;
    public PoliceRecoveryVehicleSave recoveryVehicle;
    public int PoliceTutorialVersion,PoliceTutorialStep;
    public bool PoliceTutorialRequired;
    public string PoliceTutorialRoadId;
    public List<string> recoveryDispatchReceipts=new List<string>();
    // M3 shift timeline: calls arrive over the shift, each with a response window; graded A-D at shift end.
    public float shiftClock;
    public string lastGrade;
    // M3 station: what the player has built at the police HQ (client 18 Nov: garages, vehicles, the station itself).
    public bool garage2,medicalRoom,cctvRoom;
    public PoliceVehicleSave vehicle2;
    // Police story "HOLD THE LINE" (Docs/Recovery/Police_Mode_Story.md). 0 = legacy career without the story,
    // 1 = Chapter 1 (First Shift) is the current shift, 2+ = chapter 1 done (later chapters not built yet).
    public int storyChapter;
    public List<string> storyTips=new List<string>();
    public int storyMarchBonus;
    public bool storyRoweLesson;
    public string storyReport;
}

[Serializable]
public sealed class PoliceVehicleSave
{
    public Vector3 position,destination;
    public float heading;
    public bool driving;
    public List<string> passengers=new List<string>();
    public List<string> suspectCallIds=new List<string>();
}

[Serializable]
public sealed class PoliceRecoveryVehicleSave
{
    public bool hired,driving;
    public Vector3 position,destination;
    public float heading;
    public string incidentId;
}

[Serializable]
public sealed class PoliceCrowdOperationSave
{
    public string id;
    public Vector3 point;
    public int state; // 0 gathering, 1 clash, 2 controlled, 3 resolved
    public float elapsed,controlProgress;
    public List<string> officerIds=new List<string>();
    public List<int> orderRevisions=new List<int>();
    public int casualties;
    public bool penaltyApplied;
}

[Serializable]
public sealed class PoliceOfficerSave
{
    public string id,duty;
    public Vector3 position,destination;
    // Missing fields deserialize as version0 and keep the legacy fallback.
    public int dutyVersion;
    public Vector3 patrolA,patrolB,guardCenter,guardSize,guardPost;
    public bool patrolReturning,rectangularGuard;
}

[Serializable]
public sealed class PoliceCallData
{
    public string id,title,detail;
    // 0 public-order assessment, 1 arrest, 2 route stewarding, 3 firm march (hold the cordon), 4 barrier down (reset it).
    public int kind,location,state;
    public float progress,deadlineSeconds=600;
    public string assignedOfficerId;
    public Vector3 suspectPosition;
    public bool positioned;
    public bool bribeAccepted,bribeDecisionMade,inVehicle;
    public int bribeOffer=180;
    public string resolution;
    // Seconds into the shift when dispatch receives the call; responseWindow counts from then.
    public float appearAt,responseWindow=90;
    public bool late;
}

/// <summary>Police career and officer roster never share the firm campaign key.</summary>
public static class PoliceCampaignStore
{
    public const string Key="HM.PoliceCampaign.v1";
    static string EditorPath
    {
        get
        {
#if UNITY_EDITOR
            if(!string.IsNullOrEmpty(SaveDataInLocal.EditorSaveOverride))return SaveDataInLocal.EditorSaveOverride+".police.json";
#endif
            return null;
        }
    }
    public static bool Exists=>EditorPath!=null?File.Exists(EditorPath):PlayerPrefs.HasKey(Key);
    public static PoliceCampaignData LoadOrCreate()
    {
        string json=EditorPath!=null?(File.Exists(EditorPath)?File.ReadAllText(EditorPath):""):PlayerPrefs.GetString(Key,"");
        PoliceCampaignData career=null;
        try{if(!string.IsNullOrEmpty(json))career=JsonUtility.FromJson<PoliceCampaignData>(json);}catch(ArgumentException){}
        if(career==null||career.version!=1||career.officers==null)career=Create();
        Ensure(career);
        if(GameCacheBootstrap.RefreshPoliceTutorial(career,GameCacheBootstrap.InstalledVersion))SaveCareer(career);
        return career;
    }
    /// <summary>New careers start the story at Chapter 1. Older automated checks that exercise the legacy call loop switch this off.</summary>
    public static bool StoryForNewCareers=true;
    public static PoliceCampaignData Create()
    {
        var d=new PlayerData{PlayerFaction="Police",ClubName="City Police",ClubShortName="CPD",FirmName="CITY POLICE",PlayerName="Police Command",PrimaryColor="#2878D0",SecondaryColor="#FFFFFF",PoliceHeat=0,Money=2500,Fans=3,CurrentLevel=1,RecoveryVersion=RecoveryProgression.Version,RecoveryGuidedStart=false,LastSessionMode="Police",AcceptedPrivacyPolicy=true};
        d.RecruitedAgents=new List<AgentData>{new AgentData("Officer Morgan",hp:120,speed:5),new AgentData("Officer Ellis",1,hp:120,speed:5),new AgentData("Officer Taylor",2,hp:120,speed:5)};
        d.TutorialAppVersion=GameCacheBootstrap.InstalledVersion;
        // Older automated police checks run on their own fixture save and exercise the legacy call loop.
        // Only the Chapter 1 playtest fixture (name contains "police-ch1") or a real career starts the story.
#if UNITY_EDITOR
        bool story=StoryForNewCareers&&(string.IsNullOrEmpty(SaveDataInLocal.EditorSaveOverride)||SaveDataInLocal.EditorSaveOverride.Contains("police-ch1"));
#else
        bool story=StoryForNewCareers;   // EditorSaveOverride only exists in the editor; device builds always start the story
#endif
        if(story)
        {
            // The chapter cast: the sergeant (coach, strongest), the rookie and a steady constable.
            d.RecruitedAgents[0].AgentName="Sgt Doyle";d.RecruitedAgents[1].AgentName="PC Rowe";d.RecruitedAgents[2].AgentName="PC Okoro";
        }
        var career=new PoliceCampaignData{officers=d,PoliceTutorialRequired=!story,storyChapter=story?1:0};Ensure(career);return career;
    }
    public static void Ensure(PoliceCampaignData career)
    {
        career.patrolChecks??=new List<int>();career.calls??=new List<PoliceCallData>();career.completedShiftKeys??=new List<string>();career.positions??=new List<PoliceOfficerSave>();
        career.bribeReceipts??=new List<string>();career.reinforcementReceipts??=new List<string>();
        career.recoveryDispatchReceipts??=new List<string>();
        // Story careers field six officers of three types (client 09 Dec: three officers in the whole city was too few).
        if(career.storyChapter>=1&&career.officers?.RecruitedAgents!=null)
            foreach(var (name,portrait) in PoliceRoles.Reinforcements)
                if(!career.officers.RecruitedAgents.Exists(a=>a!=null&&a.AgentName==name))
                    career.officers.RecruitedAgents.Add(new AgentData(name,portrait,hp:160,speed:5));
        if(career.policingVersion<1)
        {
            career.policingVersion=1;career.integrity=80;career.morale=75;
            // Preserve existing injury ratios while upgrading the specialist unit.
            foreach(var officer in career.officers.RecruitedAgents)if(officer!=null)
            {
                float ratio=officer.MaxHp>0?Mathf.Clamp01(officer.CurrentHp/officer.MaxHp):0;
                officer.MaxHp=Mathf.Max(160,officer.MaxHp);officer.CurrentHp=officer.MaxHp*ratio;
                officer.Strength=Mathf.Max(18,officer.Strength);
            }
        }
        career.storyTips??=new List<string>();
        // Chapter 1 is an authored shift (PoliceChapterOne): no legacy timed calls.
        if(career.calls.Count==0&&career.storyChapter!=1)
        {
            // Calls arrive across the shift (appearAt) so the player must split officers between patrol and response.
            career.calls.Add(new PoliceCallData{id="S"+career.shift+":shop",title="REPORTED SHOPLIFTING",detail="A witness saw a suspect near the shopping street. Send an officer, find the suspect, ARREST and book them at the station.",kind=1,location=2,appearAt=0,responseWindow=120});
            career.calls.Add(new PoliceCallData{id="S"+career.shift+":route",title="KEEP THE STATION ROUTE OPEN",detail="Supporters need a clear arrival route. Hold the station approach for 15 seconds.",kind=2,location=7,appearAt=40,responseWindow=90});
            if(career.shift>=2)career.calls.Add(new PoliceCallData{id="S"+career.shift+":pub",title="FIGHT OUTSIDE THE PUB",detail="Two lads squaring up outside the pub. Get there before it spreads, ARREST the instigator.",kind=1,location=1,appearAt=110,responseWindow=90});
            if(career.shift>=2)career.calls.Add(new PoliceCallData{id="S"+career.shift+":barrier",title="CROWD BARRIER DOWN",detail="A crowd barrier on the walk from the park to the ground is down. Get an officer there and hold 6 seconds to set it back up.",kind=4,location=6,appearAt=75,responseWindow=80});
            if(career.shift>=3)career.calls.Add(new PoliceCallData{id="S"+career.shift+":march",title="FIRM MARCHING ON THE GROUND",detail="An away firm is marching along the waterfront toward the ground. Put 2 officers on the cordon before they arrive and hold it 12 seconds to turn them back.",kind=3,location=8,appearAt=150,responseWindow=60});
        }
        foreach(var call in career.calls)if(call!=null&&call.responseWindow<=0)call.responseWindow=90;
    }
    public static bool AcceptBribe(PoliceCampaignData career,PoliceCallData call)
    {
        if(career==null||call==null||string.IsNullOrEmpty(call.id)||call.state!=1||call.bribeAccepted||call.inVehicle||career.bribeReceipts.Contains(call.id))return false;
        career.bribeReceipts.Add(call.id);call.bribeDecisionMade=true;call.bribeAccepted=true;call.resolution="BRIBED";call.state=4;
        int amount=Mathf.Clamp(call.bribeOffer,80,600);career.officers.Money+=amount;career.acceptedBribes++;career.resolvedCalls++;
        career.integrity=Mathf.Max(0,career.integrity-18);career.trust=Mathf.Max(0,career.trust-8);career.morale=Mathf.Max(0,career.morale-6);
        career.disciplineDebt+=150;return true;
    }
    public const int HireCost=500,GarageCost=1500,MedicalCost=800,CctvCost=1000;
    /// <summary>Station upgrades are one-time purchases from the shift grant. Returns false if owned or unaffordable.</summary>
    public static bool BuyStation(PoliceCampaignData career,string item)
    {
        if(career==null)return false;
        int cost=item=="garage"?GarageCost:item=="medical"?MedicalCost:item=="cctv"?CctvCost:-1;
        bool owned=item=="garage"?career.garage2:item=="medical"?career.medicalRoom:item=="cctv"?career.cctvRoom:true;
        if(cost<0||owned||career.officers.Money<cost)return false;
        career.officers.Money-=cost;
        if(item=="garage")career.garage2=true;else if(item=="medical")career.medicalRoom=true;else career.cctvRoom=true;
        return true;
    }
    public static bool ReinforcementEligible(PoliceCampaignData career)=>career!=null&&career.integrity>=55&&career.trust>=55&&career.morale>=35&&
        career.officers.Money>=500&&!career.reinforcementReceipts.Contains("shift-"+career.shift)&&career.officers.RecruitedAgents.Count<6;
    public static bool FinishShift(PoliceCampaignData career)
    {
        if(career==null||career.patrolChecks.Count<3||career.calls.Count==0||career.calls.Exists(c=>c.state<4))return false;
        string key="shift-"+career.shift;
        if(career.completedShiftKeys.Contains(key))return false;
        career.completedShiftKeys.Add(key);career.completedShifts++;career.officers.Money+=750;
        career.lastDisciplineCost=Mathf.Min(career.officers.Money,career.disciplineDebt);career.officers.Money-=career.lastDisciplineCost;career.disciplineDebt-=career.lastDisciplineCost;
        career.trust=Mathf.Clamp(career.trust+(career.integrity<40?-6:5),0,100);career.morale=Mathf.Clamp(career.morale+(career.integrity<40?-8:2),0,100);
        if(!career.bribeReceipts.Exists(r=>r.StartsWith("S"+career.shift+":")))career.integrity=Mathf.Min(100,career.integrity+2);
        career.lastGrade=Grade(career);
        career.trust=Mathf.Clamp(career.trust+(career.lastGrade=="A"?5:career.lastGrade=="B"?2:career.lastGrade=="D"?-5:0),0,100);
        return true;
    }
    public static void NextShift(PoliceCampaignData career)
    {
        if(!career.completedShiftKeys.Contains("shift-"+career.shift))return;
        career.shift++;career.shiftClock=0;career.patrolChecks.Clear();career.calls.Clear();career.positions.Clear();career.vehicle=null;career.vehicle2=null;career.crowdOperation=null;
        career.officers.MatchDay=career.shift;
        if(career.recoveryVehicle!=null){career.recoveryVehicle.driving=false;career.recoveryVehicle.incidentId=null;}
        foreach(var officer in career.officers.RecruitedAgents)if(officer!=null)officer.FullHeal();
        Ensure(career);
    }
    /// <summary>A-D from calls answered inside their window, suspects booked (not bribed) and no late calls.</summary>
    public static string Grade(PoliceCampaignData career)
    {
        if(career==null||career.calls.Count==0)return "C";
        float onTime=career.calls.FindAll(c=>!c.late&&!c.bribeAccepted).Count/(float)career.calls.Count;
        var arrests=career.calls.FindAll(c=>c.kind==1);
        float booked=arrests.Count==0?1:arrests.FindAll(c=>c.resolution=="BOOKED").Count/(float)arrests.Count;
        float score=onTime*60+booked*30+(career.bribeReceipts.Exists(r=>r.StartsWith("S"+career.shift+":"))?0:10)-(career.crowdOperation!=null&&career.crowdOperation.penaltyApplied?10:0);
        return score>=85?"A":score>=65?"B":score>=45?"C":"D";
    }
    public static void Save(PlayerData projected)
    {
        var career=PoliceCityMode.Career;
        if(career==null)return;
        if(projected!=null)career.officers=projected;
        PoliceCityMode.Instance?.CaptureState();SaveCareer(career);
    }
    /// <summary>Raw JSON of the saved Police career, "" when none (cloud sync).</summary>
    public static string RawJson()
    {
        if(EditorPath!=null)return File.Exists(EditorPath)?File.ReadAllText(EditorPath):"";
        return PlayerPrefs.GetString(Key,"");
    }
    /// <summary>Replaces the Police career with a cloud copy after checking that it parses as a v1 career; the previous one is kept as a backup.</summary>
    public static bool RestoreRaw(string json)
    {
        if(string.IsNullOrEmpty(json))return false;
        PoliceCampaignData career=null;
        try{career=JsonUtility.FromJson<PoliceCampaignData>(json);}catch(ArgumentException){return false;}
        if(career==null||career.version!=1||career.officers==null)return false;
        string old=RawJson();
        if(EditorPath!=null){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(EditorPath)));if(old.Length>0)File.WriteAllText(EditorPath+".bak",old);File.WriteAllText(EditorPath,json);return true;}
        if(old.Length>0)PlayerPrefs.SetString(Key+".bak",old);
        PlayerPrefs.SetString(Key,json);PlayerPrefs.Save();return true;
    }
    public static void SaveCareer(PoliceCampaignData career)
    {
        if(career==null)return;Ensure(career);string json=JsonUtility.ToJson(career);
        if(EditorPath!=null){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(EditorPath)));File.WriteAllText(EditorPath,json);return;}
        PlayerPrefs.SetString(Key,json);PlayerPrefs.Save();
    }
}
