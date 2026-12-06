#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Play-mode performance probe on an isolated save, at the Android ("Mobile") quality level.
/// Profiles the main thread (Unity profiler hierarchy), GPU/CPU frame timing and render counters at
/// gameplay, zoomed-out, close and camera-drag views on a Home day and during a live Matchday, and
/// inventories what the scene keeps alive. Optional first phase logs the real mouse wheel gate.
/// Editor numbers stand in for relative cost only; they are not device measurements.
/// </summary>
[InitializeOnLoad]
public static class PerfProbe
{
    const string Key="HM.PerfProbe",Save="Artifacts/Recovery/perf-probe-save.json",Report="Artifacts/Recovery/perf-probe.txt";
    static readonly List<string> lines=new List<string>();
    static bool running,finished;static double deadline;
    static PerfProbe()
    {
        if(SessionState.GetBool(Key,false))SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(Save);
        EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;
    }
    public static void Begin(bool wheel,string label="")
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Run from edit mode.");
        RedesignAssets.Ensure();Directory.CreateDirectory("Artifacts/Recovery");
        SessionState.SetBool(Key+".wheel",wheel);SessionState.SetString(Key+".label",label);
        SessionState.SetString(Key+".old",SaveDataInLocal.EditorSaveOverride??"");SessionState.SetInt(Key+".marker",PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey,-1));
        SessionState.SetInt(Key+".quality",QualitySettings.GetQualityLevel());
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey,1);SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(Save);
        var data=new PlayerData{PlayerName="Perf Probe",Money=5000,Fans=3};RecoveryProgression.Begin(data);
        foreach(var name in new[]{"Perf One","Perf Two","Perf Three","Perf Four","Perf Five","Perf Six","Perf Seven","Perf Eight","Perf Nine","Perf Ten","Perf Eleven"})data.RecruitedAgents.Add(new AgentData(name,hp:1000,speed:2.5f));
        SaveDataInLocal.DataSave(data);SessionState.SetBool(Key,true);File.WriteAllText(Report,"RUNNING "+DateTime.UtcNow.ToString("O"));
        // The APK uses the "Mobile" quality level (Android default); the editor otherwise runs "PC".
        int mobile=Array.IndexOf(QualitySettings.names,"Mobile");if(mobile>=0)QualitySettings.SetQualityLevel(mobile,true);
        EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){lines.Clear();running=finished=false;deadline=EditorApplication.timeSinceStartup+480;CityGameplay.HomeMode=true;LandscapeSceneBuilder.SetGameViewSize("2400x1080");SceneManager.LoadScene("Gameplay");}
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key,false);SaveDataInLocal.EditorSaveOverride=SessionState.GetString(Key+".old","");
            int marker=SessionState.GetInt(Key+".marker",-1);if(marker<0)PlayerPrefs.DeleteKey(GameCacheBootstrap.InstallMarkerKey);else PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey,marker);
            QualitySettings.SetQualityLevel(SessionState.GetInt(Key+".quality",QualitySettings.GetQualityLevel()),true);
            ProfilerDriver.enabled=false;
        }
    }
    static bool Ready()=>GameData.instance&&BattleManager.instance&&BattleManager.instance.BattleActive&&HomeTerritorySystem.Instance&&CameraPanTouchOnly.Instance&&StadiumMatchdayActivity.Instance;
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||finished)return;
        if(EditorApplication.timeSinceStartup>deadline){Finish("Perf probe watchdog expired.");return;}
        if(running||!Ready())return;running=true;deadline=EditorApplication.timeSinceStartup+(SessionState.GetBool(Key+".wheel",false)?520:420);
        var host=new GameObject("Perf Probe Runner");UnityEngine.Object.DontDestroyOnLoad(host);host.AddComponent<PerfProbeRunner>().StartCoroutine(Observe(Run()));
    }
    static IEnumerator Observe(IEnumerator routine)
    {
        while(true){bool more=false;object current=null;try{more=routine.MoveNext();if(more)current=routine.Current;}catch(Exception error){Finish(error.ToString());yield break;}if(!more){Finish(null);yield break;}yield return current;}
    }
    static void Write(){File.WriteAllLines(Report,lines);}
    static void Finish(string error)
    {
        if(finished)return;finished=true;if(error!=null)lines.Add("ERROR "+error);
        lines.Add("NOTE Editor play mode at the Mobile quality level, 2400x1080 Game view. Relative costs only; not an Android device measurement.");
        lines.Add("UTC "+DateTime.UtcNow.ToString("O"));Write();Time.timeScale=1;ProfilerDriver.enabled=false;EditorApplication.isPlaying=false;
    }
    static IEnumerator Run()
    {
        lines.Add("PERF PROBE "+SessionState.GetString(Key+".label","")+" quality="+QualitySettings.names[QualitySettings.GetQualityLevel()]);Write();
        yield return new WaitForSecondsRealtime(4f);
        var cam=CameraPanTouchOnly.Instance;
        if(SessionState.GetBool(Key+".wheel",false))
        {
            // Real wheel: the operator scrolls over the Game view; each line is one 0.25 s window.
            File.WriteAllText("Artifacts/Recovery/perf-probe-wheel-ready.txt",DateTime.UtcNow.ToString("O"));
            float end=Time.realtimeSinceStartup+75f;
            while(Time.realtimeSinceStartup<end)
            {
                float windowEnd=Time.realtimeSinceStartup+.25f,maxScroll=0;int startFrame=cam.LastWheelZoomFrame;
                while(Time.realtimeSinceStartup<windowEnd){var m=Mouse.current;if(m!=null){float s=m.scroll.ReadValue().y;if(Mathf.Abs(s)>Mathf.Abs(maxScroll))maxScroll=s;}yield return null;}
                if(Mathf.Abs(maxScroll)>0||cam.LastWheelZoomFrame!=startFrame)
                {
                    var pos=Mouse.current!=null?Mouse.current.position.ReadValue():Vector2.zero;
                    lines.Add($"WHEEL t={Time.realtimeSinceStartup:0.00} scroll={maxScroll:0.###} zoomed={(cam.LastWheelZoomFrame!=startFrame)} camY={cam.transform.position.y:0.0} focus={EditorWindow.focusedWindow?.GetType().Name} mouse={pos} screen={Screen.width}x{Screen.height} gate=[{CameraPanTouchOnly.DescribeWheelGate(pos)}]");Write();
                }
            }
            lines.Add($"WHEEL window closed camY={cam.transform.position.y:0.0}");Write();
        }
        if(SessionState.GetString(Key+".label","")=="police"){yield return PoliceCars(cam);yield break;}
        Settings();Inventory("Home day");Micro();Write();
        float min=Field(cam,"camMinHeight"),max=Field(cam,"camMaxHeight");
        var home=CityGameplay.Instance.Home;
        foreach(var view in Views(min,max)){cam.FocusOn(home);cam.ForceHeight(view.height);yield return new WaitForSecondsRealtime(2f);yield return Capture("Home day · "+view.name,cam,home,false);Write();}
        yield return Capture("Home day · camera drag across the city",cam,home,true);Write();
        bool began=StadiumMatchdayActivity.Instance.BeginMatchday();Check(began||StadiumMatchdayActivity.Instance.HasStarted,"Matchday running ("+(began?"started by probe":"already started by its schedule")+")");
        yield return new WaitForSecondsRealtime(14f);
        Inventory("Matchday");Write();
        var stadium=StadiumMatchdayActivity.Instance.transform.position;
        foreach(var view in Views(min,max)){cam.FocusOn(stadium);cam.ForceHeight(view.height);yield return new WaitForSecondsRealtime(2f);yield return Capture("Matchday · "+view.name,cam,stadium,false);Write();}
        yield return Capture("Matchday · camera drag across the city",cam,stadium,true);Write();
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/perf-probe-matchday.png");yield return null;
    }
    static void Check(bool ok,string what){lines.Add((ok?"PASS ":"FAIL ")+what);}
    /// <summary>Patrol cars use the shared city police car: facing = travel direction, sirens on the roof, no legacy van mesh.</summary>
    static IEnumerator PoliceCars(CameraPanTouchOnly cam)
    {
        var police=UnityEngine.Object.FindFirstObjectByType<LivePoliceSystem>();
        float until=Time.realtimeSinceStartup+40f;
        while(Time.realtimeSinceStartup<until&&(!police||police.ActivePatrolCars.Count(c=>c)==0)){if(!police)police=UnityEngine.Object.FindFirstObjectByType<LivePoliceSystem>();yield return new WaitForSecondsRealtime(.5f);}
        Check(Resources.Load<GameObject>("Vehicles/PoliceCar")!=null,"Shared police car model (Resources/Vehicles/PoliceCar) loads");
        var cars=police?police.ActivePatrolCars.Where(c=>c).ToList():new List<PoliceCarChaser>();
        Check(cars.Count>0,$"Patrol cars on the road ({cars.Count})");Write();
        if(cars.Count==0)yield break;
        // Travel direction vs facing, measured over 2 s of real driving for every patrol car.
        var start=cars.Select(c=>c.transform.position).ToArray();
        yield return new WaitForSecondsRealtime(2f);
        int moving=0,aligned=0;
        for(int i=0;i<cars.Count;i++)
        {
            if(!cars[i])continue;var delta=cars[i].transform.position-start[i];delta.y=0;
            if(delta.magnitude<1f)continue;moving++;
            var fwd=cars[i].transform.forward;fwd.y=0;float dot=Vector3.Dot(fwd.normalized,delta.normalized);
            if(dot>.85f)aligned++;
            var rends=cars[i].GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray();
            var b=rends.Length>0?rends[0].bounds:new Bounds(cars[i].transform.position,Vector3.zero);foreach(var r in rends)b.Encapsulate(r.bounds);
            lines.Add($"  {cars[i].name}: moved={delta.magnitude:0.0}m facingDot={dot:0.00} body={b.size.x:0.0}x{b.size.y:0.0}x{b.size.z:0.0} roofY={b.max.y-cars[i].transform.position.y:0.00} sirenHeight={cars[i].sirenHeight:0.00}");
        }
        Check(moving==0||aligned==moving,$"Moving patrol cars face their travel direction ({aligned}/{moving})");
        Check(cars.All(c=>!c||c.sirenHeight>.5f&&c.sirenHeight<4f),"Siren height sits just above the roof for every patrol car");
        // Every police-named vehicle mesh in the scene: the legacy VW van must not appear.
        var meshes=UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
            .Where(f=>f.sharedMesh&&f.GetComponentInParent<PoliceCarChaser>()!=null||f.sharedMesh&&f.transform.root.name.IndexOf("police",StringComparison.OrdinalIgnoreCase)>=0&&f.GetComponent<MeshRenderer>()&&f.sharedMesh.vertexCount>2000)
            .Select(f=>f.sharedMesh.name).Distinct().OrderBy(n=>n).ToList();
        lines.Add("POLICE VEHICLE MESHES: "+string.Join(", ",meshes));
        var legacyVan=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/police-car-belgian-vw-transporter/VW_transporter_Model.prefab");
        var legacy=legacyVan
            ?new HashSet<Mesh>(legacyVan.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).Where(m=>m)):new HashSet<Mesh>();
        var legacyFilters=UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(f=>f.sharedMesh&&legacy.Contains(f.sharedMesh)).ToList();
        int legacyInScene=legacyFilters.Count;
        foreach(var owner in legacyFilters.Select(f=>f.transform.parent?f.transform.parent:f.transform).Distinct().Take(8))
            lines.Add($"  legacy van at {HierarchyPath(owner)} active={owner.gameObject.activeInHierarchy} scene={owner.gameObject.scene.name} pos={owner.position}");
        Check(legacy.Count>0&&legacyInScene==0,$"No legacy VW police van mesh anywhere in the scene (legacy meshes={legacy.Count}, in scene={legacyInScene})");
        Write();
        // Close follow shot of the first moving car.
        var subject=cars.FirstOrDefault(c=>c)??cars[0];
        float min=Field(cam,"camMinHeight");cam.ForceHeight(min);
        float followEnd=Time.realtimeSinceStartup+3f;
        while(Time.realtimeSinceStartup<followEnd&&subject){cam.FocusOn(subject.transform.position);yield return null;}
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/police-car-patrol.png");yield return null;yield return null;
        lines.Add("SCREENSHOT Artifacts/Recovery/police-car-patrol.png");
    }
    /// <summary>Cost of individual calls the HUD and minimap make on their refresh frames.</summary>
    static void Micro()
    {
        var d=GameManager.Data;lines.Add("MICRO (ms per call, mean of 20):");
        void Time(string name,Action call){call();var watch=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<20;i++)call();lines.Add($"  {watch.Elapsed.TotalMilliseconds/20,8:0.000}  {name}");}
        Time("CampaignMissions.Steps",()=>CampaignMissions.Steps(d));
        Time("CampaignMissions.Ensure",()=>CampaignMissions.Ensure(d));
        Time("RecoveryProgression.Ensure",()=>RecoveryProgression.Ensure(d));
        Time("RecoveryProgression.NextGoal",()=>RecoveryProgression.NextGoal(d));
        Time("RecoveryProgression.OrientationHint",()=>RecoveryProgression.OrientationHint(d));
        Time("StreetTurfDirector.OwnedCount",()=>StreetTurfDirector.OwnedCount(d,1));
        Time("HomeTerritorySystem.Built",()=>HomeTerritorySystem.Built(d,0));
        Time("FindFirstObjectByType<LandscapeBattleHUD>",()=>UnityEngine.Object.FindFirstObjectByType<LandscapeBattleHUD>());
        Time("FindFirstObjectByType<StadiumMatchdayActivity>",()=>UnityEngine.Object.FindFirstObjectByType<StadiumMatchdayActivity>());
        Time("GameObject.Find(LevelPanel)",()=>GameObject.Find("LevelPanel"));
        Time("FindObjectsByType<SocialNpc>",()=>UnityEngine.Object.FindObjectsByType<SocialNpc>(FindObjectsSortMode.None));
        Time("FindObjectsByType<GangArea>",()=>UnityEngine.Object.FindObjectsByType<GangArea>(FindObjectsSortMode.None));
        Time("FindObjectsByType<PedestrianController>",()=>UnityEngine.Object.FindObjectsByType<PedestrianController>(FindObjectsSortMode.None));
        Time("FindObjectsByType<MatchdayGroupMarker>",()=>UnityEngine.Object.FindObjectsByType<MatchdayGroupMarker>(FindObjectsSortMode.None));
    }
    static IEnumerable<(string name,float height)> Views(float min,float max)
    {
        yield return ("gameplay view",Mathf.Lerp(min,max,.45f));
        yield return ("zoomed out",max);
        yield return ("close",min);
    }
    static float Field(object target,string name)=>(float)(target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(target)??0f);

    static readonly string[] RenderCounters={"SetPass Calls Count","Draw Calls Count","Batches Count","Triangles Count","Vertices Count","Shadow Casters Count","Visible Skinned Meshes Count"};
    static IEnumerator Capture(string label,CameraPanTouchOnly cam,Vector3 anchor,bool drag,int frames=150)
    {
        var recorders=RenderCounters.Select(n=>ProfilerRecorder.StartNew(ProfilerCategory.Render,n)).ToArray();
        var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
        double[] sums=new double[recorders.Length];double gcSum=0;
        var deltas=new List<float>();double cpuMain=0,gpu=0;int timingSamples=0;var timings=new FrameTiming[1];
        ProfilerDriver.profileEditor=false;ProfilerDriver.ClearAllFrames();ProfilerDriver.enabled=true;
        yield return null;
        float last=Time.realtimeSinceStartup;
        Vector3 a=anchor+new Vector3(-260,0,-180),b=anchor+new Vector3(260,0,200);
        for(int f=0;f<frames;f++)
        {
            if(drag&&f%6==0){float t=Mathf.PingPong(f/(float)frames*2f,1f);cam.FocusOn(Vector3.Lerp(a,b,t));}
            yield return null;
            float now=Time.realtimeSinceStartup;deltas.Add(now-last);last=now;
            for(int i=0;i<recorders.Length;i++)if(recorders[i].Valid)sums[i]+=recorders[i].LastValue;
            if(gc.Valid)gcSum+=gc.LastValue;
            FrameTimingManager.CaptureFrameTimings();if(FrameTimingManager.GetLatestTimings(1,timings)>0){cpuMain+=timings[0].cpuMainThreadFrameTime;gpu+=timings[0].gpuFrameTime;timingSamples++;}
        }
        ProfilerDriver.enabled=false;
        var sorted=deltas.OrderBy(d=>d).ToList();
        float avg=deltas.Average(),p95=sorted[(int)(sorted.Count*.95f)],worst=sorted[sorted.Count-1];
        lines.Add("");lines.Add($"=== {label} (camY={cam.transform.position.y:0}) ===");
        lines.Add($"FRAME avg={avg*1000:0.0}ms ({1f/avg:0.0} fps) p95={p95*1000:0.0}ms worst={worst*1000:0.0}ms"+(timingSamples>0?$" cpuMain={cpuMain/timingSamples:0.0}ms gpu={gpu/timingSamples:0.0}ms":" frameTiming=unavailable"));
        lines.Add("RENDER "+string.Join(" ",RenderCounters.Select((n,i)=>recorders[i].Valid?$"{n.Replace(" Count","").Replace(" ","")}={sums[i]/frames:0}":$"{n}=n/a"))+$" gcPerFrame={gcSum/frames/1024:0.0}KB");
        foreach(var r in recorders)r.Dispose();gc.Dispose();
        Aggregate();
    }
    static void Aggregate()
    {
        int first=ProfilerDriver.firstFrameIndex,lastFrame=ProfilerDriver.lastFrameIndex;
        if(first<0||lastFrame<first){lines.Add("PROFILER no frames recorded");return;}
        var self=new Dictionary<string,double>();var total=new Dictionary<string,double>();var gcBy=new Dictionary<string,double>();
        double playerLoop=0,editorLoop=0;int counted=0;var children=new List<int>();
        int worstFrame=-1;float worstMs=0;
        for(int frame=first;frame<=lastFrame;frame++)
        {
            using(var view=ProfilerDriver.GetHierarchyFrameDataView(frame,0,HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,HierarchyFrameDataView.columnTotalTime,false))
            {
                if(view==null||!view.valid)continue;counted++;
                int root=view.GetRootItemID();view.GetItemChildren(root,children);
                foreach(int top in children.ToArray())
                {
                    string topName=view.GetItemName(top);float topTotal=view.GetItemColumnDataAsFloat(top,HierarchyFrameDataView.columnTotalTime);
                    if(topName=="PlayerLoop"){playerLoop+=topTotal;if(topTotal>worstMs){worstMs=topTotal;worstFrame=frame;}}else if(topName=="EditorLoop"){editorLoop+=topTotal;continue;}
                    Walk(view,top,0,self,total,gcBy);
                }
            }
        }
        if(counted==0){lines.Add("PROFILER no readable frames");return;}
        lines.Add($"PROFILER frames={counted} PlayerLoop={playerLoop/counted:0.00}ms EditorLoop={editorLoop/counted:0.00}ms (editor-only, excluded below)");
        lines.Add("TOP SELF (ms/frame):");
        foreach(var kv in self.OrderByDescending(k=>k.Value).Take(32))lines.Add($"  {kv.Value/counted,7:0.00}  {kv.Key}");
        lines.Add("TOP SCRIPTS (total ms/frame):");
        foreach(var kv in total.Where(k=>k.Key.Contains("()")||k.Key.Contains("[Invoke]")||k.Key.Contains("[Coroutine")).OrderByDescending(k=>k.Value).Take(25))lines.Add($"  {kv.Value/counted,7:0.00}  {kv.Key}");
        lines.Add("TOP SYSTEMS (total ms/frame, depth<=3):");
        foreach(var kv in total.Where(k=>!k.Key.Contains("()")&&!k.Key.Contains("[Invoke]")).OrderByDescending(k=>k.Value).Take(24))lines.Add($"  {kv.Value/counted,7:0.00}  {kv.Key}");
        lines.Add("TOP GC ALLOC (KB/frame):");
        foreach(var kv in gcBy.OrderByDescending(k=>k.Value).Take(10))if(kv.Value>0)lines.Add($"  {kv.Value/counted/1024,7:0.0}  {kv.Key}");
        if(worstFrame<0)return;
        // The single slowest frame: what a hitch is made of.
        var wSelf=new Dictionary<string,double>();var wTotal=new Dictionary<string,double>();var wGc=new Dictionary<string,double>();
        using(var view=ProfilerDriver.GetHierarchyFrameDataView(worstFrame,0,HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,HierarchyFrameDataView.columnTotalTime,false))
        {
            if(view==null||!view.valid)return;view.GetItemChildren(view.GetRootItemID(),children);
            foreach(int top in children.ToArray())if(view.GetItemName(top)!="EditorLoop")Walk(view,top,0,wSelf,wTotal,wGc);
        }
        lines.Add($"WORST FRAME PlayerLoop={worstMs:0.0}ms self:");
        foreach(var kv in wSelf.OrderByDescending(k=>k.Value).Take(10))lines.Add($"  {kv.Value,7:0.00}  {kv.Key}");
        lines.Add("WORST FRAME scripts (total):");
        foreach(var kv in wTotal.Where(k=>k.Key.Contains("()")||k.Key.Contains("[Invoke]")).OrderByDescending(k=>k.Value).Take(8))lines.Add($"  {kv.Value,7:0.00}  {kv.Key}");
    }
    static void Walk(HierarchyFrameDataView view,int id,int depth,Dictionary<string,double> self,Dictionary<string,double> total,Dictionary<string,double> gcBy)
    {
        string name=view.GetItemName(id);
        Add(self,name,view.GetItemColumnDataAsFloat(id,HierarchyFrameDataView.columnSelfTime));
        if(depth<=3||name.Contains("()")||name.Contains("[Invoke]"))Add(total,name,view.GetItemColumnDataAsFloat(id,HierarchyFrameDataView.columnTotalTime));
        Add(gcBy,name,view.GetItemColumnDataAsFloat(id,HierarchyFrameDataView.columnGcMemory));
        var kids=new List<int>();view.GetItemChildren(id,kids);
        foreach(int child in kids)Walk(view,child,depth+1,self,total,gcBy);
    }
    static void Add(Dictionary<string,double> map,string key,double value){map.TryGetValue(key,out var v);map[key]=v+value;}

    static void Settings()
    {
        var rp=GraphicsSettings.currentRenderPipeline;var sb=new StringBuilder("SETTINGS ");
        sb.Append($"quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} pipeline={(rp?rp.name:"builtin")} lodBias={QualitySettings.lodBias} maxLOD={QualitySettings.maximumLODLevel} skinWeights={QualitySettings.skinWeights} vSync={QualitySettings.vSyncCount} targetFps={Application.targetFrameRate}");
        if(rp)foreach(var p in new[]{"renderScale","msaaSampleCount","supportsHDR","shadowDistance","shadowCascadeCount","mainLightShadowmapResolution","maxAdditionalLightsCount","additionalLightsRenderingMode","supportsAdditionalLightShadows","supportsSoftShadows","useSRPBatcher","supportsCameraDepthTexture","supportsCameraOpaqueTexture","upscalingFilter"})
        {var prop=rp.GetType().GetProperty(p,BindingFlags.Instance|BindingFlags.Public);if(prop!=null)sb.Append($" {p}={prop.GetValue(rp)}");}
        var cam=Camera.main;if(cam)sb.Append($" camFar={cam.farClipPlane} occlusionCulling={cam.useOcclusionCulling} occlusionData={StaticOcclusionCulling.umbraDataSize}B fov={cam.fieldOfView}");
        lines.Add(sb.ToString());
    }
    static void Inventory(string label)
    {
        lines.Add("");lines.Add($"### INVENTORY {label}");
        var renderers=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(r=>r.enabled&&!r.forceRenderingOff).ToArray();
        var lodRenderers=new HashSet<Renderer>();var lodGroups=UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
        foreach(var g in lodGroups)foreach(var lod in g.GetLODs())foreach(var r in lod.renderers)if(r)lodRenderers.Add(r);
        long Tris(Renderer r){Mesh m=r is SkinnedMeshRenderer s?s.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh;if(!m)return 0;long t=0;for(int i=0;i<m.subMeshCount;i++)t+=m.GetIndexCount(i)/3;return t;}
        var meshR=renderers.OfType<MeshRenderer>().ToArray();var skinned=renderers.OfType<SkinnedMeshRenderer>().ToArray();
        long allTris=meshR.Sum(Tris),visTris=meshR.Where(r=>r.isVisible).Sum(Tris);
        lines.Add($"RENDERERS mesh={meshR.Length} (visible {meshR.Count(r=>r.isVisible)}, staticBatched {meshR.Count(r=>r.isPartOfStaticBatch)}, inLODGroup {meshR.Count(lodRenderers.Contains)}, castShadows {meshR.Count(r=>r.shadowCastingMode!=ShadowCastingMode.Off)}) tris={allTris/1000}k visibleTris={visTris/1000}k skinned={skinned.Length} (visible {skinned.Count(r=>r.isVisible)}) particles={renderers.OfType<ParticleSystemRenderer>().Count()} lodGroups={lodGroups.Length} materials={renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().Count()} meshes={meshR.Select(r=>r.GetComponent<MeshFilter>()?.sharedMesh).Where(m=>m).Distinct().Count()}");
        lines.Add("HEAVIEST MESH RENDERERS OUTSIDE LOD GROUPS (tris, castShadows, static):");
        foreach(var r in meshR.Where(r=>!lodRenderers.Contains(r)).OrderByDescending(Tris).Take(12))lines.Add($"  {Tris(r),8} {(r.shadowCastingMode!=ShadowCastingMode.Off?"S":"-")}{(r.isPartOfStaticBatch?"B":"-")} {HierarchyPath(r.transform)}");
        var heavyNames=meshR.Where(r=>!lodRenderers.Contains(r)).GroupBy(r=>r.GetComponent<MeshFilter>()?.sharedMesh?.name??"?").Select(g=>(g.Key,count:g.Count(),tris:g.Sum(Tris))).OrderByDescending(g=>g.tris).Take(12);
        lines.Add("MESHES BY TOTAL TRIS (outside LOD groups):");foreach(var g in heavyNames)lines.Add($"  {g.tris/1000,6}k x{g.count,4} {g.Key}");
        var animators=UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(a=>a.enabled).ToArray();
        lines.Add($"ANIMATORS {animators.Length} "+string.Join(" ",animators.GroupBy(a=>a.cullingMode).Select(g=>$"{g.Key}={g.Count()}"))+$" skinnedOffscreenUpdate={skinned.Count(s=>s.updateWhenOffscreen)} skinQuality="+string.Join(",",skinned.GroupBy(s=>s.quality).Select(g=>$"{g.Key}:{g.Count()}")));
        var agents=UnityEngine.Object.FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Count(a=>a.enabled);
        var bodies=UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
        var colliders=UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Count(c=>c.enabled);
        var lights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(l=>l.enabled).ToArray();
        var canvases=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
        lines.Add($"AGENTS navAgents={agents} rigidbodies={bodies.Length} (dynamic {bodies.Count(b=>!b.isKinematic)}) colliders={colliders} lights={lights.Length} (shadowed {lights.Count(l=>l.shadows!=LightShadows.None)}) canvases={canvases.Length} gameObjects={UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Length}");
        var behaviours=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(b=>b.enabled);
        lines.Add("ENABLED BEHAVIOURS BY TYPE: "+string.Join(", ",behaviours.GroupBy(b=>b.GetType().Name).OrderByDescending(g=>g.Count()).Take(28).Select(g=>$"{g.Key}={g.Count()}")));
    }
    static string HierarchyPath(Transform t){var parts=new List<string>();for(int i=0;t&&i<4;i++,t=t.parent)parts.Insert(0,t.name);return string.Join("/",parts);}
}
public class PerfProbeRunner:MonoBehaviour{}
#endif
