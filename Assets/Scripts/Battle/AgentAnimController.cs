using System.Collections.Generic;
using UnityEngine;

/// <summary>Drives code-owned locomotion and contextual animation without delegating damage to animation events.</summary>
public sealed class AgentAnimController
{
    static readonly string[] Strikes =
    {
        "Punching", "Cross Punch", "Punch Combo", "Quad Punch", "Kicking", "Mma Kick", "Mma Kick 2",
        AgentAnimParams.States.RightPunching, AgentAnimParams.States.LeftPunching,
        AgentAnimParams.States.RightCross, AgentAnimParams.States.RightHook
    };
    static readonly string[] Reactions = { "Hit To Body", "Rib Hit", "Head Hit" };
    static readonly string[] Falls =
    {
        "Dying", "Dying Backwards", "Falling Back Death", "Shoulder Hit And Fall",
        AgentAnimParams.States.DeathFallBack, AgentAnimParams.States.DeathFallForward
    };
    static readonly string[] Cheers =
    {
        "Cheering", "Clapping", "Taunt", "Taunt Gesture", "Rallying", "Standing Clap",
        "Victory", "Excited", "Happy Hand Gesture", "Cheering (1)", "Standing Fist Pump"
    };
    static readonly string[] Downtime = { "Disappointed", "Disappoint", "Task Talk", AgentAnimParams.States.Idle };

    readonly Animator animator;
    readonly AgentController crew;
    readonly EnemyController enemy;
    readonly CharacterVisualProfile legacyProfile;
    readonly CharacterMotionSet motions;
    readonly CityCharacterVisibility visibility;
    readonly List<string> attacks = new(8);
    readonly List<string> hits = new(3);
    readonly List<string> deaths = new(4);
    readonly List<string> cheers = new(10);
    readonly List<string> downtime = new(4);
    readonly string runState, walkState;
    /// <summary>WP6 character (AC_Fan / AC_Police): Speed blend plus Punch / Hit / Fall states instead of the old clip names.</summary>
    readonly bool wp6;
    public bool IsWp6 => wp6;
    static readonly int SpeedId = Animator.StringToHash("Speed");
    SupporterGestureAnimation gesture;
    string state, lastAttack, lastReaction;
    float visualLockedUntil, attackLockedUntil, contactAt, reactUntil;
    float nextTaskProbe, speedBlend, deathSeconds;
    bool terminal, delayedReaction, heavyReaction, zoneKnown, gaitMoving;
    Zone pendingZone;
    int locomotion;
    readonly bool police;
    // Stride matching: authored ground speed of the walk/run clips (model-local units/s, baked by
    // StrideSpeedBaker) against the body's measured world speed keeps planted feet from skating.
    readonly float walkGround, runGround;
    Vector3 lastPosition;
    float lastSampleTime;
    bool hasLastPosition;
    float worldSpeed, yawRate, lastYaw, turnUntil;
    /// <summary>Test switch: false restores the old normalised-speed playback (used for before/after measurement).</summary>
    public static bool StrideMatching = true;
    /// <summary>Multiplier on the baked stride reference (calibration; 1 = as measured).</summary>
    public static float StrideScale = 1f;
    /// <summary>Smoothed horizontal world speed of this body (m/s), measured from its motion.</summary>
    public float WorldSpeed => worldSpeed;
    /// <summary>Current walk/run playback rate relative to the clip's authored stride (1 = feet planted).</summary>
    public float LocomotionRate => locomotion == 0 || !animator ? 0f : animator.speed;

    /// <summary>Police Mode decides who runs with the rifle (armed officers only, they carry the carbine). Null: foot police chase on the Police Run, crew police use the plain run (no random pick).</summary>
    public static System.Func<AgentController, bool> PoliceRifleRun;
    /// <summary>The run clip this body uses (read-only; Police Mode evidence).</summary>
    public string RunState => runState;

    public AgentAnimController(Animator target)
    {
        animator = target;
        if (!animator || !animator.runtimeAnimatorController) return;
        crew = animator.GetComponentInParent<AgentController>();
        enemy = animator.GetComponentInParent<EnemyController>();
        gesture = animator.GetComponentInParent<SupporterGestureAnimation>();
        legacyProfile = animator.GetComponent<CharacterVisualProfile>();
        motions = animator.GetComponent<CharacterMotionSet>();
        police = (enemy && enemy.firmName == "POLICE") || (crew && GameManager.IsPolicePlayer);
        runState = police && Has("Police Run") && (crew ? PoliceRifleRun != null && PoliceRifleRun(crew) : true) ? "Police Run" :
            Has(AgentAnimParams.States.Running) ? AgentAnimParams.States.Running : AgentAnimParams.States.UnarmedRun;
        walkState = Has(AgentAnimParams.States.Walking) ? AgentAnimParams.States.Walking : "Walking 2";
        wp6 = Has("Locomotion") && Has("Fall");
        if (wp6) { runState = walkState = "Locomotion"; }
        if (motions && motions.TryGet(walkState, out var walkMotion)) walkGround = walkMotion.groundSpeed;
        if (motions && motions.TryGet(runState, out var runMotion)) runGround = runMotion.groundSpeed;
        // Rivals/supporters/foot police charge at a jog: use the shorter-stride run so it
        // plays near its authored rate instead of a slow-motion sprint.
        if (enemy && motions && runState != AgentAnimParams.States.UnarmedRun && Has(AgentAnimParams.States.UnarmedRun)
            && motions.TryGet(AgentAnimParams.States.UnarmedRun, out var jog) && jog.groundSpeed > walkGround && (runGround <= 0 || jog.groundSpeed < runGround))
        { runState = AgentAnimParams.States.UnarmedRun; runGround = jog.groundSpeed; }
        int start = motions ? 0 : 7, end = motions ? 7 : Strikes.Length;
        for (int i = start; i < end; i++) if (Has(Strikes[i])) attacks.Add(Strikes[i]);
        if (motions)
        {   // WP13 T2 (WP6b 5.5): combo order Punching -> Cross Punch -> Punch Combo, Mma Kick is the finisher; no random pick
            var order = new List<string>();
            foreach (var c in ComboOrder) if (Has(c)) order.Add(c);
            if (order.Count > 0) { attacks.Clear(); attacks.AddRange(order); }
            if (Has("Mma Kick")) finisher = "Mma Kick";
        }
        Collect(Reactions, hits);
        Collect(Falls, deaths, motions ? 0 : 4, motions ? 4 : Falls.Length);
        Collect(Cheers, cheers);
        Collect(Downtime, downtime);
        if (wp6)
        {   // WP6 states (Docs/Recovery/New_City/WP6_Characters.md)
            foreach (var s in new[] { "Punch_Jab", "Punch_Cross", "Punch_Hook", "Baton_Strike", "Baton_Swing" }) if (Has(s)) attacks.Add(s);
            foreach (var s in new[] { "Hit_Chest", "Hit_Head" }) if (Has(s)) hits.Add(s);
            if (Has("Fall")) deaths.Add("Fall");
            foreach (var s in new[] { "Cheer", "Chant", "Celebrate" }) if (Has(s)) cheers.Add(s);
            // 24 Dec animation audit (WP6b 5.5): the Mixamo fight set replaces the Blender punches when the controller carries it
            // (rebuild with NewCityCharacterSetup): combo Punching, Cross Punch, finisher Mma Kick; reactions by zone; no random pick.
            var nr = new List<string>(); foreach (var c in ComboOrder) if (Has(c)) nr.Add(c);
            if (nr.Count > 0) { attacks.Clear(); attacks.AddRange(nr); if (Has("Mma Kick")) finisher = "Mma Kick"; mixamoFight = true; }
            mixamoHits = Has("Head Hit") && Has("Hit To Body");
        }
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullCompletely;
        animator.speed = 1f;
        visibility = CityCharacterVisibility.Attach(animator);
        PlayImmediate(wp6 ? "Locomotion" : AgentAnimParams.States.Idle);
    }

    /// <summary>Where a strike lands: the victim plays the matching reaction (a kick to the ribs no longer snaps the head).</summary>
    public enum Zone { Head, Body, Ribs }
    /// <summary>QA counters: light hits that played the reaction for where the blow landed, and ones that could not.</summary>
    public static int MatchedReactions, UnmatchedReactions;
    /// <summary>Zone of the strike this actor threw last.</summary>
    public Zone LastStrikeZone { get; private set; }
    static Zone ZoneOf(string strike) => strike switch
    {
        "Quad Punch" or "Kicking" => Zone.Body,
        "Mma Kick" or "Mma Kick 2" => Zone.Ribs,
        _ => Zone.Head,
    };
    static string ReactionFor(Zone zone) => zone switch { Zone.Body => "Hit To Body", Zone.Ribs => "Rib Hit", _ => "Head Hit" };
    /// <summary>Zone of the blow a hitter is throwing (head when unknown).</summary>
    public static Zone ZoneFrom(MonoBehaviour attacker) => attacker is AgentController a && a.Anim != null ? a.Anim.LastStrikeZone : attacker is EnemyController e && e.Anim != null ? e.Anim.LastStrikeZone : Zone.Head;

    public bool CanStartAttack => Time.time >= attackLockedUntil && Time.time >= visualLockedUntil && !terminal;
    public float DeathSeconds => deathSeconds > 0 ? deathSeconds : legacyProfile ? legacyProfile.deathSeconds : 2f;
    bool Ready => animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController;

    bool Has(string name) => !string.IsNullOrEmpty(name) && animator.HasState(0, Animator.StringToHash(name));

    void Collect(string[] names, List<string> results, int start = 0, int end = int.MaxValue)
    {
        for (int i = start; i < Mathf.Min(end, names.Length); i++)
            if (Has(names[i])) results.Add(names[i]);
    }

    static readonly string[] ComboOrder = { "Punching", "Cross Punch", "Punch Combo" };
    string finisher;
    bool mixamoFight, mixamoHits;
    /// <summary>Animation-audit evidence: true when this body fights with the Mixamo combo (Punching, Cross Punch, Mma Kick finisher).</summary>
    public bool UsesMixamoFight => mixamoFight;
    public string Gait => locomotion == 2 ? "run" : locomotion == 1 ? "walk" : "idle";
    int combo; float lastSwingAt;
    /// <summary>Set by the caller when the target is below 20 % health: the next strike is the Mma Kick finisher.</summary>
    public bool FinisherNext;
    bool lastHitStrong, lastHitFromSide;
    string taskName; float taskSince;

    /// <summary>WP13 T2: one task, one clip. Treat kneels down then holds the kneel; Pickup, Talk and Watch use their MX clips.</summary>
    string TaskClip(string requested)
    {
        if (requested != taskName) { taskName = requested; taskSince = Time.time; }
        switch (requested)
        {
            case "Task Treat":
                if (!Has("MX_Kneel_Down")) return null;
                float down = motions && motions.TryGet("MX_Kneel_Down", out var m) ? m.seconds : 1.5f;
                return Time.time - taskSince < down || !Has("MX_Kneel_Idle") ? "MX_Kneel_Down" : "MX_Kneel_Idle";
            case "Task Pickup": return Has("MX_Pick_Up") ? "MX_Pick_Up" : null;
            case "Task Talk": return Has("MX_Talk") ? "MX_Talk" : null;
            case "Task Watch": return Has("MX_Look_Around") ? "MX_Look_Around" : null;
        }
        return null;
    }

    // ── Police story actions (additive, 09 Dec 2026; Docs/Recovery/Police_Mode_Animations.md) ──
    // An authored action clip (cuff, lift barrier, talk ...) plays to its end without locomotion
    // crossfading over it. WalkOverride / IdleOverride swap the gait or idle for a carried state
    // (carry walk, cuffed walk, line stance) while navigation keeps moving the body.
    float actionUntil;
    public string WalkOverride, IdleOverride;
    public bool InAction => Time.time < actionUntil;
    public bool HasClip(string name) => Ready && Has(name);
    /// <summary>Plays an authored action for <paramref name="seconds"/>; returns 0 when the state is missing.</summary>
    public float PlayAction(string name, float seconds, float fade = .12f)
    {
        if (terminal || !Ready || !Has(name)) return 0f;
        actionUntil = Time.time + seconds;
        visualLockedUntil = Mathf.Max(visualLockedUntil, actionUntil);
        animator.speed = 1f; locomotion = 0;
        CrossFade(name, fade, restart: true);
        return seconds;
    }
    public void EndAction() { actionUntil = 0f; visualLockedUntil = Mathf.Min(visualLockedUntil, Time.time); }

    // ── WP13 Hooligan events (WP6b clip map 5.3 / 5.5): each clip fires only from its gameplay event, never by chance ──
    bool fleeing, fleeMoved; float fleeSince, fleeFrom;
    /// <summary>The group broke and runs (raid repelled, ambush or push beaten): MX_Run_LookBack while the body moves;
    /// it clears itself once the body has run and stopped. A crew RETREAT order plays it too (see Tick).</summary>
    public void Flee() { float wait = FightFeel.MoraleBreak(animator ? animator.transform.position : Vector3.zero); fleeing = true; fleeMoved = false; fleeSince = Time.time; fleeFrom = Time.time + wait; }   // morale break: the crew icon blinks first, then the run starts
    /// <summary>A one-shot for a gameplay event (Cheer, Celebrate, MX_Defeated); only an idle body that is not striking or reacting plays it.</summary>
    public bool PlayEvent(string state, float seconds)
    {
        state = EventClip(state);
        return !terminal && Ready && Has(state) && worldSpeed < .35f && Time.time >= visualLockedUntil && PlayAction(state, seconds) > 0;
    }
    /// <summary>WP6b 5.5: a goal / task cheer is Mixamo Cheering, a win is Victory (the Blender Cheer / Celebrate remain the fallback).</summary>
    string EventClip(string state) => state == "Cheer" && Has("Cheering") ? "Cheering" : state == "Celebrate" && Has("Victory") ? "Victory" : state;
    /// <summary>Reaction for the zone the blow landed in: Mixamo Head Hit / Hit To Body when the controller has them, else the Blender pair.</summary>
    string WpReaction(Zone zone) => mixamoHits ? (zone == Zone.Head ? "Head Hit" : zone == Zone.Ribs && Has("Rib Hit") ? "Rib Hit" : "Hit To Body") : zone == Zone.Head ? "Hit_Head" : "Hit_Chest";
    /// <summary>Event one-shot for every live crew member within <paramref name="radius"/> of a point (radius 0: the whole crew).</summary>
    public static int CrewEvent(string state, float seconds, Vector3 at, float radius = 0f)
    {
        int played = 0;
        if (BattleManager.instance)
            foreach (var a in BattleManager.instance.PlayerAgents)
                if (a && a.IsAlive && a.Anim != null && (radius <= 0f || FlatDistance(a.transform.position, at) < radius) && a.Anim.PlayEvent(state, seconds)) played++;
        return played;
    }
    /// <summary>Every live lad of a beaten group runs off looking back (MX_Run_LookBack).</summary>
    public static void Flee(IEnumerable<EnemyController> lads) { foreach (var e in lads) if (e && e.IsAlive && e.Anim != null) e.Anim.Flee(); }
    static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
    /// <summary>S1a: idle at the pub (CityGameplay location 1), crew and friendly fans drink (MX_Drink).</summary>
    bool AtPub() => CityGameplay.Instance && CityGameplay.Instance.Locations != null && CityGameplay.Instance.Locations.Length > 1
        && FlatDistance(animator.transform.position, CityGameplay.Instance.Locations[1]) < PubRadius;
    public const float PubRadius = 9f;

    /// <summary>25 Dec (developer: "one hits, the other reacts naturally"): real length, start offset (long wind-ups are cut in) and contact
    /// frame of the Mixamo strikes, measured by the clip-sheet command; a strike plays through its contact and its recovery.</summary>
    static bool MixamoStrike(string name, out float seconds, out float from, out float contact)
    {
        switch (name)
        {
            case "Punching": seconds = 1.0f; from = .08f; contact = .43f; return true;
            case "Cross Punch": seconds = 1.9f; from = .55f; contact = 1.14f; return true;
            case "Mma Kick": seconds = 1.55f; from = .16f; contact = .69f; return true;
        }
        seconds = from = contact = 0f; return false;
    }
    /// <summary>How long a reaction is shown before the body may swing again (rest of the clip blends out under the next pose).</summary>
    const float LightReaction = .72f, HeavyReaction = .95f;
    float reactLightFrom;
    /// <summary>A MOVE order is walked (never the run clip); chases, retreats and routs still run. Set by AgentController before Tick.</summary>
    public bool WalkOnly;

    public void Tick(float speed, bool isFighting = false)
    {
        if (terminal || !Ready) return;
        MeasureWorldSpeed();
        if (Time.time < actionUntil) return;
        if (delayedReaction && Time.time >= contactAt)
        {
            delayedReaction = false;
            React(heavyReaction);
            heavyReaction = false;
        }

        // Cancelling a strike to move should feel immediate. Hit reactions on a
        // moving agent use a short blend and do not stop its navigation.
        // A hit reaction plays out even if navigation is still moving the body; walk/run must not pop over it.
        if (Time.time < visualLockedUntil && (speed < .28f || Time.time < reactUntil)) return;
        speedBlend = Mathf.Lerp(speedBlend, Mathf.Clamp(speed, 0, 1.6f), 1 - Mathf.Exp(-18 * Time.deltaTime));
        bool moving = speedBlend > (locomotion == 0 ? .085f : .045f);
        if (wp6)
        {   // WP6 (AC_Fan / AC_Police): one Speed-driven blend for idle, walk, run and sprint
            float bodyScale = Mathf.Max(.01f, animator.transform.lossyScale.x);
            float metres = worldSpeed / bodyScale;
            // 24 Dec animation audit: plain MX_Walk / MX_Run by the real speed (GaitBlend), never an idle-walk mix at low speed,
            // and the playback rate follows the ground speed so the feet do not skate.
            gaitMoving = GaitBlend.Moving(metres, gaitMoving) && moving && (!isFighting || metres > (gaitMoving ? .45f : .8f));   // a fighter shoved a few centimetres keeps his guard, no walk steps on the spot
            // turn in place (no authored turn clip): a standing body turning faster than 60 degrees per second steps round, the walk at a low rate
            if (!gaitMoving && yawRate > 60f && !fleeing && !isFighting && string.IsNullOrEmpty(IdleOverride)) turnUntil = Time.time + .3f;
            bool stepTurn = !gaitMoving && Time.time < turnUntil;
            animator.speed = gaitMoving ? GaitBlend.Rate(metres) : stepTurn ? GaitBlend.TurnRate : 1f;
            bool walkOnly = WalkOnly && !fleeing && !isFighting;
            if (walkOnly && gaitMoving) animator.speed = Mathf.Clamp(metres / GaitBlend.WalkRef, .55f, 1.75f);
            animator.SetFloat(SpeedId, walkOnly && gaitMoving ? GaitBlend.WalkRef : GaitBlend.Param(metres, gaitMoving || stepTurn), GaitBlend.Damp, Time.deltaTime);
            moving = gaitMoving;
            locomotion = moving ? (metres > GaitBlend.WalkTo && !walkOnly ? 2 : 1) : 0;
            // WP13 S14: a beaten group or a RETREAT order runs looking back (in-place loop, rate follows the real speed)
            if (fleeing) { if (moving) fleeMoved = true; else if (fleeMoved || Time.time - fleeSince > 6f) fleeing = false; }
            bool flee = moving && ((fleeing && Time.time >= fleeFrom) || crew && crew.CurrentState == AgentController.State.Retreating) && Has("MX_Run_LookBack");
            if (flee) animator.speed = Mathf.Clamp(metres / 3.5f, .6f, 1.4f);
            CrossFade(flee ? "MX_Run_LookBack" : moving || stepTurn ? "Locomotion" : IdleState(isFighting), .18f);
            return;
        }
        bool run = speedBlend > (locomotion == 2 ? .54f : .67f);
        float scale = Mathf.Max(.01f, animator.transform.lossyScale.x);
        float walkRef = walkGround * scale * StrideScale, runRef = (runGround > 0 ? runGround : walkGround * 2.4f) * scale * StrideScale;
        bool strideMatched = StrideMatching && walkGround > 0;
        if (moving && strideMatched)
        {
            // Pick the gait the body's real speed is closest to, so a slow body never plays a slowed run.
            float split = Mathf.Sqrt(walkRef * runRef);
            run = worldSpeed > split * (locomotion == 2 ? .9f : 1.1f);
        }
        bool overrideGait = !string.IsNullOrEmpty(WalkOverride) && Has(WalkOverride);
        if (overrideGait) run = false;
        if (moving && run)
        {
            locomotion = 2;
            float rate = strideMatched ? Mathf.Clamp(worldSpeed / runRef, .45f, 1.6f) : Mathf.Clamp(speedBlend, .78f, 1.37f);
            animator.speed = Mathf.Lerp(animator.speed, rate, strideMatched ? .5f : .28f);
            CrossFade(runState, .14f);
        }
        else if (moving)
        {
            locomotion = 1;
            float rate = strideMatched ? Mathf.Clamp(worldSpeed / walkRef, .6f, 2f) : Mathf.Clamp(speedBlend / .45f, .72f, 1.25f);
            animator.speed = Mathf.Lerp(animator.speed, rate, strideMatched ? .5f : .28f);
            CrossFade(overrideGait ? WalkOverride : walkState, .16f);
        }
        else
        {
            locomotion = 0;
            animator.speed = 1;
            CrossFade(IdleState(isFighting), .18f);
        }
    }

    void MeasureWorldSpeed()
    {
        // Tick is skipped on some frames (held, reacting); measure over the real elapsed time.
        float dt = Time.time - lastSampleTime;
        if (dt <= 0f) return;
        lastSampleTime = Time.time;
        var position = animator.transform.position;
        if (hasLastPosition && dt < .5f)
        {
            var delta = position - lastPosition; delta.y = 0;
            // Teleports (warps, pooled respawns) must not read as a sprint.
            float instant = Mathf.Min(delta.magnitude / dt, 12f);
            if (delta.sqrMagnitude > 25f) instant = worldSpeed;
            worldSpeed = Mathf.Lerp(worldSpeed, instant, 1 - Mathf.Exp(-14f * dt));
        }
        float yaw = animator.transform.eulerAngles.y; yawRate = Mathf.Lerp(yawRate, Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / dt, 1 - Mathf.Exp(-14f * dt)); lastYaw = yaw;
        lastPosition = position;
        hasLastPosition = true;
    }

    string IdleState(bool fighting)
    {
        if (!string.IsNullOrEmpty(IdleOverride) && Has(IdleOverride)) return IdleOverride;
        // WP13 S15: stopped by police (the response call) or in custody: hands up until released
        if (!police && Has("BL_Surrender") && (crew ? MatchdayStreetOperations.IsHeldByPolice(crew) : enemy && MatchdayStreetOperations.IsDetained(enemy))) return "BL_Surrender";
        if (fighting && Has(AgentAnimParams.States.BattleIdle)) return AgentAnimParams.States.BattleIdle;
        if (police && Has("Police Watch")) return "Police Watch";
        if (!gesture && Time.time >= nextTaskProbe)
        {
            nextTaskProbe = Time.time + 1;
            gesture = animator.GetComponentInParent<SupporterGestureAnimation>();
        }
        string requested = gesture ? gesture.RequestedState : null;
        bool cheering = requested == "Task Chant";
        bool supporter = enemy && enemy.IsAmbientMatchdayUnit && !enemy.isHostile;
        // 25 Dec developer: a normal idle everywhere (the drinking pose at the pub looked like carrying something)
        // WP13 T2: no random gesture. Task Chant = Rallying (loop); ambient supporters stand in Idle; goal / kick-off / win
        // clips are played by their events through IdleOverride or CrossFadeTo.
        if (cheering && !police)
        {
            if (Has("Rallying")) return "Rallying";
            if (wp6 && Has("Chant")) return "Chant";
            if (cheers.Count > 0) return cheers[0];
        }
        else if (supporter && !police) return wp6 ? "Locomotion" : AgentAnimParams.States.Idle;
        var task = TaskClip(requested);
        if (task != null) return task;
        if (Has(requested)) return requested;
        return wp6 ? "Locomotion" : AgentAnimParams.States.Idle;   // WP6: idles live inside the Locomotion blend
    }

    /// <summary>Returns the contact delay in game seconds, even if this actor is offscreen.</summary>
    public float PlayAttack()
    {
        float delay = GameplayTuning.Current.impactDelay;
        if (!CanStartAttack) return delay;
        if (Time.time - lastSwingAt > 2.5f) combo = 0;   // a new fight restarts the combo
        string strike = FinisherNext && finisher != null ? finisher : attacks.Count == 0 ? null : attacks[combo % attacks.Count];
        FinisherNext = false; combo++; lastSwingAt = Time.time;
        if (strike == null) return delay;
        lastAttack = strike;
        LastStrikeZone = ZoneOf(strike);
        float length = .70f, rate = 1f, contactFraction = 0f;
        if (motions && motions.TryGet(strike, out var motion))
        {
            length = motion.seconds;
            contactFraction = motion.contact;
            rate = Mathf.Clamp(length / .89f, 1f, 1.65f);
        }
        else if (legacyProfile && legacyProfile.attackSeconds != null)
        {
            int index = System.Array.IndexOf(Strikes, strike) - 7;
            if (index >= 0 && index < legacyProfile.attackSeconds.Length) length = legacyProfile.attackSeconds[index];
        }
        float from = 0f;
        if (wp6 && MixamoStrike(strike, out float whole, out from, out float contactAtClip))
        {   // stays inside the attack interval: the swing lands on its contact frame, then recovers to the guard
            rate = strike == "Punching" ? 1.05f : 1.25f; length = whole - from; contactFraction = (contactAtClip - from) / length;
        }
        float played = length / rate;
        if (contactFraction > 0)
            delay = Mathf.Clamp(played * contactFraction, .08f, Mathf.Max(.09f, played - .06f));
        contactAt = Time.time + delay;
        visualLockedUntil = Time.time + Mathf.Max(delay + .07f, played - .10f);
        attackLockedUntil = visualLockedUntil + .07f;
        if (Ready)
        {
            animator.speed = rate;
            CrossFade(strike, .09f, restart: true, from);
        }
        return delay;
    }

    /// <summary>Plays the hit reaction on the attacker's contact frame. Returns true when it interrupted this actor's own swing (the caller cancels that swing's damage).</summary>
    public bool PlayHit() => React(false);
    /// <summary>Reaction matched to where the blow lands; a blow from the side or behind plays the side flinch.</summary>
    public bool PlayHit(Zone zone, bool fromSide) { pendingZone = fromSide ? Zone.Ribs : zone; zoneKnown = true; lastHitFromSide = fromSide; return React(false); }
    public bool PlayKnockdown() => React(true);

    bool React(bool strong)
    {
        if (terminal) return false;
        float untilContact = contactAt - Time.time;
        // Only a punch about to land (<0.12 s) trades blows; otherwise the hit interrupts the swing.
        if (untilContact > 0 && untilContact <= .12f)
        {
            delayedReaction = true;
            heavyReaction |= strong;
            return false;
        }
        bool interrupted = untilContact > .12f;
        delayedReaction = false;
        contactAt = 0;
        string matched = zoneKnown ? (wp6 ? WpReaction(pendingZone) : ReactionFor(pendingZone)) : null;
        if (matched != null && !Has(matched)) matched = null;
        lastHitStrong = strong;
        if (!strong) { if (matched != null) MatchedReactions++; else if (zoneKnown) UnmatchedReactions++; }
        zoneKnown = false;
        string reaction = strong && motions && Has("Shoulder Hit And Fall") ? "Shoulder Hit And Fall" : matched ?? (Has(ReactionFor(Zone.Head)) ? ReactionFor(Zone.Head) : hits.Count > 0 ? hits[0] : null);   // no random fallback
        if (reaction == null) reaction = AgentAnimParams.States.ReadyIdle;
        if (wp6 && strong && Has("Hit_Knockback")) reaction = "Hit_Knockback";   // WP6: heavy blow
        lastReaction = reaction;
        bool longClip = wp6 && mixamoHits;
        // a second light blow inside the first flinch does not restart it (five lads on one man froze him in the first frame)
        if (longClip && !strong && Time.time < reactLightFrom) return interrupted;
        if (longClip) reactLightFrom = Time.time + (strong ? HeavyReaction : .45f);
        visualLockedUntil = reactUntil = Time.time + (longClip ? (strong ? HeavyReaction : LightReaction) : strong ? .53f : .29f);
        // A staggered fighter cannot swing straight back through its own reaction.
        attackLockedUntil = Mathf.Max(attackLockedUntil, visualLockedUntil + .05f);
        if (Ready)
        {
            animator.speed = longClip ? (strong ? 1f : 1.3f) : strong ? 1.32f : 1f;
            CrossFade(reaction, .07f, restart: true);
        }
        return interrupted;
    }

    public void CancelAction()
    {
        visualLockedUntil = attackLockedUntil = contactAt = reactUntil = 0;
        delayedReaction = heavyReaction = false;
    }

    public void PlayDie()
    {
        terminal = true;
        // WP13 T2 (WP6b 5.5): Shoulder Hit And Fall after a heavy hit, DeathFallForward after a blow from behind/side, else Falling Back Death
        string fall = wp6 && Has("Fall") ? "Fall"
            : lastHitStrong && Has("Shoulder Hit And Fall") ? "Shoulder Hit And Fall"
            : lastHitFromSide && Has(AgentAnimParams.States.DeathFallForward) ? AgentAnimParams.States.DeathFallForward
            : Has("Falling Back Death") ? "Falling Back Death"
            : deaths.Count > 0 ? deaths[0] : AgentAnimParams.States.DeathFallBack;
        if (motions && motions.TryGet(fall, out var motion))
            deathSeconds = Mathf.Clamp(motion.seconds, .6f, 4f);
        if (visibility) visibility.PreserveVisibleFall();
        if (Ready)
        {
            animator.speed = 1;
            CrossFade(fall, .09f, restart: true);
        }
    }

    public void PlayImmediate(string name)
    {
        if (!Ready || !Has(name)) return;
        state = name;
        animator.Play(Animator.StringToHash(name), 0, 0);
    }

    public void CrossFadeTo(string name, float fadeDuration = .15f) => CrossFade(name, fadeDuration, restart: true);

    void CrossFade(string name, float duration, bool restart = false, float from = 0f)
    {
        if (!Ready || (!restart && state == name) || !Has(name)) return;
        state = name;
        animator.CrossFadeInFixedTime(Animator.StringToHash(name), duration, 0, from);
    }
}
