#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 20 Dec (bridge "wp6b-portraits"): the squad panel showed the old M2 face atlas, so the crew looked like other
    /// people than the bodies on the street. This renders head-and-shoulders portraits of the actual WP6b bodies
    /// (Josh, Remy, Brian, Megan in the Home kit, then the Rival kit) into a 4x4 atlas with the same cell layout as
    /// the old one: Assets/Resources/NewCityPortraits/CrewFaces.png. Slot order = <see cref="NewCityHooligan.PortraitLooks"/>.
    /// </summary>
    public static class NewCityPortraits
    {
        const string Out = "Assets/Resources/NewCityPortraits/CrewFaces.png";
        const int Cell = 256, Grid = 4;

        public static string Build()
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/NewCity/Art/Characters/WP6b/Anims/MX_Talk.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
            var atlas = new Texture2D(Cell * Grid, Cell * Grid, TextureFormat.RGBA32, false);
            var bg = new Color(.11f, .14f, .16f, 1f);
            atlas.SetPixels(Enumerable.Repeat(bg, Cell * Cell * Grid * Grid).ToArray());
            var root = new Vector3(0, -1000, 0);
            var lightGo = new GameObject("__portrait_key"); var key = lightGo.AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.25f; key.color = new Color(1f, .96f, .9f);
            lightGo.transform.rotation = Quaternion.Euler(28, 200, 0);
            var fillGo = new GameObject("__portrait_fill"); var fill = fillGo.AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = .45f; fill.color = new Color(.7f, .8f, 1f);
            fillGo.transform.rotation = Quaternion.Euler(10, 140, 0);
            var camGo = new GameObject("__portrait_cam"); var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg; cam.fieldOfView = 24; cam.nearClipPlane = .05f; cam.farClipPlane = 6f;
            var rt = new RenderTexture(Cell, Cell, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 }; rt.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.D24_UNorm_S8_UInt; cam.allowMSAA = false; cam.allowHDR = false;
            cam.targetTexture = rt;
            int done = 0; var missing = new System.Collections.Generic.List<string>();
            try
            {
                var looks = NewCityHooligan.PortraitLooks;
                for (int i = 0; i < looks.Length && i < Grid * Grid; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Characters/" + looks[i] + ".prefab");
                    if (!prefab) { missing.Add(looks[i]); continue; }
                    var go = (GameObject)Object.Instantiate(prefab, root, Quaternion.identity);
                    PlayableGraph graph = default;
                    try
                    {
                        foreach (var lod in go.GetComponentsInChildren<LODGroup>(true)) lod.ForceLOD(0);
                        var anim = go.GetComponentInChildren<Animator>(true);
                        if (anim && clip)
                        {
                            anim.runtimeAnimatorController = null;
                            var p = AnimationPlayableUtilities.PlayClip(anim, clip, out graph);
                            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); p.SetTime(clip.length * .3f); graph.Evaluate(0);
                        }
                        var head = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                        Vector3 target = head ? head.position + Vector3.up * .02f : root + Vector3.up * 1.62f;
                        // 22 Dec: bodies face +root.forward; the MSAA render texture lost depth under URP (front view showed the back of the head), so no MSAA
                        Vector3 facing = go.transform.forward;
                        cam.transform.position = target + facing * 1.05f + Vector3.Cross(Vector3.up, facing) * .10f + Vector3.up * .03f;
                        cam.transform.LookAt(target - Vector3.up * .08f - Vector3.Cross(Vector3.up, facing) * .07f);   // the MX_Talk pose leans the head to its left
                        cam.Render();
                        var prev = RenderTexture.active; RenderTexture.active = rt;
                        var tex = new Texture2D(Cell, Cell, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0); tex.Apply();
                        RenderTexture.active = prev;
                        int cx = i % Grid, cy = Grid - 1 - i / Grid;   // row 0 at the top, as FaceCrop reads it
                        atlas.SetPixels(cx * Cell, cy * Cell, Cell, Cell, tex.GetPixels());
                        Object.DestroyImmediate(tex); done++;
                    }
                    finally { if (graph.IsValid()) graph.Destroy(); Object.DestroyImmediate(go); }
                }
            }
            finally
            {
                cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo); Object.DestroyImmediate(fillGo);
            }
            atlas.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Out));
            File.WriteAllBytes(Out, atlas.EncodeToPNG()); Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(Out, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(Out);
            ti.textureType = TextureImporterType.Default; ti.mipmapEnabled = false; ti.sRGBTexture = true; ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            return $"{done} portraits -> {Out}" + (missing.Count > 0 ? "; MISSING " + string.Join(", ", missing) : "");
        }
    }
}
#endif
