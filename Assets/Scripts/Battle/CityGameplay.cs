using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using TMPro;

public sealed class CityGameplay : MonoBehaviour
{
    public static CityGameplay Instance { get; private set; }
    public static bool HomeMode = true;
    public Vector3 Home => BattleManager.instance.playerSpawnRoot.position;
    public string[] LocationNames { get; private set; } = System.Array.Empty<string>();
    public Vector3[] Locations { get; private set; }
    public Vector3 StadiumEntrance { get; private set; }
    bool stadiumEntranceConnected;
    RectTransform frame;
    GameObject cameraPanel, districtPanel;
    TextMeshProUGUI status;
    bool defending;
    public bool IsDefendingHome => defending;
    public string HomeDefenceStatus => !defending ? "" :
        $"HQ {Mathf.CeilToInt(homeIntegrity)}% · {intruders.Count(e=>e&&e.IsAlive)} rivals · {Mathf.CeilToInt(defenceTime)}s";
    float defenceTime;
    int initialRivals;
    float homeIntegrity;
    EnemyController[] intruders=System.Array.Empty<EnemyController>();
    public enum FeedSignal { Log, Success, Warning, Alert }
    readonly System.Collections.Generic.Queue<string> eventFeed=new System.Collections.Generic.Queue<string>();
    public string EventText=>string.Join("\n\n",eventFeed.Reverse());
    public FeedSignal ActiveSignal { get; private set; } = FeedSignal.Log;
    public float SignalUntil { get; private set; }
    public string SignalBanner => ActiveSignal == FeedSignal.Alert ? "!!!!  ALERT  !!!!" : ActiveSignal == FeedSignal.Warning ? "!!!!  WARNING  !!!!" : "MONITORING";
    public void PostEvent(string message)
    {
        if(string.IsNullOrWhiteSpace(message))return;
        CityNewsFeed.Post(message,CityNewsFeed.ClassifyChannel(message));
        if(status)status.text=message;
        var signal = Classify(message);
        if (signal == FeedSignal.Alert || signal == FeedSignal.Warning)
        {
            ActiveSignal = signal;
            SignalUntil = Time.unscaledTime + 9f;
        }
        else if (signal == FeedSignal.Success)
        {
            ActiveSignal = FeedSignal.Success;
            SignalUntil = 0f;
        }
        int clock = (int)Time.timeSinceLevelLoad;
        string stamp = $"{clock / 60:00}:{clock % 60:00}";
        string color = signal == FeedSignal.Alert ? "#FF3B30" : signal == FeedSignal.Warning ? "#F5C518" : signal == FeedSignal.Success ? "#3DDC97" : "#E7EEF2";
        string tag = signal == FeedSignal.Alert ? "ALERT" : signal == FeedSignal.Warning ? "WARN" : signal == FeedSignal.Success ? "OK" : "LOG";
        eventFeed.Enqueue($"<color=#8AA0A8>{stamp}</color>  <color={color}>{tag}  {message}</color>");
        while(eventFeed.Count>8)eventFeed.Dequeue();
    }

    static FeedSignal Classify(string message)
    {
        string m = message.ToUpperInvariant();
        if (Has(m, "BEATEN", "PAID OFF", "SEPARATED", "DEFENDED")) return FeedSignal.Success;
        if (Has(m, "ARREST", "POLICE", "FLASHPOINT", "CLASH", "INTRUSION", "FAILED", "HEAT", "WASTED", "EMERGENCY", "SEARCHING", "RIVAL FAN"))
            return FeedSignal.Alert;
        if (Has(m, "COMPLETE", "SECURED", "JOINED", "TOUGHER", "RECOVERY", "QUEUED", "RESTORED", "INCOME", "HEALTHY"))
            return FeedSignal.Success;
        if (Has(m, "NEED", "INSUFFICIENT", "SELECT", "BLOCK", "CANCEL", "FULL", "WARNING", "RISING", "WATCH", "CHOOSE", "EXPAND", "TAX", "CLOSER"))
            return FeedSignal.Warning;
        return FeedSignal.Log;
    }

    static bool Has(string message, params string[] keys)
    {
        for (int i = 0; i < keys.Length; i++)
            if (message.Contains(keys[i])) return true;
        return false;
    }
    public static void EnsureExists() { if (!Instance) BattleManager.instance.gameObject.AddComponent<CityGameplay>(); }
    void Awake() { Instance=this;CityNewsFeed.Ensure(); }
    void OnDestroy() { if(Instance==this)Instance=null; }
    IEnumerator Start()
    {
        while(!BattleManager.instance.playerSpawnRoot)yield return null;
        yield return null; // Let scene navigation and camera initialization finish before choosing service approaches.
        Physics.SyncTransforms();
        ConfigureLocations();
        ResolveLandmarkLocations();
        ClearRailDistrictTrees();
        // 24 Dec: one piece per frame behind the loading bar (all of this in one frame was a 1.1 s freeze)
        for(int i=0;i<Locations.Length;i++)
        {
            if(i!=5||!stadiumEntranceConnected)Locations[i]=ReachableApproach(Home,Locations[i]);
            var marker=new GameObject(LocationNames[i]); marker.transform.position=Locations[i];
            MiniMapIconFactory.Register(marker.transform,MiniMapIconFactory.Kind.Turf,LocationNames[i]);
            ZoneLabelUtil.Create(marker.transform,LocationNames[i],3.6f,6.8f);
            if(!(HomeMode&&i==5))marker.AddComponent<CityLocationLabel>().LocationIndex=i;
            else if(marker.transform.Find("ZoneLabel"))marker.transform.Find("ZoneLabel").gameObject.SetActive(false);
            BuildLocationMarker(marker.transform,i);
            yield return null;
        }
        yield return null;
        AlignControlPointsToLandmarks();
        if(HomeMode && Locations.Length>5)
        {
            StadiumMatchdayActivity.Ensure(Locations[5]);
        yield return null;
            CitySocialActivity.EnsurePub(Locations[1]);
        yield return null;
            CityLifeActivity.Ensure("SHOPS",Locations[2],2);
        yield return null;
            CityLifeActivity.Ensure("GYM",Locations[3],2);
        yield return null;
            CityLifeActivity.Ensure("HOSPITAL",Locations[4],2);
        yield return null;
            CityLifeActivity.Ensure("CHURCH",Locations[6],2);
        yield return null;
            CityLifeActivity.Ensure("STATION",Locations[7],2);
        yield return null;
            CityLifeActivity.Ensure("DOLPHINARIUM",Locations[8],2);
        yield return null;
            if(!NewCityHooligan.Active){   // WP9: no old-city landmark buildings in A1
            CityLifeActivity.Ensure("BARBER",CityLandmarks.Barber(Locations[2]+new Vector3(-14f,0f,10f)).Point,2);
        yield return null;
            CityLifeActivity.Ensure("FIRE STATION",CityLandmarks.FireStation(Locations[7]+new Vector3(16f,0f,-12f)).Point,2);
        yield return null;
            CityLifeActivity.Ensure("SCHOOL",CityLandmarks.School(Locations[6]+new Vector3(18f,0f,8f)).Point,2);
        yield return null;
            }
            CityLifeActivity.Ensure("STADIUM APPROACH",Locations[5]+new Vector3(0,0,-16),3);
        yield return null;
        }
        else if(!HomeMode && Locations.Length>0)
        {
            CitySocialActivity.EnsureArrival(Locations[0],LocationNames[0]);
        yield return null;
            CitySocialActivity.EnsurePub(Locations[1]);
        yield return null;
            CityLifeActivity.Ensure(LocationNames[2],Locations[2],2);
        yield return null;
            CityLifeActivity.Ensure(LocationNames[3],Locations[3],2);
        yield return null;
            CityLifeActivity.Ensure(LocationNames[4],Locations[4],2);
        yield return null;
            CityLifeActivity.Ensure(LocationNames[6],Locations[6],2);
        yield return null;
            CityLifeActivity.Ensure(LocationNames[7],Locations[7],2);
        yield return null;
            CityLifeActivity.Ensure(LocationNames[8],Locations[8],2);
        yield return null;
            CityLifeActivity.Ensure("AWAY STAND",Locations[5]+new Vector3(-8,0,-8),3);
        yield return null;
        }
        bool freshJobs=!CityOperationsSystem.Instance;var operations=CityOperationsSystem.Ensure(this);if(freshJobs)yield return operations.CreateNodes(this);
        yield return null;
        if(!HomeMode&&!GetComponent<AwayExtractionSystem>())gameObject.AddComponent<AwayExtractionSystem>();
        if(!GetComponent<CrewWorldLabels>())gameObject.AddComponent<CrewWorldLabels>();
        CityActionSystem.Ensure(this);
        yield return null;
        if(!GetComponent<CityDevelopmentSystem>())gameObject.AddComponent<CityDevelopmentSystem>();
        yield return null;
        CityActivityStreaming.Ensure();
        yield return null;
        if (!NewCityHooligan.Active && !GetComponent<RtsBuildingVisibility>()) gameObject.AddComponent<RtsBuildingVisibility>();   // WP9: it would hide whole 64 m merged cells in the new city
        if (!GetComponent<CityTrainSchedule>()) gameObject.AddComponent<CityTrainSchedule>();
        if (!GetComponent<LivingRivalDirector>()) gameObject.AddComponent<LivingRivalDirector>();
        if (!GetComponent<ConciseCityButtons>()) gameObject.AddComponent<ConciseCityButtons>();
        while(!FindFirstObjectByType<LandscapeBattleHUD>())yield return null;
        frame=FindFirstObjectByType<LandscapeBattleHUD>().frame;
        NpcConversationUI.Ensure(frame);
        yield return null;
        PedestrianActionHud.Ensure(frame);
        yield return null;
        HideLegacyCameraControls();
        BuildCompactCameraControls();
        LandscapeUI.Button("CityDistrict",frame,HomeMode?"HOME":"AWAY",560,18,100,36).onClick.AddListener(()=>
        {
            if(HomeMode)
            {
                CameraPanTouchOnly.Instance?.FocusOn(Home);
            }
            else ToggleDestinations();
        });
        status=null;
        BuildCameraPanel(); BuildDistrictPanel();
        yield return null;
        gameObject.AddComponent<CityMissionHUD>().Build(frame);
        yield return null;
        operations.AttachHud(frame);
        yield return null;
        if(HomeMode&&!PoliceCityMode.Active&&!GetComponent<HomeTerritorySystem>())gameObject.AddComponent<HomeTerritorySystem>();
        yield return null;
        if(!PoliceCityMode.Active)gameObject.AddComponent<ModernCityHud>().Initialize(frame,GetComponent<CityMissionHUD>());
        yield return null;
        PostEvent(HomeMode ? "The crew is at Home Territory." : "The crew has arrived for the away trip.");
        while(BattleManager.instance.PlayerAgents.Count==0)yield return null;
        if(HomeMode&&!PoliceCityMode.Active)CheckCampaignCompletion(false);
        CameraPanTouchOnly.Instance?.CenterOnSelection();
        float wait=8f;
        while(wait>0f&&FindObjectsByType<GangArea>(FindObjectsSortMode.None).Length==0)
        {
            wait-=Time.deltaTime;
            yield return null;
        }
        yield return null;
        CityZoneClearance.Resolve();
        PlaceRecruitButton();
        PlaceRecoveryWard();
    }

    void PlaceRecruitButton()
    {
        foreach (var old in FindObjectsByType<RecruitArea>(FindObjectsSortMode.None))
            if (old) Destroy(old.gameObject);
        Vector3 point = ReachableApproach(Home, Home + new Vector3(12f, 0f, 8f));
        var marker = new GameObject("RECRUITMENT");
        marker.transform.position = point;
        marker.AddComponent<RecruitmentPin>().Point = point;
    }

    void PlaceRecoveryWard()
    {
        if (Locations == null || Locations.Length < 5) return;
        Vector3 hospital = Locations[4];
        Vector3 point = ReachableApproach(Home, hospital + new Vector3(16f, 0f, 10f));
        if (Vector3.Distance(point, hospital) < 8f)
            point = ReachableApproach(Home, hospital + new Vector3(-16f, 0f, 8f));
        var marker = new GameObject("RECOVERY WARD");
        marker.transform.position = point;
        marker.AddComponent<RecoveryWardPin>().Point = point;
        if (!GetComponent<SquadBoard>()) gameObject.AddComponent<SquadBoard>();
    }

    void HideLegacyCameraControls()
    {
        foreach(var name in new[]{"CenterCamera","CenterCameraButton","CameraZoomInButton","CameraZoomOutButton","CameraRotateButton"})
        {
            var t=FindHudChild(name);
            if(t)t.gameObject.SetActive(false);
        }
    }

    Transform FindHudChild(string name)
    {
        if(!frame)return null;
        foreach(var t in frame.GetComponentsInChildren<Transform>(true))
            if(t.name==name)return t;
        return null;
    }

    void BuildCompactCameraControls()
    {
        // Stacked under the minimap (bottom-right), matching map width with real padding.
        var camera = CameraTextButton("CameraSetup", "CAMERA", 24f, 796f, 130f, 44f);
        camera.onClick.AddListener(() => cameraPanel.SetActive(!cameraPanel.activeSelf));

        var recenter = CameraTextButton("RecenterCamera", "RECENTRE", 162f, 796f, 130f, 44f);
        recenter.onClick.AddListener(() => CameraPanTouchOnly.Instance?.CenterOnSelection());
    }

    Button CameraTextButton(string name, string label, float right, float bottom, float w, float h)
    {
        var button = LandscapeUI.Button(name, frame, label, 0, 0, w, h, "dark");
        button.gameObject.name = name;
        var rt = button.transform as RectTransform;
        if (rt)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(right, -bottom);
            rt.sizeDelta = new Vector2(w, h);
        }
        var text = button.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
        if (text)
        {
            text.fontSize = 17;
            text.fontSizeMin = 14;
            text.fontSizeMax = 17;
            text.enableAutoSizing = false;
            text.color = LandscapeUI.White;
            text.fontStyle = FontStyles.Bold;
            text.overflowMode = TextOverflowModes.Overflow;
        }
        var image = button.targetGraphic as Image;
        if (image)
        {
            image.color = new Color(.045f, .075f, .095f, .96f);
            var outline = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.45f, .65f, .72f, .70f);
            outline.effectDistance = new Vector2(1, -1);
        }
        return button;
    }

    void ConfigureLocations()
    {
        if (NewCityHooligan.Active && NewCityHooligan.Fill(out var ncNames, out var ncLocs)) { LocationNames = ncNames; Locations = ncLocs; return; }   // WP9: A1 CityPoints
        if (HomeMode)
        {
            LocationNames = new [] {"HEADQUARTERS","LOCAL PUB","RECRUITMENT","TRAINING","RECOVERY","STADIUM","CENTRAL PARK","RAIL DISTRICT","WATERFRONT"};
            Locations = new [] { Home, Home+new Vector3(-30,0,-30), Home+new Vector3(30,0,0),
                Home+new Vector3(0,0,30), Home+new Vector3(-15,0,0),new Vector3(97,0,-285),
                new Vector3(187.5f,0,75),new Vector3(165,0,-180),new Vector3(120,0,225) };
            return;
        }

        string dest = GameManager.Data?.LastSelectedDestination ?? "East Docks";
        if (dest == "North End")
        {
            LocationNames = new [] {"COACH DROP-OFF","NORTH END PUB","MARKET CUT","ESTATE COURT","RAIL ARCHES","AWAY STAND","BUS ROUTE","SOCIAL CLUB","BACK STREETS"};
            Locations = new [] { Home, new Vector3(82,0,104), new Vector3(44,0,116), new Vector3(112,0,136), new Vector3(64,0,162), new Vector3(98,0,28), new Vector3(28,0,60), new Vector3(136,0,88), new Vector3(34,0,154) };
            return;
        }
        if (dest == "Riverside")
        {
            LocationNames = new [] {"RIVER ARRIVAL","RIVERSIDE PUB","PROMENADE","BOATYARD","PARK GATES","BRIDGE ROUTE","WATERFRONT","STATION WALK","SOUTH ALLEY"};
            Locations = new [] { Home, new Vector3(150,0,198), new Vector3(122,0,228), new Vector3(188,0,216), new Vector3(186,0,74), new Vector3(146,0,154), new Vector3(120,0,225), new Vector3(165,0,-180), new Vector3(96,0,184) };
            return;
        }
        if (dest == "Old Town")
        {
            LocationNames = new [] {"OLD TOWN GATE","CROWN PUB","CATHEDRAL LANE","BACK MARKET","TOWN SQUARE","OLD STAND","SIDE STREET","RIVAL LOCAL","ESCAPE ROUTE"};
            Locations = new [] { Home, new Vector3(-86,0,128), new Vector3(-124,0,154), new Vector3(-54,0,104), new Vector3(-112,0,78), new Vector3(-160,0,34), new Vector3(-44,0,148), new Vector3(-136,0,116), new Vector3(-72,0,54) };
            return;
        }

        LocationNames = new [] {"DOCK ARRIVAL","EAST DOCKS PUB","WAREHOUSE ROW","FERRY ROAD","CONTAINER YARD","AWAY STAND","CANAL BRIDGE","LOCK GATES","SERVICE LANE"};
        Locations = new [] { Home, new Vector3(244,0,-82), new Vector3(270,0,-56), new Vector3(218,0,-118), new Vector3(286,0,-132), new Vector3(196,0,-188), new Vector3(250,0,-32), new Vector3(304,0,-84), new Vector3(216,0,-52) };
    }
    void ResolveLandmarkLocations()
    {
        if(Locations==null||Locations.Length<=5||NewCityHooligan.Active)return;   // WP9: new-city points are final
        var stadium=FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .FirstOrDefault(t=>t&&string.Equals(t.name,"stadium_001",System.StringComparison.OrdinalIgnoreCase));
        if(stadium)
        {
            var renderers=stadium.GetComponentsInChildren<Renderer>(true);
            var bounds=renderers.Length>0?renderers[0].bounds:new Bounds(stadium.position,new Vector3(40,4,40));
            foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            var apron=new Vector3(bounds.center.x,Locations[5].y,bounds.max.z+10);
            StadiumEntrance=apron;
            var path=new NavMeshPath();
            float bestPhysical=float.MaxValue,bestConnected=float.MaxValue;
            Vector3 connected=Locations[5];
            // The north apron is the stadium entrance. Sample the adjacent pavements
            // as well as the radial fallback used by the original district binding.
            for(int ring=0;ring<=7;ring++)
            for(int direction=0;direction<(ring==0?1:16);direction++)
            {
                float angle=direction*Mathf.PI/8;
                var requested=apron+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*ring*7;
                if(!NavMesh.SamplePosition(requested,out var hit,5,NavMesh.AllAreas)||Mathf.Abs(hit.position.y-apron.y)>2)continue;
                if(hit.position.x>bounds.min.x-3&&hit.position.x<bounds.max.x+3&&
                    hit.position.z>bounds.min.z-3&&hit.position.z<bounds.max.z+3)continue;
                float distance=(hit.position-apron).sqrMagnitude;
                if(distance<bestPhysical){bestPhysical=distance;StadiumEntrance=hit.position;}
                if(distance>=bestConnected||!NavMesh.CalculatePath(Home,hit.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                if(!NavMesh.CalculatePath(hit.position,Home,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                bestConnected=distance;
                connected=hit.position;
            }
            stadiumEntranceConnected=bestConnected<float.MaxValue;
            if(stadiumEntranceConnected)Locations[5]=connected;
            LocationNames[5]=HomeMode?"CITY STADIUM":"STADIUM AWAY END";
            Debug.Log($"[CityGameplay] Stadium entrance {StadiumEntrance}, connected approach {connected}, local route {stadiumEntranceConnected}.");
        }
        else StadiumEntrance=Locations[5];
        BindDistrictBuildings();
    }

    void BindDistrictBuildings()
    {
        if(Locations==null||Locations.Length<9)return;
        Snap(1,CityLandmarks.Pub(Locations[1]),HomeMode?"LOCAL PUB":LocationNames[1]);
        Snap(2,CityLandmarks.Mall(Locations[2]),HomeMode?"SHOPS":LocationNames[2]);
        Snap(3,CityLandmarks.Gym(Locations[3]),HomeMode?"GYM":LocationNames[3]);
        Snap(4,CityLandmarks.Hospital(Locations[4]),HomeMode?"HOSPITAL":LocationNames[4]);
        Snap(6,CityLandmarks.Church(Locations[6]),HomeMode?"CHURCH":LocationNames[6]);
        Snap(7,CityLandmarks.Station(Locations[7]),HomeMode?"STATION":LocationNames[7]);
        Snap(8,CityLandmarks.Dolphinarium(Locations[8]),HomeMode?"DOLPHINARIUM":LocationNames[8]);
    }

    void Snap(int index,CityLandmarks.Spot spot,string name)
    {
        if(index<0||index>=Locations.Length)return;
        // Authored landmark pivots are often inside a building or on a detached
        // decorative NavMesh island. Always expose the nearest point the crew
        // can actually reach from headquarters.
        Locations[index]=ReachableApproach(Home,CityLandmarks.ClearNearby(spot.Point));
        var clear=CityLandmarks.ClearNearby(Locations[index]);
        var path=new UnityEngine.AI.NavMeshPath();
        if(UnityEngine.AI.NavMesh.CalculatePath(Home,clear,UnityEngine.AI.NavMesh.AllAreas,path)&&path.status==UnityEngine.AI.NavMeshPathStatus.PathComplete)Locations[index]=clear;
        if(!string.IsNullOrEmpty(name))LocationNames[index]=name;
    }

    void ClearRailDistrictTrees()
    {
        if(!HomeMode||NewCityHooligan.Active||Locations==null||Locations.Length<=7)return;
        Vector3 rail=Locations[7];int removed=0;
        foreach(var candidate in FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            if(!candidate||candidate.parent==null||!candidate.name.ToLowerInvariant().Contains("tree"))continue;
            Vector3 delta=candidate.position-rail;delta.y=0;
            if(delta.sqrMagnitude>58f*58f)continue;
            candidate.gameObject.SetActive(false);removed++;
        }
        if(removed>0)Debug.Log($"[CityGameplay] Cleared {removed} tree objects around Rail District for tactical visibility.");
    }
    void AlignControlPointsToLandmarks()
    {
        var points=FindObjectsByType<TerritoryControlPoint>(FindObjectsSortMode.None);
        Vector3[] offsets={new Vector3(16f,0,-10f),new Vector3(14f,0,12f),new Vector3(-16f,0,10f)};
        int placed=0;
        foreach(var point in points)
        {
            if(!point)continue;
            int index=LocationIndexFor(point.zoneName);if(index<0)continue;
            Vector3 offset=offsets[placed%offsets.Length];
            Vector3 target=ReachableApproach(Home,Locations[index]+offset);
            point.transform.position=target;
            placed++;
            float holdRadius=point.detectionRadius;
            foreach(var gang in FindObjectsByType<GangArea>(FindObjectsSortMode.None))
            {
                if(!gang)continue;
                float need=holdRadius+gang.Radius+CityZoneClearance.Gap;
                Vector3 delta=gang.transform.position-target;delta.y=0f;
                if(delta.sqrMagnitude>=need*need)continue;
                Vector3 dir=delta.sqrMagnitude<.01f?Vector3.right:delta.normalized;
                Vector3 clear=target+dir*need;
                if(NavMesh.SamplePosition(clear,out var hit,16f,NavMesh.AllAreas))clear=hit.position;
                Vector3 old=gang.transform.position;
                gang.transform.position=clear;
                var guards=BattleManager.instance?.EnemyAgents
                    .Where(e=>e&&e.IsAlive&&e.firmName==gang.GangName).ToArray();
                if(guards==null)continue;
                Vector3 shift=clear-old;shift.y=0f;
                for(int i=0;i<guards.Length;i++)
                {
                    Vector3 desired=guards[i].transform.position+shift;
                    if(NavMesh.SamplePosition(desired,out var memberHit,8f,NavMesh.AllAreas))desired=memberHit.position;
                    var nav=guards[i].GetComponent<NavMeshAgent>();if(nav&&nav.enabled&&nav.isOnNavMesh)nav.Warp(desired);else guards[i].transform.position=desired;
                    guards[i].SetGangCenter(clear);
                }
            }
        }
        CityZoneClearance.Resolve();
        BattleManager.instance?.FillEmptyTurfs();
    }

    int LocationIndexFor(string zone)
    {
        string value=(zone??string.Empty).ToLowerInvariant();
        if(value.Contains("stadium")||value.Contains("stand"))return 5;
        if(value.Contains("pub"))return 1;
        if(value.Contains("training"))return 3;
        for(int i=0;i<LocationNames.Length;i++)
        {
            string location=LocationNames[i].ToLowerInvariant();
            if(location.Contains(value)||value.Contains(location))return i;
            string first=value.Split(' ').FirstOrDefault();if(!string.IsNullOrEmpty(first)&&location.Contains(first))return i;
        }
        return -1;
    }
    public static Vector3 ReachableApproach(Vector3 origin,Vector3 destination)
    {
        var path=new NavMeshPath();
        var returnPath=new NavMeshPath();
        var crew=BattleManager.instance?BattleManager.instance.PlayerAgents.FirstOrDefault(a=>a&&a.IsAlive):null;
        var agent=crew?crew.GetComponent<NavMeshAgent>():null;
        var filter=new NavMeshQueryFilter{agentTypeID=agent?agent.agentTypeID:0,areaMask=agent?agent.areaMask:NavMesh.AllAreas};
        Vector3 best=origin;
        float bestDistance=(destination-origin).sqrMagnitude;
        bool found=false;
        for(int ring=0;ring<=48;ring++)
        for(int direction=0;direction<(ring==0?1:24);direction++)
        {
            float angle=direction*Mathf.PI*2f/24f;
            var candidate=destination+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*ring*14f;
            if(NavMesh.SamplePosition(candidate,out var hit,8f,filter) &&
                CityActivityStreaming.TryStreetPoint(hit.position,out _,.5f) &&
                NavMesh.CalculatePath(origin,hit.position,filter,path) && path.status==NavMeshPathStatus.PathComplete &&
                NavMesh.CalculatePath(hit.position,origin,filter,returnPath) && returnPath.status==NavMeshPathStatus.PathComplete)
            {
                float distance=(hit.position-destination).sqrMagnitude;
                if(distance<bestDistance){bestDistance=distance;best=hit.position;found=true;}
                // The first reachable ring is already the closest practical
                // street band; finish it, then return without scanning the city.
                if(ring==0)return hit.position;
            }
            if(direction==(ring==0?0:23)&&found)return best;
        }
        Debug.LogWarning("No connected city approach near "+destination+"; using headquarters fallback.");
        return origin;
    }
    void BuildCameraPanel()
    {
        cameraPanel=LandscapeUI.Panel("CameraSettings",frame,970,300,350,500,true).gameObject;
        LandscapeUI.Text("Heading",cameraPanel.transform,"TACTICAL CAMERA",22,14,270,36,24,null,true);
        var tuning=GameplayTuning.Current;
        float fov=PlayerPrefs.GetFloat("CityCameraFov",tuning.cameraFov),
            height=PlayerPrefs.GetFloat("CityCameraHeight",tuning.explorationHeight),
            pitch=PlayerPrefs.GetFloat("CityCameraPitch",tuning.cameraPitch),
            yaw=PlayerPrefs.GetFloat("CityCameraYaw",CameraPanTouchOnly.CityDefaultYaw);
        SliderRow(cameraPanel.transform,"FIELD OF VIEW",65,40,85,fov,v=>{fov=v;Apply();});
        SliderRow(cameraPanel.transform,"HEIGHT",135,18,120,height,v=>{height=v;Apply();});
        SliderRow(cameraPanel.transform,"ANGLE",205,38,85,pitch,v=>{pitch=v;Apply();});
        SliderRow(cameraPanel.transform,"360 ROTATE",275,0,360,yaw,v=>{yaw=v;Apply();});
        LandscapeUI.Button("ResetCamera",cameraPanel.transform,"RESET",20,365,145,48).onClick.AddListener(()=>
        {
            var tune=GameplayTuning.Current;
            fov=tune.cameraFov; height=tune.explorationHeight; pitch=tune.cameraPitch; yaw=CameraPanTouchOnly.CityDefaultYaw;
            Apply();
            SetSlider("FIELD OF VIEW", fov);
            SetSlider("HEIGHT", height);
            SetSlider("ANGLE", pitch);
            SetSlider("360 ROTATE", yaw);
        });
        LandscapeUI.Button("Center",cameraPanel.transform,"RECENTRE",182,365,145,48).onClick.AddListener(()=>CameraPanTouchOnly.Instance?.CenterOnSelection());
        LandscapeUI.Button("Close",cameraPanel.transform,"DONE",20,425,307,48).onClick.AddListener(()=>{PlayerPrefs.Save();cameraPanel.SetActive(false);});
        cameraPanel.SetActive(false);
        void Apply()=>CameraPanTouchOnly.Instance?.ConfigureCity(fov,height,pitch,yaw);
        void SetSlider(string name,float value)
        {
            var slider=cameraPanel.transform.Find(name+" Slider")?.GetComponent<UnityEngine.UI.Slider>();
            if(slider)slider.value=value;
        }
    }
    public void CloseCityPanels(){if(cameraPanel)cameraPanel.SetActive(false);if(districtPanel)districtPanel.SetActive(false);}
    public void ToggleCameraSettings(){if(cameraPanel){bool open=!cameraPanel.activeSelf;CityUiSheets.Open(this,CloseCityPanels);cameraPanel.SetActive(open);}}
    public void ShowIntelReport()
    {
        var d=GameManager.Data;if(d==null)return;
        GamePopup.Instance.Show("DISTRICT INTELLIGENCE",
            $"Intel: {d.CityIntel}/10\nSupplies: {d.CitySupplies}\nTickets: {d.MatchTickets}\nSocial momentum: {d.SocialMomentum}\nTransport: {(d.TransportPrepared?"READY":"NOT PREPARED")}\nPolice heat: {d.PoliceHeat}/10\n\nScouting unlocks ticket, police and transport decisions. Use the mission plan to see what each resource enables.",
            new GamePopup.Option("OPEN OPERATIONS",LandscapeUI.Green,()=>CityOperationsSystem.Instance?.OpenBoard()),
            new GamePopup.Option("CLOSE",LandscapeUI.PanelColor,null));
    }
    static void SliderRow(Transform p,string name,float y,float min,float max,float value,UnityEngine.Events.UnityAction<float> changed)
    {
        var text=LandscapeUI.Text(name,p,name+"  "+value.ToString("0"),22,y,300,30,19);
        var rt=LandscapeUI.Rect(name+" Slider",p,26,y+37,294,25);
        var background=rt.gameObject.AddComponent<Image>();background.color=new Color(.18f,.21f,.23f);
        var slider=rt.gameObject.AddComponent<Slider>();slider.minValue=min;slider.maxValue=max;
        var handle=LandscapeUI.Image("Handle",rt,0,0,24,30,null,LandscapeUI.Green);
        slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;slider.value=value;
        slider.onValueChanged.AddListener(v=>{text.text=name+"  "+v.ToString("0");changed(v);});
    }
    void BuildDistrictPanel()
    {
        districtPanel=LandscapeUI.Panel("DistrictLocations",frame,280,170,430,570,true).gameObject;
        LandscapeUI.Text("Title",districtPanel.transform,HomeMode?"HOME DISTRICT":"AWAY DISTRICT",20,12,365,36,25,null,true);
        for(int i=0;i<LocationNames.Length;i++)
        {
            int location=i;
            LandscapeUI.Button("Location"+i,districtPanel.transform,LocationNames[i],20,58+i*49,390,44).onClick.AddListener(()=>SendSquadTo(location));
        }
        LandscapeUI.Button("CloseDistrict",districtPanel.transform,"CLOSE",20,510,390,44).onClick.AddListener(()=>districtPanel.SetActive(false));
        districtPanel.SetActive(false);
    }

    public void ToggleDestinations()
    {
        if(!districtPanel)return;
        bool open=!districtPanel.activeSelf;CityUiSheets.Open(this,CloseCityPanels);districtPanel.SetActive(open);
    }

    void SendSquadTo(int index)
    {
        if(districtPanel)districtPanel.SetActive(false);
        if(Locations==null||index<0||index>=Locations.Length)return;
        var selected=AgentSelectionManager.instance;
        if(selected==null||selected.SelectedAgents==null||selected.SelectedAgents.Count==0)
        {
            PostEvent("SELECT THE CREW FIRST");
            BattleUIController.instance?.ShowAlert("SELECT THE CREW FIRST",1.4f);
            return;
        }
        selected.CommandSelectedMoveTo(Locations[index]);
        CameraPanTouchOnly.Instance?.FocusOn(Locations[index]);
        PostEvent("MOVING TO "+LocationNames[index]);
    }

    void BuildLocationMarker(Transform marker,int index)
    {
        var color=index==0?new Color(.15f,.78f,1f,1f):
            HomeMode&&index<5?new Color(.20f,.90f,.48f,1f):new Color(1f,.72f,.12f,1f);
        ZoneVolumeFactory.Create(marker,color,index==0?4.2f:3.1f);
    }
    public void OpenLocation(int index)
    {
        if(Locations==null || index<0 || index>=Locations.Length)return;
        if(districtPanel)districtPanel.SetActive(false);
        if(HomeMode&&index==5&&StadiumMatchdayControl.Instance)
        {
            StadiumMatchdayControl.Instance.FocusAndOpen();
            return;
        }
        CameraPanTouchOnly.Instance?.FocusOn(Locations[index]);
        if(!HomeMode&&index==0){AwayExtractionSystem.Instance?.RequestExtraction();return;}
        if(HomeMode&&index==0&&ModernCityHud.Instance){ModernCityHud.Instance.OpenHome();return;}
        bool major=HomeMode && (index==0 || index==1 || index==3 || index==4);
        if(!major && index!=2)
        {
            var marker=GameObject.Find(LocationNames[index]);
            if(marker)
            {
                int place=index;
                WorldChoiceBar.Present(marker.transform,LocationNames[index],
                    ("MOVE",LandscapeUI.Green,()=>AgentSelectionManager.instance?.CommandSelectedMoveTo(Locations[place])));
                return;
            }
        }
        var options=new System.Collections.Generic.List<GamePopup.Option>();
        options.Add(new GamePopup.Option("MOVE SELECTED",LandscapeUI.Green,()=>AgentSelectionManager.instance?.CommandSelectedMoveTo(Locations[index])));
        if(HomeMode && index==0)
        {
            options.Add(new GamePopup.Option("RECRUIT", LandscapeUI.Green, () => OpenRecruitment(Locations[0], "HEADQUARTERS")));
            options.Add(new GamePopup.Option("TRAINING", LandscapeUI.Green, () => OpenLocation(3)));
            options.Add(new GamePopup.Option("RECOVERY", LandscapeUI.Green, () => GetComponent<SquadBoard>()?.ShowWard()));
            options.Add(new GamePopup.Option("MANAGE / AWAY TRIPS",LandscapeUI.PanelColor,()=>{BattleManager.instance.PersistBattleProgress();GameManager.LoadScene(GameManager.SCENE_DASHBOARD);}));
            options.Add(new GamePopup.Option("DEFEND HOME",LandscapeUI.Red,BeginDefence));
        }
        if(HomeMode && index==1)options.Add(new GamePopup.Option("RALLY CREW - 100",LandscapeUI.Green,()=>Service(index,100)));
        if(HomeMode && index==2)
        {
            OpenRecruitment(Locations[index],LocationNames[index]);
            return;
        }
        if(HomeMode && index==3)options.Add(new GamePopup.Option("TRAIN SQUAD - 300",LandscapeUI.Green,()=>Service(index,300)));
        if(HomeMode && index==4)options.Add(new GamePopup.Option("RECOVERY WARD",LandscapeUI.Green,()=>GetComponent<SquadBoard>()?.ShowWard()));
        options.Add(new GamePopup.Option("CLOSE",LandscapeUI.PanelColor,null));
        string description=HomeMode
            ? index==0?"Prepare the firm, organize the crew and protect your headquarters.":index<5?"Services are available to your crew here.":"Send a group to guard the stadium approach on Matchday."
            : index==5?"Scout the stadium approach before engaging rival firms.":"Choose your route through the district and keep a way back to ARRIVAL.";
        GamePopup.Instance.Show(LocationNames[index],description,options.ToArray());
    }
    void Service(int index,int cost)
    {
        var bm=BattleManager.instance;var d=GameManager.Data;
        if(d==null)return;
        var nearby=bm.PlayerAgents.Where(a=>a&&a.IsAlive&&Vector3.Distance(a.transform.position,Locations[index])<16).ToArray();
        if(nearby.Length==0 && index!=4){PostEvent("MOVE YOUR SQUAD TO "+LocationNames[index]);return;}
        if(d.Money<cost){PostEvent("INSUFFICIENT FUNDS");return;}
        if(index==2 && bm.PlayerAgents.Count(a=>a&&a.IsAlive)>=bm.maxPlayerAgents){PostEvent("SQUAD FULL");return;}
        if(index==3 && d.HomeTrainingLevel>=5){PostEvent("TRAINING COMPLETE");return;}
        if(index==4)
        {
            bm.PersistBattleProgress();
            // Keep the persisted roster authoritative even if it was reloaded while the city scene stayed alive.
            foreach(var live in bm.PlayerAgents.Where(a=>a&&a.Data!=null))
            {
                var saved=d.RecruitedAgents?.FirstOrDefault(a=>a!=null&&a.AgentId==live.Data.AgentId);
                if(saved!=null)saved.CurrentHp=live.CurrentHp;
            }
        }
        if(index==4 && (d.RecruitedAgents==null || d.RecruitedAgents.All(a=>a==null || a.CurrentHp>=a.MaxHp))){PostEvent("SQUAD ALREADY HEALTHY");return;}
        if(index==4)
        {
            var injured=d.RecruitedAgents.Where(a=>a!=null && a.CurrentHp<a.MaxHp).ToArray();
            int total=injured.Length*cost;
            if(d.Money<total){PostEvent("INSUFFICIENT FUNDS");return;}
            if (!SquadCare.RecoverAll(total)) return;
            bm.PersistBattleProgress();
            PostEvent("RECOVERY COMPLETE - "+injured.Length+" MEMBER"+(injured.Length==1?"":"S")+" RESTORED");
            AgentSelectionManager.CreateCommandMarker(Locations[index],LandscapeUI.Green,$"{injured.Length} RESTORED · -£{total:N0}");
            return;
        }
        d.Money-=cost;
        if(index==1)d.FanMorale=Mathf.Min(100,d.FanMorale+10);
        if(index==2)bm.SpawnRecruitedAgentAt(Locations[index],"Local Recruit");
        if(index==3){foreach(var a in nearby)a.Data.Strength+=2;d.HomeTrainingLevel++;d.LastTrainingMatchday=d.MatchDay;}
        bm.PersistBattleProgress();PostEvent(LocationNames[index]+" - COMPLETE");CheckCampaignCompletion();
    }
    /// <summary>
    /// Opens the same four-campaign recruitment board used at headquarters.
    /// New members spawn at this venue; the crew is sent here if they are not already on site.
    /// </summary>
    public void OpenRecruitment(Vector3 at,string venue)
    {
        var bm=BattleManager.instance;
        if(bm!=null&&!bm.PlayerAgents.Any(a=>a&&a.IsAlive&&Vector3.Distance(a.transform.position,at)<18f))
        {
            AgentSelectionManager.instance?.CommandSelectedMoveTo(at);
            AgentSelectionManager.CreateCommandMarker(at,LandscapeUI.Green,"RECRUITMENT");
            PostEvent("CREW MOVING TO "+venue);
        }
        CameraPanTouchOnly.Instance?.FocusOn(at);
        RecruitPackagePanel.Instance.Show(at,venue);
    }
    // Legacy quick-queue kept for the editor service checks.
    void QueueFans()
    {
        var d=GameManager.Data;
        if(d==null)return;
        if(!BattleManager.instance.PlayerAgents.Any(a=>a&&a.IsAlive&&Vector3.Distance(a.transform.position,Locations[2])<16))
        {PostEvent("MOVE YOUR SQUAD TO RECRUITMENT");return;}
        if(d.Money<300){PostEvent("INSUFFICIENT FUNDS");return;}
        d.Money-=300;d.PendingFansGain+=2;RivalGrowthSystem.NoteQueuedRecruits(2);GameManager.Save();PostEvent("2 FANS QUEUED FOR NEXT MATCHDAY");
    }
    public void BeginDefence()
    {
        if(!HomeMode || defending || GameManager.Data==null)return;
        var unfinished=CampaignMissions.Steps(GameManager.Data,1).FirstOrDefault(s=>s.id!="defence"&&!s.Complete);
        if(!string.IsNullOrEmpty(unfinished.id)){BattleUIController.instance?.ShowAlert(unfinished.title+" FIRST",3.5f);return;}
        if(GameManager.Data.HomeDefenceCompleted)return;
        foreach(var old in intruders)if(old)Destroy(old.gameObject);
        var bm=BattleManager.instance;
        if(!bm.enemyAgentPrefab){PostEvent("DEFENCE UNAVAILABLE - MISSING RIVAL PREFAB");return;}
        intruders=new EnemyController[3];
        for(int i=0;i<intruders.Length;i++)
        {
            var point=ReachableApproach(Home,Home+new Vector3(36+i*2,0,-25));
            var enemy=Instantiate(bm.enemyAgentPrefab,point,Quaternion.identity).GetComponent<EnemyController>();
            enemy.Initialise(35,5,3,1,bm.portraitRegistry);enemy.firmName="Home Intruders";
            enemy.isHostile=true;enemy.detectionRadius=12;enemy.defenceObjective=bm.playerSpawnRoot;
            enemy.SetCinematicIdle(false);bm.RegisterEnemy(enemy);intruders[i]=enemy;
        }
        defending=true;defenceTime=150;initialRivals=intruders.Length;homeIntegrity=100;
        PostEvent("RIVAL INTRUSION - PROTECT HEADQUARTERS");
        CameraPanTouchOnly.Instance?.FocusOn(Home);
    }
    void Update()
    {
        if(!defending)return;
        defenceTime-=Time.deltaTime;
        int remaining=intruders.Count(e=>e&&e.IsAlive);
        homeIntegrity-=intruders.Count(e=>e&&e.IsAlive&&Vector3.Distance(e.transform.position,Home)<7)*Time.deltaTime*3;
        if(status)status.text=$"DEFEND HQ  {initialRivals-remaining}/{initialRivals}  HQ {Mathf.CeilToInt(homeIntegrity)}%  {Mathf.CeilToInt(defenceTime)}s";
        if(remaining==0)
        {
            defending=false;var d=GameManager.Data;
            if(!d.HomeDefenceCompleted){d.HomeDefenceCompleted=true;d.Money+=1500;d.Reputation+=5;GameManager.Save();}
            PostEvent("HOME DEFENDED +£1,500 / +5 REP");
            // Mid-mission this is a feed line and a marker, not a screen; the mission-complete card still shows.
            if(!CheckCampaignCompletion())
                AgentSelectionManager.CreateCommandMarker(Home,LandscapeUI.Green,"HQ SECURED");
        }
        else if(defenceTime<=0 || homeIntegrity<=0 || !BattleManager.instance.PlayerAgents.Any(a=>a&&a.IsAlive))
        {
            defending=false;
            foreach(var enemy in intruders)if(enemy){enemy.defenceObjective=null;enemy.isHostile=false;}
            PostEvent("DEFENCE FAILED - REGROUP AT HEADQUARTERS");
        }
    }

    public bool CheckCampaignCompletion(bool showPopup=true)
    {
        var d=GameManager.Data;
        if(!CampaignMissions.TryComplete(d,out var mission))return false;
        BattleManager.instance?.PersistBattleProgress();GameManager.Save();
        bool campaignComplete=d.CompletedCampaignMissions!=null&&d.CompletedCampaignMissions.Count>=CampaignMissions.MissionCount;
        string next=campaignComplete?"The five-mission campaign is complete.":$"Mission {d.CurrentLevel:00} is now unlocked: {CampaignMissions.Get(d.CurrentLevel).title}.";
        string stock=mission.number>1?$" · {CampaignMissions.AwayStockDelivery} supplies delivered to Home.":"";
        PostEvent($"MISSION {mission.number:00} COMPLETE +£{mission.reward:N0}"+stock);
        if(!showPopup)return true;
        if(mission.number==1)
        {
            GamePopup.Instance.Show("HEADQUARTERS SECURED",
                $"Home defended. £{mission.reward:N0} saved. Riverside is now available.",
                new GamePopup.Option("PLAN AWAY",LandscapeUI.Green,()=>GetComponent<CityMissionHUD>()?.OpenTripPlanner()),
                new GamePopup.Option("STAY AT HOME",LandscapeUI.PanelColor,()=>CameraPanTouchOnly.Instance?.FocusOn(Home)));
            return true;
        }
        GamePopup.Instance.Show(
            campaignComplete?"CAMPAIGN COMPLETE":$"MISSION {mission.number:00} COMPLETE",
            mission.title+"\n\nReward £"+mission.reward.ToString("N0")+stock+"\n"+next,
            new GamePopup.Option("RETURN TO HQ",LandscapeUI.Green,()=>
            {
                BattleManager.instance?.PersistBattleProgress();
                GameManager.instance?.ReturnToDashboard();
            }));
        return true;
    }
}
