using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reveal buildings on touch or while they intersect the camera body.
/// Owner rule (08 Dec 2026, both Hooligan and Police modes): this is a top-down game, so no unit is
/// ever hidden by a roof, canopy, deck, wall or building. Anything tall between the camera and a
/// visible unit is hidden until the unit is clear; the surface a unit stands on and roads stay.
/// </summary>
public sealed class RtsBuildingVisibility : MonoBehaviour
{
    public static RtsBuildingVisibility Instance { get; private set; }
    readonly List<Renderer> buildings=new List<Renderer>();
    readonly Dictionary<Renderer,bool> cameraHidden = new Dictionary<Renderer,bool>();
    readonly List<Renderer> restored = new List<Renderer>();
    static readonly string[] BuildingPrefixes = {
        "business_center_", "casino_", "airport_", "college_", "cosmodrome_", "fire_station_", "gas_station_",
        "government_bilding_", "hospital_", "police_department_", "railway_station_", "school_", "tram_depot_",
        "university_", "church_", "mosque_", "synagogue_", "elite_residental_building_", "residental_building_",
        "residential_building_", "bar_", "barbershop_", "burger_shop_", "cinema_", "coffee_shop_", "fastfood_",
        "gym_", "ice_cream_shop_", "library_", "mall_", "music_store_", "pizzeria_", "supermarket_",
        "tool_store_", "eiffel_tower_", "skyscraper_", "stadium_", "home_facility_building_"
    };
    Renderer revealed;
    bool previousHidden;
    float restoreAt;
    public Renderer RevealedBuilding=>revealed;
    public static bool IsBuildingName(string value)
    {
        string name=(value??"").ToLowerInvariant();
        if(IsStreetSurface(name))return false;
        foreach(var prefix in BuildingPrefixes)if(name.StartsWith(prefix))return true;
        return false;
    }
    static bool IsStreetSurface(string name) =>
        name.Contains("platform") || name.Contains("parking") || name.Contains("road") ||
        name.Contains("bridge") || name.Contains("park_") || name.Contains("ground") ||
        name.Contains("terrain") || name.Contains("sidewalk") || name.Contains("pavement") ||
        name.Contains("rail_track") || name.StartsWith("rail_") || name.Contains("crosswalk");

    static bool IsBuildingRenderer(Renderer renderer)
    {
        if(renderer.TryGetComponent<MeshFilter>(out var mesh)&&mesh.sharedMesh&&
            IsStreetSurface(mesh.sharedMesh.name.ToLowerInvariant()))return false;
        for(var node=renderer.transform;node;node=node.parent)
        {
            if(IsStreetSurface(node.name.ToLowerInvariant()))return false;
            if(IsBuildingName(node.name))return true;
        }
        return false;
    }
    void Awake(){Instance=this;}
    public static void RegisterFacility(GameObject model)
    {
        if(!model)return;
        foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            string name=renderer.name.ToLowerInvariant();
            if(IsStreetSurface(name))continue;
            if(!renderer.name.StartsWith("home_facility_building_"))renderer.name="home_facility_building_"+renderer.name;
            if(Instance&&!Instance.buildings.Contains(renderer))Instance.buildings.Add(renderer);
            if(Instance)Instance.AddOccluder(renderer);
        }
        if(Instance)Instance.buildings.RemoveAll(r=>!r);
    }
    void Start()
    {
        foreach(var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if(IsBuildingRenderer(renderer)){if(!buildings.Contains(renderer))buildings.Add(renderer);AddOccluder(renderer);}
            else if(IsTallStructure(renderer))AddOccluder(renderer);
        }
    }

    // ── Unit occlusion (roofs, canopies, decks, walls) ────────────────────────────────
    const float Cell=12f;
    readonly Dictionary<long,List<Renderer>> occluderGrid=new Dictionary<long,List<Renderer>>();
    readonly HashSet<Renderer> occluderSet=new HashSet<Renderer>();
    readonly Dictionary<Renderer,float> unitHiddenUntil=new Dictionary<Renderer,float>();
    readonly HashSet<Renderer> unitOccluders=new HashSet<Renderer>();
    readonly HashSet<long> cellsSeen=new HashSet<long>();
    readonly List<Renderer> expired=new List<Renderer>();
    float nextUnitScan;
    public int OccluderCount=>occluderSet.Count;
    public bool IsHiddenForUnits(Renderer renderer)=>renderer&&unitOccluders.Contains(renderer);
    static long Key(int x,int z)=>((long)x<<32)^(uint)z;
    /// <summary>Static, non-actor geometry tall enough to cover a person from the top-down camera.</summary>
    static bool IsTallStructure(Renderer renderer)
    {
        var b=renderer.bounds;
        // Tall things (walls, buildings) or anything raised overhead (roofs, canopies, decks), however thin.
        bool tall=b.size.y>=2.5f&&b.max.y>=3.2f,overhead=b.min.y>=2.2f&&b.size.x+b.size.z>=3f;
        if(!tall&&!overhead||b.size.x>140f||b.size.z>140f)return false;
        if(renderer.GetComponentInParent<AgentController>()||renderer.GetComponentInParent<EnemyController>()||
           renderer.GetComponentInParent<Rigidbody>()||renderer.GetComponentInParent<UnityEngine.AI.NavMeshAgent>()||
           renderer.GetComponentInParent<PolicePatrolVehicle>()||renderer.GetComponentInParent<PoliceRecoveryVehicle>()||
           renderer.GetComponentInParent<Canvas>())return false;
        for(var node=renderer.transform;node;node=node.parent)
        {
            string n=node.name.ToLowerInvariant();
            if(n.Contains("terrain")||n.Contains("ground")||n.StartsWith("road_")||n.Contains("crosswalk")||n.Contains("sidewalk")||
               n.Contains("car")||n.Contains("bus")||n.Contains("vehicle")||n.Contains("traffic")||n.Contains("zone")||n.Contains("marker"))return false;
        }
        return true;
    }
    void AddOccluder(Renderer renderer)
    {
        if(!renderer||!occluderSet.Add(renderer))return;
        var b=renderer.bounds;
        for(int x=Mathf.FloorToInt(b.min.x/Cell);x<=Mathf.FloorToInt(b.max.x/Cell);x++)
            for(int z=Mathf.FloorToInt(b.min.z/Cell);z<=Mathf.FloorToInt(b.max.z/Cell);z++)
            {
                long k=Key(x,z);
                if(!occluderGrid.TryGetValue(k,out var list))occluderGrid[k]=list=new List<Renderer>();
                list.Add(renderer);
            }
    }
    /// <summary>Registers runtime geometry (e.g. a built facility) as a possible unit occluder.</summary>
    public static void RegisterOccluder(GameObject root)
    {
        if(!Instance||!root)return;
        foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))if(IsTallStructure(renderer)||IsBuildingName(renderer.name))Instance.AddOccluder(renderer);
    }
    void ScanUnits(Camera camera)
    {
        float now=Time.unscaledTime;
        if(now>=nextUnitScan)
        {
            nextUnitScan=now+.1f;
            var battle=BattleManager.instance;
            if(battle)
            {
                foreach(var actor in battle.PlayerAgents)if(actor&&actor.IsAlive&&actor.gameObject.activeInHierarchy&&!PolicePatrolVehicle.IsMounted(actor)){if(TestUnit(camera,actor.transform.position,now)&&NewCityHooligan.Active)coveredUntil[actor.transform]=now+.45f;}
                foreach(var enemy in battle.EnemyAgents)if(enemy&&enemy.IsAlive&&enemy.gameObject.activeInHierarchy){if(TestUnit(camera,enemy.transform.position,now)&&NewCityHooligan.Active)coveredUntil[enemy.transform]=now+.45f;}
            }
        }
        unitOccluders.Clear();expired.Clear();
        bool newCity=NewCityHooligan.Active;
        UpdateCues(newCity);   // (same flag as LateUpdate)
        if(newCity)unitHiddenUntil.Clear();   // WP13 T10: nothing is hidden in the new city; the ring + pin cue stands in
        foreach(var entry in unitHiddenUntil){if(!entry.Key||entry.Value<now)expired.Add(entry.Key);else unitOccluders.Add(entry.Key);}
        foreach(var renderer in expired)unitHiddenUntil.Remove(renderer);
    }
    bool TestUnit(Camera camera,Vector3 feet,float now)
    {
        bool covered=false;
        var view=camera.WorldToViewportPoint(feet);
        if(view.z<=0||view.x<-.05f||view.x>1.05f||view.y<-.05f||view.y>1.05f)return false;
        var origin=camera.transform.position;
        for(int p=0;p<2;p++)
        {
            var target=feet+Vector3.up*(p==0?.4f:1.6f);
            var delta=target-origin;float distance=delta.magnitude;if(distance<1)continue;
            var ray=new Ray(origin,delta/distance);
            // Walk the grid cells under the camera-to-unit segment (cheap on mobile: a few cells per unit).
            cellsSeen.Clear();
            int steps=Mathf.CeilToInt(new Vector2(delta.x,delta.z).magnitude/(Cell*.5f))+1;
            for(int s=0;s<=steps;s++)
            {
                var q=Vector3.Lerp(target,origin,s/(float)steps);
                long k=Key(Mathf.FloorToInt(q.x/Cell),Mathf.FloorToInt(q.z/Cell));
                if(!cellsSeen.Add(k)||!occluderGrid.TryGetValue(k,out var list))continue;
                for(int i=0;i<list.Count;i++)
                {
                    var renderer=list[i];
                    if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                    var b=renderer.bounds;
                    // Never hide what the unit is standing on.
                    if(b.max.y<feet.y+1.2f)continue;
                    if(!b.IntersectRay(ray,out float enter)||enter>distance-.5f)continue;
                    var collider=renderer.GetComponent<Collider>();
                    if(collider&&collider.enabled&&!collider.isTrigger&&!collider.Raycast(ray,out _,distance-.5f))
                    {
                        // The collider is the precise shape; a miss means only the box overlapped. A roof
                        // directly overhead still counts even if it has no top collider.
                        if(!(b.min.y>feet.y+1.8f&&b.Contains(new Vector3(feet.x,b.center.y,feet.z))))continue;
                    }
                    unitHiddenUntil[renderer]=now+.45f;covered=true;
                }
            }
        }
        return covered;
    }

    // ── New city (WP13 T10): merged building cells are never hidden; a unit behind one gets a see-through ring + pin ──
    readonly Dictionary<Transform,float> coveredUntil=new Dictionary<Transform,float>();
    readonly Dictionary<Transform,LineRenderer[]> cues=new Dictionary<Transform,LineRenderer[]>();
    readonly List<Transform> cueExpired=new List<Transform>();
    static Material cueMaterial;
    /// <summary>Units currently behind a building that show a ring + pin cue (new city only).</summary>
    public int CueCount{get{int n=0;foreach(var c in cues)if(c.Value[0]&&c.Value[0].enabled)n++;return n;}}
    public bool HasCue(Transform unit)=>unit&&cues.TryGetValue(unit,out var c)&&c[0]&&c[0].enabled;
    void UpdateCues(bool on)
    {
        float now=Time.unscaledTime;
        cueExpired.Clear();
        foreach(var e in coveredUntil)if(!e.Key||e.Value<now||!on)cueExpired.Add(e.Key);
        foreach(var k in cueExpired)coveredUntil.Remove(k);
        foreach(var c in cues)if(!c.Key||!coveredUntil.ContainsKey(c.Key)){if(c.Value[0])c.Value[0].enabled=false;if(c.Value[1])c.Value[1].enabled=false;}
        foreach(var e in coveredUntil)
        {
            if(!cues.TryGetValue(e.Key,out var lr)||!lr[0])cues[e.Key]=lr=MakeCue(e.Key);
            Vector3 f=e.Key.position+Vector3.up*.12f;
            for(int i=0;i<=24;i++){float a=i*Mathf.PI*2f/24f;lr[0].SetPosition(i,f+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*1.15f);}
            lr[1].SetPosition(0,f);lr[1].SetPosition(1,f+Vector3.up*4.5f);
            lr[0].enabled=lr[1].enabled=true;
        }
        if(cues.Count>64){cueExpired.Clear();foreach(var c in cues)if(!c.Key)cueExpired.Add(c.Key);foreach(var k in cueExpired)cues.Remove(k);}
    }
    LineRenderer[] MakeCue(Transform unit)
    {
        if(!cueMaterial){cueMaterial=new Material(Shader.Find("Sprites/Default")){renderQueue=4000};cueMaterial.SetInt("unity_GUIZTestMode",(int)UnityEngine.Rendering.CompareFunction.Always);}
        var go=new GameObject("WP13 behind-building cue");go.transform.SetParent(transform,false);
        var col=unit.GetComponent<AgentController>()?new Color(.35f,1f,.55f,.95f):new Color(1f,.3f,.25f,.95f);
        LineRenderer Make(string n,int pts,float w)
        {
            var o=new GameObject(n);o.transform.SetParent(go.transform,false);
            var l=o.AddComponent<LineRenderer>();l.useWorldSpace=true;l.positionCount=pts;l.widthMultiplier=w;l.sharedMaterial=cueMaterial;
            l.startColor=l.endColor=col;l.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;l.receiveShadows=false;return l;
        }
        return new[]{Make("ring",25,.14f),Make("pin",2,.1f)};
    }
    public bool TryRevealAt(Vector2 screenPoint)
    {
        if(!Camera.main)return false;
        var ray=Camera.main.ScreenPointToRay(screenPoint);
        Renderer nearest=null;float best=float.MaxValue;
        foreach(var building in buildings)
        {
            if(!building||!building.enabled||!building.gameObject.activeInHierarchy)continue;
            if(building.bounds.IntersectRay(ray,out float distance)&&distance>0&&distance<best){nearest=building;best=distance;}
        }
        if(!nearest)return false;
        if(nearest==revealed){RestoreReveal();return true;}
        RestoreReveal();revealed=nearest;
        previousHidden=cameraHidden.TryGetValue(nearest,out var original)?original:nearest.forceRenderingOff;
        nearest.forceRenderingOff=true;restoreAt=Time.unscaledTime+12f;
        CityGameplay.Instance?.PostEvent("Building temporarily hidden. Tap it again to restore; streets stay visible.");
        return true;
    }
    void RestoreReveal()
    {
        if(revealed)revealed.forceRenderingOff=cameraHidden.ContainsKey(revealed)||previousHidden;
        revealed=null;
    }
    public void RestoreAll()
    {
        RestoreReveal();
        foreach(var entry in cameraHidden)if(entry.Key)entry.Key.forceRenderingOff=entry.Value;
        cameraHidden.Clear();
    }
    void LateUpdate()
    {
        if(revealed&&Time.unscaledTime>=restoreAt)RestoreReveal();
        var camera=Camera.main;
        if(!camera){RestoreAll();return;}
        float near=camera.nearClipPlane;
        float halfHeight=camera.orthographic?camera.orthographicSize:near*Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad);
        float radius=Mathf.Clamp(halfHeight*Mathf.Max(1f,camera.aspect)+.35f,.65f,2.5f);
        Vector3 position=camera.transform.position;
        Vector3 nearCenter=position+camera.transform.forward*near;
        bool newCity=NewCityHooligan.Active;
        PrepareSelectedRays(camera);ScanUnits(camera);
        foreach(var renderer in unitOccluders)
        {
            if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
            if(!cameraHidden.ContainsKey(renderer))cameraHidden.Add(renderer,renderer==revealed?previousHidden:renderer.forceRenderingOff);
            renderer.forceRenderingOff=true;
        }
        for(int b=0;b<buildings.Count;b++)
        {
            var renderer=buildings[b];
            if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
            var bounds=renderer.bounds;
            if(bounds.SqrDistance(position)>radius*radius&&bounds.SqrDistance(nearCenter)>radius*radius&&(newCity||!OccludesSelected(bounds)))continue;
            if(!cameraHidden.ContainsKey(renderer))
                cameraHidden.Add(renderer,renderer==revealed?previousHidden:renderer.forceRenderingOff);
            renderer.forceRenderingOff=true;
        }
        restored.Clear();
        foreach(var entry in cameraHidden)
        {
            var renderer=entry.Key;
            if(renderer&&renderer.enabled&&renderer.gameObject.activeInHierarchy)
            {
                float exitRadius=radius+.2f;
                var bounds=renderer.bounds;
                if(bounds.SqrDistance(position)<=exitRadius*exitRadius||bounds.SqrDistance(nearCenter)<=exitRadius*exitRadius||(!newCity&&OccludesSelected(bounds))||unitOccluders.Contains(renderer))continue;
            }
            if(renderer)renderer.forceRenderingOff=renderer==revealed||entry.Value;
            restored.Add(renderer);
        }
        foreach(var renderer in restored)cameraHidden.Remove(renderer);
    }
    // Camera-to-member rays for on-screen selected members, built once per frame. Building them
    // per building (with a boxed enumerator each time) allocated ~15 KB per frame.
    readonly List<Ray> selectedRays=new List<Ray>();
    readonly List<float> selectedDistances=new List<float>();
    void PrepareSelectedRays(Camera camera)
    {
        selectedRays.Clear();selectedDistances.Clear();
        var selection=AgentSelectionManager.instance;if(!selection)return;
        var selected=selection.SelectedAgents;var origin=camera.transform.position;
        for(int i=0;i<selected.Count;i++)
        {
            var actor=selected[i];
            if(!actor||!actor.IsAlive||!actor.gameObject.activeInHierarchy)continue;
            var point=actor.transform.position+Vector3.up*1.4f;var screen=camera.WorldToViewportPoint(point);
            if(screen.z<=0||screen.x<0||screen.x>1||screen.y<0||screen.y>1)continue;
            var delta=point-origin;float distance=delta.magnitude;
            selectedRays.Add(new Ray(origin,delta.normalized));selectedDistances.Add(distance);
        }
    }
    bool OccludesSelected(Bounds bounds)
    {
        for(int i=0;i<selectedRays.Count;i++)
            if(bounds.IntersectRay(selectedRays[i],out float hit)&&hit<selectedDistances[i]-1)return true;
        return false;
    }
    void OnDisable(){RestoreAll();}
    void OnDestroy(){RestoreAll();if(Instance==this)Instance=null;}
}
