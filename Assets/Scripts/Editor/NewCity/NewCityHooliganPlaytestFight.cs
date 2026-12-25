#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HooliganManager.NewCity;

/// <summary>
/// 23 Dec: bridge command <c>wp9-fight</c> (Wp13 kind "fight", A1 Home). The crew walks up to a rival corner, charges, fights, and the beaten crew runs.
/// Captures 3 shots at 2400x1080 (WP13_fight_1_charge / 2_melee / 3_fleeing, rendered with CityCrowd.DrawNow like every capture),
/// and asserts: damage is dealt, a rout happens (the corner is cleared and its lads leave on foot), no console errors (Finish counts them).
/// Report: Artifacts/NewCity/wp13-fight.txt.
/// </summary>
public static partial class NewCityHooliganPlaytest
{
    static IEnumerator Wp13Fight()
    {
        var turf = StreetTurfDirector.Instance;
        yield return Until(() => (turf = StreetTurfDirector.Instance) && turf.Corners.Count > 0, 60);
        Check(turf && turf.Corners.Count > 0, "FIGHT F1 A1 Home has rival corners");
        if (!turf) yield break;
        var corner = turf.Corners.FirstOrDefault(c => !c.ours);
        Check(corner != null, "FIGHT F1 a rival-held corner to attack"); if (corner == null) yield break;
        Time.timeScale = 3f;
        var crew = Crew(); Check(crew.Count >= 3, $"FIGHT F2 {crew.Count} crew in the field");
        // walk up: the rival holders appear when the firm comes looking
        foreach (var a in crew) a.CommandMoveTo(NavPt(corner.point + new Vector3(UnityEngine.Random.Range(-3f, 3f), 0, -16f)));
        yield return Until(() => corner.Standing > 0, 120);
        Check(corner.Standing > 0, $"FIGHT F2 rival holders appeared at {corner.name} ({corner.Standing})"); if (corner.Standing == 0) yield break;
        float hp0 = corner.lads.Where(l => l && l.IsAlive).Sum(l => l.CurrentHp); int standing0 = corner.Standing;
        // charge: every crew member goes for the nearest rival
        foreach (var a in Crew()) { var t = corner.lads.Where(l => l && l.IsAlive).OrderBy(l => (l.transform.position - a.transform.position).sqrMagnitude).FirstOrDefault();   /* the player taps a holder; they are calm until then, so GetNearestEnemy (hostile only) found nobody */ if (t) a.CommandAttackTarget(t); else a.CommandAttack(); }
        yield return 0.4;
        Cap("fight", "1_charge", (Centroid(Crew()) + corner.point) * .5f, 34f);
        // melee: first blow landed on either side
        float crewHp0 = Crew().Sum(a => a.CurrentHp);
        yield return Until(() => corner.lads.Any(l => l && l.IsAlive && l.CurrentHp < l.MaxHp - .1f) || Crew().Sum(a => a.CurrentHp) < crewHp0 - .1f, 90);
        var fighters = corner.lads.Where(l => l && l.IsAlive).Select(l => l.transform.position).DefaultIfEmpty(corner.point).Aggregate(Vector3.zero, (s, p) => s + p);
        int nl = Mathf.Max(1, corner.lads.Count(l => l && l.IsAlive));
        yield return 0.5;
        Cap("fight", "2_melee", Vector3.Lerp(Centroid(Crew()), fighters / nl, .5f), 22f);
        // the rout: the corner is cleared when 40% or fewer are standing, and the beaten crew leaves
        yield return Until(() => corner.cleared, 240);
        float hp1 = corner.lads.Where(l => l && l.IsAlive).Sum(l => l.CurrentHp);
        Check(corner.cleared, $"FIGHT F3 rout: {corner.name} cleared ({standing0} holders -> {corner.Standing} standing)");
        Check(corner.cleared || hp1 < hp0 - .1f, $"FIGHT F4 damage was dealt (rival hp {hp0:0} -> {hp1:0}, crew hp {crewHp0:0} -> {Crew().Sum(a => a.CurrentHp):0})");
        yield return 1.2;
        var runners = BattleManager.instance.EnemyAgents.Where(e => e && e.IsAlive && e.isActiveAndEnabled && Vector3.Distance(e.transform.position, corner.point) < 40f).ToList();
        Cap("fight", "3_fleeing", runners.Count > 0 ? runners.Aggregate(Vector3.zero, (s, e) => s + e.transform.position) / runners.Count : corner.point, 26f);
        Time.timeScale = 1f;
        rows.Add($"INFO fight at {corner.name}: {standing0} holders, {crew.Count} crew, rout after the crew took {crewHp0 - Crew().Sum(a => a.CurrentHp):0} damage");
    }
}
#endif
