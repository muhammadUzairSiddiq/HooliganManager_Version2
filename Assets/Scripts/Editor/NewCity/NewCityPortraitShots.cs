#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 24 Dec in-game unit icons (bridge "portraits"): one head-and-shoulders portrait for EVERY character prefab the game spawns
    /// (Assets/NewCity/Art/Prefabs/Characters/WP6b_*.prefab), from a real Mixamo/HM idle frame, 3/4 front, soft key + cool rim light,
    /// transparent background (black/white matte), rendered at 512 and box-downscaled to 256 in premultiplied alpha.
    /// Output: Assets/Resources/UnitPortraits/{prefab name}.png (Sprite). Runtime lookup: UnitPortraits.Get(prefabName).
    /// Edit mode, a PreviewRenderUtility scene: no open scene is touched.
    /// </summary>
    public static class NewCityPortraitShots
    {
        const string Out = "Assets/Resources/UnitPortraits/", Chars = "Assets/NewCity/Art/Prefabs/Characters/", Hm = "Assets/NewCity/Art/Characters/Animations/HM_Anims.fbx", Look = "Assets/NewCity/Art/Characters/WP6b/Anims/MX_Look_Around.fbx";
        const int Big = 512, Size = 256;

        static AnimationClip Clip(string fbx, string name = null)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            if (name != null) { var m = all.FirstOrDefault(c => c.name == name) ?? all.FirstOrDefault(c => c.name.EndsWith(name)); if (m) return m; }
            return all.FirstOrDefault();
        }

        // closes the one-pixel dither holes of the character shader and removes colour speckle (3x3 median on solid pixels)
        static Color32[] Clean(Color32[] src, int n)
        {
            var a = (Color32[])src.Clone();
            for (int y = 1; y < n - 1; y++) for (int x = 1; x < n - 1; x++)
            {
                int i = y * n + x; int solid = 0, r = 0, g = 0, bl = 0;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { if (dx == 0 && dy == 0) continue; var p = src[i + dy * n + dx]; if (p.a > 200) { solid++; r += p.r; g += p.g; bl += p.b; } }
                if (src[i].a < 200 && solid >= 5) a[i] = new Color32((byte)(r / solid), (byte)(g / solid), (byte)(bl / solid), 255);
            }
            var o = (Color32[])a.Clone(); var rs = new int[9]; var gs = new int[9]; var bs = new int[9];
            for (int y = 1; y < n - 1; y++) for (int x = 1; x < n - 1; x++)
            {
                int i = y * n + x; if (a[i].a < 250) continue; int k = 0;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { var p = a[i + dy * n + dx]; if (p.a > 250) { rs[k] = p.r; gs[k] = p.g; bs[k] = p.b; k++; } }
                if (k < 7) continue; System.Array.Sort(rs, 0, k); System.Array.Sort(gs, 0, k); System.Array.Sort(bs, 0, k); o[i] = new Color32((byte)rs[k / 2], (byte)gs[k / 2], (byte)bs[k / 2], a[i].a);
            }
            return o;
        }

        // 2x2 box downscale in premultiplied alpha (no dark/white fringes)
        static Color32[] Down(Color32[] s)
        {
            var d = new Color32[Size * Size];
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
            {
                float r = 0, g = 0, b = 0, al = 0;
                for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++) { var p = s[(y * 2 + dy) * Big + x * 2 + dx]; float pa = p.a / 255f; r += p.r * pa; g += p.g * pa; b += p.b * pa; al += pa; }
                if (al < .001f) { d[y * Size + x] = new Color32(0, 0, 0, 0); continue; }
                d[y * Size + x] = new Color32((byte)Mathf.Min(255, r / al), (byte)Mathf.Min(255, g / al), (byte)Mathf.Min(255, b / al), (byte)Mathf.Min(255, al / 4f * 255f));
            }
            return d;
        }

        public static string Run()
        {
            Directory.CreateDirectory(Out);
            var idle = Clip(Hm, "Idle") ?? Clip(Look);
            var sb = new System.Text.StringBuilder(); int n = 0;
            var prefabs = Directory.GetFiles(Chars, "WP6b_*.prefab").Select(Path.GetFileNameWithoutExtension).OrderBy(s => s).ToArray();
            if (!idle) return "portraits: no idle clip";
            var pru = new PreviewRenderUtility(); try
            {
                pru.camera.fieldOfView = 16f; pru.camera.nearClipPlane = .1f; pru.camera.farClipPlane = 60f;
                pru.camera.clearFlags = CameraClearFlags.SolidColor;
                pru.ambientColor = new Color(.5f, .5f, .55f);
                { var ucd = pru.camera.gameObject.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() ?? pru.camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); ucd.renderPostProcessing = false; ucd.renderShadows = true; ucd.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None; pru.camera.allowMSAA = true; foreach (var l in pru.lights) { l.shadows = LightShadows.Soft; l.shadowStrength = .8f; l.shadowBias = .05f; l.shadowNormalBias = .4f; } }   // 25 Dec: URP camera data + game-like soft shadows (neck mottle test)
                pru.lights[0].intensity = 1.15f; pru.lights[0].color = new Color(1f, .95f, .88f); pru.lights[0].transform.rotation = Quaternion.Euler(30f, -38f, 0f);   // soft warm key
                pru.lights[1].intensity = .6f; pru.lights[1].color = new Color(.7f, .8f, 1f); pru.lights[1].transform.rotation = Quaternion.Euler(18f, 160f, 0f);       // cool rim
                foreach (var name in prefabs)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Chars + name + ".prefab");
                    if (!prefab) { sb.AppendLine("SKIP " + name + " (no prefab)"); continue; }
                    var go = Object.Instantiate(prefab); go.hideFlags = HideFlags.HideAndDontSave; go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var anim = go.GetComponent<Animator>() ?? go.GetComponentInChildren<Animator>(); if (anim) { anim.applyRootMotion = false; anim.enabled = false; }
                    if (!name.Contains("Riot")) idle.SampleAnimation(go, idle.length * .35f);   // the riot shield (skinned to the hand) covers the face in the idle pose: keep the bind pose
                    pru.AddSingleGO(go);
                    foreach (var lg in go.GetComponentsInChildren<LODGroup>()) { lg.fadeMode = LODFadeMode.None; lg.ForceLOD(0); }
                    foreach (var rd in go.GetComponentsInChildren<Renderer>()) if (rd.name.ToLowerInvariant().Contains("shield") || rd.transform.parent && rd.transform.parent.name.ToLowerInvariant().Contains("shield")) rd.enabled = false;   // riot shield hides the face
                    if (name.Contains("Riot")) sb.AppendLine("RIOT materials: " + string.Join(" ; ", go.GetComponentsInChildren<Renderer>().Select(r => r.name + "=" + string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "null")))));
                    var head = anim ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                    if (!head) { sb.AppendLine("SKIP " + name + " (no head bone)"); Object.DestroyImmediate(go); continue; }
                    Vector3 hp = head.position; float headTop = hp.y + .21f;
                    float h = .44f;                                                   // framed window height (m): head in the upper ~60%, shoulders below
                    Vector3 focus = new Vector3(hp.x, headTop - h * .5f + .02f, hp.z);
                    float dist = h * .5f / Mathf.Tan(pru.camera.fieldOfView * .5f * Mathf.Deg2Rad);
                    // 3/4 front: face direction = the head bone's forward flattened; rotate 28 degrees to the side, 6 degrees from above
                    Vector3 fwd = Vector3.ProjectOnPlane(go.transform.forward, Vector3.up).normalized; if (fwd.sqrMagnitude < .01f) fwd = Vector3.forward;
                    var dir = Quaternion.Euler(6f, 28f, 0f) * -fwd;
                    pru.camera.transform.position = focus + dir * dist; pru.camera.transform.LookAt(focus);
                    pru.camera.nearClipPlane = name.Contains("Riot") ? Mathf.Max(.1f, Vector3.Distance(pru.camera.transform.position, hp) - .125f) : .1f;   // riot: clip away the solid visor in front of the face
                    Color32[] Shot(Color bg) { pru.camera.backgroundColor = bg; pru.BeginStaticPreview(new Rect(0, 0, Big, Big)); pru.camera.Render(); var t = pru.EndStaticPreview(); var px = t.GetPixels32(); Object.DestroyImmediate(t); return px; }
                    Color32[] Matte()
                    {
                        var onBlack = Shot(Color.black); var onWhite = Shot(Color.white); var o = new Color32[onBlack.Length];
                        for (int i = 0; i < o.Length; i++)
                        {
                            float a = Mathf.Clamp01(1f - (onWhite[i].r - onBlack[i].r + onWhite[i].g - onBlack[i].g + onWhite[i].b - onBlack[i].b) / (3f * 255f));
                            if (a < .004f) { o[i] = new Color32(0, 0, 0, 0); continue; }
                            o[i] = new Color32((byte)Mathf.Min(255, onBlack[i].r / a), (byte)Mathf.Min(255, onBlack[i].g / a), (byte)Mathf.Min(255, onBlack[i].b / a), (byte)(a * 255f));
                        }
                        return o;
                    }
                    var outPx = Matte();
                    if (name.Contains("Riot"))
                    {   // visor-free face from the clipped render, everything else (vest, shoulders) from the normal one
                        var clipped = outPx; pru.camera.nearClipPlane = .1f; var full = Matte();
                        var sp = pru.camera.WorldToScreenPoint(hp + Vector3.up * .0f); float rx = 175f, ry = 210f, soft = 16f;
                        for (int y = 0; y < Big; y++) for (int x = 0; x < Big; x++)
                        {
                            float e = Mathf.Sqrt(((x - sp.x) / rx) * ((x - sp.x) / rx) + ((y - sp.y) / ry) * ((y - sp.y) / ry));
                            float wgt = Mathf.Clamp01((1f - e) * (rx / soft) + .5f); int i = y * Big + x;
                            var cA = clipped[i]; var cB = full[i]; float aa = cA.a / 255f * wgt + cB.a / 255f * (1f - wgt);
                            if (aa < .004f) { outPx[i] = new Color32(0, 0, 0, 0); continue; }
                            float wa = cA.a / 255f * wgt, wb = cB.a / 255f * (1f - wgt), s = wa + wb;
                            outPx[i] = new Color32((byte)((cA.r * wa + cB.r * wb) / s), (byte)((cA.g * wa + cB.g * wb) / s), (byte)((cA.b * wa + cB.b * wb) / s), (byte)(aa * 255f));
                        }
                    }
                    var small = Down(Clean(Clean(outPx, Big), Big));
                    var png = new Texture2D(Size, Size, TextureFormat.RGBA32, false); png.SetPixels32(small); png.Apply();
                    string path = Out + name + ".png"; File.WriteAllBytes(path, png.EncodeToPNG());
                    sb.AppendLine($"OK {path} corner alpha {png.GetPixel(2, 2).a:0.00}, centre alpha {png.GetPixel(Size / 2, Size / 2).a:0.00}");
                    Object.DestroyImmediate(png); Object.DestroyImmediate(go); n++;
                }
            }
            finally { pru.Cleanup(); }
            AssetDatabase.Refresh();
            foreach (var name in prefabs)
            {
                var imp = AssetImporter.GetAtPath(Out + name + ".png") as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; imp.alphaIsTransparency = true; imp.mipmapEnabled = false;
                imp.maxTextureSize = 256; imp.textureCompression = TextureImporterCompression.Uncompressed; imp.SaveAndReimport();
            }
            // contact sheet (review only, outside Resources)
            var sheet = new Texture2D(Size * 6, Size * ((prefabs.Length + 5) / 6), TextureFormat.RGBA32, false);
            sheet.SetPixels32(Enumerable.Repeat(new Color32(40, 48, 56, 255), sheet.width * sheet.height).ToArray());
            for (int k = 0; k < prefabs.Length; k++)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Out + prefabs[k] + ".png"); if (!t) continue;
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false); tex.LoadImage(File.ReadAllBytes(Out + prefabs[k] + ".png")); var px = tex.GetPixels32();
                int cx = (k % 6) * Size, cy = sheet.height - Size - (k / 6) * Size;
                for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) { var p = px[y * Size + x]; var bgp = sheet.GetPixel(cx + x, cy + y); float a = p.a / 255f; sheet.SetPixel(cx + x, cy + y, new Color(Mathf.Lerp(bgp.r, p.r / 255f, a), Mathf.Lerp(bgp.g, p.g / 255f, a), Mathf.Lerp(bgp.b, p.b / 255f, a), 1f)); }
                Object.DestroyImmediate(tex);
            }
            sheet.Apply(); Directory.CreateDirectory("Artifacts/NewCity/Captures"); File.WriteAllBytes("Artifacts/NewCity/Captures/UnitPortraits_contact.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
            File.WriteAllText("Artifacts/NewCity/portraits.txt", sb.ToString());
            return $"portraits: {n} PNGs in {Out}";
        }
    }
}
#endif
