using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The street war between matchdays (Assets/HOOLIGAN.md §4): rival crews hold three corners of the district.
/// ATTACK: beat the crew holding a corner, then stand on it to take it.
/// GROW:   every corner you hold pays protection money each minute (Home) and counts toward district upgrades.
/// HOLD:   at Home the rivals send crews to retake your corners. Word reaches you 30 s before they arrive, so the
///         player can move people. A member on Guard/Patrol there stops them and earns the corner a guard bonus;
///         an empty corner is lost. The player has to split the firm between HQ, corners and Matchday duties.
///         The more corners you hold, the bigger the retake crews. Holding all three secures the district (one-off bonus).
/// Away the same corners are the enemy's ground: taking them is a campaign task and pays once.
/// </summary>
public sealed class StreetTurfDirector : MonoBehaviour
{
    public static StreetTurfDirector Instance { get; private set; }

    public sealed class Corner
    {
        public string name, firm;
        /// <summary>Save key name (old-city corner name); <see cref="name"/> is the display name.</summary>
        public string saveName;
        public Vector3 point;
        public int size;
        /// <summary>Planned holders (before the away scaling in SpawnHolders).</summary>
        public int planned;
        public bool ours, cleared, retaking, warned;
        public float capture, occupied, nextIncome, nextRetake, retakeAt, idleSince;
        public readonly List<EnemyController> lads = new List<EnemyController>();
        public readonly List<int> lives = new List<int>();
        public Transform marker;
        public TextMeshPro label;

        public int Standing
        {
            get
            {
                int n = 0;
                for (int i = 0; i < lads.Count; i++)
                    if (lads[i] && lads[i].IsAlive && lads[i].LifeRevision == lives[i] && lads[i].gameObject.activeInHierarchy) n++;
                return n;
            }
        }
    }

    public const float EngageRadius = 12f, HoldRadius = 7f, CaptureSeconds = 6f, OccupySeconds = 15f;
    public const float IncomeEvery = 60f, RetakeMin = 150f, RetakeMax = 230f, RetakeTimeout = 100f;
    public const int Income = 60, HomeCaptureCash = 150, AwayCaptureCash = 200, CaptureReputation = 3, RetakeBeatenCash = 50;
    /// <summary>Warning before a retake crew arrives, and the extra income a corner pays while a member guards it.</summary>
    public const float WarnSeconds = 30f;
    public const int GuardBonus = 30, DistrictCash = 200, DistrictReputation = 5;
    const float ActivateRadius = 60f;
    static readonly int[] HomeSites = { 2, 6, 8 };
    static readonly string[] HomeNames = { "BARBER CORNER", "CHURCH STREET", "SEAFRONT" };
    static readonly string[] AwaySuffix = { "HIGH STREET", "STATION ROW", "MARKET" };
    static readonly Color RivalColour = new Color(.78f, .14f, .12f);

    readonly List<Corner> corners = new List<Corner>();
    public IReadOnlyList<Corner> Corners => corners;
    float nextTick, nextCrowd;
    bool built;

    /// <summary>Called from the city HUD each frame; creates the director once per city scene.</summary>
    public static void Ensure()
    {
        if (Instance || !CityGameplay.Instance || !BattleManager.instance) return;
        Instance = CityGameplay.Instance.gameObject.AddComponent<StreetTurfDirector>();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public static int Mission => CityGameplay.HomeMode ? 1 : Mathf.Max(1, GameManager.Data?.CurrentLevel ?? 1);
    public static string SaveKey(int mission, string name) => $"M{mission}:{name}";

    /// <summary>Corners held right now in this mode's district.</summary>
    public static int OwnedCount(PlayerData d, int mission)
    {
        if (d?.CityCapturedZones == null) return 0;
        int n = 0;
        string[] names = mission == 1 ? HomeNames : AwayNames(DestinationName(d));
        foreach (var name in names) if (d.CityCapturedZones.Contains(SaveKey(mission, name))) n++;
        return n;
    }

    static string DestinationName(PlayerData d) => (d?.LastSelectedDestination ?? "AWAY").ToUpperInvariant();
    static string[] AwayNames(string destination) => new[] { destination + " " + AwaySuffix[0], destination + " " + AwaySuffix[1], destination + " " + AwaySuffix[2] };

    /// <summary>The corner the player should look at next (retake in progress first, then the nearest rival corner).</summary>
    public bool TryNextTarget(out Vector3 point)
    {
        if (TryAlert(out _, out point)) return true;
        float best = float.MaxValue; point = default;
        var home = CityGameplay.Instance ? CityGameplay.Instance.Home : Vector3.zero;
        foreach (var c in corners)
        {
            if (c.ours) continue;
            float d = CityBusinessSystem.HorizontalDistance(c.point, home);
            if (d < best) { best = d; point = c.point; }
        }
        return best < float.MaxValue;
    }

    /// <summary>The most urgent corner threat (a retake under way, then one on its way) as one short HUD line.</summary>
    public bool TryAlert(out string text, out Vector3 point)
    {
        text = null; point = default;
        if (!built || !CityGameplay.HomeMode || StadiumMatchdayActivity.IsMatchdayActive) return false;
        Corner warned = null;
        foreach (var c in corners)
        {
            if (!c.ours) continue;
            if (c.retaking) { text = $"DEFEND {c.name} · {c.firm} are there"; point = c.point; return true; }
            if (c.warned && warned == null) warned = c;
        }
        if (warned == null) return false;
        text = $"{warned.firm} hit {warned.name} in {SecondsLeft(warned)}s · GUARD IT";
        point = warned.point;
        return true;
    }

    /// <summary>Protection money per minute from corners held right now (Home only), guard bonus included.</summary>
    public int IncomePerMinute
    {
        get
        {
            if (!built || !CityGameplay.HomeMode) return 0;
            int total = 0;
            foreach (var c in corners) if (c.ours) total += Income + (Guarded(c) ? GuardBonus : 0);
            return total;
        }
    }

    static int SecondsLeft(Corner corner) => Mathf.CeilToInt(Mathf.Max(0, corner.nextRetake - Time.time));
    static bool Guarded(Corner corner) => NearestCrew(corner.point, HoldRadius + 5f);

    bool Allowed
    {
        get
        {
            var d = GameManager.Data;
            if (d == null || GuidedCityTutorial.BlocksInput || GuidedCityTutorial.CombatSuppressed) return false;
            // The street war opens once the firm has a base (Home) — the first chapter teaches HQ first.
            if (!PlayerProgression.IsUnlocked(PlayerProgression.F.Patrol)) return false;   // progression: the street war opens at level 5
            return !CityGameplay.HomeMode || HomeTerritorySystem.Built(d, 0);
        }
    }

    void Build()
    {
        var city = CityGameplay.Instance;
        if (!city || city.Locations == null || city.Locations.Length <= 8) return;
        built = true;
        var data = GameManager.Data;
        string[] names = CityGameplay.HomeMode ? HomeNames : AwayNames(DestinationName(data));
        for (int i = 0; i < HomeSites.Length; i++)
        {
            var site = city.Locations[HomeSites[i]] + new Vector3(i % 2 == 0 ? 10f : -10f, 0, 8f);
            var point = CityGameplay.ReachableApproach(city.Home, site);
            var corner = new Corner
            {
                name = NewCityHooligan.CornerName(i) ?? names[i],
                saveName = names[i],
                firm = PickFirm(i),
                point = point,
                size = CityGameplay.HomeMode ? 3 + (i == 2 ? 1 : 0) : 4 + (i == 2 ? 1 : 0),
                planned = CityGameplay.HomeMode ? 3 + (i == 2 ? 1 : 0) : 4 + (i == 2 ? 1 : 0),
                ours = data?.CityCapturedZones?.Contains(SaveKey(Mission, names[i])) == true,
                nextIncome = Time.time + IncomeEvery,
                nextRetake = Time.time + RetakeMin * .8f + i * 30f
            };
            var host = new GameObject("TURF · " + corner.name).transform;
            host.SetParent(transform);
            host.position = point;
            corner.marker = host;
            corner.label = ZoneLabelUtil.Create(host, "", 4.6f, 6f);
            var billboard = corner.label.GetComponent<ZoneLabelBillboard>();
            if (billboard) billboard.ForceWhite = false;
            MiniMapIconFactory.Register(host, MiniMapIconFactory.Kind.Turf, corner.name);
            corners.Add(corner);
        }
    }

    void Update()
    {
        if (Time.deltaTime <= 0) return;
        if (!built) { if (Allowed) Build(); return; }
        bool allowed = Allowed;
        for (int i = 0; i < corners.Count; i++) { UpdateLabel(corners[i], allowed); if (NewCityHooligan.Active) NewCityHooligan.ShowTurf(corners[i].point, corners[i].ours); }
        if (NewCityHooligan.Active && Time.time >= nextCrowd && (nextCrowd = Time.time + .25f) > 0)
            foreach (var c in corners)
            {   // WP9b: the rival crew on a corner reads as a WP12 crowd disc with a tension bar (closer crew = higher)
                int standing = c.Standing; Vector3 centre = c.point; int n = 0; Vector3 sum = Vector3.zero;
                foreach (var lad in c.lads) if (lad && lad.IsAlive && lad.gameObject.activeInHierarchy) { sum += lad.transform.position; n++; }
                if (n > 0) centre = sum / n;
                var crew = NearestCrew(centre, 40f);
                float tension = crew ? 1f - CityBusinessSystem.HorizontalDistance(crew.transform.position, centre) / 40f : .12f;
                NewCityHooligan.ShowCrowd(c, allowed && standing > 0 && !c.ours, centre, c.firm + " · " + c.name, standing, true, tension);
            }
        if (!allowed || Time.time < nextTick) return;
        nextTick = Time.time + .5f;
        for (int i = 0; i < corners.Count; i++)
        {
            var corner = corners[i];
            if (corner.ours) TickOwned(corner);
            else TickRival(corner);
        }
    }

    // ── Rival corner: attack, clear, stand on it ─────────────────────────
    void TickRival(Corner corner)
    {
        bool matchday = StadiumMatchdayActivity.IsMatchdayActive;
        bool crewClose = NearestCrew(corner.point, ActivateRadius);
        bool watched = CityActivityStreaming.InView(corner.point, .15f);
        if (corner.lads.Count == 0 && !corner.cleared)
        {
            // Holders appear when the firm comes looking (or the camera does). On Matchday they are at the match.
            if (!matchday && (crewClose || watched)) SpawnHolders(corner);
        }
        else if (corner.lads.Count > 0 && !corner.cleared)
        {
            if (crewClose || watched || AnyHostile(corner)) corner.idleSince = Time.time;
            else if (Time.time - corner.idleSince > 25f || matchday) { DespawnLads(corner); return; }
            Engage(corner);
            if (corner.Standing <= Mathf.FloorToInt(corner.size * .4f))
            {
                corner.cleared = true;
                corner.idleSince = Time.time;
                Withdraw(corner);
                News($"{RivalVoice.Crew(corner.firm)} RAN FROM {corner.name} · stand a member on it to take the corner.");
            }
        }
        if (!corner.cleared) return;
        // Walk away from a cleared corner and its crew regroups there.
        if (crewClose) corner.idleSince = Time.time;
        else if (Time.time - corner.idleSince > 40f) { corner.cleared = false; corner.capture = 0; return; }
        // Taking the corner: a member stands on it with no rival in the way.
        bool held = NearestCrew(corner.point, HoldRadius) && !RivalWithin(corner, HoldRadius + 2f);
        corner.capture = held ? corner.capture + .5f : Mathf.Max(0, corner.capture - .25f);
        if (corner.capture >= CaptureSeconds) Capture(corner);
    }

    void Capture(Corner corner)
    {
        var d = GameManager.Data;
        DespawnLads(corner);
        corner.ours = true;
        corner.cleared = false;
        corner.capture = 0;
        corner.nextIncome = Time.time + IncomeEvery;
        corner.nextRetake = Time.time + Random.Range(RetakeMin, RetakeMax);
        d.CityCapturedZones ??= new List<string>();
        string key = SaveKey(Mission, corner.saveName ?? corner.name);
        if (!d.CityCapturedZones.Contains(key)) d.CityCapturedZones.Add(key);
        CampaignMissions.RecordTerritory(d, corner.name);
        int cash = CityGameplay.HomeMode ? HomeCaptureCash : AwayCaptureCash;
        d.Money += cash;
        d.Reputation += CaptureReputation;
        News(CityGameplay.HomeMode
            ? $"{corner.name} IS YOURS · +£{cash} now, +£{Income}/min while you hold it. {RivalVoice.Taunt(corner.firm, corners.IndexOf(corner))}"
            : $"{corner.name} TAKEN · +£{cash}. {RivalVoice.Crew(corner.firm)} are losing their own ground.");
        AgentSelectionManager.CreateCommandMarker(corner.point, LandscapeUI.Green, "CORNER TAKEN");
        GameFeedback.Emit(GameFeedbackEvent.TaskComplete, corner.point);
        CheckDistrict(d);
        GameManager.Save();
        CityGameplay.Instance?.CheckCampaignCompletion(false);
    }

    /// <summary>All three Home corners at once: the district is yours. Paid once per save.</summary>
    void CheckDistrict(PlayerData d)
    {
        if (!CityGameplay.HomeMode || d == null || HeldCorners() < corners.Count) return;
        if (CampaignMissions.ActionCount(d, Mission, "district") > 0) return;
        CampaignMissions.RecordAction(d, "district", "home");
        d.Money += DistrictCash;
        d.Reputation += DistrictReputation;
        News($"THE DISTRICT IS YOURS · all three corners held. +£{DistrictCash}, +{DistrictReputation} reputation. Bigger crews will come for them.");
    }

    int HeldCorners()
    {
        int n = 0;
        foreach (var c in corners) if (c.ours) n++;
        return n;
    }

    // ── Our corner: income and rival retakes ─────────────────────────────
    void TickOwned(Corner corner)
    {
        var d = GameManager.Data;
        if (CityGameplay.HomeMode && Time.time >= corner.nextIncome)
        {
            corner.nextIncome = Time.time + IncomeEvery;
            int paid = Income + (Guarded(corner) ? GuardBonus : 0);
            d.Money += paid;
            AgentSelectionManager.CreateCommandMarker(corner.point, LandscapeUI.Green, "+£" + paid);
        }
        if (!CityGameplay.HomeMode) return;
        if (!corner.retaking)
        {
            // Retakes wait while Matchday runs: the raids are the pressure then.
            if (StadiumMatchdayActivity.IsMatchdayActive) { corner.warned = false; return; }
            if (!corner.warned) { if (Time.time >= corner.nextRetake - WarnSeconds) Warn(corner); }
            else if (Time.time >= corner.nextRetake) LaunchRetake(corner);
            return;
        }
        Engage(corner);
        int standing = corner.Standing;
        if (standing <= Mathf.FloorToInt(corner.size * .4f))
        {
            EndRetake(corner);
            d.Money += RetakeBeatenCash;
            News($"{RivalVoice.Crew(corner.firm)} BEATEN AT {corner.name} · the corner stays yours. +£{RetakeBeatenCash}");
            GameFeedback.Emit(GameFeedbackEvent.TaskComplete, corner.point);
            GameManager.Save();
            return;
        }
        if (Time.time - corner.retakeAt > RetakeTimeout) { DespawnLads(corner); corner.retaking = false; corner.nextRetake = Time.time + RetakeMin; return; }
        bool defended = NearestCrew(corner.point, HoldRadius + 5f);
        bool arrived = RivalWithin(corner, HoldRadius + 3f);
        if (arrived && !defended)
        {
            corner.occupied += .5f;
            if (corner.occupied >= OccupySeconds) Lose(corner);
        }
        else corner.occupied = Mathf.Max(0, corner.occupied - .5f);
    }

    /// <summary>Word on the street: who is coming and where, a full warning ahead, so the player can move people.</summary>
    void Warn(Corner corner)
    {
        corner.warned = true;
        corner.nextRetake = Mathf.Max(corner.nextRetake, Time.time + WarnSeconds);
        corner.firm = PickFirm(corners.IndexOf(corner) + 1);
        string advice = Guarded(corner) ? "Your guard is there; send more if they are short." : "Put a member on GUARD there.";
        News($"WORD ON THE STREET · {RivalVoice.Crew(corner.firm)} want {corner.name} back · {Mathf.RoundToInt(WarnSeconds)}s. {advice}");
        GameFeedback.Emit(GameFeedbackEvent.Warning, corner.point);
    }

    void LaunchRetake(Corner corner)
    {
        var start = SpawnPoint(corner.point, 55f);
        corner.lads.Clear();
        corner.lives.Clear();
        corner.warned = false;
        // The more of the district you hold, the harder they push back.
        corner.size = HeldCorners() >= 3 ? 4 : 3;
        for (int i = 0; i < corner.size; i++)
        {
            var lad = Spawn(start + new Vector3((i % 3 - 1) * 1.4f, 0, 0), corner);
            if (!lad) continue;
            lad.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
            if (!lad.TryBeginEscort(corner.point + new Vector3((i - 1) * 1.6f, 0, 0), true)) lad.TryBeginEscort(corner.point, true);
        }
        if (corner.lads.Count == 0) { corner.nextRetake = Time.time + 30f; return; }
        corner.size = corner.lads.Count;
        corner.retaking = true;
        corner.retakeAt = Time.time;
        corner.occupied = 0;
        News($"{corner.firm} ({corner.size}) ARE AT {corner.name} · fight them off or lose the corner.");
        GameFeedback.Emit(GameFeedbackEvent.Warning, corner.point);
    }

    void EndRetake(Corner corner)
    {
        corner.retaking = false;
        corner.occupied = 0;
        corner.nextRetake = Time.time + Random.Range(RetakeMin, RetakeMax);
        Withdraw(corner);
    }

    void Lose(Corner corner)
    {
        var d = GameManager.Data;
        corner.ours = false;
        corner.retaking = false;
        corner.warned = false;
        corner.cleared = false;
        corner.occupied = 0;
        d.CityCapturedZones?.Remove(SaveKey(Mission, corner.saveName ?? corner.name));
        d.Reputation = Mathf.Max(0, d.Reputation - 2);
        // The retake crew now holds the corner: the player has to take it back.
        corner.idleSince = Time.time;
        foreach (var lad in corner.lads) if (lad && lad.IsAlive) { lad.EndEscort(); lad.HoldFire(true); }
        News($"{corner.name} LOST to {RivalVoice.Crew(corner.firm)} · no income until you take it back. -2 reputation.");
        GameFeedback.Emit(GameFeedbackEvent.TaskFailed, corner.point);
        GameManager.Save();
    }

    // ── Shared helpers ───────────────────────────────────────────────────
    void SpawnHolders(Corner corner)
    {
        corner.lads.Clear();
        corner.lives.Clear();
        // Away: the same scaling and cap as the ambush (never more than half the standing travellers, never below 2), so a small crew is not
        // buried by three full corners on the walk; they only turn hostile when the crew comes within EngageRadius of a holder.
        if (!CityGameplay.HomeMode) corner.size = AwayMatchdayDirector.Scaled(corner.planned > 0 ? corner.planned : corner.size, .5f, AwayMatchdayDirector.StandingTravellers());
        for (int i = 0; i < corner.size; i++)
        {
            float angle = i * Mathf.PI * 2f / corner.size;
            var spot = corner.point + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 2.2f;
            if (NavMesh.SamplePosition(spot, out var hit, 3f, NavMesh.AllAreas)) spot = hit.position;
            var lad = Spawn(spot, corner);
            if (lad) lad.HoldFire(true);
        }
        corner.idleSince = Time.time;
    }

    EnemyController Spawn(Vector3 position, Corner corner)
    {
        var battle = BattleManager.instance;
        if (!battle) return null;
        float hp = CityGameplay.HomeMode ? 70f : 80f, damage = CityGameplay.HomeMode ? 5.5f : 6.5f;
        if (!CityGameplay.HomeMode) { float k = AwayMatchdayDirector.Aggression(AwayMatchdayDirector.StandingTravellers()); hp *= k; damage *= k; }   // same hp / damage scaling as the ambush
        var lad = battle.SpawnMatchdayFighter(position, corner.firm, RivalColour, hp, damage, MatchdayUnitRole.RivalSupporter, corner.firm + " · " + corner.name, true, true);
        if (!lad) return null;
        corner.lads.Add(lad);
        corner.lives.Add(lad.LifeRevision);
        return lad;
    }

    void Engage(Corner corner)
    {
        for (int i = 0; i < corner.lads.Count; i++)
        {
            var lad = corner.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != corner.lives[i] || lad.isHostile) continue;
            var crew = NearestCrew(lad.transform.position, EngageRadius);
            if (!crew || PoliceIntervention.BlocksCombat(crew, lad)) continue;
            lad.EndEscort();
            lad.HoldFire(false);
            var legs = lad.GetComponent<NavMeshAgent>();
            if (legs && legs.enabled && legs.isOnNavMesh) legs.isStopped = false;
            lad.isHostile = true;
            lad.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
            lad.AlertToTarget(crew);
        }
    }

    static bool AnyHostile(Corner corner)
    {
        foreach (var lad in corner.lads) if (lad && lad.IsAlive && lad.isHostile) return true;
        return false;
    }

    static bool RivalWithin(Corner corner, float radius)
    {
        for (int i = 0; i < corner.lads.Count; i++)
        {
            var lad = corner.lads[i];
            if (lad && lad.IsAlive && lad.LifeRevision == corner.lives[i] &&
                CityBusinessSystem.HorizontalDistance(lad.transform.position, corner.point) < radius) return true;
        }
        return false;
    }

    void Withdraw(Corner corner)
    {
        var away = SpawnPoint(corner.point, 45f);
        for (int i = 0; i < corner.lads.Count; i++)
        {
            var lad = corner.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != corner.lives[i]) continue;
            lad.StandDown();
            lad.TryBeginEscort(away, true);
            lad.Anim?.Flee();   // 23 Dec: a beaten corner crew visibly runs (MX_Run_LookBack), like the raid and away routs
        }
        StartCoroutine(DespawnLater(corner, new List<EnemyController>(corner.lads), new List<int>(corner.lives)));
        corner.lads.Clear();
        corner.lives.Clear();
    }

    System.Collections.IEnumerator DespawnLater(Corner corner, List<EnemyController> lads, List<int> lives)
    {
        yield return new WaitForSeconds(14f);
        for (int i = 0; i < lads.Count; i++)
            if (lads[i] && lads[i].LifeRevision == lives[i]) BattleManager.instance?.DespawnMatchdayFighter(lads[i]);
    }

    static void DespawnLads(Corner corner)
    {
        for (int i = 0; i < corner.lads.Count; i++)
            if (corner.lads[i] && corner.lads[i].LifeRevision == corner.lives[i]) BattleManager.instance?.DespawnMatchdayFighter(corner.lads[i]);
        corner.lads.Clear();
        corner.lives.Clear();
    }

    void UpdateLabel(Corner corner, bool allowed)
    {
        if (!corner.label) return;
        string text;
        if (!allowed) text = "";
        else if (corner.ours)
            text = corner.retaking ? $"{corner.name} UNDER ATTACK\n{corner.firm} ({corner.Standing}) · SEND CREW" :
                corner.warned ? $"{corner.name} · {corner.firm} COMING\n{SecondsLeft(corner)}s · GUARD IT" :
                !CityGameplay.HomeMode ? $"TAKEN · {corner.name}" :
                Guarded(corner) ? $"YOUR CORNER · {corner.name}\nGUARDED · +£{Income + GuardBonus}/min" :
                $"YOUR CORNER · {corner.name}\n+£{Income}/min · guard it +£{GuardBonus}";
        else if (corner.cleared)
            text = $"TAKE {corner.name}\n{Mathf.RoundToInt(corner.capture / CaptureSeconds * 100)}% · STAND ON IT";
        else
            text = NewCityHooligan.Active && corner.Standing > 0 ? "" :   // new city: the WP12 crowd label carries crew, corner and tension
                   NewCityHooligan.Active ? $"RIVAL CORNER · {corner.name}" + (CityGameplay.HomeMode ? $"\n+£{Income}/min" : "") :   // new city: the crowd label names the crew
                   $"RIVAL CORNER · {corner.name}\n{corner.firm}" + (corner.lads.Count > 0 ? $" ({corner.Standing})" : "") +
                   (CityGameplay.HomeMode ? $" · +£{Income}/min" : "");
        if (corner.label.text != text) corner.label.text = text;
        corner.label.color = corner.ours ? (corner.retaking || corner.warned ? new Color(1f, .45f, .2f) : new Color(.35f, 1f, .45f)) : new Color(1f, .35f, .25f);
        corner.label.gameObject.SetActive(text.Length > 0);
    }

    static AgentController NearestCrew(Vector3 point, float radius)
    {
        if (!BattleManager.instance) return null;
        AgentController best = null;
        float bestDistance = radius;
        foreach (var crew in BattleManager.instance.PlayerAgents)
        {
            if (!crew || !crew.IsAlive || crew.IsActivityLocked || !crew.gameObject.activeInHierarchy || PoliceIntervention.HoldsCrew(crew)) continue;
            float d = CityBusinessSystem.HorizontalDistance(crew.transform.position, point);
            if (d <= bestDistance) { bestDistance = d; best = crew; }
        }
        return best;
    }

    static Vector3 SpawnPoint(Vector3 target, float distance)
    {
        var path = new NavMeshPath();
        float start = Random.Range(0f, 360f);
        for (int ring = 0; ring < 8; ring++)
        {
            var dir = Quaternion.Euler(0, start + ring * 45f, 0) * Vector3.forward;
            if (NavMesh.SamplePosition(target + dir * distance, out var hit, 12f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(hit.position, target, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                return hit.position;
        }
        return NavMesh.SamplePosition(target + Vector3.forward * 25f, out var near, 15f, NavMesh.AllAreas) ? near.position : target;
    }

    static string PickFirm(int index)
    {
        var names = new List<string>();
        foreach (var area in FindObjectsByType<GangArea>(FindObjectsSortMode.None))
            if (area && !string.IsNullOrEmpty(area.GangName) && !RivalSettlement.IsSettled(area.GangName)) names.Add(area.GangName.ToUpperInvariant());
        if (names.Count == 0) return "THE DOCKERS";
        names.Sort();
        return names[index % names.Count];
    }

    static void News(string message) => CityGameplay.Instance?.PostEvent(message);
}
