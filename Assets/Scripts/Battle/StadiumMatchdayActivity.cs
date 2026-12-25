using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using HooliganManager.NewCity;

/// <summary>
/// Lightweight, mobile-safe matchday life around the home stadium.
/// Supporters stay local rather than consuming the city-wide pedestrian budget.
/// </summary>
public sealed class StadiumMatchdayActivity : MonoBehaviour
{
    public static StadiumMatchdayActivity Instance {get;private set;}
    public bool HasStarted => GameManager.Data!=null && GameManager.Data.MatchdayStartedDay==matchday;
    public static bool IsMatchdayActive => Instance && Instance.HasStarted && Instance.phase!=MatchdayPhase.Aftermath;
    float saveClock, lastStreamAt, attritionClock;
    public Vector3 StadiumApproach => stadiumCenter;
    public MatchdayStreetOperations StreetOperations { get; private set; }
    public bool IsAftermath=>HasStarted&&phase==MatchdayPhase.Aftermath;
    public bool AutomaticMatchdaysEnabled { get; set; } = true;
    public const float FirstMatchdayDelay = 100f;
    const float IntervalBetweenMatchdays = 160f;
    public float SecondsUntilAutomaticMatchday
    {
        get
        {
            var data = GameManager.Data;
            if (!AutomaticMatchdaysEnabled || HasStarted || data == null) return -1f;
            float delay = data.MatchdayLastClosedDay == 0 ? FirstMatchdayDelay : IntervalBetweenMatchdays;
            return Mathf.Max(0, delay - data.HomeMatchdayWait);
        }
    }
    /// <summary>The first Matchday waits until the HQ exists: a new player is not raided mid-lesson
    /// and never told to guard a building that is not there yet.</summary>
    public bool WaitingForHeadquarters => GameManager.Data != null && GameManager.Data.MatchdayLastClosedDay == 0 && !HasStarted && !HomeTerritorySystem.Built(GameManager.Data, 0);
    const float AftermathDuration = 30f;
    public float ElapsedSeconds=>GameManager.Data?.MatchdayElapsedSeconds??0f;
    public float PhaseSeconds=>phaseClock;

    void Awake(){Instance=this;}
    void OnDestroy(){if(Instance==this)Instance=null;}
    const int SupporterCount = 10;
    readonly List<GameObject> supporters = new List<GameObject>();
    Vector3 stadiumCenter;
    enum MatchdayPhase { Arrival, BuildUp, RivalPressure, Kickoff, Dispersal, Aftermath }
    MatchdayPhase phase=MatchdayPhase.Arrival;
    float phaseClock;
    bool rivalFansSpawned;
    bool eventPopupShown;
    bool atmosphereEventResolved;
    readonly List<GameObject> rivalFans=new List<GameObject>();
    readonly List<GameObject> policePresence=new List<GameObject>();
    readonly List<MatchdayGroupState> groups = new List<MatchdayGroupState>();
    int conflictsStarted;
    TextMeshPro phaseLabel, eventLabel;
    const float PhaseDuration=90f;
    float nextStreamTick;
    float nextStreetConflict=35f, nextReplacement=150f;

    public int ActiveFanCount
    {
        get
        {
            supporters.RemoveAll(x => !x);
            homeBodies.RemoveAll(x => !x || !x.IsAlive);
            return supporters.Count + homeBodies.Count;
        }
    }

    public bool AtmosphereReady { get; private set; }
    public string CurrentPhase => HasStarted?phase.ToString().ToUpperInvariant():"PREPARATION";
    public int RivalFanCount
    {
        get
        {
            rivalFans.RemoveAll(x => !x);
            rivalBodies.RemoveAll(x => !x || !x.IsAlive);
            return rivalFans.Count + rivalBodies.Count;
        }
    }
    public int PolicePresenceCount
    {
        get
        {
            policePresence.RemoveAll(x => !x);
            return policePresence.Count + groups
                .Where(g => g.Role == MatchdayUnitRole.Police)
                .Sum(g => g.Members.Count(x => x && x.IsAlive));
        }
    }
    public bool EscalationResolved => atmosphereEventResolved;
    public bool RealModelBound { get; private set; }
    public int ActiveGroupCount => groups.Count(g => g != null && g.Members.Any(m => m && m.IsAlive));
    public int ActiveConflictCount => groups.Count(g => g != null && g.InConflict) / 2;
    public int SimulatedGroupCount => groups.Count(g=>g.Slots.Any(s=>s.Hp>0&&!s.Detained));
    public int StreamedBodyCount => groups.Sum(g=>g.Members.Count(m=>m&&m.IsAlive&&m.gameObject.activeInHierarchy));
    public void AppendHeat(List<CityHeatSample> target)
    {
        foreach(var group in groups)
        {
            int count=0;var center=Vector3.zero;
            foreach(var slot in group.Slots)if(slot.Hp>0){center+=slot.Body?slot.Body.transform.position:slot.Position;count++;}
            if(count>0)target.Add(new CityHeatSample(center/count,count));
        }
    }
    public void AddHomeSupporters(int count)
    {
        if(!livingStarted||count<=0)return;
        // Reinforce the persistent street groups; the existing streamer controls
        // when their pooled models enter view and caps expensive active actors.
        foreach(var group in groups.Where(g=>g.Role==MatchdayUnitRole.HomeSupporter))
        {
            if(CityActivityStreaming.InView(group.HomePocket,.2f))continue;
            foreach(var slot in group.Slots.Where(s=>s.Hp<=0&&!s.Detained))
            {if(count--<=0)return;slot.Hp=65;slot.WasSpawned=false;slot.Position=group.HomePocket;}
            while(group.Slots.Count<15&&count>0){group.Slots.Add(new MemberState{Hp=65,Position=group.HomePocket});count--;}
        }
        int ordinal=0;
        while(count>0&&ordinal<40&&groups.Count(g=>g.Role==MatchdayUnitRole.HomeSupporter)<20)
        {
            var city=CityGameplay.Instance;if(!city||city.Locations.Length==0)break;
            var point=city.Locations[(ordinal++ +7)%city.Locations.Length]+new Vector3(24,0,24);
            if(CityActivityStreaming.InView(point,.2f))continue;
            int size=Mathf.Min(15,count);if(size<3)break;
            CreateSupporterGroup(BattleManager.instance,GameManager.Data.FirmName,new Color(.38f,.88f,.14f),MatchdayUnitRole.HomeSupporter,point,size);count-=size;
        }
    }

    sealed class MemberState
    {
        public float Hp;
        public Vector3 Position;
        public EnemyController Body;
        public bool WasSpawned, Detained;
        // Off-screen records follow the street network, not a straight line,
        // so a body that streams back in appears on the street it was walking.
        public Vector3[] Route; public int Leg; public Vector3 RouteGoal;
    }

    sealed class MatchdayGroupState
    {
        public string Name;
        public Color Color;
        public MatchdayUnitRole Role;
        public Vector3 HomePocket;
        public readonly List<EnemyController> Members = new List<EnemyController>();
        public MatchdayGroupMarker Marker;
        public float NextTaskAt;
        public int TaskIndex;
        public bool InConflict, GateQueue;
        public string CordonId;
        public readonly List<MemberState> Slots=new List<MemberState>();
        public Vector3 Destination;
        public string Task="ARRIVING IN GROUPS";
        public MatchdayGroupState Opponent;
        public float ConflictUntil;
    }

    public static StadiumMatchdayActivity Ensure(Vector3 center)
    {
        var existing = FindFirstObjectByType<StadiumMatchdayActivity>();
        if (existing){EnsureCrowdPresentation(existing);return existing;}
        var root = new GameObject("Stadium Matchday Activity");
        root.transform.position = center;
        var activity = root.AddComponent<StadiumMatchdayActivity>();
        activity.stadiumCenter = center;
        // The crowd renderer is attached only after imported character poses are available.
        EnsureCrowdPresentation(activity);
        return activity;
    }
    static void EnsureCrowdPresentation(StadiumMatchdayActivity activity)
    {
        if(Resources.Load<CrowdPoseLibrary>("FloreswaCrowd/Poses")&&!activity.GetComponent<StadiumCrowdRenderer>())activity.gameObject.AddComponent<StadiumCrowdRenderer>();
        if(!activity.GetComponent<StadiumCrowdAudio>())activity.gameObject.AddComponent<StadiumCrowdAudio>();
    }

    IEnumerator Start()
    {
        CityActivityStreaming.Ensure();
        CityRoadIncidentSystem.Ensure();
        BuildAtmosphere();
        if(!GetComponent<StadiumCrowdAudio>())gameObject.AddComponent<StadiumCrowdAudio>();
        MatchdayStrategySystem.Ensure(this,stadiumCenter);
        StreetOperations=gameObject.AddComponent<MatchdayStreetOperations>();
        MatchdayRaidDirector.Ensure(this);
        MatchdayDressing.Ensure(this);
        var d=GameManager.Data;
        if(HasStarted&&AutomaticMatchdaysEnabled)StreetOperations.AdoptAutomaticDay();
        StreetOperations.Initialize(this);
        if(HasStarted)
        {
            if(!System.Enum.TryParse(d.MatchdayPhase,out phase))phase=MatchdayPhase.Arrival;
            phaseClock=Mathf.Clamp(d.MatchdayPhaseSeconds,0,PhaseDuration);
            atmosphereEventResolved=d.MatchdayIncidentResolved;
            StartCoroutine(LivingMatchday());
            if(IsAftermath&&StreetOperations.IsCurrent)StreetOperations.FinishDay();
        }
        else SetPhaseText("PREPARATION",LandscapeUI.Gold);
        StadiumMatchdayControl.Create(this,CityGameplay.Instance.StadiumEntrance);
        yield break;
    }

    public bool BeginMatchday()
    {
        return BeginMatchday(false);
    }

    bool BeginMatchday(bool automatic)
    {
        if(HasStarted){OpenBriefing();return false;}
        var d=GameManager.Data;
        if(!automatic)
        {
            if(!MatchdayStrategySystem.CanStart(d,out string reason) || !MatchdayStrategySystem.RoutesReachable(out reason))
            {CityGameplay.Instance?.PostEvent(reason);BattleUIController.instance?.ShowAlert(reason,3f);return false;}
            if(!MatchdayTactics.Commit(d))return false;
        }
        else d.HomeMatchdayWait=0;
        d.MatchdayStartedDay=matchday;d.MatchdayPhase=MatchdayPhase.Arrival.ToString();d.MatchdayPhaseSeconds=0;
        d.MatchdayIncidentResolved=false;d.MatchdayCompletedResponses=new List<string>();
        d.MatchdayStadiumResponseSeconds=0;d.MatchdayPubResponseSeconds=0;
        d.MatchdayElapsedSeconds=0;d.MatchdayFailedResponses=new List<string>();d.MatchdayPenalizedResponses=new List<string>();
        d.MatchdayGroups=new List<MatchdayGroupSave>();d.MatchdayGroupsDay=matchday;
        phase=MatchdayPhase.Arrival;phaseClock=0;atmosphereEventResolved=false;
        StreetOperations.StartDay(automatic);
        nextStreetConflict=Time.time+(automatic?42f:8f);
        StartCoroutine(LivingMatchday());
        MatchdayStrategySystem.Instance?.ActivateResponses();
        GameManager.Save();
        CityGameplay.Instance?.PostEvent(automatic?"MATCHDAY · the first fans are arriving at the station.":
            "MATCHDAY STARTED · handle the stadium queue, rally fans, reopen a road or restock the pub. Complete two objectives.");
        return true;
    }

    int matchday => GameManager.Data?.MatchDay ?? 1;

    bool pendingEscalation;

    void Update()
    {
        if(GuidedCityTutorial.CombatSuppressed||Time.deltaTime<=0||!StreetOperations)return;
        if(!HasStarted)
        {
            TickCalendar();
            return;
        }
        // Matchday decisions are available on HOME; never interrupt camera control
        // with an unsolicited modal while the user is managing another task.
        StreamGroups();
        UpdateGroupTasks();
        ScanClashes();
        if(livingStarted&&(int)phase<(int)MatchdayPhase.Dispersal&&Time.time>=nextStreetConflict)
        {
            nextStreetConflict=Time.time+(StreetOperations.Automatic?32f:Random.Range(14f,24f));
            BeginConcurrentFlashpoints(Mathf.Max(0,(StreetOperations.Automatic?2:StreetOperations.IsCurrent?5:3)-ActiveConflictCount));
        }
        atmosphereEventResolved=GameManager.Data?.MatchdayIncidentResolved==true;
        if(!AtmosphereReady)return;
        saveClock+=Time.deltaTime;
        if(saveClock>=15f){saveClock=0;GameManager.Save();}
        if(phase==MatchdayPhase.Aftermath)
        {
            if(StreetOperations.Automatic)
            {
                phaseClock+=Time.deltaTime;
                GameManager.Data.MatchdayPhaseSeconds=phaseClock;
                // A stock-rescue carrier (postponed shop feature) gets a short grace period; it can never freeze the calendar.
                if(phaseClock>=AftermathDuration&&(GameManager.Data.ActiveStockRescue==null||phaseClock>=AftermathDuration*3))AdvanceCalendar();
            }
            return;
        }
        GameManager.Data.MatchdayElapsedSeconds+=Time.deltaTime;
        phaseClock+=Time.deltaTime;
        if(GameManager.Data!=null)GameManager.Data.MatchdayPhaseSeconds=phaseClock;
        float duration=StreetOperations.Automatic?(phase==MatchdayPhase.Dispersal?45f:55f):
            phase==MatchdayPhase.Dispersal?60f:PhaseDuration;
        if(phaseClock<duration)return;
        phaseClock=0f;
        phase=(MatchdayPhase)Mathf.Min((int)MatchdayPhase.Aftermath,(int)phase+1);
        ApplyPhase(phase);
    }

    void TickCalendar()
    {
        var data=GameManager.Data;
        var battle=BattleManager.instance;
        if(!AutomaticMatchdaysEnabled||!CityGameplay.HomeMode||PoliceCityMode.Active||data==null||
            !battle||!battle.BattleActive||!battle.PlayerAgents.Any(crew=>crew&&crew.IsAlive))return;
        if(WaitingForHeadquarters)return;
        data.HomeMatchdayWait+=Time.deltaTime;
        saveClock+=Time.deltaTime;
        if(data.HomeMatchdayWait>=(data.MatchdayLastClosedDay==0?FirstMatchdayDelay:IntervalBetweenMatchdays))
            BeginMatchday(true);
        else if(saveClock>=15f){saveClock=0;GameManager.Save();}
    }

    void AdvanceCalendar()
    {
        var data=GameManager.Data;
        StadiumMatchdayControl.Instance?.CloseScorecard();
        StreetOperations.ResetForNextDay();
        CityRoadIncidentSystem.Instance?.FinishMatchdayCordons();
        MatchdayStrategySystem.Instance?.ResetFixtureActors();
        foreach(var group in groups)
        {
            foreach(var slot in group.Slots)
                if(slot.Body&&slot.Body.IsAlive&&slot.Body.gameObject.activeInHierarchy)
                    BattleManager.instance.DespawnMatchdayFighter(slot.Body);
            if(group.Marker)Destroy(group.Marker.gameObject);
        }
        groups.Clear();homeBodies.Clear();rivalBodies.Clear();
        livingStarted=false;
        data.MatchdayLastClosedDay=matchday;
        data.HomeMatchdayWait=0;
        BattleManager.instance.PersistBattleProgress();
        GameData.instance.EndMatchDay(false);
        BattleManager.instance.ReinforceLivingRivals();
        SetPhaseText("STADIUM",LandscapeUI.Gold);
    }

    void ApplyPhase(MatchdayPhase next)
    {
        if(GameManager.Data!=null){GameManager.Data.MatchdayPhase=next.ToString();GameManager.Data.MatchdayPhaseSeconds=0;GameManager.Save();}
        switch(next)
        {
            case MatchdayPhase.BuildUp:
                SetPhaseText("BUILD-UP",new Color(1f,.78f,.20f));
                CityGameplay.Instance?.PostEvent("MATCHDAY BUILD-UP · PUBS ARE FULL · STREET ACTIVITY IS RISING");
                SpawnPolicePresence(2);
                if(!StreetOperations.Automatic)BeginConcurrentFlashpoints(1);
                break;
            case MatchdayPhase.RivalPressure:
                SetPhaseText("RIVAL FANS ARRIVING",new Color(1f,.28f,.24f));
                SpawnRivalFans();SpawnPolicePresence(3);
                CityCrowd.Play(CityCrowd.Kit.Rival,CityCrowd.CrowdAction.Taunt,14f,stadiumCenter,80f);   // crowd actions: rival group arrives in range -> taunt
                if(!StreetOperations.Automatic)
                {
                    BeginConcurrentFlashpoints(2);
                    CityGameplay.Instance?.PostEvent("RIVAL FANS ARRIVE · CHOOSE HOW TO PROTECT THE HOME SUPPORTERS");
                }
                pendingEscalation=true;
                break;
            case MatchdayPhase.Kickoff:
                SetPhaseText("KICKOFF",new Color(.25f,1f,.60f));
                CityGameplay.Instance?.PostEvent("KICKOFF · STADIUM APPROACH IS ACTIVE · KEEP THE ROUTES CLEAR");
                AssignPhaseTasks("TURNSTILE MOVEMENT");
                CityCrowd.Play(CityCrowd.Kit.Home,CityCrowd.CrowdAction.Clap,10f);   // crowd actions: kick-off applause
                CityCrowd.Play(CityCrowd.Kit.Rival,CityCrowd.CrowdAction.Clap,10f);
                break;
            case MatchdayPhase.Dispersal:
                SetPhaseText("DISPERSAL",new Color(.45f,.78f,1f));
                foreach(var group in groups.Where(g=>g.InConflict).ToArray())EndConflict(group);
                CityGameplay.Instance?.PostEvent("DISPERSAL · fans are heading back to the station.");
                AssignPhaseTasks("RETURN TO STATION");
                {   // crowd actions: full time. The winning side cheers (raids held vs lost so far).
                    var street=GameManager.Data?.MatchdayStreet;bool homeWon=street==null||street.raidsRepelled>=street.raidsLost;
                    CityCrowd.Play(homeWon?CityCrowd.Kit.Home:CityCrowd.Kit.Rival,CityCrowd.CrowdAction.Cheer,12f);
                }
                break;
            case MatchdayPhase.Aftermath:
                SetPhaseText("POST-MATCH",new Color(.45f,.78f,1f));
                CityGameplay.Instance?.PostEvent("POST-MATCH WINDOW · FANS DISPERSE · POLICE ARE WATCHING THE EXITS");
                AssignPhaseTasks("POST-MATCH DISPERSAL");
                if(StreetOperations&&StreetOperations.IsCurrent)StreetOperations.FinishDay();
                break;
        }
    }

    void ShowEscalationChoice()
    {
        if(atmosphereEventResolved)return;
        pendingEscalation=false;
    }

    void OpenEscalationChoice()
    {
        StadiumMatchdayControl.Instance?.Activate();
    }

    void ResolveEscalation(string choice)
    {
        // A response assigns real crew. Only on-site work records completion.
        MatchdayStrategySystem.Instance?.Assign(choice=="STEWARDS"?0:1);
    }

    public void OpenBriefing()
    {
        StadiumMatchdayControl.Instance?.FocusAndOpen();
    }

    void BuildAtmosphere()
    {
        var model=FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(t=>t&&t.name=="stadium_001");
        if(model)
        {
            var renderers=model.GetComponentsInChildren<Renderer>(true);
            Bounds bounds=renderers.Length>0?renderers[0].bounds:new Bounds(model.position,new Vector3(40,4,40));
            for(int i=1;i<renderers.Length;i++)bounds.Encapsulate(renderers[i].bounds);
            RealModelBound=Vector2.Distance(new Vector2(bounds.center.x,bounds.center.z),new Vector2(stadiumCenter.x,stadiumCenter.z))<=Mathf.Max(bounds.extents.x,bounds.extents.z)+80f;
        }
        // The stadium model and destination pin already identify this area.
        // Phase, decisions and event detail belong in the command desk.
        Color club=new Color(.15f,.6f,.25f);
        if(GameManager.Data!=null)ColorUtility.TryParseHtmlString(GameManager.Data.PrimaryColor,out club);
        for(int i=0;i<4;i++)BuildFlag(new Vector3((i-1.5f)*8f,0,-10f),club,Color.white,i%2==0);

        AtmosphereReady = true;
    }

    void BuildMatchdayFacilities(Color primary, Color secondary)
    {
        // Original lightweight props: ticket/food stalls and queue lanes make
        // the stadium approach read as a functioning matchday destination.
        for (int i = -1; i <= 1; i++)
        {
            var stall = new GameObject("Matchday Vendor Stall");
            stall.transform.SetParent(transform, false);
            stall.transform.localPosition = new Vector3(i * 7f, 0f, -13f);
            Primitive(stall.transform, PrimitiveType.Cube, "Vendor Counter", new Vector3(0f, 1f, 0f), new Vector3(4.2f, 2f, 2.1f), i % 2 == 0 ? primary : secondary);
            Primitive(stall.transform, PrimitiveType.Cube, "Striped Awning", new Vector3(0f, 2.45f, 0f), new Vector3(4.8f, .28f, 2.6f), i % 2 == 0 ? secondary : primary);
        }

        for (int lane = -2; lane <= 2; lane++)
        {
            Primitive(transform, PrimitiveType.Cube, "Stadium Queue Rail", new Vector3(lane * 3f, .55f, 6f), new Vector3(.10f, 1.1f, 10f), new Color(.72f, .74f, .76f));
        }
    }

    static void Primitive(Transform parent, PrimitiveType type, string objectName, Vector3 localPosition, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = objectName;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        RemoveCollider(go);
        Paint(go, color);
    }

    void BuildFlag(Vector3 localPosition, Color primary, Color secondary, bool flip)
    {
        var root = new GameObject("Supporter Banner");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = localPosition;
        root.transform.LookAt(transform.position);

        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "Banner Pole";
        pole.transform.SetParent(root.transform, false);
        pole.transform.localPosition = Vector3.up * 2.2f;
        pole.transform.localScale = new Vector3(.08f, 2.2f, .08f);
        RemoveCollider(pole);
        Paint(pole, new Color(.65f, .68f, .70f));

        var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
        flag.name = "Club Colour Flag";
        flag.transform.SetParent(root.transform, false);
        flag.transform.localPosition = new Vector3(flip ? -.7f : .7f, 3.65f, 0f);
        flag.transform.localScale = new Vector3(1.35f, .72f, .06f);
        flag.AddComponent<MatchdayFlagWave>();
        RemoveCollider(flag);
        Paint(flag, flip ? primary : secondary);
    }

    void BuildApproachLights(Color clubColor)
    {
        for (int i = -3; i <= 3; i++)
        {
            var light = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            light.name = "Matchday Approach Light";
            light.transform.SetParent(transform, false);
            light.transform.localPosition = new Vector3(i * 4f, .08f, 12f);
            light.transform.localScale = new Vector3(.55f, .08f, .55f);
            RemoveCollider(light);
            Paint(light, Color.Lerp(clubColor, Color.white, .25f));
        }
    }

    void SetPhaseText(string value,Color color)
    {
        if(phaseLabel){phaseLabel.text=value+"\n<size=66%>HOME STADIUM MATCHDAY</size>";phaseLabel.color=color;}
        if(eventLabel&&!atmosphereEventResolved)eventLabel.text="LIVE EVENT\n<size=66%>DECIDE HOW TO HANDLE THE CROWD</size>";
    }

    readonly List<EnemyController> rivalBodies = new List<EnemyController>();
    readonly List<EnemyController> homeBodies = new List<EnemyController>();
    bool livingStarted;
    float clashScan;

    IEnumerator LivingMatchday()
    {
        float wait = 10f;
        while (wait > 0f && (BattleManager.instance == null || FindObjectsByType<GangArea>(FindObjectsSortMode.None).Length==0))
        {
            wait -= Time.deltaTime;
            yield return null;
        }
        var bm = BattleManager.instance;
        if (!bm || livingStarted) yield break;
        livingStarted = true;
        if(RestoreGroups())yield break;

        // Every active campaign gang gets its own named, colour-matched away group.
        // This keeps the stadium representative of the current RTS map instead of
        // inventing unrelated anonymous crowds.
        var activeGangs = FindObjectsByType<GangArea>(FindObjectsSortMode.None)
            .Where(g => g && !string.IsNullOrWhiteSpace(g.GangName))
            .GroupBy(g => g.GangName)
            .Select(g => g.First())
            .ToList();
        if (activeGangs.Count == 0)
        {
            var bots = GameManager.Data?.RivalBots;
            if (bots != null)
            {
                foreach (var bot in bots.Where(b=>b!=null))
                {
                    Color color;
                    if (!ColorUtility.TryParseHtmlString(bot.primaryColor, out color))
                        color = new Color(.85f, .18f, .16f);
                    CreateSupporterGroup(bm, bot.firmName, color, MatchdayUnitRole.RivalSupporter,
                        StadiumPocket(groups.Count, 58f), 16);
                }
            }
        }
        else
        {
            for (int i = 0; i < activeGangs.Count; i++)
                CreateSupporterGroup(bm, activeGangs[i].GangName, activeGangs[i].ZoneColor,
                    MatchdayUnitRole.RivalSupporter, StadiumPocket(i, 58f), Random.Range(6,13));
        }

        // The player's firm has the strongest visible presence: three separate
        // supporter groups and more members than each individual rival group.
        var data = GameManager.Data;
        string homeName = !string.IsNullOrWhiteSpace(data?.FirmName) ? data.FirmName : "HOME SUPPORT";
        Color homeColor = new Color(.12f,.85f,.25f);
        Vector3[] homeSpots =
        {
            stadiumCenter + new Vector3(35f, 0f, -30f),
            stadiumCenter + new Vector3(-35f, 0f, -30f),
            stadiumCenter + new Vector3(0f, 0f, -65f)
        };
        foreach (Vector3 homeSpot in homeSpots)
            CreateSupporterGroup(bm, homeName, homeColor, MatchdayUnitRole.HomeSupporter, homeSpot, Random.Range(6,13));

        // Four independent foot-patrol groups continuously circulate around the ground.
        Color policeColor = new Color(0.15f, 0.38f, 0.95f);
        for (int i = 0; i < 4; i++)
            CreateSupporterGroup(bm, "POLICE", policeColor, MatchdayUnitRole.Police,
                StadiumPocket(i, 82f, 45f), 10);

        var city=CityGameplay.Instance;
        if(city&&city.Locations.Length>7)
        {
            foreach(int district in new[]{1,7})
            {
                Vector3 pocket=city.Locations[district];
                CreateSupporterGroup(bm,"POLICE",policeColor,MatchdayUnitRole.Police,pocket,10);
                CreateSupporterGroup(bm,homeName,homeColor,MatchdayUnitRole.HomeSupporter,pocket+Vector3.right*26,Random.Range(6,13));
                var rivalGroup=groups.FirstOrDefault(g=>g.Role==MatchdayUnitRole.RivalSupporter);
                if(rivalGroup!=null)CreateSupporterGroup(bm,rivalGroup.Name,rivalGroup.Color,MatchdayUnitRole.RivalSupporter,pocket-Vector3.right*26,Random.Range(6,13));
            }
        }

        AssignPhaseTasks("ARRIVING IN GROUPS");
        if(data!=null)AddHomeSupporters(Mathf.Max(0,data.StrategySupporters-groups.Where(g=>g.Role==MatchdayUnitRole.HomeSupporter).Sum(g=>g.Slots.Count)));

        CityGameplay.Instance?.PostEvent("MATCHDAY · RIVAL GROUPS, HOME SUPPORT AND POLICE ARE MOVING AROUND THE STADIUM");
    }

    public void CaptureState()
    {
        var d=GameManager.Data;
        if(d==null||!HasStarted||!livingStarted)return;
        d.MatchdayGroupsDay=matchday;
        d.MatchdayGroups=new List<MatchdayGroupSave>();
        foreach(var group in groups)
        {
            var saved=new MatchdayGroupSave{name=group.Name,color="#"+ColorUtility.ToHtmlStringRGBA(group.Color),role=(int)group.Role,
                home=group.HomePocket,destination=group.Destination,task=group.Task,taskIndex=group.TaskIndex,inConflict=group.InConflict,
                gateQueue=group.GateQueue,cordonId=group.CordonId,
                opponent=group.Opponent==null?-1:groups.IndexOf(group.Opponent),nextTaskSeconds=Mathf.Max(0,group.NextTaskAt-Time.time),conflictSeconds=Mathf.Max(0,group.ConflictUntil-Time.time)};
            foreach(var member in group.Slots)saved.members.Add(new MatchdayMemberSave{hp=member.Body?member.Body.CurrentHp:member.Hp,
                position=member.Body?member.Body.transform.position:member.Position,wasSpawned=member.WasSpawned,detained=member.Detained});
            d.MatchdayGroups.Add(saved);
        }
    }

    bool RestoreGroups()
    {
        var d=GameManager.Data;
        if(d?.MatchdayGroupsDay!=matchday||d.MatchdayGroups==null||d.MatchdayGroups.Count==0)return false;
        foreach(var saved in d.MatchdayGroups)
        {
            ColorUtility.TryParseHtmlString(saved.color,out var color);
            var group=CreateSupporterGroup(BattleManager.instance,saved.name,color,(MatchdayUnitRole)saved.role,saved.home,0);
            group.HomePocket=saved.home;group.Destination=saved.destination;group.Task=saved.task;group.TaskIndex=saved.taskIndex;
            group.InConflict=saved.inConflict;group.GateQueue=saved.gateQueue;group.CordonId=saved.cordonId;
            group.NextTaskAt=Time.time+saved.nextTaskSeconds;group.ConflictUntil=Time.time+saved.conflictSeconds;
            foreach(var member in saved.members??new List<MatchdayMemberSave>())group.Slots.Add(new MemberState{Hp=member.hp,Position=member.position,WasSpawned=true,Detained=member.detained});
            group.Marker.SetTask(group.Task);
        }
        for(int i=0;i<groups.Count;i++)
        {int opponent=d.MatchdayGroups[i].opponent;if(opponent>=0&&opponent<groups.Count)groups[i].Opponent=groups[opponent];}
        return true;
    }

    public void RetryMissedResponses()
    {
        var d=GameManager.Data;
        if(!IsAftermath||d==null||d.MatchdayIncidentResolved)return;
        d.MatchdayFailedResponses=new List<string>();
        bool streetDay=StreetOperations&&StreetOperations.IsCurrent;
        d.MatchdayElapsedSeconds=streetDay?0:180;
        phase=streetDay?MatchdayPhase.Arrival:MatchdayPhase.RivalPressure;
        phaseClock=0;
        if(streetDay)
        {
            StreetOperations.ResetRoadSchedule();
            nextStreetConflict=Time.time+8f;
        }
        ApplyPhase(phase);GameManager.Save();
        CityGameplay.Instance?.PostEvent("RESPONSE RETRY - cover the missed locations before dispersal. Covered locations keep their outcome.");
    }

    public void CloseMatchday()
    {
        CloseMatchday(false);
    }

    public void CloseMatchday(bool planAway)
    {
        var d=GameManager.Data;
        if(!IsAftermath||d==null||!d.MatchdayIncidentResolved||d.MatchdayLastClosedDay>=matchday)return;
        if(planAway&&!CampaignMissions.HomeCleared(d))return;
        d.MatchdayLastClosedDay=matchday;
        BattleManager.instance?.PersistBattleProgress();
        GameData.instance.EndMatchDay();
        if(planAway)GameManager.instance.OpenAwayPlanner();
        else GameManager.instance.EnterHomeTerritory();
    }

    MatchdayGroupState CreateSupporterGroup(BattleManager bm, string groupName, Color color,
                                             MatchdayUnitRole role, Vector3 pocket, int count)
    {
        pocket = SeparatePocket(pocket);
        var state = new MatchdayGroupState
        {
            Name = groupName,
            Color = color,
            Role = role,
            HomePocket = pocket,
            Destination = pocket,
            NextTaskAt = Time.time + Random.Range(5f, 10f),
            TaskIndex = groups.Count
        };

        var markerObject = new GameObject("Matchday Group · " + groupName);
        markerObject.transform.SetParent(transform, true);
        markerObject.transform.position = pocket;
        state.Marker = markerObject.AddComponent<MatchdayGroupMarker>();
        state.Marker.Setup(groupName, color, role, 3.8f);

        for (int member = 0; member < count; member++)
        {
            float angle = member * Mathf.PI * 2f / Mathf.Max(1, count);
            Vector3 offset = role==MatchdayUnitRole.Police?new Vector3((member-4.5f)*1.65f,0,0):new Vector3((member%5-2)*1.7f,0,member/5*1.7f);
            state.Slots.Add(new MemberState { Hp=role==MatchdayUnitRole.Police?85f:65f, Position=pocket+offset });
        }
        state.Marker.Bind(state.Members);
        groups.Add(state);
        return state;
    }

    Vector3 SeparatePocket(Vector3 guess)
    {
        for(int ring=0;ring<12;ring++)
        for(int i=0;i<16;i++)
        {
            float angle=i*Mathf.PI/8f;
            var p=guess+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*ring*8f;
            if(!CityActivityStreaming.TryStreetPoint(p,out p,5f))continue;
            if(groups.Any(g=>(g.HomePocket-p).sqrMagnitude<22f*22f))continue;
            return p;
        }
        return Sample(guess);
    }

    static Vector3 StreamPosition(MatchdayGroupState group)
    {
        foreach(var slot in group.Slots)
            if(slot.Hp>0&&!slot.Detained)return slot.Body?slot.Body.transform.position:slot.Position;
        return group.Destination;
    }

    struct StreamEntry{public MatchdayGroupState group;public Vector3 position;public int rank;public float distance;}
    readonly List<StreamEntry> streamOrder=new List<StreamEntry>();
    float recordClock;
    static readonly System.Comparison<StreamEntry> CompareStreamEntries=(a,b)=>a.rank!=b.rank?a.rank.CompareTo(b.rank):a.distance.CompareTo(b.distance);
    void StreamGroups()
    {
        if(Time.time<nextStreamTick||!BattleManager.instance)return;
        float streamDt=Mathf.Clamp(Time.time-lastStreamAt,.001f,.25f);lastStreamAt=Time.time;
        nextStreamTick=Time.time+.035f;
        var focus=CityActivityStreaming.GroundFocus(Camera.main);
        int available=CityActivityStreaming.BodyBudget-8;
        // Same order as before (in view, then gate/cordon groups, then nearest), sorted in a reused
        // buffer: the LINQ chain allocated on every tick (28 per second).
        streamOrder.Clear();
        foreach(var candidate in groups)
        {
            var at=StreamPosition(candidate);
            int rank=(CityActivityStreaming.InView(at)?0:2)+(candidate.GateQueue||candidate.CordonId!=null?0:1);
            streamOrder.Add(new StreamEntry{group=candidate,position=at,rank=rank,distance=(at-focus).sqrMagnitude});
        }
        streamOrder.Sort(CompareStreamEntries);
        // Off-screen records move at 4 Hz (each move is a NavMesh sample); bodies still update every tick.
        recordClock+=streamDt;bool moveRecords=recordClock>=.25f;float recordDt=recordClock;if(moveRecords)recordClock=0;
        // A group coming into range used to spawn every body in one frame (Matchday hitches of
        // 0.5 s); bodies now arrive at most four per tick, groups in view first.
        int spawnBudget=4;
        // Bodies just off-screen stay (no popping at the edge) unless the actor cap is close.
        bool overBudget=CityActivityStreaming.Instance&&CityActivityStreaming.Instance.LiveAmbientBodies>=CityActivityStreaming.BodyBudget-6;
        foreach(var entry in streamOrder)
        {
            var group=entry.group;
            var cordon=group.CordonId==null?null:CityRoadIncidentSystem.Instance?.GetIncident(group.CordonId);
            if(group.InConflict&&Time.time>=group.ConflictUntil)EndConflict(group);
            bool interested=CityActivityStreaming.Interested(entry.position,group.Members.Count>0);
            int living=0;foreach(var counted in group.Slots)if(counted.Hp>0&&!counted.Detained)living++;
            bool near=interested&&living>0&&available>=living;
            if(near)available-=living;
            for(int memberIndex=0;memberIndex<group.Slots.Count;memberIndex++)
            {
                var slot=group.Slots[memberIndex];
                if(slot.Detained)continue;
                if(slot.Body)
                {
                    slot.Hp=slot.Body.CurrentHp;slot.Position=slot.Body.transform.position;slot.Route=null;
                    if(!slot.Body.IsAlive||!slot.Body.gameObject.activeInHierarchy){slot.Hp=0;slot.Body=null;}
                    else if(!near&&!CityActivityStreaming.InView(slot.Position,overBudget?.1f:.35f)&&!slot.Body.isHostile&&!(StreetOperations&&StreetOperations.IsPursuing(slot.Body)))
                    {
                        BattleManager.instance.DespawnMatchdayFighter(slot.Body);slot.Body=null;
                    }
                }
                else if(moveRecords && slot.Hp>0 && (!group.GateQueue||StreetOperations.Automatic&&group.Task.StartsWith("WALKING THROUGH")) &&
                    (cordon==null||cordon.IsCleared))
                {
                    // Keep the record moving toward its task while the pooled
                    // presentation is absent. Returning never resets its health.
                    slot.Position=AdvanceRecord(slot,group.Destination+MemberOffset(group,memberIndex),2.2f*recordDt);
                }
                if(!near||slot.Body||slot.Hp<=0||spawnBudget<=0)continue;
                spawnBudget--;
                var offset=MemberOffset(group,memberIndex);
                var spawn=Sample(slot.Position);
                var groupName=group.GateQueue?"STADIUM GATE QUEUE":group.CordonId??group.Name;
                var body=BattleManager.instance.SpawnMatchdayFighter(spawn,group.Name,group.Color,
                    group.Role==MatchdayUnitRole.Police?85f:65f,group.Role==MatchdayUnitRole.Police?8f:7f,
                    group.Role,groupName,group.GateQueue||group.CordonId!=null);
                if(!body)continue;
                slot.Body=body;slot.WasSpawned=true;body.RestoreStreamedHealth(slot.Hp);
                if(group.Role==MatchdayUnitRole.Police&&StreetOperations&&StreetOperations.IsCurrent)body.HoldFire(true);
                if(cordon!=null&&!cordon.IsCleared)
                    CityRoadIncidentSystem.Instance.TryQueueArrival(body,cordon.WalkingBypassEnd,cordon.Id);
                else if(group.GateQueue && group.Task.StartsWith("WALKING THROUGH") || cordon!=null&&cordon.IsCleared)
                    SendGateFan(body,group.Destination,offset);
                else if(group.GateQueue||!CityRoadIncidentSystem.Instance||!CityRoadIncidentSystem.Instance.TryQueueArrival(body,group.Destination+offset))
                    body.GetComponent<MatchdayMarch>()?.Bind(group.Destination+offset,group.Role==MatchdayUnitRole.Police?.15f:.65f,group.Task);
            }
            group.Members.Clear();
            foreach(var slot in group.Slots)if(slot.Body&&slot.Body.IsAlive)group.Members.Add(slot.Body);
            group.Marker.Bind(group.Members);
            if(group.Members.Count==0)group.Marker.transform.position=StreamPosition(group);
        }
        attritionClock+=streamDt;
        if(attritionClock>=1f)
        {
            attritionClock=0;
            // Offscreen-only encounters advance records, never pooled colliders.
            // Onscreen combat remains controlled by the normal character AI.
            foreach(var group in groups.Where(g=>g.InConflict&&g.Opponent!=null&&g.Members.Count==0&&g.Opponent.Members.Count==0))
            {
                if(Vector3.Distance(group.Destination,group.Opponent.Destination)>12f)continue;
                var member=group.Slots.FirstOrDefault(m=>m.Hp>0&&!m.Detained);
                if(member!=null){member.Hp=Mathf.Max(0,member.Hp-3f);if(member.Hp<=0&&group.Role!=MatchdayUnitRole.Police)CitySupportNetwork.Lost(group.Name,group.Role==MatchdayUnitRole.HomeSupporter);}
            }
        }
        homeBodies.Clear();rivalBodies.Clear();
        foreach(var g in groups)
        {
            if(g.Role==MatchdayUnitRole.HomeSupporter)homeBodies.AddRange(g.Members);
            if(g.Role==MatchdayUnitRole.RivalSupporter)rivalBodies.AddRange(g.Members);
        }
    }

    void EndConflict(MatchdayGroupState group)
    {
        var other=group.Opponent;
        foreach(var g in new[]{group,other})
        {
            if(g==null)continue;
            g.InConflict=false;g.Opponent=null;
            foreach(var m in g.Members)if(m){m.StandDown();m.GetComponent<MatchdayMarch>()?.SetConflictActive(false);}
            SetGroupTask(g,"REGROUPING",g.HomePocket,2.2f);
            g.NextTaskAt=Time.time+18f;
        }
        {   // crowd actions: police charge -> the fans around the flashpoint run
            var at=group.Members.FirstOrDefault(m=>m)?.transform.position??stadiumCenter;
            CityCrowd.Play(CityCrowd.Kit.Rival,CityCrowd.CrowdAction.Run,4f,at,35f);
            CityCrowd.Play(CityCrowd.Kit.Home,CityCrowd.CrowdAction.Run,4f,at,20f);
        }
        CityGameplay.Instance?.PostEvent("POLICE SEPARATED A FLASHPOINT · GROUPS ARE REGROUPING");
    }

    public void NoteBodyDown(EnemyController body)
    {
        foreach(var group in groups)foreach(var slot in group.Slots)
            if(slot.Body==body&&slot.Hp>0)
            {
                slot.Hp=0;slot.Body=null;
                if(group.Role!=MatchdayUnitRole.Police)CitySupportNetwork.Lost(group.Name,group.Role==MatchdayUnitRole.HomeSupporter);
            }
    }

    Vector3 StadiumPocket(int index, float radius, float offsetDegrees = 20f)
    {
        int rivalCount = Mathf.Max(1, FindObjectsByType<GangArea>(FindObjectsSortMode.None).Length);
        float angle = (offsetDegrees + index * 360f / Mathf.Max(4, rivalCount)) * Mathf.Deg2Rad;
        return stadiumCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
    }

    void UpdateGroupTasks()
    {
        if (!livingStarted || groups.Count == 0) return;
        // Sort only on frames where some group is due a new task (it sorted every frame).
        bool due = false;
        foreach (var g in groups)
            if (g != null && !g.InConflict && Time.time >= g.NextTaskAt && !((g.GateQueue||g.CordonId!=null) && phase<MatchdayPhase.Dispersal)) { due = true; break; }
        if (!due) return;
        var focusNow = CityActivityStreaming.GroundFocus(Camera.main);
        foreach (var group in groups.OrderBy(g=>g.Role==MatchdayUnitRole.Police?0:1).ThenBy(g=>(g.Destination-focusNow).sqrMagnitude))
        {
            if (group == null || group.InConflict || Time.time < group.NextTaskAt ||
                ((group.GateQueue||group.CordonId!=null) && phase<MatchdayPhase.Dispersal)) continue;
            group.NextTaskAt = Time.time + Random.Range(7f, 12f);
            group.TaskIndex++;

            if((int)phase>=(int)MatchdayPhase.Dispersal)
            {
                var city=CityGameplay.Instance;
                SetGroupTask(group,group.Role==MatchdayUnitRole.Police?"WATCH EXITS":"LEAVING VIA STATION",city&&city.Locations.Length>7?city.Locations[7]:group.HomePocket,2.2f);
                continue;
            }
            string[] tasks;
            float radius;
            switch (group.Role)
            {
                case MatchdayUnitRole.HomeSupporter:
                    tasks = new[] { "CHANT & RALLY", "QUEUE AT TURNSTILES", "ESCORT HOME FANS", "WATCH HOME END" };
                    radius = phase == MatchdayPhase.Aftermath ? 31f : 13f + group.TaskIndex % 3 * 3f;
                    break;
                case MatchdayUnitRole.RivalSupporter:
                    tasks = new[] { "ARRIVING TOGETHER", "REGROUP AT AWAY END", "SCOUT STADIUM ROUTE", "MOVE TO TURNSTILES" };
                    radius = phase == MatchdayPhase.Aftermath ? 36f : 22f + group.TaskIndex % 2 * 4f;
                    break;
                default:
                    tasks = new[] { "FOOT PATROL", "WATCH APPROACH", "SEPARATE GROUPS", "PROTECT GATES" };
                    radius = 18f + group.TaskIndex % 3 * 4f;
                    break;
            }
            float angle=group.TaskIndex*1.7f;
            Vector3 destination = group.HomePocket+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(group.Role==MatchdayUnitRole.Police?9f:28f);
            SetGroupTask(group, tasks[group.TaskIndex % tasks.Length], destination, 2.2f);
        }
    }

    void SetGroupTask(MatchdayGroupState group, string task, Vector3 destination, float radius)
    {
        if (group == null) return;
        destination = Sample(destination);
        group.Destination=destination;group.Task=task;
        group.Marker?.SetTask(task);
        for(int i=0;i<group.Members.Count;i++)
        {
            var member=group.Members[i];
            if (!member || !member.IsAlive || member.isHostile) continue;
            Vector3 offset=group.Role==MatchdayUnitRole.Police?new Vector3((i-4.5f)*1.65f,0,0):new Vector3((i%5-2)*1.7f,0,i/5*1.7f);
            if(group.Role==MatchdayUnitRole.Police&&member.IsEscorting)continue;
            if(group.GateQueue&&task.StartsWith("WALKING THROUGH"))
            {
                SendGateFan(member,destination,offset);
                continue;
            }
            if(!group.GateQueue&&(CityRoadIncidentSystem.IsQueued(member)||CityRoadIncidentSystem.Instance&&CityRoadIncidentSystem.Instance.TryQueueArrival(member,destination+offset)))continue;
            var march=member.GetComponent<MatchdayMarch>();
            if(march)
            {
                if(group.Role!=MatchdayUnitRole.Police)member.HoldFire(false);
                march.enabled=true;
                march.Bind(destination+offset,group.Role==MatchdayUnitRole.Police?.15f:.65f,task);
            }
        }
    }

    void AssignPhaseTasks(string task)
    {
        foreach (var group in groups)
        {
            if (group == null || group.InConflict || ((group.GateQueue||group.CordonId!=null) && phase<MatchdayPhase.Dispersal)) continue;
            Vector3 destination = phase == MatchdayPhase.Aftermath
                ? group.HomePocket + (group.HomePocket - stadiumCenter).normalized * 16f
                : group.HomePocket;
            SetGroupTask(group, task, destination, group.Role == MatchdayUnitRole.Police ? 9f : 5f);
        }
    }

    void BeginConcurrentFlashpoints(int desired)
    {
        var rivals = groups.Where(g => g.Role == MatchdayUnitRole.RivalSupporter && !g.InConflict&&!RivalSettlement.IsSettled(g.Name)).OrderBy(g=>g.NextTaskAt).ToList();
        var homes = groups.Where(g => g.Role != MatchdayUnitRole.Police && !g.GateQueue && g.CordonId==null &&
            !g.InConflict&&!RivalSettlement.IsSettled(g.Name)).ToList();
        int count = Mathf.Min(desired, Mathf.Min(rivals.Count, homes.Count));
        for (int i = 0; i < count; i++)
        {
            if(rivals[i].InConflict)continue;
            var home=homes.Where(g=>!g.InConflict&&g!=rivals[i]&&g.Name!=rivals[i].Name).OrderBy(g=>(g.HomePocket-rivals[i].HomePocket).sqrMagnitude).FirstOrDefault();
            if(home==null)continue;homes.Remove(home);
            Vector3 flashpoint = (home.HomePocket+rivals[i].HomePocket)*.5f;
            QueueFlashpoint(rivals[i], home, Sample(flashpoint));
        }
    }

    void QueueFlashpoint(MatchdayGroupState rival, MatchdayGroupState home, Vector3 location)
    {
        rival.InConflict = home.InConflict = true;
        rival.Opponent=home;home.Opponent=rival;
        rival.ConflictUntil=home.ConflictUntil=Time.time+55f;
        SetGroupTask(rival, "MOVING TO FLASHPOINT", location + Vector3.right * 1.6f, 2.2f);
        SetGroupTask(home, "HOLDING HOME ROUTE", location - Vector3.right * 1.6f, 2.2f);
        conflictsStarted++;
        if(!StreetOperations.Automatic)
            CityGameplay.Instance?.PostEvent("LIVE FLASHPOINT · " + rival.Name.ToUpperInvariant() + " AND " + home.Name.ToUpperInvariant());
    }

    void DeescalateOneFlashpoint()
    {
        var group=groups.FirstOrDefault(g=>g.InConflict);
        if(group!=null)EndConflict(group);
    }

    void ScanClashes()
    {
        if (!livingStarted) return;
        clashScan -= Time.deltaTime;
        if (clashScan > 0f) return;
        clashScan = 1.4f;
        if(!StreetOperations||!StreetOperations.IsCurrent)
        foreach(var policeGroup in groups.Where(g=>g.Role==MatchdayUnitRole.Police))
        foreach(var officer in policeGroup.Members)
        {
            if(!officer||!officer.IsAlive||officer.isHostile)continue;
            var aggressor=groups.Where(g=>g.InConflict).SelectMany(g=>g.Members)
                .Where(m=>m&&m.IsAlive&&m.isHostile&&!RivalSettlement.IsSettled(m.firmName))
                .OrderBy(m=>(m.transform.position-officer.transform.position).sqrMagnitude).FirstOrDefault();
            if(!aggressor||(aggressor.transform.position-officer.transform.position).sqrMagnitude>22*22)continue;
            officer.isHostile=true;officer.AlertToTarget(aggressor);officer.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
        }
        foreach (var rival in rivalBodies)
        {
            if (!rival || !rival.IsAlive || rival.isHostile || CityRoadIncidentSystem.IsQueued(rival)) continue;
            var group=groups.FirstOrDefault(g=>g.InConflict&&g.Members.Contains(rival));
            if(group?.Opponent==null)continue;
            EnemyController nearest = null;
            float best = 8f;
            foreach (var fan in group.Opponent.Members)
            {
                if (!fan || !fan.IsAlive || CityRoadIncidentSystem.IsQueued(fan)) continue;
                float distance = Vector3.Distance(rival.transform.position, fan.transform.position);
                if (distance < best) { best = distance; nearest = fan; }
            }
            if (!nearest) continue;
            rival.isHostile = true;
            nearest.isHostile = true;
            rival.AlertToTarget(nearest);
            nearest.AlertToTarget(rival);
            rival.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
            CityCrowd.Play(CityCrowd.Kit.Rival,CityCrowd.CrowdAction.Taunt,6f,rival.transform.position,30f);   // crowd actions: rival group in range of a clash taunts
            nearest.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
            if(!StreetOperations.Automatic)
                CityGameplay.Instance?.PostEvent(rival.firmName + " IS CLASHING WITH HOME SUPPORT");
        }
    }

    public IEnumerable<EnemyController> StreetPatrols() => groups
        .Where(group=>group.Role==MatchdayUnitRole.Police)
        .SelectMany(group=>group.Members)
        .Where(officer=>officer&&officer.IsAlive&&officer.gameObject.activeInHierarchy);

    public bool EnsureGateQueue(Vector3 point)
    {
        if(!livingStarted)return false;
        if(groups.Any(group=>group.GateQueue))return true;
        var queue=CreateSupporterGroup(BattleManager.instance,GameManager.Data.FirmName,
            new Color(.2f,.85f,.3f),MatchdayUnitRole.HomeSupporter,point,11);
        queue.GateQueue=true;
        SpreadQueue(queue,point);
        SetGroupTask(queue,"WAITING FOR A GATE",point,3f);
        return true;
    }

    public void RouteGateQueue(Vector3 point,string gate)
    {
        var queue=groups.FirstOrDefault(group=>group.GateQueue);
        if(queue==null)return;
        if(!queue.Task.StartsWith("WALKING THROUGH"))
        {
            queue.Destination=point;
            queue.Task="WALKING THROUGH "+gate;
            queue.Marker.SetTask(queue.Task);
            queue.NextTaskAt=0;
        }
        if(Time.time<queue.NextTaskAt)return;
        queue.NextTaskAt=Time.time+1.8f;
        for(int i=0;i<queue.Members.Count;i++)
        {
            var fan=queue.Members[i];
            var nav=fan.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if(!nav||!nav.enabled||!nav.isOnNavMesh||nav.pathPending||
                Vector3.Distance(fan.transform.position,point)<4||fan.IsEscorting&&nav.hasPath&&nav.velocity.sqrMagnitude>.04f)
                continue;
            nav.avoidancePriority=33+i;
            SendGateFan(fan,point,new Vector3((i%5-2)*.85f,0,i/5*.85f));
        }
    }

    static void SendGateFan(EnemyController fan,Vector3 point,Vector3 offset)
    {
        if(!fan||!fan.IsAlive||fan.isHostile)return;
        var march=fan.GetComponent<MatchdayMarch>();
        if(march)march.enabled=false;
        if(!fan.TryBeginEscort(point+offset*.5f,false))fan.TryBeginEscort(point,false);
    }

    public int GateQueueAt(Vector3 point,bool simulate=false) => groups.Where(group=>group.GateQueue)
        .SelectMany(group=>group.Slots).Count(slot=>!slot.Detained&&
            (slot.Body?slot.Body.IsAlive&&slot.Body.gameObject.activeInHierarchy:simulate&&slot.Hp>0)&&
            CityBusinessSystem.HorizontalDistance(slot.Body?slot.Body.transform.position:slot.Position,point)<6f);

    public bool EnsureCordonQueue(CityRoadIncidentSystem.RoadIncident road)
    {
        if(!livingStarted)return false;
        if(groups.Any(group=>group.CordonId==road.Id))return true;
        var queue=CreateSupporterGroup(BattleManager.instance,GameManager.Data.FirmName,
            new Color(.35f,.83f,.2f),MatchdayUnitRole.HomeSupporter,road.WalkingBypassStart,7);
        queue.CordonId=road.Id;
        SpreadQueue(queue,road.WalkingBypassStart);
        queue.Destination=road.WalkingBypassEnd;
        queue.Task="WAITING AT ROADBLOCK";
        queue.Marker.SetTask(queue.Task);
        return true;
    }

    public void ReleaseCordonQueue(CityRoadIncidentSystem.RoadIncident road)
    {
        var group=groups.FirstOrDefault(candidate=>candidate.CordonId==road.Id);
        if(group==null)return;
        group.Task="ROAD REOPENED";
        group.Marker.SetTask(group.Task);
        for(int i=0;i<group.Members.Count;i++)
            SendGateFan(group.Members[i],road.WalkingBypassEnd,new Vector3((i%3-1)*1.1f,0,0));
    }

    static void SpreadQueue(MatchdayGroupState group,Vector3 point)
    {
        var prefab=BattleManager.instance.enemyAgentPrefab;
        var nav=prefab?prefab.GetComponent<UnityEngine.AI.NavMeshAgent>():null;
        if(!nav)return;
        var filter=new UnityEngine.AI.NavMeshQueryFilter{agentTypeID=nav.agentTypeID,areaMask=nav.areaMask};
        var path=new UnityEngine.AI.NavMeshPath();
        for(int i=0;i<group.Slots.Count;i++)
        {
            var offset=new Vector3((i%4-1.5f)*1.3f,0,(i/4-1)*1.5f);
            group.Slots[i].Position=UnityEngine.AI.NavMesh.SamplePosition(point+offset,out var hit,1.5f,filter)&&
                UnityEngine.AI.NavMesh.CalculatePath(point,hit.position,filter,path)&&path.status==UnityEngine.AI.NavMeshPathStatus.PathComplete
                ?hit.position:point;
        }
    }

    public bool BookSupporter(EnemyController actor, MatchdayStreetState state)
    {
        foreach(var group in groups)
        {
            var member=group.Slots.FirstOrDefault(slot=>slot.Body==actor);
            if(member==null)continue;
            if(group.Role==MatchdayUnitRole.HomeSupporter)state.homeBooked++;
            else state.rivalBooked++;
            member.Hp=actor.CurrentHp;
            member.Position=actor.transform.position;
            member.Detained=true;
            member.Body=null;
            group.Members.Remove(actor);
            BattleManager.instance.DespawnMatchdayFighter(actor);
            if(!StreetOperations.Automatic||state.homeBooked+state.rivalBooked==1)
                CityGameplay.Instance?.PostEvent($"POLICE BOOKED A {group.Name.ToUpperInvariant()} SUPPORTER");
            return true;
        }
        return false;
    }

    public bool DispatchArrivalWave(int wave)
    {
        if(!livingStarted||!CityGameplay.Instance)return false;
        var battle=BattleManager.instance;
        var city=CityGameplay.Instance;
        var rival=groups.FirstOrDefault(group=>group.Role==MatchdayUnitRole.RivalSupporter);
        var home=GameManager.Data.FirmName;
        var rail=city.Locations[7];
        var destination=wave%2==0?city.Locations[1]:stadiumCenter;
        var arrival=CreateSupporterGroup(battle,home,new Color(.12f,.85f,.25f),MatchdayUnitRole.HomeSupporter,rail+Vector3.right*8,9);
        SetGroupTask(arrival,"RAIL ARRIVALS · HOME FANS",destination,4f);
        arrival.NextTaskAt=Time.time+55f;
        if(rival!=null)
        {
            var visitors=CreateSupporterGroup(battle,rival.Name,rival.Color,MatchdayUnitRole.RivalSupporter,rail-Vector3.right*12,9);
            SetGroupTask(visitors,"RAIL ARRIVALS · VISITING FANS",destination+Vector3.right*14,4f);
            visitors.NextTaskAt=Time.time+55f;
        }
        CityGameplay.Instance?.PostEvent("RAIL ARRIVALS · new home and visiting supporter groups are heading into the district.");
        return true;
    }

    public void SendRivalReinforcements(string firm)
    {
        var source=groups.FirstOrDefault(group=>group.Role==MatchdayUnitRole.RivalSupporter&&
            RivalGrowthSystem.BaseName(group.Name)==RivalGrowthSystem.BaseName(firm));
        var point=StreetOperations.GuardPoint;
        var approach=MatchdayStrategySystem.Instance?MatchdayStrategySystem.Instance.EscortPickup:point+Vector3.right*25;
        var squad=CreateSupporterGroup(BattleManager.instance,firm,source?.Color??new Color(.86f,.2f,.13f),
            MatchdayUnitRole.RivalSupporter,approach,4);
        SetGroupTask(squad,"REINFORCEMENTS",point,2f);
        squad.NextTaskAt=Time.time+40f;
    }

    static Vector3 MemberOffset(MatchdayGroupState group,int memberIndex)=>group.Role==MatchdayUnitRole.Police
        ?new Vector3((memberIndex-4.5f)*1.65f,0,0):new Vector3((memberIndex%5-2)*1.7f,0,memberIndex/5*1.7f);

    // Created on first use: NavMeshPath cannot be built in a static/field initializer.
    static UnityEngine.AI.NavMeshPath recordPath;
    /// <summary>Moves an off-screen record along the street route to its own place in the group.</summary>
    static Vector3 AdvanceRecord(MemberState slot,Vector3 goal,float step)
    {
        if(slot.Route==null||(slot.RouteGoal-goal).sqrMagnitude>4f)
        {
            slot.RouteGoal=goal;slot.Leg=1;slot.Route=null;
            var from=Sample(slot.Position);var to=Sample(goal);
            recordPath??=new UnityEngine.AI.NavMeshPath();
            if(UnityEngine.AI.NavMesh.CalculatePath(from,to,UnityEngine.AI.NavMesh.AllAreas,recordPath)&&recordPath.status!=UnityEngine.AI.NavMeshPathStatus.PathInvalid)
                slot.Route=recordPath.corners;
            if(slot.Route==null||slot.Route.Length<2)slot.Route=new[]{from,to};
            slot.Position=from;
        }
        var at=slot.Position;
        while(step>0f&&slot.Leg<slot.Route.Length)
        {
            var corner=slot.Route[slot.Leg];float gap=Vector3.Distance(at,corner);
            if(gap>step){at=Vector3.MoveTowards(at,corner,step);break;}
            at=corner;step-=gap;slot.Leg++;
        }
        return at;
    }

    static Vector3 Sample(Vector3 guess)
    {
        if (UnityEngine.AI.NavMesh.SamplePosition(guess, out var hit, 14f, UnityEngine.AI.NavMesh.AllAreas))
            return HooliganManager.NewCity.NavIntegrity.StreetSide(hit.position);   // never into a closed back yard
        return guess;
    }

    void SpawnRivalFans()
    {
        // Named groups already represent every rival; no anonymous duplicate crowd.
        rivalFansSpawned=true;
    }

    void LegacySpawnRivalFans()
    {
        if(rivalFansSpawned)return;rivalFansSpawned=true;
        var spawner=FindFirstObjectByType<PedestrianSpawner>();if(!spawner||!spawner.IsInitialized)return;
        for(int i=0;i<3;i++)
        {
            float angle=Mathf.PI*2f*i/3f;Vector3 pos=stadiumCenter+new Vector3(Mathf.Cos(angle)*30f,0,Mathf.Sin(angle)*30f);
            var fan=spawner.SpawnActivityPedestrian(pos,5f,transform,"RIVAL FANS",true);
            if(!fan)continue;rivalFans.Add(fan);
            ZoneVolumeFactory.Create(fan.transform,new Color(1f,.15f,.12f,1f),2.2f);
            var label=ZoneLabelUtil.Create(fan.transform,"RIVAL FAN",3.8f,5.6f);
        }
    }

    void SpawnPolicePresence(int count)
    {
        // Patrol groups are data-driven; never spawn empty rings as police stand-ins.
        if(GameManager.Data!=null)GameManager.Data.MatchdayPolicePresence=count;
    }

    static Color ReadClubColor(string html, Color fallback)
    {
        return !string.IsNullOrWhiteSpace(html) && ColorUtility.TryParseHtmlString(html, out Color parsed) ? parsed : fallback;
    }

    static void RemoveCollider(GameObject go)
    {
        var collider = go.GetComponent<Collider>();
        if (collider) Destroy(collider);
    }

    static void Paint(GameObject go, Color color)
    {
        var renderer = go.GetComponent<Renderer>();
        if (!renderer) return;
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (shader) renderer.material = new Material(shader) { color = color };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}

/// <summary>Keeps a matchday group walking its own pocket until a fight starts.</summary>
public sealed class MatchdayMarch : MonoBehaviour
{
    public Vector3 Pocket;
    public float Radius = 5f;
    public string CurrentTask { get; private set; }
    UnityEngine.AI.NavMeshAgent nav;
    bool conflictActive;
    float nextDestinationAt;

    public void Bind(Vector3 pocket, float radius, string task = "MOVING AS GROUP")
    {
        Pocket = pocket;
        Radius = radius;
        CurrentTask = task;
        conflictActive=false;
        nextDestinationAt = 0f;
        if(nav&&nav.enabled&&nav.isOnNavMesh)
        {
            nav.ResetPath();
            if(UnityEngine.AI.NavMesh.SamplePosition(pocket,out var hit,4f,UnityEngine.AI.NavMesh.AllAreas))nav.SetDestination(hit.position);
        }
    }

    public void SetConflictActive(bool active)
    {
        conflictActive = active;
    }

    void Awake()
    {
        nav = GetComponent<UnityEngine.AI.NavMeshAgent>();
        if(!GetComponent<SupporterGestureAnimation>())gameObject.AddComponent<SupporterGestureAnimation>();
    }

    void Update()
    {
        var body = GetComponent<EnemyController>();
        if (!body || !body.IsAmbientMatchdayUnit || !body.IsAlive || body.isHostile || conflictActive) return;
        if (!nav || !nav.enabled || !nav.isOnNavMesh) return;
        if (Time.time < nextDestinationAt) return;
        if (nav.pathPending || (nav.hasPath && nav.remainingDistance > 0.8f)) return;
        nextDestinationAt = Time.time + Random.Range(1.2f, 3.2f);
        Vector2 ring = Random.insideUnitCircle * Radius;
        Vector3 guess = Pocket + new Vector3(ring.x, 0f, ring.y);
        if (UnityEngine.AI.NavMesh.SamplePosition(guess, out var hit, 6f, UnityEngine.AI.NavMesh.AllAreas))
            nav.SetDestination(HooliganManager.NewCity.NavIntegrity.StreetSide(hit.position));
    }
}

/// <summary>World-space circle and live task title for one matchday group.</summary>
public sealed class MatchdayGroupMarker : MonoBehaviour
{
    void OnEnable(){SceneRegistry<MatchdayGroupMarker>.Add(this);}
    void OnDisable(){SceneRegistry<MatchdayGroupMarker>.Remove(this);}
    public string GroupName { get; private set; }
    public Color GroupColor { get; private set; }
    public MatchdayUnitRole Role { get; private set; }
    public string CurrentTask { get; private set; }
    public float Radius { get; private set; }

    readonly List<EnemyController> members = new List<EnemyController>();
    TextMeshPro label;
    LineRenderer ring;

    public void Setup(string groupName, Color color, MatchdayUnitRole role, float radius)
    {
        GroupName = string.IsNullOrWhiteSpace(groupName) ? "SUPPORTERS" : groupName;
        GroupColor = color;
        Role = role;
        Radius = radius;
        CurrentTask = role == MatchdayUnitRole.Police ? "FOOT PATROL" : "ARRIVING IN GROUPS";
        // Clothing identifies supporters; selection rings belong to selected player crew only.
        label = ZoneLabelUtil.Create(transform, LabelText(), 3.4f, 4f);
        label.name = "MatchdayGroupTitle";
        label.color = Color.Lerp(color, Color.white, .28f);
        label.GetComponent<ZoneLabelBillboard>().ForceWhite=false;
        MiniMapIconFactory.Register(transform,
            role == MatchdayUnitRole.Police ? MiniMapIconFactory.Kind.Police : MiniMapIconFactory.Kind.Gang,
            GroupName);
    }

    public void Bind(IEnumerable<EnemyController> source)
    {
        members.Clear();
        if (source != null) members.AddRange(source.Where(x => x));
    }

    public void SetTask(string task)
    {
        CurrentTask = string.IsNullOrWhiteSpace(task) ? "MOVING" : task;
        if (label) label.text = LabelText();
    }

    string LabelText() => GroupName.ToUpperInvariant();

    void LateUpdate()
    {
        Vector3 center = Vector3.zero;
        int alive = 0;
        foreach (var member in members)
        {
            if (!member || !member.IsAlive) continue;
            center += member.transform.position;
            alive++;
        }
        if (alive > 0) transform.position = Vector3.Lerp(transform.position, center / alive, 1f - Mathf.Exp(-6f * Time.deltaTime));
        if (label) label.gameObject.SetActive(alive > 0);
        if (ring) ring.enabled=alive>0;
    }
}
