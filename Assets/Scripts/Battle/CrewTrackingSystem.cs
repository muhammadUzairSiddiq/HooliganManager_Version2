using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// <summary>World-view crew tracking. Routes come from the live navigation path, never a straight-line guess.</summary>
public sealed class CrewTrackingSystem:MonoBehaviour
{
    public static CrewTrackingSystem Instance {get;private set;}
    static AgentController tracked;
    public static AgentController TrackedMember=>tracked&&tracked.IsAlive?tracked:null;
    public const string AllRoutesKey="Crew.ShowAllRoutes";
    public static bool ShowAllRoutes {get=>PlayerPrefs.GetInt(AllRoutesKey,0)!=0;set{PlayerPrefs.SetInt(AllRoutesKey,value?1:0);PlayerPrefs.Save();}}
    public const int MaximumRoutes=24,MaximumCorners=256;
    public int VisibleRouteCount {get;private set;}
    public int VisibleEdgeCount {get;private set;}
    public int CachedMemberCount=>records.Count;
    public sealed class RouteRecord
    {
        public AgentController Member;
        public NavMeshAgent Nav;
        public readonly Vector3[] Corners=new Vector3[MaximumCorners];
        public int Count,Revision=-1;
        public float Metres;
        public Vector3 Destination,Origin;
        public string From="",To="";
        internal LineRenderer Line;
        internal LineRenderer DestinationPin;
    }
    readonly Dictionary<AgentController,RouteRecord> records=new Dictionary<AgentController,RouteRecord>();
    readonly List<AgentController> removed=new List<AgentController>();
    readonly List<Rect> occupiedEdges=new List<Rect>(5);
    readonly Button[] edges=new Button[5];
    readonly AgentController[] edgeMembers=new AgentController[5];
    RectTransform frame;
    RectTransform trackingBar;
    TextMeshProUGUI trackingText;
    Material routeMaterial;
    Material pinMaterial;
    float nextRefresh,nextRoster;
    public static void Ensure(){if(!Instance)new GameObject("Crew world routes and tracking").AddComponent<CrewTrackingSystem>();}
    void Awake(){Instance=this;}
    void OnDestroy()
    {
        if(Instance==this){Instance=null;tracked=null;}
        foreach(var row in records.Values)if(row.Line)Destroy(row.Line.gameObject);
        foreach(var button in edges)if(button)Destroy(button.gameObject);
        if(trackingBar)Destroy(trackingBar.gameObject);
        if(routeMaterial)Destroy(routeMaterial);
        if(pinMaterial)Destroy(pinMaterial);
    }
    public static void FocusMember(AgentController member)
    {
        if(!member||!member.IsAlive)return;Ensure();
        CameraPanTouchOnly.Instance?.FocusOn(WorldPosition(member));
    }
    public static void TrackMember(AgentController member)
    {
        if(!member||!member.IsAlive)return;Ensure();tracked=member;
        CameraPanTouchOnly.Instance?.FollowMember(member);
        Instance.nextRefresh=0;
    }
    public static void StopTracking(){tracked=null;CameraPanTouchOnly.Instance?.ClearFollow();}
    public static bool IsWatched(AgentController member)=>member&&member.IsAlive&&(member.IsSelected||member==TrackedMember||ShowAllRoutes);
    public static Vector3 WorldPosition(AgentController member)=>PolicePatrolVehicle.IsMounted(member)?PolicePatrolVehicle.CarOf(member).transform.position:member?member.transform.position:Vector3.zero;
    public static Color MemberColor(AgentController member)
    {
        string id=member?.Data?.AgentId??member?.name??"crew";uint hash=2166136261;
        for(int i=0;i<id.Length;i++)hash=(hash^id[i])*16777619;
        return Color.HSVToRGB(.28f+(hash%1000)/1000f*.26f,.62f,1f);
    }
    public RouteRecord GetRoute(AgentController member){records.TryGetValue(member,out var route);return route;}
    public static string PlaceName(Vector3 point)
    {
        var city=CityGameplay.Instance;
        if(!city)return "STREET";
        if(CityGameplay.HomeMode&&HomeTerritorySystem.Instance&&HomeTerritorySystem.Instance.WorldBounds.Contains(new Vector3(point.x,HomeTerritorySystem.Instance.WorldBounds.center.y,point.z)))return "HOME";
        float distance=45f*45f;string best="STREET";
        if(city.Locations!=null)for(int i=0;i<city.Locations.Length&&i<city.LocationNames.Length;i++)
        {
            var delta=city.Locations[i]-point;delta.y=0;if(delta.sqrMagnitude>=distance)continue;
            distance=delta.sqrMagnitude;best=city.LocationNames[i];
        }
        return best;
    }
    public static string Describe(AgentController member)
    {
        if(!member)return "UNAVAILABLE";
        if(PolicePatrolVehicle.IsMounted(member))return "IN PATROL VAN";
        var route=Instance?Instance.GetRoute(member):null;
        if(route!=null&&route.Count>1)return $"{route.From} → {route.To} · {route.Metres:0}m";
        if(member.CurrentState==AgentController.State.MovingToPoint||member.CurrentState==AgentController.State.Retreating)
        {
            float distance=route?.Nav&&route.Nav.enabled&&route.Nav.isOnNavMesh?route.Nav.remainingDistance:0;
            return "TO "+PlaceName(member.CommandDestination)+(float.IsInfinity(distance)||distance<1?"":$" · {distance:0}m");
        }
        if(member.IsActivityLocked)return "WORKING ON SITE";
        return member.CurrentOrder!=AgentController.StandingOrder.None?member.CurrentOrder.ToString().ToUpperInvariant():member.CurrentState==AgentController.State.AutoAttacking?"IN COMBAT":"AT "+PlaceName(member.transform.position);
    }
    void Update()
    {
        if(!BattleManager.instance)return;
        if(tracked&&!tracked.IsAlive)StopTracking();
        if(Time.unscaledTime>=nextRoster){nextRoster=Time.unscaledTime+1f;RefreshRoster();}
        if(Time.unscaledTime<nextRefresh)return;nextRefresh=Time.unscaledTime+.18f;
        if(!frame)frame=WorldButtonLayer.Frame();
        VisibleRouteCount=0;
        foreach(var row in records.Values)RefreshRoute(row);
        UpdateIndicators();
    }
    void RefreshRoster()
    {
        var actors=BattleManager.instance.PlayerAgents;
        foreach(var actor in actors)
        {
            if(!actor||!actor.IsAlive||records.ContainsKey(actor)||records.Count>=MaximumRoutes)continue;
            records.Add(actor,new RouteRecord{Member=actor,Nav=actor.GetComponent<NavMeshAgent>()});
        }
        removed.Clear();foreach(var pair in records)
        {
            bool present=false;foreach(var actor in actors)if(actor==pair.Key){present=true;break;}
            if(!pair.Key||!pair.Key.IsAlive||!present)removed.Add(pair.Key);
        }
        foreach(var actor in removed){if(records[actor].Line)Destroy(records[actor].Line.gameObject);records.Remove(actor);}
    }
    void RefreshRoute(RouteRecord row)
    {
        var actor=row.Member;var nav=row.Nav;
        bool valid=IsWatched(actor)&&actor.gameObject.activeInHierarchy&&!PolicePatrolVehicle.IsMounted(actor)&&nav&&nav.enabled&&nav.isOnNavMesh&&nav.hasPath&&!nav.pathPending&&nav.pathStatus==NavMeshPathStatus.PathComplete;
        row.Count=0;row.Metres=0;
        if(valid)
        {
            row.Destination=nav.destination;
            if(row.Revision!=actor.OrderRevision){row.Revision=actor.OrderRevision;row.Origin=actor.transform.position;row.From=PlaceName(row.Origin);}
            row.To=PlaceName(row.Destination);
            row.Count=nav.path.GetCornersNonAlloc(row.Corners);
            if(row.Count>0)row.Corners[0]=actor.transform.position;
            for(int i=1;i<row.Count;i++)row.Metres+=Vector3.Distance(row.Corners[i-1],row.Corners[i]);
        }
        bool show=valid&&row.Count>1&&row.Metres>1f&&!LiveMiniMap.IsExpanded;
        if(!show){if(row.Line)row.Line.enabled=false;if(row.DestinationPin)row.DestinationPin.gameObject.SetActive(false);return;}
        if(!row.Line)row.Line=CreateLine(actor);
        row.Line.enabled=true;row.Line.positionCount=row.Count;
        for(int i=0;i<row.Count;i++)row.Line.SetPosition(i,row.Corners[i]+Vector3.up*.12f);
        // Dots drift toward the destination so the direction of travel reads at a glance.
        if(scrollFrame!=Time.frameCount&&routeMaterial){scrollFrame=Time.frameCount;routeMaterial.mainTextureOffset=new Vector2(-Time.unscaledTime*.9f,0);}
        if(!row.DestinationPin)row.DestinationPin=CreateDestination(row.Line.transform,MemberColor(actor));
        var marker=row.DestinationPin.transform;
        marker.gameObject.SetActive(true);
        marker.SetPositionAndRotation(row.Destination+Vector3.up*.08f,Quaternion.identity); // parent line is rotated flat
        // Ring stays on the street; the diamond bobs and turns slowly above it.
        var diamond=marker.GetChild(1);
        float bob=GameFeedback.ReducedMotion?0:Mathf.Sin(Time.unscaledTime*2.4f)*.14f;
        diamond.localPosition=Vector3.up*(1.55f+bob);
        diamond.localRotation=Quaternion.Euler(0,GameFeedback.ReducedMotion?0:Time.unscaledTime*70f,0);
        VisibleRouteCount++;
    }
    int scrollFrame=-1;
    static Mesh ringMesh,diamondMesh;
    static readonly Dictionary<Color32,Material> markerMaterials=new Dictionary<Color32,Material>();
    /// <summary>Flat ground ring plus a floating diamond in the member's colour.</summary>
    LineRenderer CreateDestination(Transform parent,Color colour)
    {
        // The row keeps a LineRenderer handle for enable/disable; the visible parts are two tiny meshes.
        var root=new GameObject("Navigation destination pin");root.transform.SetParent(parent,false);
        var handle=root.AddComponent<LineRenderer>();handle.positionCount=0;handle.enabled=false;
        if(!ringMesh)ringMesh=BuildRing(.95f,.13f,40);
        if(!diamondMesh)diamondMesh=BuildDiamond(.26f,.42f);
        var material=MarkerMaterial(colour);
        var ring=new GameObject("Destination ring",typeof(MeshFilter),typeof(MeshRenderer));
        ring.transform.SetParent(root.transform,false);ring.GetComponent<MeshFilter>().sharedMesh=ringMesh;
        var diamond=new GameObject("Destination marker",typeof(MeshFilter),typeof(MeshRenderer));
        diamond.transform.SetParent(root.transform,false);diamond.GetComponent<MeshFilter>().sharedMesh=diamondMesh;
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;r.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        return handle;
    }
    /// <summary>Shared floating diamond for other order pins (patrol A/B, scout, attack).</summary>
    internal static GameObject Diamond(Transform parent,Color colour,float height)
    {
        if(!diamondMesh)diamondMesh=BuildDiamond(.26f,.42f);
        var diamond=new GameObject("Order marker",typeof(MeshFilter),typeof(MeshRenderer));
        diamond.transform.SetParent(parent,false);diamond.transform.localPosition=Vector3.up*height;
        diamond.GetComponent<MeshFilter>().sharedMesh=diamondMesh;
        var r=diamond.GetComponent<MeshRenderer>();r.sharedMaterial=MarkerMaterial(colour);
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        return diamond;
    }
    static Material MarkerMaterial(Color colour)
    {
        Color32 key=colour;
        if(markerMaterials.TryGetValue(key,out var cached)&&cached)return cached;
        var material=new Material(Shader.Find("Sprites/Default")??Shader.Find("Universal Render Pipeline/Unlit")){name="Destination marker",color=new Color(colour.r,colour.g,colour.b,.95f)};
        material.renderQueue=3100;
        markerMaterials[key]=material;return material;
    }
    static Mesh BuildRing(float radius,float width,int segments)
    {
        var vertices=new Vector3[segments*2];var triangles=new int[segments*6];
        for(int i=0;i<segments;i++)
        {
            float a=i*Mathf.PI*2/segments;var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            vertices[i*2]=d*(radius-width);vertices[i*2+1]=d*radius;
            int n=(i+1)%segments,t=i*6;
            triangles[t]=i*2;triangles[t+1]=n*2;triangles[t+2]=i*2+1;
            triangles[t+3]=i*2+1;triangles[t+4]=n*2;triangles[t+5]=n*2+1;
        }
        var mesh=new Mesh{name="Destination ring",vertices=vertices,triangles=triangles};mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    static Mesh BuildDiamond(float radius,float height)
    {
        // A downward-pointing gem: four sides up to a short top, four down to the tip.
        var v=new[]{new Vector3(0,height*.55f,0),new Vector3(radius,height*.2f,0),new Vector3(0,height*.2f,radius),new Vector3(-radius,height*.2f,0),new Vector3(0,height*.2f,-radius),new Vector3(0,-height,0)};
        var t=new[]{0,2,1,0,3,2,0,4,3,0,1,4,5,1,2,5,2,3,5,3,4,5,4,1};
        var mesh=new Mesh{name="Destination diamond",vertices=v,triangles=t};mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    LineRenderer CreateLine(AgentController member)
    {
        if(!routeMaterial)
        {
            var source=Resources.Load<Material>("Presentation/CrewRoute");
            routeMaterial=source?new Material(source):new Material(Shader.Find("Sprites/Default")??Shader.Find("Universal Render Pipeline/Unlit"));
            // Soft round dots: one dot per 0.9 m tile on a 0.36 m ribbon (ellipse in texture space compensates).
            const int W=128,H=64;var dots=new Texture2D(W,H,TextureFormat.RGBA32,true);dots.wrapMode=TextureWrapMode.Repeat;dots.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[W*H];
            for(int y=0;y<H;y++)for(int x=0;x<W;x++)
            {
                float dx=(x+.5f-W*.5f)/26f,dy=(y+.5f-H*.5f)/27f,d=Mathf.Sqrt(dx*dx+dy*dy);
                byte a=(byte)(Mathf.Clamp01((1f-d)*9f)*255);pixels[y*W+x]=new Color32(255,255,255,a);
            }
            dots.SetPixels32(pixels);dots.Apply(true);
            routeMaterial.mainTexture=dots;routeMaterial.mainTextureScale=new Vector2(1f/.9f,1);
        }
        var host=new GameObject(member.Data.AgentName+" actual remaining route");host.transform.SetParent(transform,false);
        // Flat on the street (TransformZ facing down) instead of a camera-facing ribbon.
        host.transform.rotation=Quaternion.Euler(90,0,0);
        var line=host.AddComponent<LineRenderer>();line.sharedMaterial=routeMaterial;line.useWorldSpace=true;line.alignment=LineAlignment.TransformZ;
        line.textureMode=LineTextureMode.Tile;
        line.startWidth=line.endWidth=.36f;line.numCornerVertices=3;line.numCapVertices=0;
        var color=MemberColor(member);line.startColor=new Color(color.r,color.g,color.b,.95f);line.endColor=new Color(color.r,color.g,color.b,.8f);
        line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
        return line;
    }
    // 25 Dec (developer: no "TAP TO FIND" labels, no white circles): a member off the screen is his own round avatar on the screen edge with a
    // small arrow; tap it and the camera goes to him. Used by every city mode; the old portrait/distance badges are off.
    const float Chip=62f;
    readonly int[] chipCount=new int[5];readonly GameObject[] chipBadge=new GameObject[5];readonly TextMeshProUGUI[] chipText=new TextMeshProUGUI[5];
    readonly Image[] chipFace=new Image[5];readonly RectTransform[] chipArrow=new RectTransform[5];readonly Image[] chipRing=new Image[5];
    Button MakeChip(string name,int i)
    {
        var button=LandscapeUI.Button(name,frame,"",0,0,Chip,Chip,"dark");
        var circle=HooliganManager.UIKit.Wp15.Wp15Atlas.Get("circle");
        var bg=button.targetGraphic as Image;if(bg){bg.sprite=circle;bg.type=Image.Type.Simple;}
        chipRing[i]=bg;
        var mask=HooliganManager.UIKit.Wp15.Wp15SimpleHud.Img("Mask",button.transform,4,4,Chip-8,Chip-8,circle,new Color(.05f,.09f,.08f,1f));
        mask.gameObject.AddComponent<Mask>().showMaskGraphic=true;mask.raycastTarget=false;
        chipFace[i]=HooliganManager.UIKit.Wp15.Wp15SimpleHud.Img("Face",mask.transform,0,0,Chip-8,Chip-8,null,Color.white);chipFace[i].raycastTarget=false;chipFace[i].preserveAspect=true;
        var arrow=HooliganManager.UIKit.Wp15.Wp15SimpleHud.Img("Arrow",button.transform,0,0,24,24,HooliganManager.UIKit.Wp15.Wp15Atlas.Icon("play"),Color.white);arrow.raycastTarget=false;
        var badge=HooliganManager.UIKit.Wp15.Wp15SimpleHud.Img("Badge",button.transform,Chip-22,-4,26,26,circle,new Color(.05f,.09f,.08f,1f));badge.raycastTarget=false;chipBadge[i]=badge.gameObject;
        chipText[i]=HooliganManager.UIKit.Wp15.Wp15SimpleHud.Label("Count",badge.transform,0,0,26,26,17,Color.white);chipText[i].alignment=TextAlignmentOptions.Center;
        var a=chipArrow[i]=arrow.rectTransform;a.anchorMin=a.anchorMax=a.pivot=new Vector2(.5f,.5f);
        return button;
    }
    void EnsureIndicators()
    {
        if(!frame)return;
        for(int i=0;i<edges.Length;i++)if(!edges[i])
        {
            int index=i;edges[i]=MakeChip("CrewOffscreen"+i,i);
            edges[i].onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();FocusMember(edgeMembers[index]);});
        }
        if(trackingBar)return;
        trackingBar=LandscapeUI.Panel("IndividualTracking",frame,920,204,585,62,true).rectTransform;
        trackingText=LandscapeUI.Text("Member",trackingBar,"",12,5,420,50,16,LandscapeUI.White,true);
        LandscapeUI.Button("StopFollow",trackingBar,"UNPIN",438,9,135,42,"dark").onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();StopTracking();});
    }
    void UpdateIndicators()
    {
        EnsureIndicators();if(!frame||!Camera.main)return;
        bool visible=!LiveMiniMap.IsExpanded&&!AgentSelectionManager.BlocksWorldTap()&&!(HooliganManager.UIKit.Wp15.Wp15Ftue.Current&&!HooliganManager.UIKit.Wp15.Wp15Ftue.Current.Free)&&!HooliganManager.UIKit.Wp15.Wp15LevelBanner.Showing;
        foreach(var button in edges)if(button)button.gameObject.SetActive(false);
        VisibleEdgeCount=0;
        if(trackingBar)
        {
            trackingBar.gameObject.SetActive(visible&&TrackedMember);
            if(TrackedMember)trackingText.text=(CameraPanTouchOnly.Instance&&CameraPanTouchOnly.Instance.IsFollowingMember?"FOLLOWING ":"PINNED ")+TrackedMember.Data.AgentName.ToUpperInvariant()+"\n"+Describe(TrackedMember);
        }
        if(!visible)return;
        occupiedEdges.Clear();
        for(int pass=0;pass<2;pass++)foreach(var row in records.Values)
        {
            var member=row.Member;
            if(!IsWatched(member)||(pass==0?member!=TrackedMember:member==TrackedMember)||VisibleEdgeCount>=edges.Length)continue;
            var p=Camera.main.WorldToScreenPoint(WorldPosition(member)+Vector3.up*2f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(frame,p,null,out var local);
            var screen=new Vector2(local.x-frame.rect.xMin,frame.rect.yMax-local.y);
            var safe=new Rect(276,126,frame.rect.width-276-80,frame.rect.height-126-HooliganManager.UIKit.Wp15.Wp15RtsHud.CommandsTop*.8334f-52f);   // clear of the squad column, the coach line and the command tiles
            if(p.z>0&&p.x>0&&p.x<Screen.width&&p.y>0&&p.y<Screen.height)continue;   // on the screen: his outline and ring show him
            // lads who stand together share one chip with a count
            int near=-1;for(int k=0;k<VisibleEdgeCount;k++)if(edgeMembers[k]&&(WorldPosition(edgeMembers[k])-WorldPosition(member)).sqrMagnitude<400f){near=k;break;}
            if(near>=0){chipCount[near]++;chipText[near].text=chipCount[near].ToString();chipBadge[near].SetActive(true);continue;}
            var center=safe.center;var direction=screen-center;if(p.z<=0)direction=-direction;
            if(direction.sqrMagnitude<.1f)direction=Vector2.down;
            float scale=Mathf.Min((safe.width*.5f)/Mathf.Max(.01f,Mathf.Abs(direction.x)),(safe.height*.5f)/Mathf.Max(.01f,Mathf.Abs(direction.y)));
            var edge=center+direction*scale;
            bool verticalEdge=Mathf.Abs(direction.x)>Mathf.Abs(direction.y),found=false;
            Rect area=default;
            for(int attempt=0;attempt<13;attempt++)
            {
                int offset=attempt==0?0:(attempt+1)/2*(attempt%2==1?1:-1);
                var candidate=edge;
                if(verticalEdge)candidate.y=Mathf.Clamp(edge.y+offset*(Chip+8),safe.yMin,safe.yMax);
                else candidate.x=Mathf.Clamp(edge.x+offset*(Chip+8),safe.xMin,safe.xMax);
                var proposed=new Rect(candidate.x-Chip*.5f-2,candidate.y-Chip*.5f-2,Chip+4,Chip+4);
                if(TrackedMember&&proposed.Overlaps(new Rect(916,200,593,70)))continue;
                bool overlaps=false;foreach(var placed in occupiedEdges)if(proposed.Overlaps(placed)){overlaps=true;break;}
                if(overlaps)continue;area=proposed;found=true;break;
            }
            if(!found)continue;occupiedEdges.Add(area);
            int slot=VisibleEdgeCount;chipCount[slot]=1;chipBadge[slot].SetActive(false);var button=edges[slot];edgeMembers[slot]=member;
            var face=ReferenceM2Presentation.PortraitOf(member);if(!face)face=HooliganManager.UIKit.Wp15.Wp15Atlas.Icon("user");
            if(chipFace[slot].sprite!=face)chipFace[slot].sprite=face;
            chipRing[slot].color=member.CurrentState==AgentController.State.AutoAttacking?new Color(1f,.3f,.22f):MemberColor(member);
            float turn=Mathf.Atan2(-direction.y,direction.x);   // frame y runs down
            chipArrow[slot].anchoredPosition=new Vector2(Mathf.Cos(turn),Mathf.Sin(turn))*(Chip*.5f+12f);chipArrow[slot].localRotation=Quaternion.Euler(0,0,turn*Mathf.Rad2Deg);
            LandscapeUI.Place((RectTransform)button.transform,area.x+2,area.y+2,Chip,Chip);button.gameObject.SetActive(true);VisibleEdgeCount++;
        }
    }
}
