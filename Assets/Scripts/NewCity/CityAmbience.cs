using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 24 Dec (perf-lane): per-area ambience, all synthesized in code at runtime (no downloads, ~0.7 MB of 11 kHz mono PCM in total,
    /// each clip generated the first time its layer is needed): a quiet city bed everywhere (distant traffic hum + wind), sea waves and
    /// gull calls in A5 Seafront and at the A7 quays, a faint crowd murmur round the stadium (A2). Every layer is a looping 2D source whose
    /// volume follows the camera focus point on the ground: full inside its zone, fading to zero over <see cref="FadeMetres"/> outside it,
    /// so walking or panning from area to area crossfades. Levels are low (they sit under the SFX pool and the gameplay music) and follow
    /// the player's SFX volume / mute. Only runs while a city area is loaded. Zones come from the planned world layout, so A5-A8 work as soon as they stream.
    /// Tuning knobs: the Level constants below. Bulk-round check: stand in A1, pan to A2 (murmur rises), A4 -> A5 (waves + gulls rise over ~30 m).
    /// </summary>
    public sealed class CityAmbience : MonoBehaviour
    {
        public const float FadeMetres = 30f;
        const int Rate = 11025;
        // base volumes, before the player's SFX volume
        const float BedLevel = .16f, WindLevel = .09f, SeaLevel = .20f, GullLevel = .12f, MurmurLevel = .15f;

        sealed class Layer
        {
            public string name; public float level; public AudioSource src; public float weight, target; public System.Func<float[]> make;
        }
        readonly List<Layer> layers = new List<Layer>(5);
        static CityAmbience instance;
        float nextScan, cityOn;
        bool inCity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance || Application.isBatchMode) return;
            var go = new GameObject("City ambience (synth)"); DontDestroyOnLoad(go);
            instance = go.AddComponent<CityAmbience>();
        }

        void Awake()
        {
            Add("city", BedLevel, CityBed); Add("wind", WindLevel, Wind); Add("sea", SeaLevel, Sea); Add("gull", GullLevel, Gulls); Add("murmur", MurmurLevel, Murmur);
        }

        void Add(string n, float level, System.Func<float[]> make)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.priority = 200; s.dopplerLevel = 0f;
            layers.Add(new Layer { name = n, level = level, src = s, make = make });
        }

        void Update()
        {
            if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 1f; inCity = FindAnyObjectByType<CityArea>() != null; }
            cityOn = Mathf.MoveTowards(cityOn, inCity ? 1f : 0f, Time.unscaledDeltaTime / 1.5f);
            float gain = GameFeedback.SfxGain * cityOn;
            var f = Focus();
            float sea = Mathf.Max(Zone(CityAreaId.A5_Seafront, f, 1f, 0f), Zone(CityAreaId.A7_EastDocks, f, .8f, 0f));
            float murmur = StadiumZone(f);
            foreach (var l in layers)
            {
                switch (l.name)
                {
                    case "city": l.target = 1f; break;
                    case "wind": l.target = .6f + .4f * sea; break;
                    case "sea": case "gull": l.target = sea; break;
                    default: l.target = murmur; break;
                }
                l.target *= gain;
                l.weight = Mathf.MoveTowards(l.weight, l.target, Time.unscaledDeltaTime * .6f);   // never a jump: even a teleport fades in about 1.5 s
                if (l.weight > .002f)
                {
                    if (!l.src.clip) { l.src.clip = Clip(l.name, l.make()); }
                    if (!l.src.isPlaying) l.src.Play();
                    l.src.volume = l.weight * l.level;
                }
                else if (l.src.isPlaying) { l.src.volume = 0f; l.src.Pause(); }
            }
        }

        static Vector3 Focus()
        {
            var cam = Camera.main; if (!cam) return Vector3.zero;
            var ray = cam.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            return new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float d) && d < 400f ? ray.GetPoint(d) : cam.transform.position;
        }

        /// <summary>1 inside the area's ground rect (shrunk by <paramref name="inset"/>), fading to 0 over FadeMetres outside it; times <paramref name="scale"/>.</summary>
        static float Zone(CityAreaId id, Vector3 p, float scale, float inset)
        {
            var r = CityWorldLayout.Ground(id);
            return RectWeight(r.xMin + inset, r.yMin + inset, r.xMax - inset, r.yMax - inset, p) * scale;
        }

        /// <summary>The stadium and its apron: a block round the middle of A2.</summary>
        static float StadiumZone(Vector3 p)
        {
            var c = CityWorldLayout.Ground(CityAreaId.A2_StadiumQuarter).center;
            return RectWeight(c.x - 55f, c.y - 55f, c.x + 55f, c.y + 55f, p);
        }

        static float RectWeight(float x0, float z0, float x1, float z1, Vector3 p)
        {
            float dx = Mathf.Max(x0 - p.x, 0f, p.x - x1), dz = Mathf.Max(z0 - p.z, 0f, p.z - z1);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return Mathf.Clamp01(1f - d / FadeMetres);
        }

        // ------------------------------------------------------------------ synthesis

        static AudioClip Clip(string name, float[] d)
        {
            float peak = 1e-4f; for (int i = 0; i < d.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            float k = .9f / peak; for (int i = 0; i < d.Length; i++) d[i] *= k;
            var c = AudioClip.Create("amb_" + name, d.Length, 1, Rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>Makes a stream of len+tail samples seamless: the tail fades into the head, so the loop point is continuous.</summary>
        static float[] Loop(float[] x, int len)
        {
            var o = new float[len]; int tail = x.Length - len;
            for (int i = 0; i < len; i++) o[i] = i < tail ? Mathf.Lerp(x[len + i], x[i], i / (float)tail) : x[i];
            return o;
        }

        static float Cycle(float t, float len, int k) => Mathf.Sin(2f * Mathf.PI * k * t / len);

        /// <summary>Distant traffic: low rumble with slow swells and a soft hiss on top.</summary>
        static float[] CityBed()
        {
            const float len = 8f; int n = (int)(len * Rate), tail = Rate / 2; var x = new float[n + tail]; var rnd = new System.Random(5); float lo = 0, lo2 = 0, hi = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate, w = (float)(rnd.NextDouble() * 2 - 1);
                lo += .018f * (w - lo); lo2 += .030f * (lo - lo2);
                hi += .20f * (w - hi);
                float swell = .65f + .35f * Cycle(t, len, 2) * .6f + .2f * Cycle(t + 1.3f, len, 5);
                x[i] = (lo2 * 9f * swell) + (hi - lo) * .05f * (.5f + .5f * Cycle(t, len, 3));
            }
            return Loop(x, n);
        }

        /// <summary>Wind: band-limited noise whose cutoff and level follow slow gusts.</summary>
        static float[] Wind()
        {
            const float len = 10f; int n = (int)(len * Rate), tail = Rate / 2; var x = new float[n + tail]; var rnd = new System.Random(9); float a = 0, b = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate, w = (float)(rnd.NextDouble() * 2 - 1);
                float gust = .5f + .5f * (.6f * Cycle(t, len, 2) + .4f * Cycle(t + .7f, len, 5));
                float cut = .03f + .07f * gust;
                a += cut * (w - a); b += cut * (a - b);
                x[i] = b * (.35f + .65f * gust) * 4f;
            }
            return Loop(x, n);
        }

        /// <summary>Waves: two overlapping swell trains of hiss that rise, break and draw back (5 s and 3.3 s cycles).</summary>
        static float[] Sea()
        {
            const float len = 10f; int n = (int)(len * Rate), tail = Rate; var x = new float[n + tail]; var rnd = new System.Random(13); float a = 0, b = 0, c = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate, w = (float)(rnd.NextDouble() * 2 - 1);
                float p1 = Mathf.Repeat(t / (len / 2f), 1f), p2 = Mathf.Repeat((t + 1.1f) / (len / 3f), 1f);
                float e1 = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(p1, .8f)), 2f), e2 = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(p2, .8f)), 2f) * .7f;
                float env = Mathf.Max(e1, e2);
                float cut = .03f + .26f * env;                    // the crest brightens
                a += cut * (w - a); b += cut * (a - b);
                c += .004f * (w - c);                              // deep body
                x[i] = b * (.15f + env) * 2.4f + c * 6f * (.4f + .6f * env);
            }
            return Loop(x, n);
        }

        /// <summary>Gulls: a few falling "kyow" calls with vibrato and a breathy edge, with long gaps.</summary>
        static float[] Gulls()
        {
            const float len = 14f; int n = (int)(len * Rate); var d = new float[n]; var rnd = new System.Random(17);
            float[] starts = { 1.1f, 1.45f, 4.8f, 5.15f, 5.5f, 8.9f, 12.0f, 12.4f };
            foreach (float s0 in starts)
            {
                float f0 = 1900f + (float)rnd.NextDouble() * 700f, dur = .22f + (float)rnd.NextDouble() * .12f, amp = .5f + (float)rnd.NextDouble() * .4f; double ph = 0;
                int i0 = (int)(s0 * Rate), cnt = (int)(dur * Rate);
                for (int i = 0; i < cnt && i0 + i < n; i++)
                {
                    float u = i / (float)cnt, f = Mathf.Lerp(f0, f0 * .62f, u * u) * (1f + .04f * Mathf.Sin(2f * Mathf.PI * 38f * u * dur));
                    ph += 2.0 * System.Math.PI * f / Rate;
                    float env = Mathf.Clamp01(u / .12f) * Mathf.Clamp01((1f - u) / .5f);
                    float tone = (float)(System.Math.Sin(ph) + .45 * System.Math.Sin(2 * ph) + .2 * System.Math.Sin(3 * ph));
                    float breath = (float)(rnd.NextDouble() * 2 - 1) * .18f;
                    d[i0 + i] += amp * env * (.55f * tone + breath);
                }
            }
            return d;
        }

        /// <summary>Crowd murmur: voice-band noise chopped by a few syllable-rate envelopes, slowly swelling.</summary>
        static float[] Murmur()
        {
            const float len = 8f; int n = (int)(len * Rate), tail = Rate / 2; var x = new float[n + tail]; var rnd = new System.Random(21); float hiA = 0, loA = 0, hiB = 0, loB = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Rate, w = (float)(rnd.NextDouble() * 2 - 1), w2 = (float)(rnd.NextDouble() * 2 - 1);
                hiA += .50f * (w - hiA); loA += .07f * (w - loA);
                hiB += .36f * (w2 - hiB); loB += .05f * (w2 - loB);
                float swell = .6f + .4f * Cycle(t, len, 2);
                float s1 = .5f + .5f * Mathf.Abs(Cycle(t, len, 25) * .6f + Cycle(t, len, 38) * .4f);
                float s2 = .5f + .5f * Mathf.Abs(Cycle(t, len, 51) * .5f + Cycle(t + .3f, len, 29) * .5f);
                x[i] = ((hiA - loA) * s1 + (hiB - loB) * s2) * swell;
            }
            return Loop(x, n);
        }
    }
}
