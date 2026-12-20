using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shop screen with three tabs: DAILY (7-day free reward calendar), PACKS (Unity IAP products) and UPGRADES
/// (spend cash on existing crew upgrades and squad care). Builds its uGUI at runtime with LandscapeUI, so the scene
/// only needs a canvas and this component. All spending/granting goes through EconomyService.
/// </summary>
public sealed class ShopController : MonoBehaviour
{
    enum Tab { Daily, Packs, Upgrades }
    Tab tab = Tab.Daily;
    RectTransform root, content;
    TextMeshProUGUI cashLabel, gemLabel, supplyLabel, intelLabel, statusLabel, dailyTimer;
    Button claimButton;
    readonly System.Collections.Generic.List<Button> tabButtons = new System.Collections.Generic.List<Button>();   // WP14 step 4: kit tabs
    float nextTick;

    void OnEnable() { EconomyService.Changed += OnEconomy; IapService.StatusChanged += SetStatus; }
    void OnDisable() { EconomyService.Changed -= OnEconomy; IapService.StatusChanged -= SetStatus; }

    void Start()
    {
        var canvas = GetComponentInParent<Canvas>();
        root = (RectTransform)(canvas ? canvas.transform : transform);
        Build();
        DailyRewardService.Observe();
        IapService.Instance.Initialize();
        Show(Tab.Daily);
    }

    void OnEconomy(Currency c, int delta, int balance, string reason) { UpdateWallet(); }

    void SetStatus(string s) { if (statusLabel) statusLabel.text = s; }

    void Build()
    {
        var holder = HooliganManager.UIKit.ResponsiveLayout.FindOrCreateFrame(root);   // WP14 req 7: SafeArea > Frame, edge-anchored below
        foreach (var old in new[] { "Card", "Title", "Wallet", "TabDAILY", "TabPACKS", "TabUPGRADES", "Content", "Status" }) { var o = holder.Find(old); if (o) DestroyNow(o.gameObject); }
        var oldVignette = root.Find("KitVignette"); if (oldVignette) DestroyNow(oldVignette.gameObject);
        tabButtons.Clear();
        var cardImage = LandscapeUI.Panel("Card", holder, 40, 28, 1520, 844); UiKitSkin_Panel(cardImage, true);
        HooliganManager.UIKit.UiKitSkin.Vignette(root.transform);
        LandscapeUI.Text("Title", holder, "SHOP", 180, 40, 400, 56, 44, LandscapeUI.White, true);
        var wallet = LandscapeUI.Rect("Wallet", holder, 780, 40, 740, 52);   // kit currency bar: cash, gems, supplies, intel with live EconomyService values
        wallet.gameObject.AddComponent<HooliganManager.UIKit.CurrencyBar>();
        string[] names = { "DAILY", "PACKS", "UPGRADES" };
        for (int i = 0; i < 3; i++)
        {
            var t = (Tab)i;
            var b = LandscapeUI.Button("Tab" + names[i], holder, names[i], 70 + i * 250, 110, 236, 56, "dark");
            b.onClick.AddListener(() => Show(t)); tabButtons.Add(b);
        }
        content = LandscapeUI.Rect("Content", holder, 70, 186, 1460, 620);
        statusLabel = LandscapeUI.Text("Status", holder, "", 70, 818, 1460, 40, 20, LandscapeUI.Muted);
        // Edge anchoring: card stretches, title and tabs stick left, the wallet sticks right, content and status stay centred.
        foreach (var n in new[] { "Title" }) HooliganManager.UIKit.ResponsiveLayout.AnchorChild(holder.Find(n) as RectTransform, null, 0f);
        HooliganManager.UIKit.ResponsiveLayout.AnchorChild(wallet, null, 1f);
        foreach (var n in new[] { "TabDAILY", "TabPACKS", "TabUPGRADES" }) HooliganManager.UIKit.ResponsiveLayout.AnchorChild(holder.Find(n) as RectTransform, null, 0f);
        // ONE frame: the card stretches to the safe frame on both axes (no fixed-height box in a taller frame); content fills the card height
        Stretch(cardImage.rectTransform, 40, 28, 40, 28);
        Stretch(content, 70, 186, 70, 70);   // full frame width and height between tabs and status; rows are centred with Ox
        HooliganManager.UIKit.ResponsiveLayout.AnchorChild(statusLabel.rectTransform);
        var backButton = holder.Find("BackButton"); if (backButton) backButton.SetAsLastSibling();   // built by ShopSceneBuilder; stays on top of the card
        UpdateWallet();
    }

    static void DestroyNow(GameObject go) { DestroyImmediate(go); }   // immediate: a deferred Destroy would leave the old "Card" findable by name for the rest of the frame

    /// <summary>Stretch to the frame with fixed margins (left, top, right, bottom in 1600x900 units); keepWidth: centred 1460 wide column, full height.</summary>
    static void Stretch(RectTransform rt, float l, float t, float r, float b, bool column = false)
    {
        if (!rt) return;
        rt.pivot = new Vector2(0, 1);
        if (column) { rt.anchorMin = new Vector2(.5f, 0); rt.anchorMax = new Vector2(.5f, 1); rt.sizeDelta = new Vector2(1460, -(t + b)); rt.anchoredPosition = new Vector2(-730, -t); }
        else { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t); }
        if (!rt.GetComponent<HooliganManager.UIKit.EdgeAnchored>()) rt.gameObject.AddComponent<HooliganManager.UIKit.EdgeAnchored>();
    }

    /// <summary>Spare height on tall frames (4:3): frame height minus the 186 top and 70 bottom margins, over the 620 design height.</summary>
    float ContentExtra { get { var fr = content ? content.parent as RectTransform : null; float h = fr && fr.rect.height > 1 ? fr.rect.height - 256f : 620f; return Mathf.Max(0f, h - 620f); } }
    /// <summary>Left offset that centres the 1460-wide design column in the real content width.</summary>
    float Ox { get { var fr = content ? content.parent as RectTransform : null; float w = fr && fr.rect.width > 1 ? fr.rect.width - 140f : 1460f; return Mathf.Max(0f, (w - 1460f) / 2f); } }

    void UpdateWallet()
    {
        if (cashLabel) cashLabel.text = "£" + EconomyService.Balance(Currency.Cash).ToString("N0");
        if (gemLabel) gemLabel.text = EconomyService.Balance(Currency.Gems).ToString("N0") + " GEMS";
        if (supplyLabel) supplyLabel.text = EconomyService.Balance(Currency.Supplies).ToString("N0") + " SUPPLIES";
        if (intelLabel) intelLabel.text = EconomyService.Balance(Currency.Intel).ToString("N0") + " INTEL";
    }

    void Show(Tab t)
    {
        for (int i = 0; i < tabButtons.Count; i++) if (tabButtons[i]) HooliganManager.UIKit.UiKitSkin.Tab(tabButtons[i], i == (int)t);
        tab = t; LandscapeUI.Clear(content); claimButton = null; dailyTimer = null; UpdateWallet();
        if (!EconomyService.Ready) { LandscapeUI.Text("NoSave", content, "No save is loaded. Start or continue a campaign from the main menu first.", 0, 40, 1460, 60, 28, LandscapeUI.Muted); return; }
        switch (t) { case Tab.Daily: BuildDaily(); break; case Tab.Packs: BuildPacks(); break; default: BuildUpgrades(); break; }
    }

    static string RewardText(DailyReward r) =>
        r.currency == Currency.Cash ? "£" + r.amount.ToString("N0") : r.amount + " " + r.currency.ToString().ToUpperInvariant();

    // ── DAILY ────────────────────────────────────────────────────────────
    void BuildDaily()
    {
        DailyRewardService.Observe();
        var table = DailyRewardTable.Load();
        int streak = DailyRewardService.VisibleStreak();
        var status = DailyRewardService.Status(out long wait, out int next);
        LandscapeUI.Text("Hint", content, "Claim once every 24 hours. Miss 48 hours and the streak starts over.", Ox, 0, 1460, 36, 22, LandscapeUI.Muted);
        float extra = ContentExtra, ox = Ox, rowX = ox + (1460f - 1444f) / 2f, cellH = 250 + extra * .55f, cellY = 60 + extra * .1f, claimY = cellY + cellH + 40 + extra * .25f;
        for (int i = 0; i < 7; i++)
        {
            bool claimed = i < next;
            bool isNext = i == next;
            var cell = LandscapeUI.Panel("Day" + (i + 1), content, rowX + i * 208, cellY, 196, cellH);
            UiKitSkin_Panel(cell, isNext); if (claimed) cell.color = new Color(.6f, .65f, .7f, .75f);
            LandscapeUI.Text("Label", cell.transform, table.days[i].label, 8, 14, 180, 34, 26, isNext ? LandscapeUI.Green : LandscapeUI.White, true, TextAlignmentOptions.Center);
            LandscapeUI.Text("Reward", cell.transform, RewardText(table.days[i]), 8, cellH / 2f - 40f, 180, 70, 28, LandscapeUI.Gold, true, TextAlignmentOptions.Center);
            if (claimed) LandscapeUI.Text("Done", cell.transform, "CLAIMED", 8, cellH - 50f, 180, 30, 20, LandscapeUI.Muted, true, TextAlignmentOptions.Center);
        }
        claimButton = LandscapeUI.Button("Claim", content, "CLAIM", ox + 470, claimY, 520, 84, "green");
        HooliganManager.UIKit.UiKitSkin.Button(claimButton, HooliganManager.UIKit.UiKitTheme.ButtonRole.Primary); HooliganManager.UIKit.UiKitSkin.Shine(claimButton);
        claimButton.onClick.AddListener(() =>
        {
            if (DailyRewardService.TryClaim(out var r)) SetStatus("Claimed " + RewardText(r) + ".");
            else SetStatus("Not ready yet.");
            Show(Tab.Daily);
        });
        dailyTimer = LandscapeUI.Text("Timer", content, "", ox + 370, claimY + 100, 720, 44, 28, LandscapeUI.White, true, TextAlignmentOptions.Center);
        RefreshDailyButton();
    }

    void RefreshDailyButton()
    {
        if (!claimButton) return;
        var status = DailyRewardService.Status(out long wait, out _);
        claimButton.interactable = status == DailyStatus.Ready;
        if (dailyTimer)
            dailyTimer.text = status == DailyStatus.Ready ? "READY TO CLAIM"
                : status == DailyStatus.Waiting ? "NEXT REWARD IN " + DailyRewardService.Format(wait)
                : status == DailyStatus.ClockError ? "DEVICE CLOCK IS BEHIND. FIX THE TIME TO CLAIM." : "";
    }

    // ── PACKS ────────────────────────────────────────────────────────────
    void BuildPacks()
    {
        var iap = IapService.Instance;
        var list = iap.Catalog.products;
        int best = BestValueIndex(list);
        for (int i = 0; i < list.Count; i++)
        {
            var p = list[i];
            var row = LandscapeUI.Panel("Pack" + p.id, content, Ox, i * 98, 1460, 88); UiKitSkin_Panel(row, i == best);
            LandscapeUI.Text("Title", row.transform, p.title, 24, 10, 640, 36, 30, LandscapeUI.White, true);
            LandscapeUI.Text("Desc", row.transform, p.description, 24, 48, 800, 30, 20, LandscapeUI.Muted);
            bool owned = iap.Owned(p);
            var buy = LandscapeUI.Button("Buy", row.transform, owned ? "OWNED" : iap.PriceOf(p), 1100, 14, 330, 60, "green");
            buy.interactable = iap.CanBuy(p);
            bool hero = (i == best || p.removeAds) && !owned;
            HooliganManager.UIKit.UiKitSkin.Button(buy, hero ? HooliganManager.UIKit.UiKitTheme.ButtonRole.Primary : HooliganManager.UIKit.UiKitTheme.ButtonRole.Secondary);   // price pill
            if (i == best && !p.removeAds) AddBadge(row, "BEST VALUE");
            else if (p.removeAds && !owned) AddBadge(row, "NO ADS");
            string id = p.id;
            buy.onClick.AddListener(() => { iap.Buy(id); Show(Tab.Packs); });
            buy.gameObject.AddComponent<HooliganManager.UIKit.UiPressWobble>();
            if (hero) HooliganManager.UIKit.UiKitSkin.Shine(buy);   // shine on the best value and on Remove Ads
        }
        if (IapService.RestoreVisible)
        {
            var restore = LandscapeUI.Button("Restore", content, "RESTORE PURCHASES", Ox, list.Count * 98 + 6, 360, 56, "dark");
            HooliganManager.UIKit.UiKitSkin.Button(restore);
            restore.onClick.AddListener(() => iap.Restore());
        }
        SetStatus(iap.Status);
    }

    // ── UPGRADES ─────────────────────────────────────────────────────────
    void BuildUpgrades()
    {
        var d = GameManager.Data;
        var t = GameplayTuning.Current;
        var scroll = LandscapeUI.Scroll("UpgradeScroll", content, Ox, 0, 1460, 620 + ContentExtra);
        var list = scroll.content;
        // Squad-wide care
        var care = LandscapeUI.Rect("Care", list, 0, 0, 1440, 84); LandscapeUI.LayoutSize(care.gameObject, 1440, 84);
        UiKitSkin_Panel(LandscapeUI.Panel("Bg", care, 0, 0, 1440, 84));
        LandscapeUI.Text("T", care, "SQUAD HEALTH CARE", 20, 10, 520, 36, 28, LandscapeUI.White, true);
        LandscapeUI.Text("D", care, "Restores every injured or downed member.", 20, 48, 700, 28, 20, LandscapeUI.Muted);
        var heal = LandscapeUI.Button("Heal", care, "HEAL ALL  £" + t.healthPackageCost.ToString("N0"), 1040, 12, 380, 60, "green");
        heal.interactable = d.Money >= t.healthPackageCost && d.RecruitedAgents != null && d.RecruitedAgents.Any(a => a != null && a.CurrentHp < a.MaxHp);
        HooliganManager.UIKit.UiKitSkin.Button(heal, HooliganManager.UIKit.UiKitTheme.ButtonRole.Primary);
        heal.onClick.AddListener(() => { SetStatus(SquadCare.RecoverAll(t.healthPackageCost) ? "Squad healed." : "Healing unavailable."); Show(Tab.Upgrades); });

        var power = LandscapeUI.Rect("Power", list, 0, 0, 1440, 84); LandscapeUI.LayoutSize(power.gameObject, 1440, 84);
        UiKitSkin_Panel(LandscapeUI.Panel("Bg", power, 0, 0, 1440, 84));
        LandscapeUI.Text("T", power, "POWER COACHING", 20, 10, 520, 36, 28, LandscapeUI.White, true);
        LandscapeUI.Text("D", power, "Adds strength to the whole roster. " + d.PowerPackagesPurchased + " of " + t.maxPowerPackages + " used.", 20, 48, 900, 28, 20, LandscapeUI.Muted);
        var pb = LandscapeUI.Button("PowerBtn", power, "OPEN  £" + t.powerPackageCost.ToString("N0"), 1040, 12, 380, 60, "dark");
        pb.interactable = d.PowerPackagesPurchased < t.maxPowerPackages && d.Money >= t.powerPackageCost;
        HooliganManager.UIKit.UiKitSkin.Button(pb);
        pb.onClick.AddListener(() => { SetStatus(SquadCare.BuyPower() ? "Power coaching bought: +" + t.packageStrength + " strength for every member." : "Power coaching unavailable."); Show(Tab.Upgrades); });

        // Gem exchange (WP14 step 3): gems convert into the earned currencies
        var gems = LandscapeUI.Rect("GemExchange", list, 0, 0, 1440, 84); LandscapeUI.LayoutSize(gems.gameObject, 1440, 84);
        UiKitSkin_Panel(LandscapeUI.Panel("Bg", gems, 0, 0, 1440, 84));
        LandscapeUI.Text("T", gems, "GEM EXCHANGE", 20, 10, 360, 36, 28, LandscapeUI.Gold, true);
        LandscapeUI.Text("D", gems, "Turn gems into cash, supplies or intel.", 20, 48, 380, 28, 20, LandscapeUI.Muted);
        for (int i = 0; i < EconomyService.GemOffers.Length; i++)
        {
            var o = EconomyService.GemOffers[i];
            var gb = LandscapeUI.Button("Gem" + o.to, gems, o.gems + " GEMS → " + o.label, 420 + i * 340, 12, 326, 60, "dark");
            gb.interactable = EconomyService.CanAfford(Currency.Gems, o.gems);
            HooliganManager.UIKit.UiKitSkin.Button(gb);
            gb.onClick.AddListener(() => { SetStatus(EconomyService.Exchange(o) ? "Exchanged " + o.gems + " gems for " + o.label + "." : "Not enough gems."); Show(Tab.Upgrades); });
        }

        // Per-member rank upgrades (health, power, speed, stamina, intel)
        string[] stats = { "health", "power", "speed", "stamina", "intel" };
        string[] names = { "HEALTH", "POWER", "SPEED", "STAMINA", "INTEL" };
        foreach (var agent in d.RecruitedAgents.Where(a => a != null && a.IsAlive))
        {
            agent.EnsureManagementProfile();
            var row = LandscapeUI.Rect("Crew", list, 0, 0, 1440, 150); LandscapeUI.LayoutSize(row.gameObject, 1440, 150);
            UiKitSkin_Panel(LandscapeUI.Panel("Bg", row, 0, 0, 1440, 150));
            LandscapeUI.Text("Name", row, agent.AgentName.ToUpperInvariant() + "   LV " + agent.FightLevel, 20, 8, 700, 36, 26, LandscapeUI.White, true);
            LandscapeUI.Text("Sub", row, $"HP {Mathf.Max(0, agent.CurrentHp):0}/{agent.MaxHp:0}   POW {agent.Strength:0}   SPD {agent.Speed:0.0}", 700, 12, 700, 28, 20, LandscapeUI.Muted);
            int[] ranks = { agent.HealthRank, agent.PowerRank, agent.SpeedRank, agent.StaminaRank, agent.IntelRank };
            for (int i = 0; i < stats.Length; i++)
            {
                int cost = SquadCare.UpgradeCost(ranks[i]);
                string label = ranks[i] >= 8 ? names[i] + " MAX" : names[i] + "  £" + cost.ToString("N0");
                var b = LandscapeUI.Button(stats[i], row, label, 16 + i * 280, 60, 266, 74, "dark");
                b.interactable = ranks[i] < 8 && d.Money >= cost;
                HooliganManager.UIKit.UiKitSkin.Button(b);
                string stat = stats[i]; var who = agent;
                b.onClick.AddListener(() => { SquadCare.Upgrade(who, stat); Show(Tab.Upgrades); });
            }
        }
    }

    static void UiKitSkin_Panel(Image image, bool accent = false) => HooliganManager.UIKit.UiKitSkin.Panel(image, accent);

    /// <summary>Best value = the most gems (then cash) per pack that is not Remove Ads; -1 if none.</summary>
    static int BestValueIndex(System.Collections.Generic.List<IapProduct> list)
    {
        int best = -1; long score = -1;
        for (int i = 0; i < list.Count; i++) { var p = list[i]; if (p == null || p.removeAds) continue; long s = p.gems * 10L + p.cash; if (s > score) { score = s; best = i; } }
        return best;
    }

    static void AddBadge(Image row, string text)
    {
        var pill = LandscapeUI.Image("Badge", row.transform, 690, 12, 150, 30, null, Color.white); HooliganManager.UIKit.UiKitSkin.Badge(pill);
        var t = LandscapeUI.Text("BadgeText", pill.transform, text, 0, 0, 150, 30, 16, LandscapeUI.White, true, TextAlignmentOptions.Center); t.enableAutoSizing = true; t.fontSizeMin = 10;
    }

    void Update()
    {
        if (tab != Tab.Daily || Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + .5f;
        RefreshDailyButton();
    }
}
