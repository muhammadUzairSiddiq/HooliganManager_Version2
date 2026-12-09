#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Police art built inside Unity (Blender's Store install is not runnable from automation on this machine, 09 Dec):
///  - the police car split into body + four hinged doors (Door_FL/FR/RL/RR) with a dark cabin and seats,
///  - a carbine and a pistol for armed officers (the "Police Run" clip is a rifle run),
///  - uniform materials for the police types (patrol, traffic hi-vis, armed response).
/// Bridge commands (PoliceStoryEditorBridge): art-dump, art-build, art-preview.
/// </summary>
public static class PoliceArtBuilder
{
    public const string Folder="Assets/Generated/PoliceArt";
    const string CarFbx="Assets/ithappy/Megacity/Meshes/Vehicles/car_024.fbx";
    const string CarPrefabSource="Assets/ithappy/Megacity/Traffic/Prefabs/Cars/Police Car New.prefab";
    public const string CarPrefab="Assets/Resources/Vehicles/PoliceCar.prefab";
    public const string Report="Artifacts/Recovery/PoliceArt";

    public static void Dump()
    {
        Directory.CreateDirectory(Report);
        var sb=new StringBuilder();
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabSource);
        foreach(var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            var m=mf.sharedMesh;if(!m)continue;
            var mr=mf.GetComponent<MeshRenderer>();
            sb.AppendLine($"{Path(mf.transform)} mesh={m.name} verts={m.vertexCount} subs={m.subMeshCount} bounds={m.bounds.center:F3}/{m.bounds.size:F3} local={mf.transform.localPosition:F3} rot={mf.transform.localEulerAngles:F1} scale={mf.transform.localScale:F3} mats={string.Join(",",mr?mr.sharedMaterials.Select(x=>x?x.name:"null"):new string[0])} readable={m.isReadable}");
            if(!m.isReadable)continue;
            var v=m.vertices;
            for(int s=0;s<m.subMeshCount;s++)
            {
                var t=m.GetTriangles(s);var b=new Bounds(v[t[0]],Vector3.zero);foreach(var i in t)b.Encapsulate(v[i]);
                sb.AppendLine($"   sub{s} tris={t.Length/3} bounds={b.center:F3}/{b.size:F3}");
            }
        }
        File.WriteAllText(Report+"/car-dump.txt",sb.ToString());
        RenderPreview(prefab,Report+"/car-src.png");
    }
    public static void PreviewPrefab(string path){Directory.CreateDirectory(Report);var go=AssetDatabase.LoadAssetAtPath<GameObject>(path);RenderPreview(go,Report+"/"+System.IO.Path.GetFileNameWithoutExtension(path)+".png");var sb=new StringBuilder();foreach(var r in go.GetComponentsInChildren<Renderer>(true))sb.AppendLine(r.name+" : "+string.Join(", ",r.sharedMaterials.Select(m=>m?m.name+" ("+(m.HasProperty("_BaseColor")?m.GetColor("_BaseColor").ToString():"")+" tex "+(m.mainTexture?m.mainTexture.name:"-")+")":"null")));File.AppendAllText(Report+"/materials.txt",path+"\n"+sb);}
    public static void Build()
    {
        Directory.CreateDirectory(Report);Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/Resources/PoliceArt");
        var log=new StringBuilder();
        BuildWeapons(log);
        BuildCar(log);
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        File.WriteAllText(Report+"/build.txt",log.ToString());
        RenderPreview(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PoliceArt/Carbine.prefab"),Report+"/carbine.png");
        RenderPreview(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PoliceArt/TrafficBaton.prefab"),Report+"/baton.png");
        RenderPreview(AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefab),Report+"/car-closed.png");
        var open=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefab));
        foreach(var t in open.GetComponentsInChildren<Transform>())if(t.name.StartsWith("Door_"))t.localRotation*=Quaternion.Euler(0,t.name.EndsWith("L")?68:-68,0);
        RenderPreview(open,Report+"/car-open.png",-35);Object.DestroyImmediate(open);
    }

    // ── Mesh kit ──────────────────────────────────────────────────────────
    sealed class Kit
    {
        public readonly List<Vector3> v=new List<Vector3>();public readonly List<Vector3> n=new List<Vector3>();public readonly List<List<int>> sub=new List<List<int>>();
        public Kit(int subs){for(int i=0;i<subs;i++)sub.Add(new List<int>());}
        public void Quad(int s,Vector3 a,Vector3 b,Vector3 c,Vector3 d){var nn=Vector3.Cross(b-a,c-a).normalized;int i=v.Count;v.AddRange(new[]{a,b,c,d});for(int k=0;k<4;k++)n.Add(nn);sub[s].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});}
        public void Box(int s,Vector3 c,Vector3 size,Quaternion r)
        {
            var h=size*.5f;Vector3 P(float x,float y,float z)=>c+r*new Vector3(x*h.x,y*h.y,z*h.z);
            Quad(s,P(-1,-1,1),P(1,-1,1),P(1,1,1),P(-1,1,1));Quad(s,P(1,-1,-1),P(-1,-1,-1),P(-1,1,-1),P(1,1,-1));
            Quad(s,P(-1,1,1),P(1,1,1),P(1,1,-1),P(-1,1,-1));Quad(s,P(-1,-1,-1),P(1,-1,-1),P(1,-1,1),P(-1,-1,1));
            Quad(s,P(1,-1,1),P(1,-1,-1),P(1,1,-1),P(1,1,1));Quad(s,P(-1,-1,-1),P(-1,-1,1),P(-1,1,1),P(-1,1,-1));
        }
        /// <summary>Cylinder along local +Z from c (length forward), capped.</summary>
        public void Tube(int s,Vector3 c,float radius,float length,Quaternion r,int seg=10)
        {
            for(int i=0;i<seg;i++)
            {
                float a0=i*Mathf.PI*2/seg,a1=(i+1)*Mathf.PI*2/seg;
                Vector3 p0=new Vector3(Mathf.Cos(a0),Mathf.Sin(a0),0)*radius,p1=new Vector3(Mathf.Cos(a1),Mathf.Sin(a1),0)*radius;
                Quad(s,c+r*p1,c+r*p0,c+r*(p0+Vector3.forward*length),c+r*(p1+Vector3.forward*length));
                int k=v.Count;var f=c+r*(Vector3.forward*length);v.AddRange(new[]{f,c+r*(p0+Vector3.forward*length),c+r*(p1+Vector3.forward*length)});for(int q=0;q<3;q++)n.Add(r*Vector3.forward);sub[s].AddRange(new[]{k,k+1,k+2});
                k=v.Count;v.AddRange(new[]{c,c+r*p1,c+r*p0});for(int q=0;q<3;q++)n.Add(r*Vector3.back);sub[s].AddRange(new[]{k,k+1,k+2});
            }
        }
        public Mesh Build(string name)
        {
            var m=new Mesh{name=name};m.SetVertices(v);m.SetNormals(n);m.subMeshCount=sub.Count;for(int i=0;i<sub.Count;i++)m.SetTriangles(sub[i],i);m.RecalculateBounds();return m;
        }
    }
    static Material Mat(string name,Color color,float smooth=.35f,float metal=0,Color? emission=null)
    {
        string path=$"{Folder}/{name}.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
        m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smooth);m.SetFloat("_Metallic",metal);
        if(emission.HasValue){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",emission.Value);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;}
        EditorUtility.SetDirty(m);return m;
    }
    static GameObject SaveModel(string name,Mesh mesh,Material[] mats)
    {
        string meshPath=$"{Folder}/{name}.asset";AssetDatabase.DeleteAsset(meshPath);AssetDatabase.CreateAsset(mesh,meshPath);
        var go=new GameObject(name);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=mats;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var prefab=PrefabUtility.SaveAsPrefabAsset(go,$"Assets/Resources/PoliceArt/{name}.prefab");Object.DestroyImmediate(go);return prefab;
    }

    /// <summary>
    /// Carbine (~0.78 m) and traffic baton, real-world metres. Origin = right-hand grip, +Z = muzzle, +Y = up.
    /// The kit scales them by characterScale at runtime.
    /// </summary>
    static void BuildWeapons(StringBuilder log)
    {
        var metal=Mat("Weapon_Metal",new Color(.09f,.095f,.1f),.55f,.6f);var poly=Mat("Weapon_Polymer",new Color(.16f,.17f,.15f),.25f);
        var k=new Kit(2);var I=Quaternion.identity;
        k.Box(0,new Vector3(0,.075f,.06f),new Vector3(.055f,.085f,.34f),I);          // receiver
        k.Box(1,new Vector3(0,.07f,.33f),new Vector3(.06f,.065f,.22f),I);            // handguard
        k.Tube(0,new Vector3(0,.08f,.44f),.012f,.22f,I);                               // barrel
        k.Tube(0,new Vector3(0,.08f,.645f),.018f,.05f,I);                              // flash hider
        k.Box(1,new Vector3(0,-.04f,.0f),new Vector3(.032f,.11f,.045f),Quaternion.Euler(-18,0,0)); // pistol grip
        k.Box(0,new Vector3(0,-.02f,.12f),new Vector3(.03f,.15f,.07f),Quaternion.Euler(12,0,0)); // magazine
        k.Box(1,new Vector3(0,.07f,-.2f),new Vector3(.045f,.075f,.2f),I);            // stock
        k.Box(1,new Vector3(0,.035f,-.3f),new Vector3(.045f,.12f,.03f),I);           // butt plate
        k.Box(0,new Vector3(0,.14f,.08f),new Vector3(.035f,.04f,.1f),I);             // optic
        k.Box(0,new Vector3(0,.125f,.2f),new Vector3(.012f,.025f,.02f),I);           // front sight
        SaveModel("Carbine",k.Build("Carbine"),new[]{metal,poly});
        var b=new Kit(2);
        b.Tube(0,new Vector3(0,0,-.06f),.02f,.13f,I);                                  // handle
        b.Tube(1,new Vector3(0,0,.07f),.024f,.32f,I);                                  // lit wand
        SaveModel("TrafficBaton",b.Build("TrafficBaton"),new[]{Mat("Baton_Handle",new Color(.08f,.08f,.08f)),Mat("Baton_Light",new Color(1f,.45f,.05f),.6f,0,new Color(2.4f,.9f,.05f))});
        log.AppendLine("weapons: Carbine (receiver, handguard, barrel, grip, magazine, stock, optic) + TrafficBaton");
    }

    // ── Police car with doors ─────────────────────────────────────────────
    static Mesh ReadableCopy(string fbx,string meshName)
    {
        var importer=(ModelImporter)AssetImporter.GetAtPath(fbx);bool was=importer.isReadable;
        if(!was){importer.isReadable=true;importer.SaveAndReimport();}
        try
        {
            var src=AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().First(m=>m.name==meshName);
            var copy=Object.Instantiate(src);copy.name=meshName+"_copy";return copy;
        }
        finally{if(!was){importer.isReadable=false;importer.SaveAndReimport();}}
    }

    static void BuildCar(StringBuilder log)
    {
        var src=ReadableCopy(CarFbx,"car_024");
        var V=src.vertices;var N=src.normals;var UV=src.uv;var C=src.colors;
        var bounds=src.bounds;float sideX=0;foreach(var p in V)if(p.y>.4f&&p.y<1.2f&&Mathf.Abs(p.z)<1f)sideX=Mathf.Max(sideX,Mathf.Abs(p.x));
        // Door volume: between the wheel arches, sill to window top, the outer skin only (mirrors excluded).
        const float sill=.34f,top=1.74f,arch=1.03f,split=.04f;
        int Door(Vector3 c,Vector3 n)
        {
            if(c.y<sill||c.y>top||Mathf.Abs(c.z)>arch||Mathf.Abs(c.x)<.55f||Mathf.Abs(c.x)>sideX+.02f)return -1;
            if(Mathf.Sign(n.x)!=Mathf.Sign(c.x)||Mathf.Abs(n.x)<(c.y>1.2f?.3f:.5f))return -1;
            if(c.y>1.05f&&c.z>.9f)return -1; // A-pillar / mirror corner
            bool left=c.x<0,front=c.z>split;
            return front?(left?0:1):(left?2:3);
        }
        string[] doorNames={"Door_FL","Door_FR","Door_RL","Door_RR"};
        var bodySubs=new List<int>[src.subMeshCount];var doorTris=new List<int>[4,2];
        for(int s=0;s<src.subMeshCount;s++)bodySubs[s]=new List<int>();
        for(int d=0;d<4;d++)for(int s=0;s<2;s++)doorTris[d,s]=new List<int>();
        int moved=0;
        for(int s=0;s<src.subMeshCount;s++)
        {
            var t=src.GetTriangles(s);
            for(int i=0;i<t.Length;i+=3)
            {
                Vector3 a=V[t[i]],b=V[t[i+1]],c=V[t[i+2]];var cen=(a+b+c)/3;var nn=Vector3.Cross(b-a,c-a).normalized;
                int d=Door(cen,nn);
                if(d<0||s>1){bodySubs[s].AddRange(new[]{t[i],t[i+1],t[i+2]});continue;}
                doorTris[d,s].AddRange(new[]{t[i],t[i+1],t[i+2]});moved++;
            }
        }
        var body=Object.Instantiate(src);body.name="PoliceCar_Body";for(int s=0;s<src.subMeshCount;s++)body.SetTriangles(bodySubs[s],s);body.RecalculateBounds();
        var mats=AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabSource).GetComponent<MeshRenderer>().sharedMaterials;
        var interior=Mat("Car_Interior",new Color(.06f,.065f,.075f),.1f);var seat=Mat("Car_Seat",new Color(.12f,.13f,.15f),.15f);
        var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabSource));
        PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        root.name="PoliceCar";
        string bodyPath=$"{Folder}/PoliceCar_Body.asset";AssetDatabase.DeleteAsset(bodyPath);AssetDatabase.CreateAsset(body,bodyPath);
        root.GetComponent<MeshFilter>().sharedMesh=body;
        for(int d=0;d<4;d++)
        {
            var used=new HashSet<int>();for(int s=0;s<2;s++)foreach(var i in doorTris[d,s])used.Add(i);
            if(used.Count==0){log.AppendLine(doorNames[d]+": no triangles");continue;}
            var db=new Bounds(V[used.First()],Vector3.zero);foreach(var i in used)db.Encapsulate(V[i]);
            // Hinge on the door's front edge, at the outer skin, mid height.
            var hinge=new Vector3(d%2==0?db.min.x:db.max.x,db.center.y,db.max.z);
            var map=new Dictionary<int,int>();var verts=new List<Vector3>();var norms=new List<Vector3>();var uvs=new List<Vector2>();var cols=new List<Color>();
            int Map(int i){if(map.TryGetValue(i,out var j))return j;j=verts.Count;map[i]=j;verts.Add(V[i]-hinge);norms.Add(N[i]);if(UV.Length>0)uvs.Add(UV[i]);if(C.Length>0)cols.Add(C[i]);return j;}
            var outer=new List<int>[2]{new List<int>(),new List<int>()};
            for(int s=0;s<2;s++)foreach(var i in doorTris[d,s])outer[s].Add(Map(i));
            // Inner face of the door panel: the same skin, flipped, slightly inset, dark trim.
            var inner=new List<int>();int baseCount=verts.Count;
            float inset=d%2==0?.035f:-.035f;
            for(int i=0;i<baseCount;i++){verts.Add(verts[i]+new Vector3(inset,0,0));norms.Add(-norms[i]);if(uvs.Count>0)uvs.Add(uvs[i]);if(cols.Count>0)cols.Add(cols[i]);}
            foreach(var s in outer)for(int i=0;i<s.Count;i+=3)inner.AddRange(new[]{s[i]+baseCount,s[i+2]+baseCount,s[i+1]+baseCount});
            var dm=new Mesh{name="PoliceCar_"+doorNames[d]};dm.SetVertices(verts);dm.SetNormals(norms);if(uvs.Count==verts.Count)dm.SetUVs(0,uvs);if(cols.Count==verts.Count)dm.SetColors(cols);
            dm.subMeshCount=3;dm.SetTriangles(outer[0],0);dm.SetTriangles(outer[1],1);dm.SetTriangles(inner,2);dm.RecalculateBounds();
            string p=$"{Folder}/PoliceCar_{doorNames[d]}.asset";AssetDatabase.DeleteAsset(p);AssetDatabase.CreateAsset(dm,p);
            var door=new GameObject(doorNames[d]);door.transform.SetParent(root.transform,false);door.transform.localPosition=hinge;
            door.AddComponent<MeshFilter>().sharedMesh=dm;door.AddComponent<MeshRenderer>().sharedMaterials=new[]{mats[0],mats.Length>1?mats[1]:mats[0],interior};
            log.AppendLine($"{doorNames[d]}: {(outer[0].Count+outer[1].Count)/3} tris, hinge {hinge:F2}, size {db.size:F2}");
        }
        // Cabin: a dark tub seen through an open door, plus four seats.
        var k=new Kit(2);float w=sideX-.24f;
        Vector3 cMin=new Vector3(-w,sill+.1f,-arch+.05f),cMax=new Vector3(w,1.42f,arch-.05f);
        Vector3 P(float x,float y,float z)=>new Vector3(Mathf.Lerp(cMin.x,cMax.x,x),Mathf.Lerp(cMin.y,cMax.y,y),Mathf.Lerp(cMin.z,cMax.z,z));
        // Inward-facing walls (visible from outside through a door gap).
        k.Quad(0,P(1,0,0),P(1,1,0),P(0,1,0),P(0,0,0));k.Quad(0,P(0,0,1),P(0,1,1),P(1,1,1),P(1,0,1));
        k.Quad(0,P(0,0,0),P(0,1,0),P(0,1,1),P(0,0,1));k.Quad(0,P(1,0,1),P(1,1,1),P(1,1,0),P(1,0,0));
        k.Quad(0,P(0,0,1),P(1,0,1),P(1,0,0),P(0,0,0));
        foreach(float z in new[]{.45f,-.55f})foreach(float x in new[]{-.45f,.45f})
        {
            k.Box(1,new Vector3(x*w*1.05f,sill+.33f,z),new Vector3(.5f,.16f,.5f),Quaternion.identity);
            k.Box(1,new Vector3(x*w*1.05f,sill+.68f,z-.27f),new Vector3(.5f,.6f,.12f),Quaternion.Euler(-12,0,0));
        }
        k.Box(1,new Vector3(-.45f*w,sill+.85f,.95f),new Vector3(.32f,.32f,.05f),Quaternion.Euler(-30,0,0)); // steering wheel
        var cabin=k.Build("PoliceCar_Cabin");string cp=$"{Folder}/PoliceCar_Cabin.asset";AssetDatabase.DeleteAsset(cp);AssetDatabase.CreateAsset(cabin,cp);
        var cab=new GameObject("Cabin");cab.transform.SetParent(root.transform,false);cab.AddComponent<MeshFilter>().sharedMesh=cabin;cab.AddComponent<MeshRenderer>().sharedMaterials=new[]{interior,seat};
        if(File.Exists(CarPrefab)&&!File.Exists(Report+"/PoliceCar.before-doors.prefab.txt"))File.Copy(CarPrefab,Report+"/PoliceCar.before-doors.prefab.txt");
        PrefabUtility.SaveAsPrefabAsset(root,CarPrefab);Object.DestroyImmediate(root);
        log.AppendLine($"car: {moved} skin triangles moved into doors; side x {sideX:F2}; body bounds {bounds.size:F2}");
    }
    static string Path(Transform t)=>t.parent?Path(t.parent)+"/"+t.name:t.name;

    /// <summary>Four-view preview (side, front, top, 3/4) of a model, rendered off-screen.</summary>
    public static void RenderPreview(GameObject source,string file,float yaw34=35)
    {
        var go=Object.Instantiate(source);go.hideFlags=HideFlags.HideAndDontSave;
        foreach(var mb in go.GetComponentsInChildren<MonoBehaviour>(true))mb.enabled=false;
        var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
        int size=512;var sheet=new Texture2D(size*2,size*2,TextureFormat.RGB24,false);
        var rt=new RenderTexture(size,size,24);
        var camGo=new GameObject("PreviewCam"){hideFlags=HideFlags.HideAndDontSave};var cam=camGo.AddComponent<Camera>();
        cam.targetTexture=rt;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.55f,.6f,.66f);cam.orthographic=true;
        float r0=b.extents.magnitude;cam.orthographicSize=r0*1.05f;cam.nearClipPlane=.01f;cam.farClipPlane=r0*10;
        var lightGo=new GameObject("PreviewLight"){hideFlags=HideFlags.HideAndDontSave};var light=lightGo.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;lightGo.transform.rotation=Quaternion.Euler(50,-30,0);
        Vector3[] dirs={Vector3.right,Vector3.forward,Vector3.up,Quaternion.Euler(0,yaw34,0)*new Vector3(1,.6f,1).normalized};
        for(int i=0;i<4;i++)
        {
            var d=dirs[i].normalized;cam.transform.position=b.center+d*r0*4;cam.transform.LookAt(b.center,i==2?Vector3.forward:Vector3.up);
            cam.Render();RenderTexture.active=rt;var tex=new Texture2D(size,size,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,size,size),0,0);tex.Apply();
            sheet.SetPixels((i%2)*size,(1-i/2)*size,size,size,tex.GetPixels());Object.DestroyImmediate(tex);
        }
        RenderTexture.active=null;sheet.Apply();File.WriteAllBytes(file,sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);Object.DestroyImmediate(camGo);Object.DestroyImmediate(lightGo);Object.DestroyImmediate(go);rt.Release();
    }
}
#endif
