#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 24 Dec UI portraits from real animation frames (bridge "portraits"): 512 px PNG, transparent background, 3/4 front view, soft key light,
    /// chest-up and full-body, into Assets/UI/Portraits/. Josh idle + cheer, Police_Foot idle, rival leader (Brian_Rival) taunt.
    /// Edit mode, a PreviewRenderUtility scene: no open scene is touched.
    /// </summary>
    public static class NewCityPortraitShots
    {
        const string Out = "Assets/UI/Portraits/", Chars = "Assets/NewCity/Art/Prefabs/Characters/", Anims = "Assets/NewCity/Art/Characters/WP6b/Anims/", Hm = "Assets/NewCity/Art/Characters/Animations/HM_Anims.fbx";
        const int Size = 512;

        static AnimationClip Clip(string fbx, string name = null)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            if (name != null) { var m = all.FirstOrDefault(c => c.name == name) ?? all.FirstOrDefault(c => c.name.EndsWith(name)); if (m) return m; }
            return all.FirstOrDefault();
        }

        // closes the one-pixel dither holes of the character shader and removes colour speckle (3x3)
        static Color32[] Clean(Color32[] src)
        {
            var a = (Color32[])src.Clone();
            for (int y = 1; y < Size - 1; y++) for (int x = 1; x < Size - 1; x++)
            {
                int i = y * Size + x; int solid = 0, r = 0, g = 0, bl = 0;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { if (dx == 0 && dy == 0) continue; var p = src[i + dy * Size + dx]; if (p.a > 200) { solid++; r += p.r; g += p.g; bl += p.b; } }
                if (src[i].a < 200 && solid >= 4) a[i] = new Color32((byte)(r / solid), (byte)(g / solid), (byte)(bl / solid), 255);
            }
            var o = (Color32[])a.Clone(); var rs = new int[9]; var gs = new int[9]; var bs = new int[9];
            for (int y = 1; y < Size - 1; y++) for (int x = 1; x < Size - 1; x++)
            {
                int i = y * Size + x; if (a[i].a < 250) continue; int k = 0, solid = 0;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { var p = a[i + dy * Size + dx]; if (p.a > 250) { rs[k] = p.r; gs[k] = p.g; bs[k] = p.b; k++; } }
                if (k < 7) continue; System.Array.Sort(rs, 0, k); System.Array.Sort(gs, 0, k); System.Array.Sort(bs, 0, k); o[i] = new Color32((byte)rs[k / 2], (byte)gs[k / 2], (byte)bs[k / 2], 255);
            }
            return o;
        }

        public static string Run()
        {
            Directory.CreateDirectory(Out);
            var idle = Clip(Hm, "Idle") ?? Clip(Anims + "MX_Look_Around.fbx");
            var cheer = Clip(Anims + "MX_Cheer.fbx"); var taunt = Clip(Anims + "MX_Taunt.fbx");
            var jobs = new (string file, string prefab, AnimationClip clip, float t, float yaw, float extra)[]
            {
                ("Josh_idle", "WP6b_Josh_Home", idle, .35f, 212f, 0f), ("Josh_cheer", "WP6b_Josh_Home", cheer, .3f, 32f, 0f),
                ("PoliceFoot_idle", "WP6b_Police_Foot", idle, .55f, 212f, .16f), ("RivalLeader_taunt", "WP6b_Brian_Rival", taunt, .4f, 212f, 0f),
            };
            var sb = new System.Text.StringBuilder(); int n = 0;
            var pru = new PreviewRenderUtility(); try
            {
                pru.camera.fieldOfView = 18f; pru.camera.nearClipPlane = .1f; pru.camera.farClipPlane = 60f;
                pru.camera.clearFlags = CameraClearFlags.SolidColor; pru.camera.backgroundColor = new Color(0, 0, 0, 0);
                pru.ambientColor = new Color(.52f, .52f, .56f);
                pru.lights[0].intensity = 1.1f; pru.lights[0].color = new Color(1f, .96f, .9f); pru.lights[0].transform.rotation = Quaternion.Euler(35f, -40f, 0f);   // soft key, upper left front
                pru.lights[1].intensity = .45f; pru.lights[1].color = new Color(.75f, .82f, 1f); pru.lights[1].transform.rotation = Quaternion.Euler(20f, 150f, 0f);   // fill
                foreach (var j in jobs)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Chars + j.prefab + ".prefab");
                    if (!prefab || !j.clip) { sb.AppendLine("SKIP " + j.file + (prefab ? " (no clip)" : " (no prefab)")); continue; }
                    var go = Object.Instantiate(prefab); go.hideFlags = HideFlags.HideAndDontSave; go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); go.transform.localScale = Vector3.one;
                    var anim = go.GetComponent<Animator>() ?? go.GetComponentInChildren<Animator>(); if (anim) anim.applyRootMotion = false;
                    j.clip.SampleAnimation(go, j.clip.length * j.t);
                    pru.AddSingleGO(go);
                    foreach (var lg in go.GetComponentsInChildren<LODGroup>()) { lg.fadeMode = LODFadeMode.None; lg.ForceLOD(0); }
                    var head = anim ? anim.GetBoneTransform(HumanBodyBones.Head) : null; var hips = anim ? anim.GetBoneTransform(HumanBodyBones.Hips) : null; var lf = anim ? anim.GetBoneTransform(HumanBodyBones.LeftFoot) : null; var rf = anim ? anim.GetBoneTransform(HumanBodyBones.RightFoot) : null;
                    var lh = anim ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null; var rh = anim ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null; float headTop = (head ? head.position.y : 1.7f) + .17f + j.extra; float topY = Mathf.Max(headTop, Mathf.Max(lh ? lh.position.y + .15f : 0f, rh ? rh.position.y + .15f : 0f)), botY = Mathf.Min(lf ? lf.position.y : 0f, rf ? rf.position.y : 0f) - .06f; var cxz = hips ? hips.position : Vector3.zero; var b = new Bounds(new Vector3(cxz.x, (topY + botY) * .5f, cxz.z), new Vector3(1f, topY - botY, 1f));
                    foreach (var variant in new[] { "chest", "full" })
                    {
                        float h = variant == "full" ? b.size.y * 1.12f : .62f;
                        Vector3 focus = variant == "full" ? b.center : new Vector3(b.center.x, headTop - h * .5f + .03f, b.center.z);
                        float dist = h * .5f / Mathf.Tan(pru.camera.fieldOfView * .5f * Mathf.Deg2Rad) * 1.08f;
                        var dir = Quaternion.Euler(6f, j.yaw, 0f) * Vector3.forward;   // 3/4 front: 32 degrees off the model's forward
                        pru.camera.transform.position = focus + dir * dist; pru.camera.transform.LookAt(focus);
                        Color32[] Shot(Color bg) { pru.camera.backgroundColor = bg; pru.BeginStaticPreview(new Rect(0, 0, Size, Size)); pru.camera.Render(); var t = pru.EndStaticPreview(); var px = t.GetPixels32(); Object.DestroyImmediate(t); return px; }
                        var onBlack = Shot(Color.black); var onWhite = Shot(Color.white); var outPx = new Color32[onBlack.Length];
                        for (int i = 0; i < outPx.Length; i++) { float a = Mathf.Clamp01(1f - (onWhite[i].r - onBlack[i].r + onWhite[i].g - onBlack[i].g + onWhite[i].b - onBlack[i].b) / (3f * 255f)); if (a < .004f) { outPx[i] = new Color32(0, 0, 0, 0); continue; } outPx[i] = new Color32((byte)Mathf.Min(255, onBlack[i].r / a), (byte)Mathf.Min(255, onBlack[i].g / a), (byte)Mathf.Min(255, onBlack[i].b / a), (byte)(a * 255f)); }
                        outPx = Clean(Clean(outPx));
                        var png = new Texture2D(Size, Size, TextureFormat.RGBA32, false); png.SetPixels32(outPx); png.Apply();
                        string path = $"{Out}{j.file}_{variant}.png"; File.WriteAllBytes(path, png.EncodeToPNG());
                        sb.AppendLine($"OK {path} corner alpha {png.GetPixel(2, 2).a:0.00}, centre alpha {png.GetPixel(Size / 2, Size / 2).a:0.00}");
                        Object.DestroyImmediate(png); n++;
                    }
                    Object.DestroyImmediate(go);
                }
            }
            finally { pru.Cleanup(); }
            AssetDatabase.Refresh();
            File.WriteAllText("Artifacts/NewCity/portraits.txt", sb.ToString());
            return $"portraits: {n} PNGs in {Out}";
        }
    }
}
#endif
