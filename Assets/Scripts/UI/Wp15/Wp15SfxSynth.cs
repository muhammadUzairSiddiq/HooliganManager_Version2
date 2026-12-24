using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec SFX pass 2: the few sounds the project has no clip for, synthesized once in code (22 kHz mono, under 1.2 s each,
    /// about 100 KB in memory together): police siren whoop, radio chirp + squelch, pea whistle, glass break.
    /// Replaced by real clips when they are downloaded (point the hook in <see cref="Wp15Sfx.Clips"/> at the file).
    /// </summary>
    public static class Wp15SfxSynth
    {
        const int Rate = 22050;
        static readonly System.Collections.Generic.Dictionary<string, AudioClip> made = new System.Collections.Generic.Dictionary<string, AudioClip>(4);

        public static AudioClip Get(string name)
        {
            if (made.TryGetValue(name, out var c) && c) return c;
            float[] d;
            switch (name)
            {
                case "siren": d = Siren(); break;
                case "radio": d = Radio(); break;
                case "whistle": d = Whistle(); break;
                case "glass": d = Glass(); break;
                case "whoosh": d = Whoosh(); break;
                case "sparkle": d = Sparkle(); break;
                case "pop": d = PopSound(); break;
                default: return null;
            }
            c = AudioClip.Create("sfx_" + name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            made[name] = c; return c;
        }

        static float Env(float t, float len, float attack, float release)
            => Mathf.Clamp01(t / Mathf.Max(attack, 1e-4f)) * Mathf.Clamp01((len - t) / Mathf.Max(release, 1e-4f));

        /// <summary>Short "whoop": rises 520 → 1450 Hz, holds, falls to 760 Hz; sine + odd harmonics for a horn-speaker edge.</summary>
        static float[] Siren()
        {
            const float len = 1.1f; int n = (int)(len * Rate); var d = new float[n]; double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, f;
                if (t < .42f) { float k = t / .42f; f = Mathf.Lerp(520f, 1450f, 1f - (1f - k) * (1f - k)); }
                else if (t < .62f) f = 1450f;
                else f = Mathf.Lerp(1450f, 760f, (t - .62f) / (len - .62f));
                ph += 2.0 * System.Math.PI * f / Rate;
                float s = (float)(System.Math.Sin(ph) + .32 * System.Math.Sin(3 * ph) + .12 * System.Math.Sin(5 * ph));
                d[i] = .42f * s * Env(t, len, .03f, .18f);
            }
            return d;
        }

        /// <summary>Radio: two quick beeps (1900 / 2500 Hz), then a short band-limited squelch tail.</summary>
        static float[] Radio()
        {
            const float len = .36f; int n = (int)(len * Rate); var d = new float[n]; var rnd = new System.Random(7); float lp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, s = 0f;
                if (t < .055f) s = .38f * Mathf.Sin(2f * Mathf.PI * 1900f * t) * Env(t, .055f, .004f, .01f);
                else if (t > .075f && t < .13f) s = .38f * Mathf.Sin(2f * Mathf.PI * 2500f * t) * Env(t - .075f, .055f, .004f, .01f);
                if (t > .13f)
                {
                    float w = (float)(rnd.NextDouble() * 2 - 1);
                    lp += .35f * (w - lp);                 // low-pass
                    float band = lp - prev; prev = lp;     // + high-pass = radio band
                    s += 1.6f * band * Mathf.Exp(-(t - .13f) * 14f);
                }
                d[i] = s;
            }
            return d;
        }

        /// <summary>Pea whistle: a short and a long blast at ~2.9 kHz with the pea trill and a little breath.</summary>
        static float[] Whistle()
        {
            const float len = .78f; int n = (int)(len * Rate); var d = new float[n]; var rnd = new System.Random(11); double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, env;
                if (t < .16f) env = Env(t, .16f, .012f, .03f);
                else if (t > .24f) env = Env(t - .24f, len - .24f, .015f, .07f);
                else env = 0f;
                float trill = Mathf.Sin(2f * Mathf.PI * 31f * t) > 0f ? 1.035f : .985f;
                ph += 2.0 * System.Math.PI * 2900.0 * trill / Rate;
                float breath = (float)(rnd.NextDouble() * 2 - 1) * .06f;
                d[i] = env * (.36f * (float)System.Math.Sin(ph) + breath);
            }
            return d;
        }

        /// <summary>UI whoosh: 0.3 s of noise through a low-pass that opens and closes (air moving past), bell envelope.</summary>
        static float[] Whoosh()
        {
            const float len = .3f; int n = (int)(len * Rate); var d = new float[n]; var rnd = new System.Random(31); float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, k = t / len;
                float bell = Mathf.Sin(Mathf.PI * Mathf.Pow(k, .7f));
                float cut = .04f + .3f * bell;                       // filter opens in the middle of the swipe
                float w = (float)(rnd.NextDouble() * 2 - 1);
                lp += cut * (w - lp); lp2 += cut * (lp - lp2);
                d[i] = 1.9f * lp2 * bell * bell;
            }
            return d;
        }

        /// <summary>Reward sparkle: six bright pings rising (2.1-4.8 kHz), 55 ms apart, each ringing out.</summary>
        static float[] Sparkle()
        {
            const float len = .75f; int n = (int)(len * Rate); var d = new float[n];
            float[] f = { 2093f, 2637f, 3136f, 3520f, 4186f, 4699f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int k = 0; k < f.Length; k++)
                {
                    float u = t - k * .055f; if (u < 0f) continue;
                    float e = Mathf.Exp(-u * 9f) * Mathf.Clamp01(u / .003f);
                    s += .11f * e * (Mathf.Sin(2f * Mathf.PI * f[k] * u) + .3f * Mathf.Sin(2f * Mathf.PI * f[k] * 2.01f * u));
                }
                d[i] = s * Env(t, len, .001f, .12f);
            }
            return d;
        }

        /// <summary>Pop: a short bubble pop, pitch drops 950 → 320 Hz in 90 ms, with a tiny click on the front.</summary>
        static float[] PopSound()
        {
            const float len = .09f; int n = (int)(len * Rate); var d = new float[n]; double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, k = t / len;
                float f = Mathf.Lerp(950f, 320f, Mathf.Sqrt(k));
                ph += 2.0 * System.Math.PI * f / Rate;
                float click = t < .002f ? (1f - t / .002f) * .4f : 0f;
                d[i] = (.5f * (float)System.Math.Sin(ph) * Mathf.Exp(-t * 38f) + click) * Env(t, len, .0015f, .02f);
            }
            return d;
        }

        /// <summary>Glass: a sharp noise crack, then a scatter of bright decaying shards (2.4-7 kHz) over ~0.6 s.</summary>
        static float[] Glass()
        {
            const float len = .8f; int n = (int)(len * Rate); var d = new float[n]; var rnd = new System.Random(23);
            const int shards = 14;
            var f = new float[shards]; var start = new float[shards]; var decay = new float[shards]; var amp = new float[shards];
            for (int k = 0; k < shards; k++)
            {
                f[k] = 2400f + (float)rnd.NextDouble() * 4600f; start[k] = (float)rnd.NextDouble() * .22f;
                decay[k] = 9f + (float)rnd.NextDouble() * 18f; amp[k] = .06f + (float)rnd.NextDouble() * .07f;
            }
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, s = 0f;
                float w = (float)(rnd.NextDouble() * 2 - 1); float hp = w - prev; prev = w;
                s += .5f * hp * Mathf.Exp(-t * 45f);                       // crack
                for (int k = 0; k < shards; k++)
                {
                    float u = t - start[k]; if (u < 0f) continue;
                    s += amp[k] * Mathf.Sin(2f * Mathf.PI * f[k] * u) * Mathf.Exp(-u * decay[k]);
                }
                d[i] = Mathf.Clamp(s, -1f, 1f) * Env(t, len, .001f, .1f);
            }
            return d;
        }
    }
}
