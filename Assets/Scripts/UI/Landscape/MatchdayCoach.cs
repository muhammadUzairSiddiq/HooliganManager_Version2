using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Matchday guidance (client, Dec 2026: "give a proper guidance of matchday, what to do and how").
/// 1. A one-time briefing card when Matchday starts: the day's raid schedule, what wins, one plan button.
/// 2. The live Matchday strip names the next threat with its countdown and the crew it needs.
/// 3. SEND n: one tap puts the nearest free crew on GUARD where the raid will land.
/// It reads MatchdayRaidDirector; outcomes stay in the existing systems.
/// </summary>
public sealed class MatchdayCoach : MonoBehaviour
{
    public static MatchdayCoach Instance { get; private set; }
    RectTransform frame, strip, card, choice;
    TextMeshProUGUI choiceTitle, choiceBody;
    MatchdayRaidDirector.Raid choiceRaid;
    TextMeshProUGUI headline, sendLabel, cardBody;
    Button send, cardPlan;
    TextMeshProUGUI cardPlanLabel;
    float next, cardShownAt;
    int briefedDay = -1;
    const float GuardSize = 18f;

    /// <summary>True while the coach writes the strip headline (ModernCityHud leaves it alone).</summary>
    public bool OwnsHeadline { get; private set; }
    public bool BriefingVisible => card && card.gameObject.activeSelf;
    public bool ChoiceVisible => choice && choice.gameObject.activeSelf;
    public string ChoiceText => ChoiceVisible && choiceBody ? choiceTitle.text + " | " + choiceBody.text : "";
    public string Headline => headline ? headline.text : "";
    public string SendCaption => send && send.gameObject.activeSelf && sendLabel ? sendLabel.text : "";

    public static void Ensure(ModernCityHud hud, RectTransform root)
    {
        var coach = hud.GetComponent<MatchdayCoach>() ?? hud.gameObject.AddComponent<MatchdayCoach>();
        coach.frame = root;
        coach.Build();
    }

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Build()
    {
        strip = (RectTransform)frame.Find("LiveMatchday");
        if (!strip || send) return;
        headline = strip.Find("Headline")?.GetComponent<TextMeshProUGUI>();
        var view = strip.Find("View")?.GetComponent<Button>();
        // Wider strip: threat line | SEND n | VIEW.
        strip.sizeDelta = new Vector2(860, strip.sizeDelta.y);
        if (headline) { headline.rectTransform.sizeDelta = new Vector2(530, headline.rectTransform.sizeDelta.y); headline.richText = true; }
        send = LandscapeUI.Button("Send", strip, "SEND", 552, 4, 170, 40, "dark");
        send.onClick.AddListener(() => { AgentSelectionManager.ConsumeUiPointer(); SendToNextThreat(); });
        sendLabel = send.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
        var sendImage = send.GetComponent<Image>();
        if (sendImage) sendImage.color = new Color(.16f, .55f, .24f, 1f);
        // VIEW keeps its job (opens the current guard opportunity, e.g. GUARD HERE); SEND covers raids.
        if (view) LandscapeUI.Place((RectTransform)view.transform, 730, 4, 120, 40);
        send.gameObject.SetActive(false);
        BuildCard();
    }

    void BuildCard()
    {
        float w = 820, h = 352;
        float x = Mathf.Max(20, (frame.rect.width - w) * .5f);
        card = LandscapeUI.Panel("MatchdayBriefing", frame, x, 150, w, h, true).rectTransform;
        LandscapeUI.Text("Title", card, "MATCHDAY · DEFEND YOUR GROUND", 24, 14, w - 48, 40, 30, LandscapeUI.Gold, true);
        LandscapeUI.Text("Why", card,
            "Rival firms will raid you today. Put crew on <b>GUARD</b> where a raid lands <b>before</b> it arrives. " +
            "Each raid beaten: <b>+£150 · +2 rep · +3 morale</b>. A lost raid costs cash or morale.", 24, 58, w - 48, 62, 19, LandscapeUI.White);
        cardBody = LandscapeUI.Text("Plan", card, "", 24, 124, w - 48, 104, 20, LandscapeUI.White);
        cardBody.richText = true;
        LandscapeUI.Text("Also", card,
            "Also: <b>PATROL</b> near police barriers so rivals can't break them · <b>GUARD</b> the stadium approach when it opens (fans safe).",
            24, 232, w - 48, 50, 17, LandscapeUI.Muted);
        cardPlan = LandscapeUI.Button("PlanHq", card, "SEND CREW TO HQ", 24, 290, 400, 50, "dark");
        cardPlanLabel = cardPlan.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
        var planImage = cardPlan.GetComponent<Image>();
        if (planImage) planImage.color = new Color(.16f, .55f, .24f, 1f);
        cardPlan.onClick.AddListener(() => { AgentSelectionManager.ConsumeUiPointer(); SendToNextThreat(); DismissCard(); });
        var mine = LandscapeUI.Button("Command", card, "I'LL COMMAND", w - 304, 290, 280, 50, "dark");
        mine.onClick.AddListener(() => { AgentSelectionManager.ConsumeUiPointer(); DismissCard(); });
        card.gameObject.SetActive(false);
        BuildChoice();
    }

    /// <summary>After a beaten raid: CHASE the runners or HOLD the post. A real choice, so a small card; the city keeps running.</summary>
    void BuildChoice()
    {
        float w = 720, h = 214;
        float x = Mathf.Max(20, (frame.rect.width - w) * .5f);
        choice = LandscapeUI.Panel("RaidChoice", frame, x, 150, w, h, true).rectTransform;
        choiceTitle = LandscapeUI.Text("Title", choice, "", 24, 12, w - 48, 38, 26, LandscapeUI.Gold, true);
        choiceBody = LandscapeUI.Text("Body", choice, "", 24, 52, w - 48, 92, 18, LandscapeUI.White);
        choiceBody.richText = true;
        var chase = LandscapeUI.Button("Chase", choice, "CHASE THEM", 24, 150, 320, 50, "dark");
        var chaseImage = chase.GetComponent<Image>();
        if (chaseImage) chaseImage.color = new Color(.62f, .2f, .16f, 1f);
        chase.onClick.AddListener(() => { AgentSelectionManager.ConsumeUiPointer(); PickChase(); });
        var hold = LandscapeUI.Button("Hold", choice, "HOLD THE LINE", w - 344, 150, 320, 50, "dark");
        var holdImage = hold.GetComponent<Image>();
        if (holdImage) holdImage.color = new Color(.16f, .55f, .24f, 1f);
        hold.onClick.AddListener(() => { AgentSelectionManager.ConsumeUiPointer(); PickHold(); });
        choice.gameObject.SetActive(false);
    }

    public void PickChase() { var raids = MatchdayRaidDirector.Instance; if (raids && choiceRaid != null) raids.ChooseChase(choiceRaid); HideChoice(); }
    public void PickHold() { var raids = MatchdayRaidDirector.Instance; if (raids && choiceRaid != null) raids.ChooseHold(choiceRaid); HideChoice(); }
    void HideChoice() { choiceRaid = null; if (choice) choice.gameObject.SetActive(false); }

    void UpdateChoice(MatchdayRaidDirector raids)
    {
        var pending = raids ? raids.PendingChoice : null;
        if (pending == null || BriefingVisible) { if (ChoiceVisible) HideChoice(); return; }
        choiceRaid = pending;
        float left = Mathf.Max(0, MatchdayRaidDirector.ChoiceSeconds - (Time.time - pending.phaseAt));
        string next = raids.TryNextThreat(out var t) && !t.live ? $" Next raid: <b>{t.Where}</b> in {Mathf.FloorToInt(t.seconds) / 60}:{Mathf.FloorToInt(t.seconds) % 60:00}." : "";
        choiceTitle.text = $"RAID BEATEN · {pending.firm} ARE RUNNING";
        choiceBody.text = $"<b>CHASE</b>: +£{MatchdayRaidDirector.ChaseCashPerLad} and +1 rep for every runner caught, but your <b>{pending.TargetName}</b> is left empty and crew can get hurt.{next}\n" +
                          $"<b>HOLD</b>: stay on guard, +{MatchdayRaidDirector.HoldMorale} morale. Holds by itself in {Mathf.CeilToInt(left)}s.";
        if (!ChoiceVisible) choice.gameObject.SetActive(true);
    }

    void HideCard() { if (card) card.gameObject.SetActive(false); }
    void DismissCard() { HideCard(); briefedDay = GameManager.Data?.MatchDay ?? 0; }

    void Update()
    {
        if (Time.unscaledTime < next || !strip) return;
        next = Time.unscaledTime + .2f;
        var stadium = StadiumMatchdayActivity.Instance;
        var raids = MatchdayRaidDirector.Instance;
        bool live = CityGameplay.HomeMode && stadium && stadium.HasStarted && !stadium.IsAftermath &&
                    stadium.StreetOperations && stadium.StreetOperations.Automatic && !GuidedCityTutorial.BlocksInput;
        OwnsHeadline = false;
        if (!live) { if (send) send.gameObject.SetActive(false); HideCard(); HideChoice(); return; }
        UpdateChoice(raids);
        MatchdayRaidDirector.Threat threat = default;
        bool hasThreat = raids && raids.TryNextThreat(out threat);

        // Briefing once per Matchday, before the first raid sets off. If a tutorial step holds the
        // screen it waits and shows afterwards (it is only marked done once the player saw it).
        int day = GameManager.Data?.MatchDay ?? 0;
        bool firstRaidPending = hasThreat && !threat.live && raids.Raids.Count == 0;
        if (briefedDay != day && firstRaidPending && !BriefingVisible)
        {
            cardBody.text = raids.BriefingLines();
            int crew = FreeCrewCount();
            if (cardPlanLabel) cardPlanLabel.text = $"SEND {Mathf.Min(threat.needed, Mathf.Max(1, crew))} TO GUARD {threat.Where}";
            card.gameObject.SetActive(true);
            cardShownAt = Time.unscaledTime;
        }
        // The card steps aside when the first raid sets off or after 25 s.
        if (BriefingVisible && (!firstRaidPending || Time.unscaledTime - cardShownAt > 25f)) DismissCard();

        if (!hasThreat || !headline) { send.gameObject.SetActive(false); return; }
        OwnsHeadline = true;
        int already = CrewGuarding(threat.point);
        bool covered = already >= threat.needed;
        string tally = raids.Raids.Count > 0 && raids.Tally.Length > 0 && !raids.Tally.EndsWith("/0") ? " · " + raids.Tally : "";
        string when = threat.live ? (raids.Raids.Any(r => r.Active && r.phase == MatchdayRaidDirector.Phase.Occupying && r.point == threat.point) ? "TAKING IT NOW" : "INCOMING")
                                  : $"in {Mathf.FloorToInt(threat.seconds) / 60}:{Mathf.FloorToInt(threat.seconds) % 60:00}";
        headline.text = covered
            ? $"MATCHDAY · {threat.Where} COVERED ({already}) · raid {when}{tally}"
            : $"MATCHDAY · RAID ON {threat.Where} {when} · {threat.size} {threat.firm} · need {threat.needed}{tally}";
        headline.color = threat.live && !covered ? new Color(1f, .42f, .32f) : LandscapeUI.Gold;
        send.gameObject.SetActive(true);
        send.interactable = !covered;
        if (sendLabel) sendLabel.text = covered ? "COVERED" : $"SEND {threat.needed - already}";
    }

    /// <summary>Guard the next threat with the crew it needs. Returns how many were sent.</summary>
    public static int SendToNextThreat()
    {
        var raids = MatchdayRaidDirector.Instance;
        if (!raids || !raids.TryNextThreat(out var threat)) return 0;
        int sent = SendCrew(threat.point, threat.needed - CrewGuarding(threat.point), threat.Where);
        if (threat.split && raids != null)
        {
            // Final push: the coach splits the crew across both targets.
            var second = raids.TargetPoint(threat.second);
            sent += SendCrew(second, threat.needed - CrewGuarding(second), MatchdayRaidDirector.Name(threat.second));
        }
        return sent;
    }

    public static int SendCrew(Vector3 point, int count, string place)
    {
        var battle = BattleManager.instance;
        if (!battle || count <= 0) return 0;
        var free = battle.PlayerAgents
            .Where(c => c && c.IsAlive && !c.IsActivityLocked && c.gameObject.activeInHierarchy && !PoliceIntervention.HoldsCrew(c) &&
                        !(c.CurrentOrder == AgentController.StandingOrder.Guard && CityBusinessSystem.HorizontalDistance(c.transform.position, point) < GuardSize))
            // Idle members first, then whoever is nearest; members guarding elsewhere are taken last.
            .OrderBy(c => c.CurrentOrder != AgentController.StandingOrder.None ? 1 : 0)
            .ThenBy(c => CityBusinessSystem.HorizontalDistance(c.transform.position, point))
            .Take(count).ToList();
        if (free.Count == 0) { CityGameplay.Instance?.PostEvent("No free crew to send · recruit more or pull someone off another job."); return 0; }
        var area = new Bounds(point, new Vector3(GuardSize, 5, GuardSize));
        var accepted = new List<AgentController>();
        for (int i = 0; i < free.Count; i++)
        {
            float angle = i * Mathf.PI * 2 / free.Count;
            var post = point + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * GuardSize * .28f;
            if (free[i].CommandGuard(area, post)) accepted.Add(free[i]);
        }
        if (accepted.Count == 0) { CityGameplay.Instance?.PostEvent($"Crew can't reach the {place} from here."); return 0; }
        RtsDutyBoundary.Create(area, accepted);
        var selection = AgentSelectionManager.instance;
        if (selection) { selection.DeselectAll(); foreach (var member in accepted) selection.Select(member); }
        if (RecoveryProgression.RecordOrder(GameManager.Data, "GUARD")) GameManager.Save();
        CityGameplay.Instance?.PostEvent($"SENT {accepted.Count} to guard your {place}.");
        CameraPanTouchOnly.Instance?.FocusOn(point);
        GameFeedback.Emit(GameFeedbackEvent.TaskComplete, point);
        return accepted.Count;
    }

    public static int CrewGuarding(Vector3 point)
    {
        var battle = BattleManager.instance;
        if (!battle) return 0;
        int n = 0;
        foreach (var c in battle.PlayerAgents)
            if (c && c.IsAlive && c.CurrentOrder == AgentController.StandingOrder.Guard &&
                CityBusinessSystem.HorizontalDistance(c.transform.position, point) < GuardSize) n++;
        return n;
    }

    static int FreeCrewCount()
    {
        var battle = BattleManager.instance;
        return battle ? battle.PlayerAgents.Count(c => c && c.IsAlive && !c.IsActivityLocked) : 0;
    }
}
