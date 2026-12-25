using System;
using System.Collections.Generic;
using UnityEngine;
using HooliganManager.NewCity.Police;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 23 Dec developer: "a new player sees too much at once". The gameplay HUD starts nearly empty and grows by level.
    /// This is ONLY the HUD side: which piece belongs to which feature, how a locked piece hides (CanvasGroup: hidden, not
    /// disabled, so the owner's own SetActive logic is untouched), the unlock moment (fly-in + pulse + one coach line, no popup)
    /// and the one-message rule (coach &gt; objective &gt; toast).
    /// The levels themselves live in PlayerProgression (ui-crowd-lane): wire it with <see cref="Connect"/> once it lands.
    /// Until then <see cref="IsUnlocked"/> is null and everything shows (no behaviour change).
    /// </summary>
    public static class Wp15HudGate
    {
        // feature ids (the level table lives in PlayerProgression)
        public const string Move = "cmd.move", Minimap = "minimap", Stats = "stats", Feed = "feed", Full = "hud.full";
        public static string Command(string name) => "cmd." + (name ?? "").Trim().ToLowerInvariant();

        /// <summary>Test override. Null = PlayerProgression decides (wired automatically on first use).</summary>
        public static Func<string, bool> IsUnlocked;
        /// <summary>Playtests / captures of the full HUD.</summary>
        public static bool UnlockAll { get => unlockAll; set { if (unlockAll == value) return; unlockAll = value; Refresh?.Invoke(); } }   // re-applies to a HUD built before the playtest set it
        static bool unlockAll;
        /// <summary>Raised when a feature unlocks (from PlayerProgression.OnUnlocked via <see cref="NotifyUnlocked"/>).</summary>
        public static event Action<string> Unlocked;

        public static bool On(string feature)
        {
            if (UnlockAll || PlayerProgression.UnlockAll || string.IsNullOrEmpty(feature)) return true;
            if (IsUnlocked != null) return IsUnlocked(feature);
            Hook();
            return PlayerProgression.IsUnlocked(Map(feature, PoliceMode.Active));
        }

        /// <summary>HUD piece -> PlayerProgression feature (the level table stays in PlayerProgression only).
        /// Pieces with no own id ride on the feature of their level: minimap L2, stats L4, feed L5, full HUD L6.</summary>
        public static string Map(string id, bool police)
        {
            switch (id)
            {
                case Minimap: return police ? PlayerProgression.F.PoliceIntervene : PlayerProgression.F.Attack;
                case Stats: return police ? PlayerProgression.F.PoliceSeparate : PlayerProgression.F.Hq;
                case Feed: return police ? PlayerProgression.F.PolicePatrol : PlayerProgression.F.Patrol;
                case Full: return police ? PlayerProgression.F.PoliceDisperse : PlayerProgression.F.Matchday;
                case "cmd.special": return PlayerProgression.F.Matchday;
            }
            if (id.StartsWith("cmd.")) return (police ? "p." : "h.") + id.Substring(4);   // h.move, h.attack, h.guard, h.patrol, h.retreat
            return id;
        }

        static bool hooked;
        static void Hook()
        {
            if (hooked) return; hooked = true;
            PlayerProgression.OnUnlocked += NotifyUnlocked;
        }

        /// <summary>One call when PlayerProgression lands: Wp15HudGate.Connect(PlayerProgression.IsUnlocked, h => PlayerProgression.OnUnlocked += h).</summary>
        public static void Connect(Func<string, bool> isUnlocked, Action<Action<string>> subscribe)
        {
            IsUnlocked = isUnlocked;
            subscribe?.Invoke(NotifyUnlocked);
            Refresh?.Invoke();
        }

        internal static event Action Refresh;
        /// <summary>Re-reads every gate now (a jump of several levels at once: Skip tutorial).</summary>
        public static void Reapply() => Refresh?.Invoke();

        public static void NotifyUnlocked(string feature)
        {
            Unlocked?.Invoke(feature);
            Refresh?.Invoke();
            if (!PlayerProgression.UnlockAll && (Wp15LevelBanner.Showing || Wp15Ftue.Running)) return;   // 25 Dec: the level banner already shows the unlock and the next lesson teaches it
            if (!quiet && Lines.TryGetValue(feature ?? "", out var line)) Wp15UnlockCoach.Say(line, feature);
        }
        static bool quiet;

        /// <summary>One line per unlock, shown in the coach card (no popup).</summary>
        public static readonly Dictionary<string, string> Lines = new Dictionary<string, string>
        {
            { PlayerProgression.F.Attack, "New: ATTACK + MINIMAP. Hit them first." },
            { PlayerProgression.F.Guard, "New: GUARD. Hold a corner." },
            { PlayerProgression.F.Hq, "New: HQ, CASH and CREW. Build your base." },
            { PlayerProgression.F.Patrol, "New: PATROL, RETREAT and the FEED." },
            { PlayerProgression.F.Matchday, "New: MATCHDAY. Morale and heat count now." },
            { PlayerProgression.F.AwayDay, "AWAY is open. Travel when you are ready." },
            { PlayerProgression.F.PoliceIntervene, "New: INTERVENE + MINIMAP. Step in fast." },
            { PlayerProgression.F.PoliceArrest, "New: ARREST. Take one in." },
            { PlayerProgression.F.PoliceSeparate, "New: SEPARATE. Keep the groups apart." },
            { PlayerProgression.F.PolicePatrol, "New: PATROL, GUARD, BLOCK and the FEED." },
            { PlayerProgression.F.PoliceDisperse, "New: DISPERSE + SUPPORT. Clear the street." },
            { PlayerProgression.F.PoliceEscort, "New: ESCORT. Walk them out." },
            { Minimap, "New: MINIMAP. See the whole area." },
            { Stats, "New: CASH and CREW. Watch your money." },
            { Feed, "New: EVENT FEED. News from the streets." },
            { Full, "New: full HUD. Morale, heat and matchday." },
            { "cmd.attack", "New: ATTACK. Hit their lads first." },
            { "cmd.guard", "New: GUARD. Hold a corner." },
            { "cmd.patrol", "New: PATROL. Walk the beat." },
            { "cmd.retreat", "New: RETREAT. Pull back to live." },
            { "cmd.special", "New: SPECIAL. Your firm's trick." },
            { "cmd.stop", "New: STOP. Hold everyone still." },
            { "cmd.intervene", "New: INTERVENE. Step in fast." },
            { "cmd.separate", "New: SEPARATE. Keep the groups apart." },
            { "cmd.arrest", "New: ARREST. Take one in." },
            { "cmd.escort", "New: ESCORT. Walk them out." },
            { "cmd.disperse", "New: DISPERSE. Clear the street." },
            { "cmd.block", "New: BLOCK. Close the road." },
        };

        /// <summary>Hides <paramref name="go"/> until <paramref name="feature"/> is unlocked. Safe to call twice; null-safe.</summary>
        /// <param name="hideWhileCoach">24 Dec layout audit: pieces that sit in the coach card's slot (Police radio strip, Hooligan matchday bar) also step aside while a coach message shows.</param>
        public static void Gate(GameObject go, string feature, bool hideWhileCoach = false)
        {
            if (!go || string.IsNullOrEmpty(feature)) return;
            var g = go.GetComponent<Wp15Gated>(); if (!g) g = go.AddComponent<Wp15Gated>();
            g.Feature = feature; g.HideWhileCoach |= hideWhileCoach; g.Apply(false);
        }

        public static void Gate(Transform root, string path, string feature, bool hideWhileCoach = false) { var t = root ? root.Find(path) : null; if (t) Gate(t.gameObject, feature, hideWhileCoach); }

        // ---------------- one message at a time: coach > objective > toast

        /// <summary>True while a coach card (FTUE or an unlock line) is on screen: toasts and objective text wait.</summary>
        public static bool CoachBusy => Wp15Ftue.Running || Wp15UnlockCoach.Showing || Wp15LevelBanner.Showing;
        /// <summary>True while the objective text is expanded (the rail's tap-to-read): toasts wait.</summary>
        public static bool ObjectiveBusy;
        /// <summary>The command tile revealed last (Wp15RtsHud.FilterCommands): the unlock coach line points at it.</summary>
        public static UnityEngine.UI.Button LastRevealed; public static float LastRevealedAt;
        public static bool ToastAllowed => !CoachBusy && !ObjectiveBusy;
    }

    /// <summary>A HUD piece that belongs to a feature. Locked: alpha 0, no taps. Unlock: flies in and pulses once.</summary>
    public sealed class Wp15Gated : MonoBehaviour
    {
        public string Feature; public bool HideWhileCoach;
        CanvasGroup group; bool shown = true, applied, coachAway;

        void Update()
        {
            if (!HideWhileCoach) return;
            bool busy = Wp15HudGate.CoachBusy;
            if (busy == coachAway) { if (!shown && group && group.alpha > 0f) { group.alpha = 0f; group.blocksRaycasts = group.interactable = false; } return; }   // a sheet that closes fades its neighbours back in: not this one
            coachAway = busy; Apply(false);
        }

        void OnEnable() { Wp15HudGate.Refresh += OnRefresh; Apply(false); }
        void OnDisable() { Wp15HudGate.Refresh -= OnRefresh; }
        void OnRefresh() => Apply(true);

        public void Apply(bool animate)
        {
            if (!group) group = Wp15Ui.Group(this);
            bool unlocked = Wp15HudGate.On(Feature), on = unlocked && !coachAway;
            if (applied && on == shown) return;
            bool appearing = applied && on && !shown;
            applied = true; shown = on;
            group.alpha = on ? 1f : 0f; group.blocksRaycasts = on; group.interactable = on;
            if (appearing && animate && transform is RectTransform rt)
            {
                // 24 Dec motion pass: a newly unlocked control pops in (0.2 -> overshoot -> 1, wobble) with a glow ring, sparks and a pop
                Wp15Motion.PopNew(rt);
                Wp15Juice.Ripple(rt, Wp15Theme.Current.reward);
                Wp15Motion.Burst(rt, Wp15Theme.Current.reward, 10, .12f, 150f);
                Wp15Sfx.Pop();
            }
        }
    }

    /// <summary>The unlock line: the same coach card, top-centre, one line, ~3.5 s, no veil, no popup. Waits while the FTUE coaches.</summary>
    public sealed class Wp15UnlockCoach : MonoBehaviour
    {
        struct Msg { public string head, body; public Sprite face; public float at; }
        static Wp15UnlockCoach instance;
        public static bool Showing => instance && instance.until > Time.unscaledTime;
        Wp15Coach coach; float until; string lastSpoken; readonly Queue<Msg> queue = new Queue<Msg>();
        static readonly Dictionary<string, Sprite> faces = new Dictionary<string, Sprite>();

        static void Ensure() { if (!instance) { var go = new GameObject("WP15 Unlock coach"); DontDestroyOnLoad(go); instance = go.AddComponent<Wp15UnlockCoach>(); } }

        public static void Say(string line, string feature = null)
        {
            if (string.IsNullOrEmpty(line)) return;
            Ensure(); instance.queue.Enqueue(new Msg { head = line, at = Time.unscaledTime });
        }

        /// <summary>24 Dec: a radio / story line with the speaker's portrait (Police op.RadioPortrait, Hooligan StoryLines.portrait),
        /// in the coach card's one slot. Same rule: after the FTUE coach and the level banner, never two messages; stale lines are dropped.</summary>
        public static void Speak(string who, string line, string portrait)
        {
            if (string.IsNullOrEmpty(line)) return;
            Ensure();
            if (line == instance.lastSpoken) return; instance.lastSpoken = line;   // the HUD re-sends the same line every refresh
            // 24 Dec developer: no characters in the UI. Police radio lines show the radio emblem, Hooligan story lines the crew crest.
            Sprite face = Wp15Atlas.Icon(HooliganManager.NewCity.Police.PoliceMode.Active ? "radio" : "crest");
            while (instance.queue.Count >= 3) instance.queue.Dequeue();   // a busy radio never piles up
            instance.queue.Enqueue(new Msg { head = string.IsNullOrEmpty(who) ? "RADIO" : who.ToUpperInvariant(), body = line, face = face, at = Time.unscaledTime });
        }

        void Update()
        {
            if (until > 0f && Time.unscaledTime >= until) { until = 0f; if (coach) { coach.HideCard(); coach.ClearTarget(); coach.SetHand(false); } }
            if (until > 0f || queue.Count == 0 || Wp15Ftue.Running || Wp15LevelBanner.Showing) return;   // coach first, then the level banner: never two messages
            var m = queue.Dequeue();
            if (m.body != null && Time.unscaledTime - m.at > 6f) return;   // a radio line that waited behind the coach is old news
            if (!coach) { coach = Wp15Coach.Create("WP15 Unlock coach card", 29990, transform); coach.SkipStepPressed = () => until = Time.unscaledTime; }
            coach.Show(); coach.Veil(Wp15VeilMode.None); coach.SetHand(false); coach.ClearTarget();
            coach.SetSpeaker(m.face);
            if (m.body != null) coach.Card(Wp15Coach.CardKind.Do, null, m.head, m.body, null, false, false);
            if (m.body != null && HooliganManager.NewCity.Police.PoliceMode.Active) Wp15HudFx.Static(coach.Safe ? coach.Safe.Find("CoachCard") as RectTransform : null);   // HUD juice: police radio static (the card already slides down)
            else
            {
                coach.Card(Wp15Coach.CardKind.Compact, null, m.head, null, null, false, false);
                var tile = Wp15HudGate.LastRevealed;   // the unlock line points at the tile that just came in
                if (tile && tile.gameObject.activeInHierarchy && Time.unscaledTime - Wp15HudGate.LastRevealedAt < 12f) { coach.Target((RectTransform)tile.transform); coach.SetHand(true); Wp15Motion.Punch((RectTransform)tile.transform, 1.12f); Wp15HudGate.LastRevealed = null; }
            }
            until = Time.unscaledTime + (m.body != null ? 4f : 3.5f);
        }
    }
}
