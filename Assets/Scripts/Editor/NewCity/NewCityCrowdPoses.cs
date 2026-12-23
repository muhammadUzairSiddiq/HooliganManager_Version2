#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// Bakes the WP6 characters (Assets/NewCity/Art/Prefabs/Characters, clips in HM_Anims.fbx) into
    /// instanced pose libraries for CityCrowd: one library per CityCrowd.Kit, 16 poses per look+clip
    /// variant from the LOD2 skins (~800 triangles per person). Vertex colour carries the look (RGB x
    /// baked AO), uv0 is zero so the instanced shader does not tint it. Output:
    /// Assets/NewCity/Dressing/Crowd/WP6_&lt;Kit&gt;.asset (built once; delete to rebake).
    /// </summary>
    public static class NewCityCrowdPoses
    {
        const string Prefabs = "Assets/NewCity/Art/Prefabs/Characters/", Clips = "Assets/NewCity/Art/Characters/Animations/HM_Anims.fbx";
        const string Folder = "Assets/NewCity/Dressing/Crowd/";
        const int Poses = 16;

        /// <summary>20 Dec: WP6b only (libraries WP6b_&lt;Kit&gt;.asset; the WP6 ones are retired). Vertex colour is the
        /// kit texture sampled at each vertex of the LOD2 skin (the instanced shader stays vertex-colour).</summary>
        public const string Prefix = "WP6b_";
        static readonly (string look, string clip)[][] Sets =
        {
            // 20 Dec: Mixamo clips only (WP6b/Anims: MX_Cheer, MX_Clap, MX_Taunt, MX_Taunt_Gesture, MX_Walk, MX_Look_Around, MX_Talk).
            // Index meaning is kept for the dressing's action lists: 0-7 standing supporters, 8-9 pavement walkers.
            // Home: the four WP6b civilians in the Home kit
            new[] { ("WP6b_Remy_Home", "MX_Cheer"), ("WP6b_Brian_Home", "MX_Clap"), ("WP6b_Josh_Home", "MX_Taunt"), ("WP6b_Megan_Home", "MX_Taunt_Gesture"), ("WP6b_Remy_Home", "MX_Clap"), ("WP6b_Brian_Home", "MX_Cheer"), ("WP6b_Megan_Home", "MX_Clap"), ("WP6b_Josh_Home", "MX_Cheer"), ("WP6b_Brian_Home", "MX_Walk"), ("WP6b_Megan_Home", "MX_Walk"), ("WP6b_Remy_Home", "MX_Run"), ("WP6b_Josh_Home", "MX_Run") },   // 10-11: flee (CityCrowd.Play Run)
            // Rival
            new[] { ("WP6b_Remy_Rival", "MX_Taunt"), ("WP6b_Brian_Rival", "MX_Cheer"), ("WP6b_Josh_Rival", "MX_Taunt_Gesture"), ("WP6b_Megan_Rival", "MX_Clap"), ("WP6b_Remy_Rival", "MX_Cheer"), ("WP6b_Brian_Rival", "MX_Taunt"), ("WP6b_Remy_Rival", "MX_Run"), ("WP6b_Josh_Rival", "MX_Run") },   // 6-7: flee
            // Police (hi-vis foot, riot with shields)
            new[] { ("WP6b_Police_Foot", "Idle"), ("WP6b_Police_Foot", "MX_Look_Around"), ("WP6b_Police_Riot", "Shield_Idle"), ("WP6b_Police_Foot", "MX_Talk"), ("WP6b_Police_Riot", "Shield_Idle"), ("WP6b_Police_Handler", "MX_Look_Around") },
            // Steward: the WP6b Brian steward kit (orange polo, 20 Dec)
            new[] { ("WP6b_Brian_Steward", "Idle"), ("WP6b_Brian_Steward", "MX_Look_Around"), ("WP6b_Brian_Steward", "MX_Talk") },
            // Mounted (WP6 horse + WP6b rider)
            new[] { ("Police_Horse_Mounted", "Horse_Idle") },
        };

        /// <summary>Bridge crowd-atlas-rebake sets this so every kit library is baked again (uv0 kept, kit atlas written).</summary>
        public static bool ForceRebake;

        public static bool Available => File.Exists(Prefabs + "WP6b_Remy_Home.prefab") && File.Exists(Clips);

        /// <summary>Bridge "crowd-rebake" (20 Dec): rebakes the pose libraries and their impostor atlases in place (same
        /// asset paths, so the dressed area scenes keep their references). Returns a one-line summary.</summary>
        public static string Rebake()
        {
            var libs = Libraries();
            var names = System.Enum.GetNames(typeof(CityCrowd.Kit));
            var parts = new List<string>();
            for (int i = 0; i < libs.Length; i++)
            {
                if (!libs[i]) { parts.Add(names[i] + " MISSING"); continue; }
                if (names[i] != "Mounted") Dresser.ImpostorMaterial(libs[i], "WP6bImpostors_" + names[i], true);
                parts.Add($"{names[i]} {libs[i].variants.Length} variants [{string.Join(", ", libs[i].variants.Select(v => v.name.Split('/').Last().Trim()).Distinct())}]");
            }
            AssetDatabase.SaveAssets();
            return string.Join("; ", parts);
        }

        static readonly Dictionary<Texture, Texture2D> readable = new Dictionary<Texture, Texture2D>();
        /// <summary>A CPU copy of a kit texture (256 px, sRGB values as stored), without touching its importer.</summary>
        static Texture2D Readable(Texture tex)
        {
            if (!tex) return null;
            if (readable.TryGetValue(tex, out var r) && r) return r;
            var rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            r = new Texture2D(256, 256, TextureFormat.RGBA32, false, false);
            r.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); r.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            return readable[tex] = r;
        }

        /// <summary>One library per CityCrowd.Kit (Home, Rival, Police, Steward, Mounted).</summary>
        public static CrowdPoseLibrary[] Libraries()
        {
            var names = System.Enum.GetNames(typeof(CityCrowd.Kit));
            var result = new CrowdPoseLibrary[names.Length];
            if (!Available) return result;
            var clips = AssetDatabase.LoadAllAssetsAtPath(Clips).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            mx.Clear();   // 20 Dec: Mixamo clips by file name (MX_Walk ...)
            foreach (var file in Directory.GetFiles("Assets/NewCity/Art/Characters/WP6b/Anims", "*.fbx"))
            {
                var c = AssetDatabase.LoadAllAssetsAtPath(file.Replace('\\', '/')).OfType<AnimationClip>().FirstOrDefault(x => !x.name.StartsWith("__preview"));
                if (c) mx[Path.GetFileNameWithoutExtension(file)] = c;
            }
            var horseClips = AssetDatabase.LoadAllAssetsAtPath("Assets/NewCity/Art/Characters/Police_Horse.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            for (int k = 0; k < names.Length && k < Sets.Length; k++)
            {
                string path = Folder + Prefix + names[k] + ".asset";
                var lib = AssetDatabase.LoadAssetAtPath<CrowdPoseLibrary>(path);
                if (!ForceRebake && lib && lib.atlas && lib.variants != null && lib.variants.Select(v => v.name).SequenceEqual(Sets[k].Select(s => s.look + " / " + s.clip))) { result[k] = lib; continue; }   // rebake when a look or clip changes
                Directory.CreateDirectory(Folder);
                if (!lib) { lib = ScriptableObject.CreateInstance<CrowdPoseLibrary>(); AssetDatabase.CreateAsset(lib, path); }
                else foreach (var old in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray()) Object.DestroyImmediate(old, true);   // rebake: drop the old pose meshes
                var variants = new List<CrowdPoseLibrary.Variant>();
                var atlas = new AtlasBuilder();
                foreach (var (look, clipName) in Sets[k])
                {
                    var v = Bake(look, clipName, clips, horseClips, atlas);
                    if (v != null) variants.Add(v);
                }
                lib.atlas = atlas.Finish(variants, Folder + Prefix + names[k] + "_Atlas.png");
                foreach (var v in variants) foreach (var m in v.poses) AssetDatabase.AddObjectToAsset(m, lib);
                lib.variants = variants.ToArray();   // 23 Dec: assign BEFORE saving (was after, so the poses were saved as {fileID: 0})
                EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets(); AssetDatabase.ForceReserializeAssets(new[] { path });
                result[k] = lib.variants.Length > 0 ? lib : null;
            }
            return result;
        }

        /// <summary>
        /// 22 Dec: one texture atlas per kit library. Slot 0 is white (skins without a kit texture); every other slot is a
        /// kit texture (Remy/Brian/Josh/Megan ...) at 256 px. Meshes keep their own uv0 while baking; Finish() remaps uv0 into
        /// the slot's cell (inset by 2 px against bilinear/mip bleed) and writes the atlas PNG with mips and ASTC for Android/iOS.
        /// </summary>
        sealed class AtlasBuilder
        {
            const int Cell = 256; const float Pad = 2f / Cell;
            readonly List<Texture2D> slots = new List<Texture2D> { null };
            public int Slot(Texture2D tex)
            {
                if (!tex) return 0;
                int i = slots.IndexOf(tex);
                if (i < 0) { slots.Add(tex); i = slots.Count - 1; }
                return i;
            }

            public Texture2D Finish(List<CrowdPoseLibrary.Variant> variants, string png)
            {
                int grid = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(slots.Count)));
                var pixels = new Color32[grid * Cell * grid * Cell];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                for (int s = 1; s < slots.Count; s++)
                {
                    var src = slots[s].GetPixels32(); int cx = (s % grid) * Cell, cy = (s / grid) * Cell;
                    for (int y = 0; y < Cell; y++)
                        for (int x = 0; x < Cell; x++) pixels[(cy + y) * grid * Cell + cx + x] = src[y * Cell + x];
                }
                var uv0 = new List<Vector2>(); var uv1 = new List<Vector2>(); int clamped = 0;
                foreach (var v in variants) foreach (var m in v.poses)
                {
                    m.GetUVs(0, uv0); m.GetUVs(1, uv1);
                    for (int i = 0; i < uv0.Count; i++)
                    {
                        int s = Mathf.RoundToInt(uv1[i].x);
                        var u = uv0[i];
                        if (u.x < 0 || u.x > 1 || u.y < 0 || u.y > 1) clamped++;
                        float lx = Mathf.Lerp(Pad, 1 - Pad, Mathf.Clamp01(u.x)), ly = Mathf.Lerp(Pad, 1 - Pad, Mathf.Clamp01(u.y));
                        uv0[i] = new Vector2(((s % grid) + lx) / grid, ((s / grid) + ly) / grid);
                    }
                    m.SetUVs(0, uv0); m.uv2 = null;
                }
                if (clamped > 0) Debug.LogWarning($"NewCityCrowdPoses: {clamped} vertex UVs outside 0..1 were clamped into their atlas cell ({png})");
                var tex = new Texture2D(grid * Cell, grid * Cell, TextureFormat.RGBA32, false, false);
                tex.SetPixels32(pixels); tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(png));
                File.WriteAllBytes(png, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(png);
                importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true; importer.alphaSource = TextureImporterAlphaSource.None;
                importer.mipmapEnabled = true; importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
                importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 1024; importer.isReadable = false;
                importer.textureCompression = TextureImporterCompression.Compressed;
                foreach (var platform in new[] { "Android", "iPhone" })
                    importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = platform, overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6, textureCompression = TextureImporterCompression.Compressed });
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            }
        }

        static readonly Dictionary<string, AnimationClip> mx = new Dictionary<string, AnimationClip>();
        static AnimationClip Find(List<AnimationClip> clips, string name) => mx.TryGetValue(name, out var m) ? m :
            (clips.FirstOrDefault(c => c.name == name) ?? clips.FirstOrDefault(c => c.name.EndsWith("|" + name) || c.name.EndsWith(name)));

        static CrowdPoseLibrary.Variant Bake(string look, string clipName, List<AnimationClip> clips, List<AnimationClip> horseClips, AtlasBuilder atlas)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + look + ".prefab");
            if (!prefab) { Debug.LogWarning("NewCityCrowdPoses: missing " + look); return null; }
            var instance = (GameObject)Object.Instantiate(prefab);
            var graphs = new List<PlayableGraph>(); var players = new List<AnimationClipPlayable>();
            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                float duration = 1f;
                foreach (var animator in instance.GetComponentsInChildren<Animator>(true))
                {
                    bool horse = animator.avatar == null || !animator.avatar.isHuman;
                    var clip = horse ? Find(horseClips, clipName) ?? Find(horseClips, "Horse_Idle") : Find(clips, horse ? clipName : (look.Contains("Mounted") ? "Ride_Idle" : clipName));
                    if (!clip) continue;
                    animator.runtimeAnimatorController = null;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var player = AnimationPlayableUtilities.PlayClip(animator, clip, out var graph);
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    graphs.Add(graph); players.Add(player);
                    if (!horse || look.Contains("Mounted")) duration = Mathf.Max(duration, clip.length);
                }
                if (players.Count == 0) { Debug.LogWarning($"NewCityCrowdPoses: no clip {clipName} for {look}"); return null; }
                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var lod2 = skins.Where(s => s.name.Contains("LOD2")).ToArray();
                if (lod2.Length > 0) skins = lod2;
                var variant = new CrowdPoseLibrary.Variant { name = look + " / " + clipName, duration = duration, poses = new Mesh[Poses] };
                for (int p = 0; p < Poses; p++)
                {
                    for (int i = 0; i < players.Count; i++)
                    {
                        var c = players[i].GetAnimationClip();
                        players[i].SetTime(c.length * p / Poses);
                        graphs[i].Evaluate(0);
                    }
                    var verts = new List<Vector3>(); var normals = new List<Vector3>(); var colours = new List<Color>(); var tris = new List<int>(); var uv0s = new List<Vector2>(); var slotUvs = new List<Vector2>();
                    foreach (var skin in skins)
                    {
                        var baked = new Mesh(); skin.BakeMesh(baked, true);
                        var m = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                        var v = baked.vertices; var n = baked.normals; var col = baked.colors; var uv = baked.uv;
                        var tint = skin.sharedMaterial && skin.sharedMaterial.HasProperty("_BaseColor") ? skin.sharedMaterial.GetColor("_BaseColor") : Color.white;
                        var kitTex = skin.sharedMaterial && skin.sharedMaterial.HasProperty("_BaseMap") ? Readable(skin.sharedMaterial.GetTexture("_BaseMap")) : null;
                        int slot = atlas.Slot(kitTex);   // 22 Dec: kit texture goes to the per-kit atlas, uv0 is kept (no vertex-colour sampling)
                        int start = verts.Count;
                        for (int i = 0; i < v.Length; i++)
                        {
                            verts.Add(m.MultiplyPoint3x4(v[i]));
                            normals.Add(n.Length == v.Length ? m.MultiplyVector(n[i]).normalized : Vector3.up);
                            var c = col.Length == v.Length ? col[i] : Color.white;
                            colours.Add(new Color(c.r * c.a * tint.r, c.g * c.a * tint.g, c.b * c.a * tint.b, 1f));   // RGB x baked AO, opaque
                            uv0s.Add(uv.Length == v.Length ? uv[i] : Vector2.zero); slotUvs.Add(new Vector2(slot, 0));   // 22 Dec: keep uv0, remapped into the kit atlas by AtlasBuilder.Finish
                        }
                        foreach (int t in baked.triangles) tris.Add(start + t);
                        Object.DestroyImmediate(baked);
                    }
                    var mesh = new Mesh { name = $"{look}_{clipName}_{p:00}", indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                    mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetColors(colours);
                    mesh.SetUVs(0, uv0s); mesh.SetUVs(1, slotUvs); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
                    variant.poses[p] = mesh;
                }
                return variant;
            }
            finally
            {
                foreach (var g in graphs) if (g.IsValid()) g.Destroy();
                Object.DestroyImmediate(instance);
            }
        }
    }
}
#endif
