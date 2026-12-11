#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// Camera tuning against the client's references (bridge "camera-match" or "camera-match:50,60,70").
    /// Loads A2 Stadium Quarter, places scale probes (1.8 m officers, a 5.9 m police van, a two-storey
    /// 6.7 m shop front) on the street in front of the camera, renders 1672x941 captures at each
    /// candidate distance, measures the probes' projected screen sizes in pixels, and writes side-by-side
    /// composites (JPEG) with police_ref_1/3/4 into Artifacts/NewCity/Camera/.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityCameraMatch
    {
        public const string Folder = "Artifacts/NewCity/Camera/";
        public const string RefFolder = "Docs/Recovery/Sources/December_09_References/";
        const int W = 1672, H = 941;
        static readonly NewCityPlayRunner runner;
        static readonly List<string> lines = new List<string>();

        static NewCityCameraMatch()
        {
            runner = new NewCityPlayRunner("HM.NewCityCameraMatch", Run, error =>
            {
                if (error != null) lines.Add("ERROR " + error);
                File.WriteAllLines(Folder + "camera-match.txt", lines);
            });
        }

        public static void Begin(string distances)
        {
            Directory.CreateDirectory(Folder);
            SessionState.SetString("HM.NewCityCameraMatch.d", string.IsNullOrEmpty(distances) ? "38,45,50,55,60,70,85" : distances);
            File.WriteAllText(Folder + "camera-match.txt", "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static IEnumerator Run()
        {
            lines.Clear();
            lines.Add("CAMERA MATCH " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  (editor Play mode, A2 Stadium Quarter greybox, " + W + "x" + H + ")");
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && !AreaLoader.Instance.IsLoading && AreaLoader.Instance.LoadsCompleted > 0, 30f);
            var loader = AreaLoader.Instance; var rig = CityCameraRig.Instance;
            loader.Load(CityAreaId.A2_StadiumQuarter);
            yield return NewCityPlayRunner.Until(() => !loader.IsLoading && loader.CurrentId == CityAreaId.A2_StadiumQuarter, 40f);
            yield return .3f;

            // Probe scene on Riverside Road in front of the fan zone (focus point).
            var focus = new Vector3(-8, 0, -12);
            var probes = new GameObject("Camera Scale Probes");
            var officerMat = Mat(new Color(.1f, .12f, .2f)); var hiVis = Mat(new Color(.85f, 1f, .1f)); var vanMat = Mat(new Color(.95f, .95f, .9f)); var shopMat = Mat(new Color(.85f, .55f, .4f));
            var officers = new List<Transform>();
            for (int i = 0; i < 6; i++)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Capsule); o.name = "Officer"; UnityEngine.Object.Destroy(o.GetComponent<Collider>());
                o.transform.SetParent(probes.transform); o.transform.localScale = new Vector3(.5f, .9f, .5f);
                o.transform.position = focus + new Vector3((i % 3) * 1.4f, .9f, (i / 3) * 1.4f);
                o.GetComponent<Renderer>().sharedMaterial = i == 0 ? hiVis : officerMat;
                officers.Add(o.transform);
            }
            var van = GameObject.CreatePrimitive(PrimitiveType.Cube); van.name = "Police van 5.9 x 2.05 x 2.6";
            UnityEngine.Object.Destroy(van.GetComponent<Collider>());
            van.transform.SetParent(probes.transform); van.transform.localScale = new Vector3(5.9f, 2.6f, 2.05f);
            van.transform.position = focus + new Vector3(10, 1.3f, -3f); van.GetComponent<Renderer>().sharedMaterial = vanMat;
            var shop = GameObject.CreatePrimitive(PrimitiveType.Cube); shop.name = "Shop front 7 x 6.7";
            UnityEngine.Object.Destroy(shop.GetComponent<Collider>());
            shop.transform.SetParent(probes.transform); shop.transform.localScale = new Vector3(7f, 6.7f, 9f);
            shop.transform.position = focus + new Vector3(-14, 3.35f, 14.5f); shop.GetComponent<Renderer>().sharedMaterial = shopMat;

            var refs = new[] { "police_ref_1.jpg", "police_ref_3.jpg", "police_ref_4.jpg" }
                .Select(n => (n, tex: LoadRef(RefFolder + n))).Where(r => r.tex).ToList();
            var distances = SessionState.GetString("HM.NewCityCameraMatch.d", "60").Split(',')
                .Select(s => float.Parse(s.Trim(), CultureInfo.InvariantCulture)).ToList();

            lines.Add("probe sizes are projected screen pixels at " + W + "x" + H + ": officer = head-to-foot height of one 1.8 m officer; van = screen length of the 5.9 m van axis; shop = facade height of a 6.7 m two-storey shop");
            lines.Add("distance_m  pitch  height_m  officer_px  van_px  shop_px  officer_group_px");
            foreach (float d in distances)
            {
                rig.SetDistance(d, true);
                rig.FocusOn(focus, true);
                rig.ApplyPose();
                yield return null;
                var cam = rig.Camera;
                cam.aspect = (float)W / H;
                float officerPx = Span(cam, officers[0].position + Vector3.down * .9f, officers[0].position + Vector3.up * .9f);
                float vanPx = Span(cam, van.transform.position + van.transform.right * 2.95f + Vector3.down * 1.3f, van.transform.position - van.transform.right * 2.95f + Vector3.down * 1.3f);
                float shopPx = Span(cam, shop.transform.position + new Vector3(0, -3.35f, -4.5f), shop.transform.position + new Vector3(0, 3.35f, -4.5f));
                float groupPx = Span(cam, officers[0].position + Vector3.down * .9f, officers[5].position + Vector3.down * .9f);
                cam.ResetAspect();
                lines.Add(string.Format(CultureInfo.InvariantCulture, "{0,10:0.0}  {1,5:0.0}  {2,8:0.0}  {3,10:0.0}  {4,6:0.0}  {5,7:0.0}  {6,16:0.0}",
                    d, rig.Pitch, cam.transform.position.y, officerPx, vanPx, shopPx, groupPx));
                string tag = d.ToString("0", CultureInfo.InvariantCulture);
                string shot = Folder + "capture_d" + tag + ".png";
                NewCityPlayRunner.Capture(cam, shot, W, H);
                var capture = new Texture2D(2, 2); capture.LoadImage(File.ReadAllBytes(shot));
                foreach (var r in refs)
                    Composite(r.tex, capture, Folder + "compare_" + Path.GetFileNameWithoutExtension(r.n) + "_d" + tag + ".jpg");
                UnityEngine.Object.Destroy(capture);
            }
            rig.ResetZoom();
            UnityEngine.Object.Destroy(probes);
            lines.Add("composites: reference on top, greybox capture below, both " + W + "x" + H);
        }

        static Material Mat(Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            return m;
        }

        static float Span(Camera cam, Vector3 a, Vector3 b)
        {
            var sa = cam.WorldToScreenPoint(a); var sb = cam.WorldToScreenPoint(b);
            float sx = (float)W / cam.pixelWidth, sy = (float)H / cam.pixelHeight;
            return new Vector2((sa.x - sb.x) * sx, (sa.y - sb.y) * sy).magnitude;
        }

        static Texture2D LoadRef(string path)
        {
            if (!File.Exists(path)) return null;
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        static void Composite(Texture2D reference, Texture2D capture, string path)
        {
            var output = new Texture2D(W, H * 2, TextureFormat.RGB24, false);
            var refPixels = Resample(reference, W, H); var capPixels = Resample(capture, W, H);
            var all = new Color32[W * H * 2];
            Array.Copy(capPixels, 0, all, 0, W * H);          // bottom half (texture rows start at the bottom)
            Array.Copy(refPixels, 0, all, W * H, W * H);      // top half
            output.SetPixels32(all); output.Apply();
            File.WriteAllBytes(path, output.EncodeToJPG(88));
            UnityEngine.Object.Destroy(output);
        }

        static Color32[] Resample(Texture2D src, int w, int h)
        {
            if (src.width == w && src.height == h) return src.GetPixels32();
            var result = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    result[y * w + x] = src.GetPixelBilinear((x + .5f) / w, (y + .5f) / h);
            return result;
        }
    }
}
#endif
