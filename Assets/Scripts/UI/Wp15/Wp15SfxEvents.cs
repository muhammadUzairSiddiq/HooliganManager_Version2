using System.Collections.Generic;
using UnityEngine;
using HooliganManager.NewCity.Police;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec SFX pass 2: game-event sounds, listened to from outside so no gameplay file changes. Lives on the Wp15Sfx runner.
    /// Police: radio chirp on DEPLOY and on every team order, siren whoop when a van starts driving (dispatch / arrest pickup / block),
    /// whistle on DISPERSE, cuff clicks + van door on an arrest. Hooligan: chant burst when an enemy group routs near the crew or a
    /// turf point is captured, crowd roar swell on matchday phase changes (kick-off, full time...), a scuffle bed (feet + body
    /// knocks) near live fights, and the odd bin / glass impact on knockdowns. Every sound goes through Wp15Sfx (positional, capped,
    /// cooldown). Cheap: polls run every 0.25-3 s, never per frame over all objects.
    /// </summary>
    public sealed class Wp15SfxEvents : MonoBehaviour
    {
        // ---------------- police ----------------
        PoliceOperation op;
        PoliceOperation.Phase lastStage;
        readonly Dictionary<PoliceVanUnit, bool> vanDriving = new Dictionary<PoliceVanUnit, bool>(8);
        float vanScanAt;

        // ---------------- hooligan ----------------
        readonly Dictionary<TerritoryControlPoint, bool> turf = new Dictionary<TerritoryControlPoint, bool>(16);
        float turfScanAt, turfPollAt;
        string matchPhase;
        float matchPollAt;

        struct Fight { public Vector3 at; public float lastHit, nextStep; public int steps; }
        readonly List<Fight> fights = new List<Fight>(3);

        void OnEnable()
        {
            FightFeel.OnHit += OnHit; FightFeel.OnKnockdown += OnKnockdown; FightFeel.OnRout += OnRout;
        }
        void OnDisable()
        {
            FightFeel.OnHit -= OnHit; FightFeel.OnKnockdown -= OnKnockdown; FightFeel.OnRout -= OnRout;
            Bind(null);
        }

        void Bind(PoliceOperation next)
        {
            if (op == next) return;
            if (op) { op.OnOrder -= OnPoliceOrder; op.OnArrest -= OnPoliceArrest; }
            op = next; vanDriving.Clear(); vanScanAt = 0f;
            if (op) { op.OnOrder += OnPoliceOrder; op.OnArrest += OnPoliceArrest; lastStage = op.Stage; }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            Bind(PoliceOperation.Instance);
            if (op) PoliceTick(now);
            else { HooliganTick(now); }
            FightTick(now);
        }

        // ================= police =================

        void PoliceTick(float now)
        {
            if (op.Stage != lastStage)
            {
                if (lastStage == PoliceOperation.Phase.Briefing && op.Stage == PoliceOperation.Phase.Deployment)
                {   // DEPLOY: control on the radio, then the vans roll
                    Wp15Sfx.Play("radio", Wp15Sfx.Group.Police, .75f, .02f);
                    Wp15Sfx.PlayLater(.45f, "siren", Wp15Sfx.Group.Police, .55f, .03f);
                }
                lastStage = op.Stage;
            }
            if (now < vanScanAt) return;
            vanScanAt = now + .25f;
            if (vanDriving.Count == 0 || Mathf.Repeat(now, 3f) < .26f)
                foreach (var v in FindObjectsByType<PoliceVanUnit>(FindObjectsSortMode.None)) if (!vanDriving.ContainsKey(v)) vanDriving[v] = v.Driving;
            List<PoliceVanUnit> dead = null;
            foreach (var kv in vanDriving)
            {
                var v = kv.Key;
                if (!v) { (dead ??= new List<PoliceVanUnit>()).Add(v); continue; }
                if (v.Driving == kv.Value) continue;
                if (v.Driving && !v.Gone) { Wp15Sfx.Play("siren", Wp15Sfx.Group.Police, .8f, .04f, v.transform.position); Wp15Sfx.Play("van.engine", Wp15Sfx.Group.Police, .55f, .04f, v.transform.position); }   // van dispatched / pulls away
                (dead ??= new List<PoliceVanUnit>()).Add(v);   // re-read below
            }
            if (dead != null) foreach (var v in dead) { if (v) vanDriving[v] = v.Driving; else vanDriving.Remove(v); }
        }

        void OnPoliceOrder(PoliceTeam t, TeamTask task)
        {
            Wp15Sfx.Play("radio", Wp15Sfx.Group.Police, .6f, .04f);   // order acknowledged on the radio (2D: it is the commander's earpiece)
            if (task == TeamTask.Disperse && t) Wp15Sfx.PlayLater(.35f, "whistle", Wp15Sfx.Group.Police, .9f, .03f, t.Centre);
        }

        void OnPoliceArrest(CrowdPerson p)
        {
            if (!p) return;
            var at = p.Position;
            if (!Wp15Sfx.Ready("cuff")) return;
            Wp15Sfx.Play("cuff", Wp15Sfx.Group.Police, .9f, .03f, at, 0f, 0f, 1.35f);
            Wp15Sfx.PlayLater(.12f, "order.arrest", Wp15Sfx.Group.Police, .75f, .03f, at, 1.6f);       // ratchet: second click
            Wp15Sfx.PlayLater(.75f, "van.door", Wp15Sfx.Group.Police, .85f, .04f, at, .68f);           // van door slides / slams
            Wp15Sfx.PlayLater(.8f, "van.thud", Wp15Sfx.Group.Police, .5f, .04f, at, .55f);
        }

        // ================= hooligan =================

        void HooliganTick(float now)
        {
            if (now >= turfPollAt)
            {
                turfPollAt = now + .5f;
                if (now >= turfScanAt)
                {
                    turfScanAt = now + 3f;
                    foreach (var tp in FindObjectsByType<TerritoryControlPoint>(FindObjectsSortMode.None)) if (!turf.ContainsKey(tp)) turf[tp] = tp.IsCaptured;
                }
                List<TerritoryControlPoint> changed = null;
                foreach (var kv in turf)
                {
                    if (!kv.Key) { (changed ??= new List<TerritoryControlPoint>()).Add(kv.Key); continue; }
                    if (kv.Key.IsCaptured == kv.Value) continue;
                    if (kv.Key.IsCaptured) ChantBurst(kv.Key.transform.position, 1f);   // turf is ours
                    (changed ??= new List<TerritoryControlPoint>()).Add(kv.Key);
                }
                if (changed != null) foreach (var k in changed) { if (k) turf[k] = k.IsCaptured; else turf.Remove(k); }
            }
            if (now >= matchPollAt)
            {
                matchPollAt = now + .5f;
                var m = StadiumMatchdayActivity.Instance;
                string phase = m && m.HasStarted ? m.CurrentPhase : null;
                if (phase != matchPhase)
                {
                    if (matchPhase != null && phase != null)
                    {   // matchday beat: the crowd swells (kick-off and full time loudest)
                        bool big = phase == "KICKOFF" || phase == "DISPERSAL";
                        Wp15Sfx.Play("roar", Wp15Sfx.Group.Crowd, big ? 1f : .7f, .03f, m.transform.position, Random.Range(2f, 10f), big ? 4.5f : 3.2f, .92f, big ? 1.4f : 1f);
                    }
                    matchPhase = phase;
                }
            }
        }

        static void ChantBurst(Vector3 at, float loud)
        {
            if (!Wp15Sfx.Ready("chant.burst")) return;
            // two overlapping slices of the terrace chant, slightly detuned, read as a firm singing together
            Wp15Sfx.Play("chant", Wp15Sfx.Group.Crowd, loud, .02f, at, Random.Range(0f, 12f), 2.4f, 1.02f, .15f);
            Wp15Sfx.Play("chant.b", Wp15Sfx.Group.Crowd, loud * .7f, .02f, at + Vector3.right * 3f, Random.Range(0f, 12f), 2.2f, .94f, .25f);
        }

        void OnRout(Vector3 at)
        {
            if (op) return;
            // an enemy group broke: our crew sings. (A crew rout gets only the generic rout cheer from Wp15Sfx.)
            foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
                if (e && (e.transform.position - at).sqrMagnitude < 16f) { ChantBurst(at, .9f); return; }
        }

        // ================= fights (both modes) =================

        void OnHit(Vector3 at, float fraction, bool heavy, bool onCrew)
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < fights.Count; i++)
            {
                if ((fights[i].at - at).sqrMagnitude > 100f) continue;
                var f = fights[i]; f.lastHit = now; f.at = Vector3.Lerp(f.at, at, .3f); fights[i] = f; return;
            }
            if (fights.Count >= 3)
            {   // replace the stalest fight
                int old = 0; for (int i = 1; i < fights.Count; i++) if (fights[i].lastHit < fights[old].lastHit) old = i;
                fights.RemoveAt(old);
            }
            fights.Add(new Fight { at = at, lastHit = now, nextStep = now + .1f });
        }

        void FightTick(float now)
        {
            for (int i = fights.Count - 1; i >= 0; i--)
            {
                var f = fights[i];
                if (now - f.lastHit > 2.5f) { fights.RemoveAt(i); continue; }
                if (now < f.nextStep) continue;
                // scuffle bed: shuffling feet around the brawl, now and then a body knock
                var p = f.at + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
                Wp15Sfx.Play((f.steps & 1) == 0 ? "scuffle.a" : "scuffle.b", Wp15Sfx.Group.Ambient, Random.Range(.28f, .42f), .12f, p, 0f, 0f, Random.Range(.78f, .95f));
                if (f.steps % 5 == 4) Wp15Sfx.Play("scuffle.hit", Wp15Sfx.Group.Ambient, .22f, .1f, p, 0f, 0f, .7f);
                f.steps++; f.nextStep = now + Random.Range(.2f, .38f);
                fights[i] = f;
            }
        }

        void OnKnockdown(Vector3 at, bool onCrew)
        {
            // street furniture: one in three knockdowns crashes into a bin or a window (cooldown 4 s each)
            if (Random.value > .33f) return;
            var p = at + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
            if (Random.value < .5f)
            {
                if (!Wp15Sfx.Ready("bin")) return;
                Wp15Sfx.Play("bin.thud", Wp15Sfx.Group.Hit, .7f, .06f, p, 0f, 0f, .6f);
                Wp15Sfx.PlayLater(.06f, "van.door", Wp15Sfx.Group.Hit, .6f, .08f, p, .55f);   // lid clang
            }
            else Wp15Sfx.Play("glass", Wp15Sfx.Group.Hit, .75f, .07f, p);
        }
    }
}
