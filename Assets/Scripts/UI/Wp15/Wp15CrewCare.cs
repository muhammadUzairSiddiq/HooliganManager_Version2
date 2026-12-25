using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 25 Dec developer: the Crew page also looks after the lads. Recovery (heal one, heal all, field medic by ad), Power-ups (CrewBoosts:
    /// cash, ad or the gem pack) and Upgrades (SquadCare.Upgrade: permanent, cash or a free training by ad). Every price goes through the
    /// economy services, every ad through AdOfferService (daily caps, one grant per ad). Nothing here is only available by ad.
    /// </summary>
    public sealed partial class Wp15CrewScreen
    {
        AgentData picked;
        static readonly Color Good = Wp15Theme.Hex(0x22B862), GoodText = Wp15Theme.Hex(0x7CF0AE), Bad = Wp15Theme.Hex(0xFF9BA1);

        // ── shared pieces ────────────────────────────────────────────────
        RectTransform Band(string name, float top, float height, int count, out Transform[] cells)
        {   // one row of equal cards over the full width
            var band = Wp15Ui.Rect(name, content, Wp15Anchor.TopLeft, 0, top, 1870, height); Wp15Ui.FillWidth(band, 0, 0, top, height);
            var hl = Wp15Ui.Row(band, 24, TextAnchor.MiddleLeft, true); hl.childControlHeight = hl.childForceExpandHeight = hl.childControlWidth = hl.childForceExpandWidth = true;
            cells = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                var c = Wp15Ui.Panel("Card" + i, band, Wp15Anchor.TopLeft, 0, 0, 100, height);
                var le = c.gameObject.AddComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; le.flexibleWidth = 1; cells[i] = c.transform;
            }
            return band;
        }

        static TextMeshProUGUI Stretch(Transform p, string text, float left, float right, float top, float h, float size, Color c, bool display = false, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, float min = 0f)
        {
            var t = Wp15Ui.Text(p, text, Wp15Anchor.TopLeft, left, top, 100, h, size, c, display, align); Wp15Ui.FillWidth(t.rectTransform, left, right, top, h);
            if (min > 0f) { t.enableAutoSizing = true; t.fontSizeMin = min; t.fontSizeMax = size; }
            return t;
        }

        static void Head(Transform p, string icon, string title, string line)
        {
            Wp15Ui.Image("Icon", p, Wp15Anchor.TopLeft, 24, 22, 116, 116, Wp15Atlas.Icon(icon), Color.white).preserveAspect = true;
            Stretch(p, title, 160, 20, 26, 56, 42, Color.white, true, TextAlignmentOptions.MidlineLeft, 26).textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(p, line, 160, 20, 84, 64, 27, Wp15Glass.Body, false, TextAlignmentOptions.TopLeft, 20);
        }

        /// <summary>The bottom button(s) of a card: both share the width.</summary>
        static Wp15Button Foot(Transform p, string label, string icon, Wp15Accent accent, int slot, int of, Action click, bool on = true)
        {
            var holder = Wp15Ui.Rect("Foot" + slot, p); holder.anchorMin = new Vector2((float)slot / of, 0); holder.anchorMax = new Vector2((slot + 1f) / of, 0); holder.pivot = new Vector2(.5f, 0);
            holder.offsetMin = new Vector2(slot == 0 ? 24 : 10, 22); holder.offsetMax = new Vector2(slot == of - 1 ? -24 : -10, 22 + 92);
            Canvas.ForceUpdateCanvases();
            var b = Wp15Ui.Button(holder, label, icon, accent, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, Mathf.Max(200, holder.rect.width));
            Wp15Ui.Fill((RectTransform)b.transform); b.Interactable = on; b.Clicked += click; return b;
        }

        static string Cash(int v) => "£" + v.ToString("N0");

        /// <summary>One rewarded ad, answered here (toast + redraw).</summary>
        void Ad(string id, string done)
        {
            var v = AdOfferService.View(id);
            if (!AdOfferService.Request(id, ok => { Wp15Toast.Show(ok ? done : "Ad not finished. No reward given"); if (this && IsUp) Rebuild(); }))
                Wp15Toast.Show(v.CanWatch ? "Ad not available, try later" : Sentence(v.Reason));
        }
        static string Sentence(string s) => string.IsNullOrEmpty(s) ? "Ad not available, try later" : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
        static string AdLabel(string id) { var v = AdOfferService.View(id); return v.status == AdOfferStatus.OfferCooldown || v.status == AdOfferStatus.GlobalCooldown ? "In " + (v.waitSeconds >= 60 ? (v.waitSeconds + 59) / 60 + " min" : v.waitSeconds + " s") : v.status == AdOfferStatus.OfferCapReached || v.status == AdOfferStatus.WindowCapReached ? "Tomorrow" : "Free"; }

        bool Need(int cash)
        {
            if (EconomyService.CanAfford(Currency.Cash, cash)) return true;
            Wp15Sfx.Error(); Wp15Toast.Show("You need " + Cash(cash)); return false;
        }
        void Done(string line) { Wp15Toast.Show(line); Rebuild(); var mm = FindFirstObjectByType<Wp15MainMenuScreen>(); if (mm) mm.Refresh(); }

        void NoCareer()
        {
            var box = Wp15Ui.Panel("Empty", content, Wp15Anchor.TopLeft, 0, 0, 1870, 1080); Wp15Ui.Fill(box.rectTransform);
            Wp15Ui.Text(box.transform, "No lads yet", Wp15Anchor.Center, 0, -20, 1200, 90, 70, Color.white, true, TextAlignmentOptions.Center);
            Wp15Ui.Text(box.transform, "Recruit your first lads on the Crew tab.", Wp15Anchor.Center, 0, 60, 1200, 50, 32, Wp15Glass.Muted, false, TextAlignmentOptions.Center);
        }
        List<AgentData> Lads() { BattleManager.instance?.PersistBattleProgress(); return Data?.RecruitedAgents == null ? new List<AgentData>() : Data.RecruitedAgents.Where(a => a != null).ToList(); }

        static Wp15PortraitFrame Face(Transform p, AgentData a, float x, float size)
        {
            var slot = Wp15Ui.Rect("Portrait", p, Wp15Anchor.Left, x, 0, size, size);
            var f = Wp15PortraitFrame.Build(slot, Wp15PortraitTeam.Crew); f.Set(LadLooks.Avatar(a), Wp15Crest.For(Data)); f.SetSelected(false); return f;
        }

        // ── Recovery ─────────────────────────────────────────────────────
        void BuildRecovery()
        {
            NewContent(470, 50, 60, 220);
            var lads = Lads(); if (lads.Count == 0) { NoCareer(); return; }
            ads.Clear(); var hurt = lads.Where(a => a.NeedsCare).OrderBy(a => a.CurrentHp / Mathf.Max(1f, a.MaxHp)).ToList();
            var tired = lads.Where(a => a.Stamina < Mathf.Max(100f, a.MaxStamina) - .5f).ToList();
            int all = SquadCare.HealAllCost(Data), rest = Rest(tired.Count);
            Band("Care", 0, 290, 3, out var c);
            Head(c[0], "medkit", "Heal everyone", hurt.Count == 0 ? "All lads are fit." : $"{hurt.Count} hurt. Cheaper than one by one.");
            Foot(c[0], hurt.Count == 0 ? "All fit" : Cash(all), null, Wp15Accent.Firm, 0, 1, () => { if (Need(all) && SquadCare.RecoverAll(all)) Done("The whole crew is back on its feet"); }, hurt.Count > 0);
            Head(c[1], "support", "Field medic", "Watch an ad. The lad who is hurt worst is healed.");
            var medic = Foot(c[1], hurt.Count == 0 ? "Not needed" : AdLabel("ad_care"), hurt.Count == 0 ? null : "play", Wp15Accent.Reward, 0, 1, () => Ad("ad_care", "The medic healed one lad"), hurt.Count > 0); if (hurt.Count > 0) ads.Add((medic, "ad_care", ""));
            Head(c[2], "clock", "Full rest", tired.Count == 0 ? "Nobody is tired." : $"{tired.Count} tired. Fills their stamina.");
            Foot(c[2], tired.Count == 0 ? "All rested" : Cash(rest), null, Wp15Accent.Firm, 0, 1, () =>
            {
                if (!Need(rest) || !EconomyService.TrySpend(Currency.Cash, rest, "crew_rest", false)) return;
                foreach (var a in tired) { if (a.MaxStamina < 1f) a.MaxStamina = 100f; a.Stamina = a.MaxStamina; }
                GameManager.Save(); Done("Rested and ready");
            }, tired.Count > 0);

            var box = Wp15Ui.Panel("Lads", content, Wp15Anchor.TopLeft, 0, 314, 1870, 700); Wp15Ui.Fill(box.rectTransform, 0, 0, 0, 314);
            var view = Wp15Ui.Rect("View", box.transform); Wp15Ui.Fill(view, 24, 20, 24, 20);
            var sr = Wp15Ui.ScrollList(view, out var rows, "Rows"); Wp15Ui.Column(rows, 12);
            foreach (var a in hurt.Concat(lads.Where(x => !x.NeedsCare))) CareRow(rows, a);
            Wp15Ui.ScrollRefresh(sr, true); RiseChildren(rows, .06f, .04f);
        }
        static int Rest(int tired) => tired * 60;

        void CareRow(Transform rows, AgentData a)
        {
            var row = GlassRow(rows, "Care_" + a.AgentName); Wp15Ui.Size(row, 1810, 128);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = le.minHeight = 128;
            Face(row.transform, a, 16, 100);
            Wp15Ui.Text(row.transform, a.AgentName, Wp15Anchor.TopLeft, 140, 18, 300, 50, 40, Color.white, true);
            bool down = a.IsDown, hurt = a.NeedsCare;
            Wp15Ui.Text(row.transform, down ? "Knocked out" : hurt ? "Hurt" : "Fit", Wp15Anchor.TopLeft, 140, 70, 300, 36, 28, down ? Bad : hurt ? Wp15Glass.Gold : GoodText);
            Gauge(row.transform, 26, "Health", a.CurrentHp, a.MaxHp, down ? Wp15Theme.Hex(0xE0484F) : hurt ? Wp15Glass.Gold : Good);
            Gauge(row.transform, 74, "Stamina", a.Stamina, a.MaxStamina, Wp15Theme.Hex(0x4F9BFF));
            if (!hurt) return;
            int cost = SquadCare.RecoveryCost(a, Data);
            var b = Wp15Ui.Button(row.transform, "Heal " + Cash(cost), null, Wp15Accent.Firm, Wp15ButtonSize.Small, Wp15Anchor.Right, 20, 0, 290);
            b.Clicked += () => { if (Need(cost) && SquadCare.Recover(a, cost)) Done(a.AgentName + " is fit again"); };
        }

        static void Gauge(Transform p, float y, string label, float v, float max, Color c)
        {
            max = Mathf.Max(1f, max); v = Mathf.Clamp(v, 0f, max);
            Wp15Ui.Text(p, label, Wp15Anchor.TopLeft, 450, y - 8, 130, 36, 26, Wp15Glass.Muted);
            Wp15Ui.Text(p, $"{Mathf.CeilToInt(v)} / {Mathf.CeilToInt(max)}", Wp15Anchor.TopRight, 340, y - 8, 170, 36, 26, Color.white, false, TextAlignmentOptions.MidlineRight);
            var m = Wp15Ui.Meter(p, Wp15Anchor.TopLeft, 590, y + 2, 400, 16, v / max, c); Wp15Ui.FillWidth((RectTransform)m.transform, 590, 530, y + 2, 16);
        }

        // ── Power-ups ────────────────────────────────────────────────────
        TextMeshProUGUI[] clocks; float nextClock; readonly List<(Wp15Button b, string id, string lead)> ads = new List<(Wp15Button, string, string)>();
        void BuildBoosts()
        {
            NewContent(470, 50, 60, 220); ads.Clear(); clocks = new TextMeshProUGUI[CrewBoosts.Count];
            if (Data == null) { NoCareer(); return; }
            for (int r = 0; r < 2; r++)
            {
                Band("Row" + r, r * 414, 390, 2, out var c);
                for (int k = 0; k < 2; k++)
                {
                    int i = r * 2 + k; string id = "ad_boost_" + CrewBoosts.Ids[i], nm = CrewBoosts.Names[i];
                    Head(c[k], CrewBoosts.Icons[i], nm, CrewBoosts.Lines[i]);
                    clocks[i] = Stretch(c[k], "", 34, 30, 178, 60, 34, Wp15Glass.GoldLight, true);
                    bool room = CrewBoosts.CanAdd(i); int price = CrewBoosts.Price[i];
                    Foot(c[k], room ? Cash(price) : "Full", null, Wp15Accent.Firm, 0, 2, () => { if (Need(price) && CrewBoosts.Buy(i)) Done(nm + ": 10 more minutes"); }, room);
                    var adB = Foot(c[k], room ? AdLabel(id) : "Full", room ? "play" : null, Wp15Accent.Reward, 1, 2, () => Ad(id, nm + ": 10 more minutes"), room); if (room) ads.Add((adB, id, ""));
                }
            }
            var pack = GlassRow(content, "Pack", true); Wp15Ui.FillWidth(pack.rectTransform, 0, 0, 828, 200);
            { var rt = pack.rectTransform; rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 1); rt.offsetMin = Vector2.zero; rt.offsetMax = new Vector2(0, -828); }
            Wp15Ui.Image("Icon", pack.transform, Wp15Anchor.Left, 30, 0, 150, 150, Wp15Atlas.Icon("special"), Color.white).preserveAspect = true;
            Wp15Ui.Text(pack.transform, "Matchday pack", Wp15Anchor.Left, 210, -34, 800, 70, 52, Color.white, true);
            Wp15Ui.Text(pack.transform, "All four power-ups, 10 minutes each. The time only runs while you play.", Wp15Anchor.Left, 210, 34, 900, 60, 30, Wp15Glass.Body);
            var buy = Wp15Ui.Button(pack.transform, CrewBoosts.PackGems + " gems", null, Wp15Accent.Firm, Wp15ButtonSize.Medium, Wp15Anchor.Right, 34, 0, 330);
            buy.Interactable = CrewBoosts.CanBuyPack;
            buy.Clicked += () =>
            {
                if (!EconomyService.CanAfford(Currency.Gems, CrewBoosts.PackGems)) { Wp15Toast.Show($"You need {CrewBoosts.PackGems} gems"); return; }
                if (CrewBoosts.BuyPack()) Done("All four power-ups are on");
            };
            nextClock = 0f;
        }

        protected override void Update()
        {
            base.Update();   // 25 Dec: without it Back only faded the page out; it stayed "open" and blocked every tap and the camera in the city
            if (tab == 0 || Time.unscaledTime < nextClock) return; nextClock = Time.unscaledTime + .5f;
            foreach (var a in ads) if (a.b) { var s = AdLabel(a.id); a.b.SetLabel(a.lead.Length > 0 ? a.lead + s.ToLowerInvariant() : s); }   // the wait counts down
            if (tab != 2 || clocks == null) return;
            for (int i = 0; i < clocks.Length; i++)
            {
                if (!clocks[i]) continue; int s = Mathf.CeilToInt(CrewBoosts.Left(i));
                UiText.Set(clocks[i], s > 0 ? $"<color=#7CF0AE>On</color>  {s / 60}:{s % 60:00} left" : "10 minutes of play"); 
            }
        }

        // ── Upgrades ─────────────────────────────────────────────────────
        static readonly string[] Stats = { "health", "power", "speed", "stamina", "intel" }, StatNames = { "Health", "Power", "Speed", "Stamina", "Wits" },
            StatLines = { "+10 health", "+2 strength", "+0.2 speed", "+15 stamina", "Shrugs off more of every hit" }, StatIcons = { "medkit", "attack", "run", "clock", "scout" };
        static int RankOf(AgentData a, int i) => i == 0 ? a.HealthRank : i == 1 ? a.PowerRank : i == 2 ? a.SpeedRank : i == 3 ? a.StaminaRank : a.IntelRank;

        void BuildUpgrades()
        {
            NewContent(470, 50, 60, 220);
            ads.Clear(); var lads = Lads(); if (lads.Count == 0) { NoCareer(); return; }
            if (picked == null || !lads.Contains(picked)) picked = lads[0];

            var left = Wp15Ui.Panel("Lads", content, Wp15Anchor.TopLeft, 0, 0, 430, 1080); { var rt = left.rectTransform; rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 1); rt.offsetMin = Vector2.zero; rt.offsetMax = new Vector2(430, 0); }
            var view = Wp15Ui.Rect("View", left.transform); Wp15Ui.Fill(view, 18, 18, 18, 18);
            var sr = Wp15Ui.ScrollList(view, out var rows, "Rows"); Wp15Ui.Column(rows, 10);
            foreach (var a in lads)
            {
                var lad = a; var row = GlassRow(rows, "Pick_" + a.AgentName, a == picked); Wp15Ui.Size(row, 390, 112);
                var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = le.minHeight = 112;
                Face(row.transform, a, 12, 88);
                Wp15Ui.Text(row.transform, a.AgentName, Wp15Anchor.TopLeft, 116, 16, 230, 46, 34, Color.white, true);
                Wp15Ui.Text(row.transform, $"Level {a.FightLevel + 1}", Wp15Anchor.TopLeft, 116, 62, 230, 34, 25, Wp15Glass.Muted);
                row.raycastTarget = true; var hit = row.gameObject.AddComponent<Button>(); hit.transition = Selectable.Transition.None; hit.onClick.AddListener(() => { if (picked == lad) return; picked = lad; Wp15Sfx.Pop(); Rebuild(); });
            }
            Wp15Ui.ScrollRefresh(sr, false);

            var box = Wp15Ui.Panel("Upgrades", content, Wp15Anchor.TopLeft, 460, 0, 1400, 1080); Wp15Ui.Fill(box.rectTransform, 460, 0, 0, 0);
            Stretch(box.transform, picked.AgentName, 40, 600, 24, 66, 54, Color.white, true, TextAlignmentOptions.MidlineLeft, 34);
            int free = Data.FreeTraining;
            Stretch(box.transform, free > 0 ? $"<color=#7CF0AE>{free} free training ready</color>" : "Upgrades stay for good.", 40, 600, 90, 44, 30, Wp15Glass.Body);
            var ad = Wp15Ui.Button(box.transform, "Free training: " + AdLabel("ad_training").ToLowerInvariant(), "play", Wp15Accent.Reward, Wp15ButtonSize.Medium, Wp15Anchor.TopRight, 34, 30, 540);
            ads.Add((ad, "ad_training", "Free training: ")); ad.Clicked += () => Ad("ad_training", "One free training. Pick any upgrade");
            Line(box.transform, 34, 34, 156);
            for (int i = 0; i < Stats.Length; i++)
            {
                int k = i, rank = RankOf(picked, i); bool max = rank >= 8; int cost = SquadCare.UpgradeCost(rank);
                var row = GlassRow(box.transform, "Stat_" + Stats[i]); Wp15Ui.FillWidth(row.rectTransform, 30, 30, 180 + i * 164, 150);
                Wp15Ui.Image("Icon", row.transform, Wp15Anchor.Left, 22, 0, 104, 104, Wp15Atlas.Icon(StatIcons[i]), Color.white).preserveAspect = true;
                Wp15Ui.Text(row.transform, StatNames[i], Wp15Anchor.TopLeft, 150, 20, 300, 54, 42, Color.white, true);
                Wp15Ui.Text(row.transform, max ? "Fully trained" : StatLines[i], Wp15Anchor.TopLeft, 150, 78, 420, 40, 28, Wp15Glass.Muted);
                for (int p = 0; p < 8; p++) Wp15Ui.Image("Pip" + p, row.transform, Wp15Anchor.Right, 340 + (7 - p) * 46, 0, 38, 20, Wp15Atlas.Get("pill"), p < rank ? Good : T.track).type = Image.Type.Sliced;
                var b = Wp15Ui.Button(row.transform, max ? "Max" : free > 0 ? "Free" : Cash(cost), null, free > 0 && !max ? Wp15Accent.Reward : Wp15Accent.Firm, Wp15ButtonSize.Medium, Wp15Anchor.Right, 22, 0, 280);
                b.Interactable = !max;
                b.Clicked += () => { if ((Data.FreeTraining > 0 || Need(cost)) && SquadCare.Upgrade(picked, Stats[k])) Done($"{picked.AgentName}: {StatNames[k].ToLowerInvariant()} up"); };
            }
        }
    }
}
