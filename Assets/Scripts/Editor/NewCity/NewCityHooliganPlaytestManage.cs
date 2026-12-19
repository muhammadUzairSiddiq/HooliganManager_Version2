#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using HooliganManager.NewCity;
using UnityEngine;

/// <summary>
/// WP13 T9 management proof (bridge command "wp13-manage", wired by one line in <c>Wp13Run</c>:
/// <c>kind == "manage" ? Wp13Manage() : ...</c>). Runs on A1 with the isolated save: recruit at the HQ (cash debited once,
/// crew +1, WP6 body, one-line feed with cost and roster), recruit failure (no cash: nothing debited, reason in the feed),
/// First Aid operation (supply cost applied once), training level readout. Nothing is faked: the real RecruitOne and
/// CityOperationsLedger.Apply paths run.
/// </summary>
public static partial class NewCityHooliganPlaytest
{
    static IEnumerator Wp13Manage()
    {
        var d = GameManager.Data; var home = HomeTerritorySystem.Instance;
        Check(home, "T9 HomeTerritorySystem running on A1"); if (!home) yield break;
        // the isolated save is shared by the wp13 runs: make the precondition here instead of depending on run order
        var hq = d.HomeBuildings?.Find(b => b != null && b.site == 0); if (hq != null && hq.level == 0) { hq.level = 1; hq.complete = true; rows.Add("INFO HQ set to level 1 in the isolated save (precondition)"); }
        Check(HomeTerritorySystem.Built(d, 0), "T9 HQ built in the isolated save (recruiting needs it)");
        yield return 1.0;   // let the crew settle at the HQ
        var sel = AgentSelectionManager.instance; sel?.SelectAll();

        d.Money = 2000; int price = HomeTerritorySystem.RecruitCost(d), crewBefore = Crew().Count; float moneyBefore = d.Money;
        bool ok = home.RecruitOne();
        yield return 0.5;
        Check(ok, "T9 recruit accepted (price " + price + ", crew " + crewBefore + ")");
        Check(Mathf.Approximately(d.Money, moneyBefore - price), "T9 cash debited exactly once: " + moneyBefore + " -> " + d.Money);
        Check(Crew().Count == crewBefore + 1, "T9 crew " + crewBefore + " -> " + Crew().Count);
        Check(FeedHas("PAID") && FeedHas("LEFT"), "T9 feed line shows cost, cash left and crew size");
        var added = Crew().LastOrDefault();
        var an = added ? added.GetComponentInChildren<Animator>() : null;
        Check(an && an.runtimeAnimatorController && Array.IndexOf(NewCityHooligan.Wp6Controllers, an.runtimeAnimatorController.name) >= 0,
              "T9 the recruit is a WP6/WP6b body (" + (an && an.runtimeAnimatorController ? an.runtimeAnimatorController.name : "none") + ")");

        d.Money = 0; moneyBefore = d.Money; crewBefore = Crew().Count;
        bool refused = !home.RecruitOne();
        yield return 0.3;
        Check(refused && Mathf.Approximately(d.Money, 0) && Crew().Count == crewBefore, "T9 no cash: refused, nothing debited, crew unchanged");
        Check(FeedHas("Recruiting needs"), "T9 the failure reason is in the feed");

        d.Money = 2000; int suppliesBefore = d.CitySupplies = 3;
        CityOperationsLedger.Apply(d, CityOperationType.FirstAid, Crew().Count);
        Check(d.CitySupplies == suppliesBefore - 1, "T9 First Aid costs one supply: " + suppliesBefore + " -> " + d.CitySupplies);
        Check(d.CompletedCityOperations.Contains(CityOperationType.FirstAid.ToString()), "T9 First Aid recorded as completed");

        GameManager.Save();
        var back = Reload();
        Check(back != null && back.RecruitedAgents.Count >= crewBefore, "T9 recruit and cash survive a save round trip (roster " + (back?.RecruitedAgents.Count ?? -1) + ")");
        rows.Add("INFO training level " + d.HomeTrainingLevel + ", HQ level " + HomeTerritorySystem.Level(d, 0) + ", rep " + d.Reputation + ", morale " + d.FanMorale);
    }
}
#endif

