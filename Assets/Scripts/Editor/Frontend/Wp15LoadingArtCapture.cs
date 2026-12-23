#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.NewCity.Police;
using HooliganManager.NewCity.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 24 Dec loading backgrounds from the game itself (bridge: <c>loading-art:capture</c>). Two Play runs with isolated saves:
    /// phase "police" renders the scenery (A1 high street, A2 stadium plaza, A3 town hall, A4 station yard: the city has no docks
    /// area) at matchday dusk, once per team grade, plus the Police van line; phase "home" renders the Hooligan crew walking.
    /// Each shot: the rig is moved there first (streaming, culling and LODs follow it), then a temporary copy of the game camera
    /// renders 2400x1080 into a RenderTexture without the UI layer (no HUD: overlay canvases are never in a camera render),
    /// CPU colour grade (Hooligan warm/green, Police cool/blue) + vignette, PNG into Assets/Resources/LoadingArt/{Hooligan,Police}/,
    /// imported by <see cref="LoadingArtImport"/> (ASTC on phones, max 2048, no Read/Write, no mips). manifest.txt lists the pool
    /// for Wp15LoadingScreen (Resources cannot list a folder, and loading the pool with LoadAll would hold every image).
    /// </summary>
    [InitializeOnLoad]
    public static class Wp15LoadingArtCapture
    {
        public const string ArtDir = "Assets/Resources/LoadingArt/";
        const string LogDir = "Artifacts/NewCity/Captures/LoadingArt/";
        const int W = 2400, H = 1080;
        static readonly NewCityPlayRunner runner;
        static string Phase { get => SessionState.GetString("HM.LoadArt.phase", "police"); set => SessionState.SetString("HM.LoadArt.phase", value); }
        static string Next { get => SessionState.GetString("HM.LoadArt.next", ""); set => SessionState.SetString("HM.LoadArt.next", value); }

        static Wp15LoadingArtCapture()
        {
            runner = new NewCityPlayRunner("HM.LoadArt", Run, Finish) { TimeoutSeconds = 600 };
            if (runner.Active && Phase == "home") SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(LogDir + "loadart-home-save.json");
            EditorApplication.update += ChainNext;
        }

        /// <summary>Bridge entry: police phase, then the home phase starts by itself after Play mode exits.</summary>
        public static void Begin(string arg = "")
        {
            Directory.CreateDirectory(LogDir);
            Directory.CreateDirectory(ArtDir + "Hooligan"); Directory.CreateDirectory(ArtDir + "Police");
            File.WriteAllText(LogDir + "_loading_art.txt", "RUNNING " + DateTime.Now + "\n");
            Next = arg == "police" ? "" : "home";
            Start(arg == "home" ? "home" : "police");
        }

        static void Start(string phase)
        {
            Phase = phase;
            if (phase == "home")
            {
                SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(LogDir + "loadart-home-save.json");
                var d = new PlayerData { Money = 10000, Fans = 4, PlayerName = "QA", AcceptedPrivacyPolicy = true, MobileTutorialRequired = false };
                for (int i = 0; i < 6; i++) d.RecruitedAgents.Add(new AgentData("Crew " + (i + 1), i));
                SaveDataInLocal.DataSave(d);
            }
            runner.Begin();
        }

        static void ChainNext()
        {
            if (string.IsNullOrEmpty(Next) || runner.Active || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            var n = Next; Next = "";
            try { Start(n); } catch (Exception e) { P("chain failed: " + e.Message); }
        }

        static void Finish(string error)
        {
            P("DONE " + Phase + " " + (error ?? "ok"));
            PoliceSave.OverridePath = null; SaveDataInLocal.EditorSaveOverride = null;
            WriteManifest();
            EditorApplication.delayCall += () => AssetDatabase.Refresh();
        }

        static void P(string s) { Directory.CreateDirectory(LogDir); File.AppendAllText(LogDir + "_loading_art.txt", s + "\n"); }

        /// <summary>manifest.txt: one "Hooligan/Name" or "Police/Name" line per PNG in the two folders.</summary>
        public static void WriteManifest()
        {
            var lines = new List<string>();
            foreach (var team in new[] { "Hooligan", "Police" })
                if (Directory.Exists(ArtDir + team))
                    lines.AddRange(Directory.GetFiles(ArtDir + team, "*.png").OrderBy(f => f).Select(f => team + "/" + Path.GetFileNameWithoutExtension(f)));
            File.WriteAllText(ArtDir + "manifest.txt", string.Join("\n", lines) + "\n");
            P("manifest " + lines.Count + " images");
        }

        // ------------------------------------------------------------------ play routine

        static IEnumerator Run()
        {
            P("start " + Phase);
            if (Phase == "home")
            {
                CityGameplay.HomeMode = true;
                NewCityHooligan.Begin(CityAreaId.A1_MarketStreet);
                yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityCameraRig.Instance, 300);
                Dusk(); yield return 3f;
                var sel = AgentSelectionManager.instance; var bm = BattleManager.instance;
                sel.SelectAll(); yield return .5f;
                var lead = bm.PlayerAgents.FirstOrDefault(a => a && a.IsAlive);
                if (lead)
                {
                    var p = lead.transform.position + lead.transform.forward * 22f;
                    if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 12f, -1)) sel.CommandSelectedGround(hit.position);
                }
                yield return 1.6f;
                var crew = bm.PlayerAgents.Where(a => a && a.IsAlive).Select(a => a.transform.position).ToList();
                var focus = crew.Count > 0 ? crew.Aggregate(Vector3.zero, (s, v) => s + v) / crew.Count : CityCameraRig.Instance.Focus;
                yield return Shot("CrewWalking", focus, 30f, -14f, 0f, hooligan: true, police: false);
                yield return 1.2f;
                crew = bm.PlayerAgents.Where(a => a && a.IsAlive).Select(a => a.transform.position).ToList();
                if (crew.Count > 0) focus = crew.Aggregate(Vector3.zero, (s, v) => s + v) / crew.Count;
                yield return Shot("CrewCloseUp", focus + Vector3.up * 1.2f, 16f, -18f, -28f, hooligan: true, police: false);
                yield break;
            }

            PoliceSave.OverridePath = Path.GetFullPath(LogDir + "loadart-police-save.json");
            var career = PoliceCareer.NewCareer(); career.tutorialDone = true; PoliceSave.Save(career);
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            Dusk();

            var spots = new (CityAreaId area, string name, string[] points, float dist, float pitch, float yaw)[]
            {
                (CityAreaId.A1_MarketStreet, "A1_HighStreet", new[] { CityPointIds.A1_CornerMarketCross, CityPointIds.A1_Landmark, CityPointIds.A1_CameraStart }, 40f, -14f, -12f),
                (CityAreaId.A2_StadiumQuarter, "A2_StadiumPlaza", new[] { CityPointIds.A2_GateMain, CityPointIds.A2_FanZone, CityPointIds.A2_CameraStart }, 50f, -13f, 10f),
                (CityAreaId.A3_CivicSquare, "A3_TownHall", new[] { CityPointIds.A3_TownHall, CityPointIds.A3_Square, CityPointIds.A3_CameraStart }, 44f, -14f, -8f),
                (CityAreaId.A4_RailwayStationYard, "A4_StationYard", new[] { CityPointIds.A4_ClockTower, CityPointIds.A4_Arrival, CityPointIds.A4_CameraStart }, 44f, -14f, 12f),
            };
            foreach (var s in spots)
            {
                if (AreaLoader.Instance.CurrentId != s.area)
                {
                    AreaLoader.Instance.Load(s.area);
                    yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentId == s.area, 120);
                    Dusk(); yield return 1f;
                }
                var pt = s.points.Select(CityPointRegistry.Get).FirstOrDefault(p => p);
                var focus = pt ? pt.Position : (AreaLoader.Instance.CurrentArea ? AreaLoader.Instance.CurrentArea.CameraStart : CityCameraRig.Instance.Focus);
                P(s.name + " area " + AreaLoader.Instance.CurrentId + " focus " + (pt ? pt.Id : "start") + " " + focus);
                yield return Shot(s.name, focus, s.dist, s.pitch, s.yaw, hooligan: true, police: true);
            }

            // Police van line: officers deployed in A1, the vans (or the team posts) in frame
            if (AreaLoader.Instance.CurrentId != CityAreaId.A1_MarketStreet)
            {
                AreaLoader.Instance.Load(CityAreaId.A1_MarketStreet);
                yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentId == CityAreaId.A1_MarketStreet, 120);
            }
            PoliceMode.Run(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Op.Teams.Count > 0, 180);
            var deploy = HooliganManager.UIKit.Wp15.Wp15Ftue.FindButton("DEPLOY"); if (deploy) { Wp15FtuePlaytest.Click(deploy); yield return 1.5f; }
            Dusk(); yield return 7f;
            var teams = PoliceMode.Op.Teams.Where(t => t).ToList();
            var vans = teams.Where(t => t.Van).Select(t => t.Van.transform.position).ToList();
            var bodies = teams.SelectMany(t => t.Officers).Where(o => o).Select(o => o.transform.position).ToList();
            var at = vans.Count > 0 ? vans : bodies.Count > 0 ? bodies : teams.Select(t => t.Home).ToList();
            var center = at.Count > 0 ? at.Aggregate(Vector3.zero, (s, v) => s + v) / at.Count : CityCameraRig.Instance.Focus;
            P("van line: vans " + vans.Count + " officers " + bodies.Count + " focus " + center);
            yield return Shot("VanLine", center, 30f, -14f, 0f, hooligan: false, police: true);
            var line = bodies.Count > 0 ? bodies.Aggregate(Vector3.zero, (s, v) => s + v) / bodies.Count : center;
            yield return Shot("OfficerLine", line + Vector3.up * 1.2f, 16f, -18f, 26f, hooligan: false, police: true);
        }

        static void Dusk()
        {
            var lm = CityLightingManager.Instance;
            if (lm && lm.Current && lm.Current.id != CityLightingPresetId.MatchdayDusk) lm.Apply(CityLightingPresetId.MatchdayDusk);
        }

        static IEnumerator Shot(string name, Vector3 focus, float dist, float pitchDelta, float yawDelta, bool hooligan, bool police)
        {
            var rig = CityCameraRig.Instance;
            if (rig) { rig.FocusOn(focus, true); rig.SetDistance(dist, true); }
            yield return 2.5f;   // streaming, culling, LODs and crowds settle around the new view
            try
            {
                var pixels = Render(rig, focus, dist, pitchDelta, yawDelta);
                if (pixels == null) { P("FAIL " + name + ": no camera"); yield break; }
                var painted = Paint(pixels);
                if (hooligan) Save(painted, "Hooligan", name, false);
                if (police) Save(painted, "Police", name, true);
                P("shot " + name);
            }
            catch (Exception e) { P("FAIL " + name + ": " + e.Message); }
        }

        static Color32[] Render(CityCameraRig rig, Vector3 focus, float dist, float pitchDelta, float yawDelta)
        {
            var main = rig && rig.Camera ? rig.Camera : Camera.main; if (!main) return null;
            var go = new GameObject("LoadingArt Camera");
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(W, H, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
            try
            {
                var cam = go.AddComponent<Camera>(); cam.CopyFrom(main);
                int ui = LayerMask.NameToLayer("UI"); if (ui >= 0) cam.cullingMask &= ~(1 << ui);
                var srcData = main.GetUniversalAdditionalCameraData(); var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = srcData.renderPostProcessing; data.renderShadows = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High;
                float pitch = (rig ? rig.PitchFor(dist) : 37f) + pitchDelta, yaw = (rig ? rig.Yaw : 45f) + yawDelta;
                var rot = Quaternion.Euler(pitch, yaw, 0f);
                cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * dist, rot);
                cam.aspect = (float)W / H; cam.targetTexture = rt;
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request); else cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(false);
                RenderTexture.active = prev; cam.targetTexture = null;
                var px = tex.GetPixels32(); UnityEngine.Object.DestroyImmediate(tex);
                return px;
            }
            finally { RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ painterly key-art pass (24 Dec: no screenshots, painted look)

        /// <summary>Paint result: brush-filtered colour (r,g,b interleaved) and an edge map for the rim light.</summary>
        sealed class Painted { public float[] rgb; public float[] edge; }

        /// <summary>
        /// Kuwahara brush filter (radius 5, 4 quadrants, the flattest quadrant's mean wins: flat strokes, kept edges) via
        /// summed-area tables, so it costs the same for any radius; then a Sobel edge map on the result for the rim light.
        /// </summary>
        static Painted Paint(Color32[] src)
        {
            const int R = 5; int SW = W + 1, n = W * H;
            var sr = new double[SW * (H + 1)]; var sg = new double[sr.Length]; var sb = new double[sr.Length]; var sl = new double[sr.Length]; var sl2 = new double[sr.Length];
            for (int y = 0; y < H; y++)
            {
                double rr = 0, gg = 0, bb = 0, ll = 0, l2 = 0;
                for (int x = 0; x < W; x++)
                {
                    var c = src[y * W + x]; double r = c.r / 255.0, g = c.g / 255.0, b = c.b / 255.0, l = r * .299 + g * .587 + b * .114;
                    rr += r; gg += g; bb += b; ll += l; l2 += l * l;
                    int i = (y + 1) * SW + x + 1, up = i - SW;
                    sr[i] = sr[up] + rr; sg[i] = sg[up] + gg; sb[i] = sb[up] + bb; sl[i] = sl[up] + ll; sl2[i] = sl2[up] + l2;
                }
            }
            double Sum(double[] s, int x0, int y0, int x1, int y1) => s[(y1 + 1) * SW + x1 + 1] - s[y0 * SW + x1 + 1] - s[(y1 + 1) * SW + x0] + s[y0 * SW + x0];
            var outRgb = new float[n * 3]; var lum = new float[n];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double best = double.MaxValue; float mr = 0, mg = 0, mb = 0;
                    for (int q = 0; q < 4; q++)
                    {
                        int x0 = q % 2 == 0 ? x - R : x, x1 = q % 2 == 0 ? x : x + R, y0 = q < 2 ? y - R : y, y1 = q < 2 ? y : y + R;
                        if (x0 < 0) x0 = 0; if (y0 < 0) y0 = 0; if (x1 >= W) x1 = W - 1; if (y1 >= H) y1 = H - 1;
                        double area = (x1 - x0 + 1) * (y1 - y0 + 1), m = Sum(sl, x0, y0, x1, y1) / area, v = Sum(sl2, x0, y0, x1, y1) / area - m * m;
                        if (v < best) { best = v; mr = (float)(Sum(sr, x0, y0, x1, y1) / area); mg = (float)(Sum(sg, x0, y0, x1, y1) / area); mb = (float)(Sum(sb, x0, y0, x1, y1) / area); }
                    }
                    int i = y * W + x; outRgb[i * 3] = mr; outRgb[i * 3 + 1] = mg; outRgb[i * 3 + 2] = mb; lum[i] = mr * .299f + mg * .587f + mb * .114f;
                }
            var edge = new float[n];
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x;
                    float gx = lum[i - W + 1] + 2 * lum[i + 1] + lum[i + W + 1] - lum[i - W - 1] - 2 * lum[i - 1] - lum[i + W - 1];
                    float gy = lum[i + W - 1] + 2 * lum[i + W] + lum[i + W + 1] - lum[i - W - 1] - 2 * lum[i - W] - lum[i - W + 1];
                    edge[i] = Mathf.Clamp01((Mathf.Sqrt(gx * gx + gy * gy) - .08f) * 2.2f);
                }
            return new Painted { rgb = outRgb, edge = edge };
        }

        /// <summary>
        /// Key-art finish per team on the painted image: soft posterize (paint bands), the menu art's warm/teal split tone
        /// (teal shadows, warm highlights), team tint (Hooligan warm/green, Police cool/blue), saturation, rim light on edges,
        /// S-curve, strong vignette and a slight grain.
        /// </summary>
        static void Save(Painted p, string team, string name, bool police)
        {
            var px = new Color32[W * H];
            float cx = W * .5f, cy = H * .55f, inv = 1f / Mathf.Sqrt(cx * cx + cy * cy);
            var rim = police ? new Vector3(.62f, .8f, 1f) : new Vector3(1f, .82f, .52f);
            uint seed = 2166136261u;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    float r = p.rgb[i * 3], g = p.rgb[i * 3 + 1], b = p.rgb[i * 3 + 2];
                    r = Mathf.Lerp(r, Mathf.Round(r * 9f) / 9f, .4f); g = Mathf.Lerp(g, Mathf.Round(g * 9f) / 9f, .4f); b = Mathf.Lerp(b, Mathf.Round(b * 9f) / 9f, .4f);
                    float l = r * .299f + g * .587f + b * .114f, sh = (1f - l) * (1f - l), hi = l * l;
                    r += -.04f * sh + .14f * hi; g += .07f * sh + .06f * hi; b += .09f * sh - .05f * hi;      // teal shadows, warm highlights
                    if (police) { r *= .88f; g *= .97f; b = b * 1.1f + .02f; } else { r *= 1.05f; g *= 1.02f; b *= .9f; }
                    l = r * .299f + g * .587f + b * .114f;
                    r = l + (r - l) * 1.2f; g = l + (g - l) * 1.2f; b = l + (b - l) * 1.2f;                       // saturation
                    float e = p.edge[i] * (.35f + .65f * l) * .32f;                                              // rim light on lit edges
                    r += rim.x * e; g += rim.y * e; b += rim.z * e;
                    r = Curve(r); g = Curve(g); b = Curve(b);
                    float dx = x - cx, dy = y - cy, v = 1f - .6f * Mathf.SmoothStep(.35f, 1.05f, Mathf.Sqrt(dx * dx + dy * dy) * inv);
                    seed ^= (uint)i; seed *= 16777619u; float grain = ((seed >> 8) & 255) / 255f * .05f - .025f;
                    px[i] = new Color32((byte)(Mathf.Clamp01(r * v + grain) * 255f), (byte)(Mathf.Clamp01(g * v + grain) * 255f), (byte)(Mathf.Clamp01(b * v + grain) * 255f), 255);
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels32(px); tex.Apply(false);
            Directory.CreateDirectory(ArtDir + team);
            File.WriteAllBytes(ArtDir + team + "/" + name + ".png", tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static float Curve(float v) { v = Mathf.Clamp01(v); return Mathf.Lerp(v, v * v * (3f - 2f * v), .45f); }
    }

    /// <summary>Import rules for Resources/LoadingArt: ASTC 6x6 on Android/iOS, max 2048, no Read/Write, no mips, sRGB, no NPOT scaling.</summary>
    public sealed class LoadingArtImport : AssetPostprocessor
    {
        /// <summary>Images dropped into Resources/LoadingArt by any lane are listed in manifest.txt automatically.</summary>
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool Art(string p) => p.Replace('\\', '/').StartsWith(Wp15LoadingArtCapture.ArtDir) && p.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
            if (imported.Any(Art) || deleted.Any(Art) || moved.Any(Art) || movedFrom.Any(Art))
            {
                Wp15LoadingArtCapture.WriteManifest();
                AssetDatabase.ImportAsset(Wp15LoadingArtCapture.ArtDir + "manifest.txt");
            }
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/LoadingArt/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None;
            ti.mipmapEnabled = false; ti.isReadable = false; ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.Compressed;
            foreach (var platform in new[] { "Android", "iPhone" })
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = platform, overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6, textureCompression = TextureImporterCompression.Compressed });
        }
    }
}
#endif
