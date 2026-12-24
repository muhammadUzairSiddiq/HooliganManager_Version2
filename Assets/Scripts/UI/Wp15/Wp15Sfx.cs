using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec SFX pass (developer: "add more sound effects"). One pooled voice set, project clips only (Resources/Audio, no downloads)
    /// plus a few short sounds synthesized in code (<see cref="Wp15SfxSynth"/>: siren whoop, radio chirp, whistle, glass),
    /// SFX volume + mute from GameFeedback, pitch variation, per-group voice caps, a device-tier voice limit (Low 8, Mid 12, High 16)
    /// and a per-hook cooldown so nothing spams. World sounds are positional 3D with distance falloff.
    /// Only the music ducks under SFX (<see cref="AnyPlaying"/>, ambient scuffle loops excluded); SFX never duck each other.
    /// Hooks: per-command order confirm, fight hits / knockdowns / routs (FightFeel events), coin cascade, error buzz, tutorial chime,
    /// crowd chant / roar; game events (police radio, sirens, whistle, cuffs, turf, matchday, scuffles) come from <see cref="Wp15SfxEvents"/>.
    /// Sirens and chants are SFX only, never part of the music.
    /// </summary>
    public sealed class Wp15Sfx : MonoBehaviour
    {
        const int Voices = 16;
        public enum Group : byte { Ui, Order, Hit, Crowd, Reward, Ambient, Police }
        static readonly int[] Cap = { 4, 3, 3, 3, 4, 3, 3 };

        /// <summary>Voices allowed at once for this device tier (pool is 16): Low 8, Mid 12, High 16.</summary>
        public static int VoiceLimit => MobileQualityTier.Current == MobileQualityTier.Tier.Low ? 8 : MobileQualityTier.Current == MobileQualityTier.Tier.Mid ? 12 : 16;

        /// <summary>Hook → clip (Resources/Audio/...; "~name" = synthesized by Wp15SfxSynth). Kept in one table so the report and tuning stay in one place.</summary>
        public static readonly (string hook, string clip)[] Clips =
        {
            ("select.police", "Presentation/metalClick"), ("select.hooligan", "Presentation/select_001"),
            ("order.move", "Presentation/footstep00"), ("order.move2", "Presentation/footstep01"),
            ("order.attack", "impact"), ("order.guard", "Presentation/metalLatch"), ("order.arrest", "Presentation/metalClick"),
            ("order.disperse", "Presentation/error_003"), ("order.van", "Presentation/chop"), ("order.other", "move"),
            ("hit.light", "Sfx/Pixabay/hit_a|impact"), ("hit.heavy", "Sfx/Pixabay/hit_b|Presentation/chop"), ("knockdown", "injury"),
            ("rout.cheer", "stadium_cheer"), ("coin", "Presentation/handleCoins"), ("step", "Presentation/confirmation_002"),
            ("error", "Presentation/error_004"), ("chant", "Sfx/Pixabay/chant|stadium_cheer"),
            // 24 Dec SFX pass 2
            ("siren", "Sfx/Pixabay/siren_a|Sfx/Pixabay/siren_b|~siren"), ("radio", "Sfx/Pixabay/radio|~radio"), ("whistle", "Sfx/Pixabay/whistle_a|Sfx/Pixabay/whistle_b|~whistle"), ("glass", "Sfx/Pixabay/glass_a|Sfx/Pixabay/glass_b|~glass"),
            ("cuff", "Sfx/Pixabay/cuff|Presentation/metalClick"), ("van.door", "Sfx/Pixabay/van_door|Presentation/metalLatch"), ("van.thud", "Presentation/chop"), ("van.engine", "Sfx/Pixabay/van_engine"), ("shout", "Sfx/Pixabay/shout|impact"), ("throw", "Sfx/Pixabay/whoosh|~whoosh"),
            ("bin", "Sfx/Pixabay/bin|Presentation/metalLatch"), ("bin.thud", "Sfx/Pixabay/bin|Presentation/chop"),
            ("scuffle.a", "Sfx/Pixabay/scuffle_loop|Presentation/footstep00"), ("scuffle.b", "Sfx/Pixabay/scuffle_loop|Presentation/footstep01"), ("scuffle.hit", "Sfx/Pixabay/hit_a|Sfx/Pixabay/hit_b|impact"),
            ("chant.burst", "Sfx/Pixabay/chant|stadium_cheer"), ("chant.b", "Sfx/Pixabay/chant|stadium_cheer"), ("roar", "Sfx/Pixabay/roar|stadium_cheer"),
            // 24 Dec motion pass: UI motion sounds
            ("whoosh", "~whoosh"), ("sparkle", "~sparkle"), ("pop", "~pop"),
        };

        /// <summary>Minimum seconds between two plays of the same hook (anything not listed: none).</summary>
        static readonly (string hook, float seconds)[] Cooldowns =
        {
            ("siren", 2.5f), ("radio", .35f), ("whistle", 1.2f), ("glass", 4f), ("bin", 4f), ("bin.thud", 4f),
            ("cuff", .5f), ("van.door", 1.5f), ("van.thud", 1.5f), ("chant.burst", 4f), ("roar", 6f), ("rout.cheer", 2f),
            ("scuffle.a", .12f), ("scuffle.b", .12f), ("scuffle.hit", .5f), ("hit.light", .05f), ("hit.heavy", .08f), ("knockdown", .25f),
            ("coin", .05f), ("error", .15f), ("whoosh", .12f), ("sparkle", .3f), ("pop", .08f),
        };

        static Wp15Sfx runner;
        readonly AudioSource[] src = new AudioSource[Voices];
        readonly Group[] grp = new Group[Voices];
        readonly float[] stopAt = new float[Voices], fadeFrom = new float[Voices], fadeInStart = new float[Voices], fadeInEnd = new float[Voices], target = new float[Voices];
        readonly System.Collections.Generic.Dictionary<string, AudioClip> cache = new System.Collections.Generic.Dictionary<string, AudioClip>(40);
        readonly System.Collections.Generic.Dictionary<string, float> lastPlay = new System.Collections.Generic.Dictionary<string, float>(40);
        struct Pending { public float at; public string hook; public Group g; public float volume, pitchVar, pitch; public Vector3? world; }
        readonly System.Collections.Generic.List<Pending> later = new System.Collections.Generic.List<Pending>(8);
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
                    runner.src[i] = s; runner.stopAt[i] = -1f; runner.fadeInEnd[i] = -1f;
                }
                go.AddComponent<Wp15SfxEvents>();   // 24 Dec SFX pass 2: police / hooligan / matchday game-event sounds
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

        readonly System.Collections.Generic.Dictionary<string, AudioClip[]> variants = new System.Collections.Generic.Dictionary<string, AudioClip[]>(40);

        /// <summary>25 Dec: a hook's clip field is "a|b|~synth": variants are picked at random each play; entries that are missing are skipped,
        /// and a "~name" entry (Wp15SfxSynth) is the fallback used only when none of the real clips loads.</summary>
        AudioClip Clip(string hook)
        {
            if (!variants.TryGetValue(hook, out var list))
            {
                string path = null; for (int i = 0; i < Clips.Length; i++) if (Clips[i].hook == hook) { path = Clips[i].clip; break; }
                var found = new System.Collections.Generic.List<AudioClip>(); string synth = null;
                if (path != null)
                    foreach (var p in path.Split('|'))
                    {
                        if (p.Length == 0) continue;
                        if (p[0] == '~') { synth = p.Substring(1); continue; }
                        var c = Resources.Load<AudioClip>("Audio/" + p); if (c) found.Add(c);
                    }
                if (found.Count == 0 && synth != null) { var s = Wp15SfxSynth.Get(synth); if (s) found.Add(s); }
                list = found.ToArray(); variants[hook] = list;
            }
            if (list.Length == 0) return null;
            var pick = list[list.Length == 1 ? 0 : Random.Range(0, list.Length)];
            return pick;
        }

        /// <summary>25 Dec: longest slice (seconds) of the long downloaded clips (they fade out over the last 0.5 s); callers may still pass their own length.</summary>
        static readonly (string hook, float seconds)[] MaxLength =
        {
            ("cuff", .9f), ("van.door", 1.3f), ("van.engine", 3f), ("roar", 4.5f), ("shout", 2.2f), ("chant", 3.5f), ("chant.burst", 3.5f), ("chant.b", 3.5f),
            ("siren", 2.4f), ("radio", 1.6f), ("whistle", 1.4f), ("glass", 1.6f), ("bin", 1.6f), ("bin.thud", 1.2f), ("throw", .8f), ("scuffle.hit", 1f),
        };
        static float DefaultLength(string hook) { for (int i = 0; i < MaxLength.Length; i++) if (MaxLength[i].hook == hook) return MaxLength[i].seconds; return 0f; }

        bool Cooling(string hook, float now)
        {
            float cd = 0f; for (int i = 0; i < Cooldowns.Length; i++) if (Cooldowns[i].hook == hook) { cd = Cooldowns[i].seconds; break; }
            if (cd <= 0f) return false;
            if (lastPlay.TryGetValue(hook, out var t) && now - t < cd) return true;
            lastPlay[hook] = now; return false;
        }

        /// <summary>True when the hook is off cooldown (and marks it used). For callers that play a set of clips as one sound.</summary>
        public static bool Ready(string hook) { var r = R; return r && !r.Cooling(hook, Time.unscaledTime); }

        /// <summary>Plays <paramref name="hook"/>. world = positional 3D at that point (distance falloff), else 2D. length &gt; 0 plays a slice
        /// from <paramref name="from"/> and fades out; fadeIn &gt; 0 swells in. Respects the hook cooldown, group caps and the tier voice limit.</summary>
        public static void Play(string hook, Group g, float volume = 1f, float pitchVar = .06f, Vector3? world = null, float from = 0f, float length = 0f, float pitch = 1f, float fadeIn = 0f)
        {
            var r = R; if (!r || GameFeedback.SfxMuted) return;
            float now = Time.unscaledTime;
            if (r.Cooling(hook, now)) return;
            var clip = r.Clip(hook); if (!clip) return;
            // voice cap per group: steal the oldest voice of the group when full
            int inGroup = 0, oldest = -1, playing = 0, oldestAmbient = -1, oldestAny = -1;
            for (int i = 0; i < Voices; i++)
            {
                if (!r.src[i].isPlaying) continue;
                playing++;
                if (oldestAny < 0 || r.src[i].time > r.src[oldestAny].time) oldestAny = i;
                if (r.grp[i] == Group.Ambient && (oldestAmbient < 0 || r.src[i].time > r.src[oldestAmbient].time)) oldestAmbient = i;
                if (r.grp[i] != g) continue;
                inGroup++; if (oldest < 0 || r.src[i].time > r.src[oldest].time) oldest = i;
            }
            int limit = VoiceLimit, v;
            if (inGroup >= Cap[(int)g] && oldest >= 0) v = oldest;
            else if (playing >= limit)
            {   // device voice limit: ambient beds never steal; anything else takes the oldest ambient voice first, then the oldest voice
                if (g == Group.Ambient) return;
                v = oldestAmbient >= 0 ? oldestAmbient : oldestAny;
                if (v < 0) return;
            }
            else
            {
                v = -1;
                for (int k = 0; k < Voices; k++) { int i = (r.next + k) % Voices; if (!r.src[i].isPlaying) { v = i; break; } }
                if (v < 0) v = r.next;
                r.next = (v + 1) % Voices;
            }
            var s = r.src[v];
            s.Stop(); s.clip = clip; r.grp[v] = g;
            float vol = Mathf.Clamp01(volume * GameFeedback.SfxGain);
            r.target[v] = vol; r.fadeFrom[v] = vol;
            if (fadeIn > 0f) { s.volume = 0f; r.fadeInStart[v] = now; r.fadeInEnd[v] = now + fadeIn; } else { s.volume = vol; r.fadeInEnd[v] = -1f; }
            s.pitch = pitch * (1f + Random.Range(-pitchVar, pitchVar));
            if (world.HasValue)
            {   // positional: mostly 3D so the RTS camera (30-60 m up) still hears close events, silent past 130 m
                s.spatialBlend = .85f; s.minDistance = 18f; s.maxDistance = 130f; s.transform.position = world.Value;
            }
            else s.spatialBlend = 0f;
            s.time = Mathf.Clamp(from, 0f, Mathf.Max(0f, clip.length - .05f));
            if (length <= 0f) { length = DefaultLength(hook); if (length > clip.length - .05f) length = 0f; }   // 25 Dec: long downloaded clips are cut and faded
            r.stopAt[v] = length > 0f ? now + length / Mathf.Max(.25f, s.pitch) : -1f;
            s.Play();
        }

        /// <summary>Plays a hook after <paramref name="delay"/> seconds (unscaled), e.g. the van door after the cuffs.</summary>
        public static void PlayLater(float delay, string hook, Group g, float volume = 1f, float pitchVar = .05f, Vector3? world = null, float pitch = 1f)
        {
            var r = R; if (!r) return;
            if (r.later.Count >= 16) return;
            r.later.Add(new Pending { at = Time.unscaledTime + delay, hook = hook, g = g, volume = volume, pitchVar = pitchVar, pitch = pitch, world = world });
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
                case "attack": case "special": Play("order.attack", Group.Order, 1f, .08f, null, 0f, 0f, .82f); Play("shout", Group.Crowd, .55f, .06f, at); break;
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

        /// <summary>24 Dec motion pass: soft air whoosh when a screen / panel slides (exit = quieter, higher).</summary>
        public static void Whoosh(bool exit = false) => Play("whoosh", Group.Ui, exit ? .3f : .42f, .07f, null, 0f, 0f, exit ? 1.25f : 1f);

        /// <summary>Reward sparkle (rising chime), optionally after <paramref name="delay"/> seconds to land on a burst.</summary>
        public static void Sparkle(float delay = 0f) { if (delay > 0f) PlayLater(delay, "sparkle", Group.Reward, .65f, .03f); else Play("sparkle", Group.Reward, .65f, .03f); }

        /// <summary>Small pop: popup card, unlocked HUD button, toast.</summary>
        public static void Pop() => Play("pop", Group.Ui, .55f, .08f);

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
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (now < later[i].at) continue;
                var p = later[i]; later.RemoveAt(i);
                Play(p.hook, p.g, p.volume, p.pitchVar, p.world, 0f, 0f, p.pitch);
            }
            bool any = false;
            for (int i = 0; i < Voices; i++) if (src[i] && src[i].isPlaying && grp[i] != Group.Ambient) { any = true; break; }
            AnyPlaying = any;   // 24 Dec: the music ducks -6 dB in gameplay while an SFX voice plays (ambient scuffle loops excluded)
            for (int i = 0; i < Voices; i++)
            {
                if (!src[i] || !src[i].isPlaying) continue;
                if (fadeInEnd[i] > 0f)
                {
                    float k = Mathf.InverseLerp(fadeInStart[i], fadeInEnd[i], now);
                    src[i].volume = target[i] * k * k;
                    if (k >= 1f) fadeInEnd[i] = -1f;
                }
                if (stopAt[i] < 0f) continue;
                float left = stopAt[i] - now;
                if (left <= 0f) { src[i].Stop(); stopAt[i] = -1f; fadeInEnd[i] = -1f; }
                else if (left < .5f) src[i].volume = fadeFrom[i] * (left / .5f);
            }
        }

        /// <summary>True while any pooled SFX voice (not the ambient scuffle bed) is playing (updated every frame).</summary>
        public static bool AnyPlaying { get; private set; }

        void OnDestroy() { if (runner == this) { runner = null; AnyPlaying = false; } }
    }
}
