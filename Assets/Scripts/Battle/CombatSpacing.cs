using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Keeps fighters from stacking on one point. Attackers take a slot on a ring around
/// their target (on the side they come from, shifted if a teammate already stands there)
/// and, once in melee, drift apart from anyone standing closer than a body width.
/// Navigation radius is left alone so streets do not jam outside fights.
/// </summary>
public static class CombatSpacing
{
    /// <summary>QA switch for before/after measurement; always on in play.</summary>
    public static bool Enabled = true;
    /// <summary>Melee slots around the target (QA toggle).</summary>
    public static bool SlotsEnabled = false; // measured Dec 2026: slots raised pile-on overlap 25% -> 87%; avoidance + drift is better
    /// <summary>Sidestep apart while trading blows (QA toggle).</summary>
    public static bool DriftEnabled = false; // measured: nav.Move sidesteps fought the avoidance solver; wider fight radius is used instead

    /// <summary>NavMesh radius on the prefabs (streets stay passable).</summary>
    public const float WalkRadius = .5f;
    /// <summary>Avoidance radius while fighting: half a body width (~0.7 m), so engaged bodies keep ~1.4 m apart.</summary>
    public static float FightRadius => Enabled && WidenEnabled ? Mathf.Max(WalkRadius, Gap * .5f) : WalkRadius;
    /// <summary>QA toggle. Measured Dec 2026: widening raised pile-on overlap 38% -> 54%, so it stays off.</summary>
    public static bool WidenEnabled = false;
    /// <summary>Attackers spread over defenders instead of all mobbing the nearest one (QA toggle).</summary>
    public static bool SpreadTargets = true;

    /// <summary>Widen avoidance only while the unit is in a fight.</summary>
    public static void SetFighting(NavMeshAgent nav, bool fighting)
    {
        if (!nav) return;
        float radius = fighting ? FightRadius : WalkRadius;
        if (!Mathf.Approximately(nav.radius, radius)) nav.radius = radius;
    }

    /// <summary>Minimum body-to-body distance in a fight (~1.3 m at scale 2.25).</summary>
    public static float Gap => GameplayTuning.Current.fightSpacing * GameplayTuning.Current.characterScale;

    /// <summary>Melee slot around the target, rotated away from slots other fighters already hold.</summary>
    /// <summary>25 Dec: a far target is followed with a new route every 1-2 s, not 4 times a second: round the stadium (300 m) the
    /// route was never finished before the next one was asked for, so both sides stopped and turned round again and again.</summary>
    public static float RouteEvery(float distance) => distance < 12f ? .25f : Mathf.Clamp(distance * .025f, .5f, 2.5f);
    public static float RouteMoved(float distance) => distance < 12f ? .36f : distance * distance * .0036f;   // squared metres the target must have moved (6 % of the distance)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void LongRoutes() => NavMesh.pathfindingIterationsPerFrame = Mathf.Max(NavMesh.pathfindingIterationsPerFrame, 250);

    public static Vector3 ApproachPoint(Transform self, Vector3 target, float reach)
    {
        if (!Enabled || !SlotsEnabled) return target;
        Vector3 dir = self.position - target; dir.y = 0;
        if (dir.sqrMagnitude < .01f) dir = self.forward;
        dir.Normalize();
        float ring = reach * .85f;
        Vector3 slot = target + dir * ring;
        // Inner ring first; when every arm's-length slot is taken, wait on an outer ring
        // (next in line) instead of shoving into the scrum.
        for (int layer = 0; layer < 2 && Crowded(slot, self); layer++)
        {
            float radius = ring + layer * Gap * 1.1f;
            slot = target + dir * radius;
            for (int i = 0; i < 8 && Crowded(slot, self); i++)
            {
                float angle = (i % 2 == 0 ? 1 : -1) * 38f * (i / 2 + 1);
                slot = target + Quaternion.Euler(0, angle, 0) * dir * radius;
            }
        }
        return NavMesh.SamplePosition(slot, out var hit, 1.5f, NavMesh.AllAreas) ? hit.position : target;
    }

    /// <summary>Push away from fighters closer than <see cref="Gap"/>; zero when spaced.</summary>
    public static Vector3 Push(Transform self)
    {
        var bm = BattleManager.instance;
        if (!bm || !Enabled) return Vector3.zero;
        Vector3 me = self.position, push = Vector3.zero;
        float gap = Gap, gapSq = gap * gap;
        foreach (var other in bm.PlayerAgents) if (other && other.transform != self && other.IsAlive) Add(me, other.transform.position, gap, gapSq, ref push);
        foreach (var other in bm.EnemyAgents) if (other && other.transform != self && other.IsAlive) Add(me, other.transform.position, gap, gapSq, ref push);
        push.y = 0;
        return Vector3.ClampMagnitude(push, 1f);
    }

    /// <summary>Applies a cached push to a stationary fighter at a calm sidestep pace.</summary>
    public static void Drift(NavMeshAgent nav, Vector3 push)
    {
        if (!DriftEnabled) return;
        if (!nav || !nav.enabled || !nav.isOnNavMesh || push.sqrMagnitude < .0025f) return;
        nav.Move(push * (GameplayTuning.Current.fightSpacingSpeed * Time.deltaTime));
    }

    static void Add(Vector3 me, Vector3 other, float gap, float gapSq, ref Vector3 push)
    {
        Vector3 d = me - other; d.y = 0;
        float sq = d.sqrMagnitude;
        if (sq >= gapSq) return;
        if (sq < .0004f) { d = Random.insideUnitSphere; d.y = 0; sq = Mathf.Max(d.sqrMagnitude, .0004f); }
        float dist = Mathf.Sqrt(sq);
        push += d / dist * ((gap - dist) / gap);
    }

    static bool Crowded(Vector3 slot, Transform self)
    {
        var bm = BattleManager.instance;
        if (!bm) return false;
        float sq = Gap * Gap * .7f;
        foreach (var other in bm.PlayerAgents) if (other && other.transform != self && other.IsAlive && Flat(other.transform.position - slot) < sq) return true;
        foreach (var other in bm.EnemyAgents) if (other && other.transform != self && other.IsAlive && Flat(other.transform.position - slot) < sq) return true;
        return false;
    }

    static float Flat(Vector3 v) => v.x * v.x + v.z * v.z;
}
