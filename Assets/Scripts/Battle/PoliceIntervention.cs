using System.Collections.Generic;
using UnityEngine;

/// <summary>A local police stop cancels both sides' combat, including queued impacts and arriving third parties.</summary>
public sealed class PoliceIntervention : MonoBehaviour
{
    static readonly List<PoliceIntervention> active = new();
    readonly HashSet<AgentController> members = new();
    readonly List<EnemyController> officers = new();
    Vector3 center;
    float radius;
    bool holdMembers = true, resist, departing;
    Transform vehicle;

    public Vector3 Center => center;
    public bool AwaitingDecision => holdMembers && !resist;
    public static PoliceIntervention Begin(Transform owner, Vector3 point, IEnumerable<AgentController> crew, float reach = 32)
    {
        var go = new GameObject("Police intervention · cease fire");
        go.transform.SetParent(owner, false); go.transform.position = point;
        var stop = go.AddComponent<PoliceIntervention>();
        stop.center = point; stop.radius = reach;
        foreach (var member in crew) if (member && member.IsAlive) stop.members.Add(member);
        if (BattleManager.instance)
        {
            foreach (var rival in BattleManager.instance.EnemyAgents)
                if (rival && rival.firmName != "POLICE" && stop.Contains(rival)) rival.StopCombatForPolice();
            foreach (var member in BattleManager.instance.PlayerAgents)
                if (member && stop.Contains(member)) member.StopCombatForPolice(stop.members.Contains(member));
        }
        return stop;
    }

    public void Resist(IEnumerable<EnemyController> detail)
    {
        holdMembers = false; resist = true;
        officers.Clear(); foreach (var officer in detail) if (officer) officers.Add(officer);
    }

    public void Depart(Transform van, IEnumerable<EnemyController> detail)
    {
        holdMembers = false; resist = false; departing = true; vehicle = van;
        officers.Clear(); foreach (var officer in detail) if (officer) officers.Add(officer);
    }

    public void Release() { active.Remove(this); Destroy(gameObject); }
    void OnEnable() { active.Add(this); }
    void OnDisable() { active.Remove(this); }

    bool Contains(MonoBehaviour actor)
    {
        if (!actor || actor.gameObject.scene != gameObject.scene) return false;
        return Vector3.ProjectOnPlane(actor.transform.position - center, Vector3.up).sqrMagnitude <= radius * radius;
    }

    public static bool HoldsCrew(AgentController actor)
    {
        foreach (var stop in active) if (stop && stop.holdMembers && stop.members.Contains(actor)) return true;
        return false;
    }

    public static bool HoldsRival(EnemyController actor)
    {
        if (!actor || actor.firmName == "POLICE") return false;
        foreach (var stop in active) if (stop && stop.Contains(actor)) return true;
        return false;
    }

    public static bool BlocksCombat(MonoBehaviour actor, MonoBehaviour target)
    {
        foreach (var stop in active)
        {
            if (!stop || !stop.Contains(actor) && !stop.Contains(target)) continue;
            if (stop.resist)
            {
                bool againstDetail = actor is AgentController crew && stop.members.Contains(crew) && target is EnemyController officer && stop.officers.Contains(officer);
                bool byDetail = target is AgentController member && stop.members.Contains(member) && actor is EnemyController police && stop.officers.Contains(police);
                if (againstDetail || byDetail) continue;
            }
            return true;
        }
        return false;
    }

    void Update()
    {
        if (!departing) return;
        bool present = vehicle && Vector3.ProjectOnPlane(vehicle.position - center, Vector3.up).sqrMagnitude < (radius + 8) * (radius + 8);
        foreach (var officer in officers)
            present |= officer && officer.IsAlive && officer.gameObject.activeInHierarchy && Contains(officer);
        if (!present) Release();
    }
}
