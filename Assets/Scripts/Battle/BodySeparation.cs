using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Final word on body spacing. Runs after navigation and resolves any two living bodies that
/// stand closer than a body width, so crew, rivals and supporters never render inside each other.
/// Engaged fighters keep the wider fight gap. NavMesh avoidance alone left bodies ~1.0-1.3 m
/// apart in a scrum (shoulders inside each other at character scale 2.25).
/// Bodies that are walking give way; a body that has arrived barely moves, so posts stay put.
/// </summary>
[DefaultExecutionOrder(900)]
public sealed class BodySeparation : MonoBehaviour
{
    /// <summary>QA switch for before/after measurement.</summary>
    public static bool Enabled = true;
    /// <summary>Centre-to-centre minimum for bodies that are just walking (~1.15 m at scale 2.25).</summary>
    public static float WalkGap => GameplayTuning.Current.characterScale * .51f;
    /// <summary>Centre-to-centre minimum when either body is in a fight (~1.4 m at scale 2.25).</summary>
    public static float FightGap => CombatSpacing.Gap;
    const int Iterations = 3;
    const float MaxStepPerSecond = 9f;

    static BodySeparation instance;
    /// <summary>QA: bodies considered and overlapping pairs resolved on the last frame.</summary>
    public static int LastBodies, LastPairs;
    struct Body { public Transform t; public NavMeshAgent nav; public bool fighting; public float give; public Vector3 p; }
    readonly List<Body> bodies = new();
    readonly List<AgentController> crew = new();
    readonly List<EnemyController> others = new();
    float nextRefresh;
    Vector3[] delta = new Vector3[64];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance) return;
        var go = new GameObject("[BodySeparation]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BodySeparation>();
    }

    void LateUpdate()
    {
        if (!Enabled || Time.deltaTime <= 0f) return;
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + .4f;
            crew.Clear(); others.Clear();
            crew.AddRange(FindObjectsByType<AgentController>(FindObjectsSortMode.None));
            others.AddRange(FindObjectsByType<EnemyController>(FindObjectsSortMode.None));
        }
        bodies.Clear();
        foreach (var a in crew)
            if (a && a.isActiveAndEnabled && a.IsAlive)
                Add(a.transform, a.GetComponent<NavMeshAgent>(), a.CurrentState == AgentController.State.AutoAttacking);
        foreach (var e in others)
            if (e && e.isActiveAndEnabled && e.IsAlive)
                Add(e.transform, e.GetComponent<NavMeshAgent>(), e.CurrentTargetTransform);
        int n = bodies.Count; LastBodies = n; LastPairs = 0;
        if (n < 2) return;

        float walkGap = WalkGap, fightGap = FightGap, maxStep = MaxStepPerSecond * Time.deltaTime;
        if (delta.Length < n) delta = new Vector3[n * 2];
        System.Array.Clear(delta, 0, n);
        for (int it = 0; it < Iterations; it++)
        {
            for (int i = 0; i < n; i++)
            {
                var bi = bodies[i];
                for (int j = i + 1; j < n; j++)
                {
                    var bj = bodies[j];
                    float gap = bi.fighting || bj.fighting ? fightGap : walkGap;
                    float dx = bi.p.x - bj.p.x, dz = bi.p.z - bj.p.z;
                    if (dx > gap || dx < -gap || dz > gap || dz < -gap) continue;
                    if (Mathf.Abs(bi.p.y - bj.p.y) > 2.5f) continue;
                    float sq = dx * dx + dz * dz;
                    if (sq >= gap * gap) continue;
                    float d = Mathf.Sqrt(sq);
                    Vector3 dir;
                    if (d < .01f) { float a = (i * 7919 + j * 104729) % 360 * Mathf.Deg2Rad; dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); d = 0; }
                    else dir = new Vector3(dx / d, 0, dz / d);
                    if (it == 0) LastPairs++;
                    float overlap = gap - d, total = bi.give + bj.give;
                    if (total <= 0f) continue;
                    var pi = dir * (overlap * bi.give / total);
                    var pj = -dir * (overlap * bj.give / total);
                    bi.p += pi; bj.p += pj; delta[i] += pi; delta[j] += pj;
                    bodies[j] = bj;
                }
                bodies[i] = bi;
            }
        }
        for (int i = 0; i < n; i++)
        {
            var step = Vector3.ClampMagnitude(delta[i], maxStep);
            if (step.sqrMagnitude < 1e-6f) continue;
            var b = bodies[i];
            if (b.nav && b.nav.enabled && b.nav.isOnNavMesh)
            {
                // A body standing on its spot (arrived, not walking) takes the nudge as its new spot;
                // otherwise it walks straight back into the pile every frame.
                bool standing = b.give < 1f && !b.nav.pathPending && b.nav.hasPath && b.nav.remainingDistance <= b.nav.stoppingDistance + 1.2f;
                b.nav.Move(step);
                if (standing && !b.fighting) b.nav.SetDestination(b.nav.destination + step);
            }
            else b.t.position += step;
        }
    }

    void Add(Transform t, NavMeshAgent nav, bool fighting)
    {
        if (!t.gameObject.activeInHierarchy) return;
        // Walking bodies give way; one standing on its post or mid-swing moves less.
        bool moving = nav && nav.enabled && nav.velocity.sqrMagnitude > .25f;
        float give = moving ? 1f : fighting ? .6f : .35f;
        bodies.Add(new Body { t = t, nav = nav, fighting = fighting, give = give, p = t.position });
    }

    /// <summary>Share of living bodies whose nearest neighbour stands closer than <paramref name="gap"/> (QA).</summary>
    public static float OverlapShare(IList<Vector3> positions, float gap)
    {
        int n = positions.Count, hit = 0;
        if (n < 2) return 0f;
        for (int i = 0; i < n; i++)
        {
            float best = float.MaxValue;
            for (int j = 0; j < n; j++)
            {
                if (i == j) continue;
                float dx = positions[i].x - positions[j].x, dz = positions[i].z - positions[j].z;
                best = Mathf.Min(best, dx * dx + dz * dz);
            }
            if (best < gap * gap) hit++;
        }
        return hit / (float)n;
    }
}
