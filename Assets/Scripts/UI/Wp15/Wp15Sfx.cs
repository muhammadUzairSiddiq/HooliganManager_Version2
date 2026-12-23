using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec SFX pass (developer: "add more sound effects"). One pooled voice set (16 AudioSources, 2D + 3D), project clips only
    /// (Resources/Audio, no downloads), SFX volume + mute from GameFeedback, pitch variation, per-group voice caps (hits: max 3).
    /// Hooks: per-command order confirm (Wp15WorldPing), fight hits / knockdowns / routs (FightFeel events), coin cascade (currency gain),
    /// error buzz (disabled tap), tutorial step chime (API for the FTUE owner), crowd one-shot chant (API, positional).
    /// Clip choices are listed in <see cref="Clips"/>; missing sounds (shouts, war-cry, whistle, siren, cuffs) use the nearest clip.
    /// </summary>
    public sealed class Wp15Sfx : MonoBehaviour
    {
        const int Voices = 16;
        public enum Group : byte { Ui, Order, Hit, Crowd, Reward }
        static readonly int[] Cap = { 4, 3, 3, 2, 4 };

        /// <summary>Hook → clip (Resources/Audio/...). Kept in one table so the report and tuning stay in one place.</summary>
        public static readonly (string hook, string clip)[] Clips =
        {
            ("select.police", "Presentation/metalClick"), ("select.hooligan", "Presentation/select_001"),
            ("order.move", "Presentation/footstep00"), ("order.move2", "Presentation/footstep01"),
            ("order.attack", "impact"), ("order.guard", "Presentation/metalLatch"), ("order.arrest", "Presentation/metalClick"),
            ("order.disperse", "Presentation/error_003"), ("order.van", "Presentation/chop"), ("order.other", "move"),
            ("hit.light", "impact"), ("hit.heavy", "Presentation/chop"), ("knockdown", "injury"),
            ("rout.cheer", "stadium_cheer"), ("coin", "Presentation/handleCoins"), ("step", "Presentation/confirmation_002"),
            ("error", "Presentation/error_004"), ("chant", "stadium_cheer"),
        };

        static Wp15Sfx runner;
        readonly AudioSource[] src = new AudioSource[Voices];
        readonly Group[] grp = new Group[Voices];
        readonly float[] stopAt = new float[Voices], fadeFrom = new float[Voices];
        readonly System.Collections.Generic.Dictionary<string, AudioClip> cache = new System.Collections.Generic.Dictionary<string, AudioClip>(24);
        int next;
        float cascadeAt = -1f; int cascadeLeft;

        static Wp15Sfx R
        {
            get
            {
                if (runner || !Application.isPlaying) return runner;
                var go = new GameObject("WP15 Sfx"); DontDestroyOnLoad(go);
                runner = go.AddComponent<Wp15Sfx>();
                for (int i = 0; i < Voices; i++)
                {
                    var v = new GameObject("Voice" + i); v.transform.SetParent(go.transform, false);
                    var s = v.AddComponent<AudioSource>(); s.playOnAwake = false; s.dopplerLevel = 0f; s.rolloffMode = AudioRolloffMode.Linear;
                    s.minDistance = 10f; s.maxDistance = 90f; s.priority = 96;
                    runner.src[i] = s; runner.stopAt[i] = -1f;
                }
                return runner;
            }
        }

        /// <summary>Creates the voice set and subscribes to the fight events (call once from any HUD; safe to call again).</summary>
        public static void Ensure() { var _ = R; }

        void OnEnable()
        {
            FightFeel.OnHit += Hit; FightFeel.OnKnockdown += Knockdown; FightFeel.OnRout += Rout;
        }
        void OnDisable()
        {
            FightFeel.OnHit -= Hit; FightFeel.OnKnockdown -= Knockdown; FightFeel.OnRout -= Rout;
        }

        AudioClip Clip(string hook)
        {
            if (cache.TryGetValue(hook, out var c)) return c;
            string path = null; for (int i = 0; i < Clips.Length; i++) if (Clips[i].hook == hook) { path = Clips[i].clip; break; }
            c = path != null ? Resources.Load<AudioClip>("Audio/" + path) : null;
            cache[hook] = c; return c;
        }

        /// <summary>Plays <paramref name="hook"/>. world = 3D at that point (0.8 blend), else 2D. length &gt; 0 plays a slice from <paramref name="from"/> and fades out.</summary>
        public static void Play(string hook, Group g, float volume = 1f, float pitchVar = .06f, Vector3? world = null, float from = 0f, float length = 0f, float pitch = 1f)
        {
            var r = R; if (!r || GameFeedback.SfxMuted) return;
            var clip = r.Clip(hook); if (!clip) return;
            // voice cap per group: steal the oldest voice of the group when full
            int inGroup = 0, oldest = -1;
            for (int i = 0; i < Voices; i++)
            {
                if (!r.src[i].isPlaying || r.grp[i] != g) continue;
                inGroup++; if (oldest < 0 || r.src[i].time > r.src[oldest].time) oldest = i;
            }
            int v;
            if (inGroup >= Cap[(int)g] && oldest >= 0) v = oldest;
            else
            {
                v = -1;
                for (int k = 0; k < Voices; k++) { int i = (r.next + k) % Voices; if (!r.src[i].isPlaying) { v = i; break; } }
                if (v < 0) v = r.next;
                r.next = (v + 1) % Voices;
            }
            var s = r.src[v];
            s.Stop(); s.clip = clip; r.grp[v] = g;
            s.volume = Mathf.Clamp01(volume * GameFeedback.SfxGain); r.fadeFrom[v] = s.volume;
            s.pitch = pitch * (1f + Random.Range(-pitchVar, pitchVar));
            s.spatialBlend = world.HasValue ? .8f : 0f;
            if (world.HasValue) s.transform.position = world.Value;
            s.time = Mathf.Clamp(from, 0f, Mathf.Max(0f, clip.length - .05f));
            r.stopAt[v] = length > 0f ? Time.unscaledTime + length : -1f;
            s.Play();
        }

        // ---------------- hooks ----------------

        /// <summary>Unit / team selected: radio click for Police, a short select tick for Hooligan.</summary>
        public static void UnitSelect(bool police) => Play(police ? "select.police" : "select.hooligan", Group.Ui, .7f);

        /// <summary>Order accepted for a command id (Wp15 icon id: move, attack, guard, block, arrest, disperse, escort...).</summary>
        public static void Order(string command, Vector3? at = null)
        {
            switch (command)
            {
                case "move": case "patrol": case "retreat": case "regroup": case "support":
                    Play("order.move", Group.Order, .9f, .05f); Play("order.move2", Group.Order, .8f, .05f, null, 0f, 0f, 1.05f); break;
                case "attack": case "special": Play("order.attack", Group.Order, 1f, .08f, null, 0f, 0f, .82f); break;
                case "guard": case "block": case "contain": case "separate": Play("order.guard", Group.Order, .9f, .05f); break;
                case "arrest": Play("order.arrest", Group.Order, 1f, .04f); Play("order.arrest", Group.Order, .8f, .04f, null, 0f, 0f, 1.25f); break;
                case "disperse": Play("order.disperse", Group.Order, .8f, .03f, null, 0f, 0f, 1.3f); break;
                case "escort": case "backup": case "intervene": Play("order.van", Group.Order, .9f, .05f, null, 0f, 0f, .85f); break;
                default: Play("order.other", Group.Order, .8f); break;
            }
        }

        void Hit(Vector3 at, float fraction, bool heavy, bool onCrew)
        {
            Play(heavy ? "hit.heavy" : "hit.light", Group.Hit, Mathf.Lerp(.55f, 1f, Mathf.Clamp01(fraction * 3f)), .08f, at, 0f, 0f, heavy ? .85f : 1f);
        }
        void Knockdown(Vector3 at, bool onCrew) => Play("knockdown", Group.Hit, .9f, .08f, at);
        void Rout(Vector3 at) => Play("rout.cheer", Group.Crowd, .85f, .04f, at, Random.Range(1f, 9f), 2.6f);

        /// <summary>Reward / purchase: 4 coin clinks rising in pitch, 70 ms apart.</summary>
        public static void CoinCascade() { var r = R; if (!r) return; r.cascadeLeft = 4; r.cascadeAt = Time.unscaledTime; }

        /// <summary>Tutorial step complete chime (for the FTUE owner to call).</summary>
        public static void StepComplete() => Play("step", Group.Ui, .85f, .02f);

        /// <summary>Invalid tap / blocked order.</summary>
        public static void Error() => Play("error", Group.Ui, .8f, .03f);

        /// <summary>Crowd one-shot chant near a big group: a 2.5 s slice of the stadium cheer, positional with distance falloff.</summary>
        public static void CrowdChant(Vector3 at, float loudness = .7f) => Play("chant", Group.Crowd, loudness, .05f, at, Random.Range(0f, 14f), 2.5f);

        void Update()
        {
            float now = Time.unscaledTime;
            if (cascadeLeft > 0 && now >= cascadeAt)
            {
                Play("coin", Group.Reward, .75f, .02f, null, 0f, 0f, 1f + (4 - cascadeLeft) * .08f);
                cascadeLeft--; cascadeAt = now + .07f;
            }
            bool any = false;
            for (int i = 0; i < Voices; i++) if (src[i] && src[i].isPlaying) { any = true; break; }
            AnyPlaying = any;   // 24 Dec: the music ducks -6 dB in gameplay while any SFX voice plays
            for (int i = 0; i < Voices; i++)
            {
                if (stopAt[i] < 0f || !src[i] || !src[i].isPlaying) continue;
                float left = stopAt[i] - now;
                if (left <= 0f) { src[i].Stop(); stopAt[i] = -1f; }
                else if (left < .5f) src[i].volume = fadeFrom[i] * (left / .5f);
            }
        }

        /// <summary>True while any pooled SFX voice is playing (updated every frame).</summary>
        public static bool AnyPlaying { get; private set; }

        void OnDestroy() { if (runner == this) { runner = null; AnyPlaying = false; } }
    }
}
