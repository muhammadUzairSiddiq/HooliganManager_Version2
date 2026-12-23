using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    public enum Wp15HudMode { Hooligan, Police }

    /// <summary>
    /// Screens 09/10: the in-match RTS HUD for both sides. View only: the game (NewCityHooligan / PoliceOperation + PoliceHud)
    /// pushes state in through the Set*/Push* methods and listens to <see cref="CommandPressed"/>, <see cref="PausePressed"/>.
    /// Layout (2400x1080 reference, anchored to safe-area edges so 4:3 and 2.16:1 both hold):
    ///   top-left objectives · top-centre timer + score/heat · top-right currency-free pause/menu · left feed ·
    ///   bottom-left selection card · bottom-centre command bar · bottom-right minimap slot.
    /// Per-frame work: timer via SetText(format, number) only when the whole second changes; no allocations.
    /// </summary>
    public sealed class Wp15RtsHud : Wp15Screen
    {
        public static readonly string[] HooliganCommands = { "move", "attack", "guard", "regroup", "retreat", "special" };
        public static readonly string[] PoliceCommands = { "arrest", "contain", "disperse", "escort", "backup", "special" };
        const int MaxObjectives = 4, MaxFeed = 4;

        public event Action<int, string> CommandPressed;   // index, icon id
        public event Action PausePressed;

        public Wp15HudMode Mode { get; private set; }
        public RectTransform MinimapSlot { get; private set; }   // put the minimap RawImage here (fills the slot)
        public RectTransform PinLayer { get; private set; }      // world pins + objective arrow live here

        Wp15Button[] commands; int selectedCommand = -1;
        TextMeshProUGUI timer, scoreLeft, scoreRight, selName, selDetail, selCount;
        Wp15Meter heat, selHealth, selMorale; Image selPortrait; RectTransform selCard;
        readonly TextMeshProUGUI[] objText = new TextMeshProUGUI[MaxObjectives]; readonly Image[] objTick = new Image[MaxObjectives];
        readonly RectTransform[] objRow = new RectTransform[MaxObjectives];
        readonly TextMeshProUGUI[] feedText = new TextMeshProUGUI[MaxFeed]; readonly Image[] feedPlate = new Image[MaxFeed];
        readonly RectTransform[] feedRow = new RectTransform[MaxFeed]; readonly float[] feedAt = new float[MaxFeed];
        int feedHead; float timeLeft = -1f; int lastSecond = -1;

        public static Wp15RtsHud Create(Wp15HudMode mode, Transform parent = null)
        {
            var hud = Create<Wp15RtsHud>(mode == Wp15HudMode.Police ? "WP15 Police HUD" : "WP15 Hooligan HUD", 20, parent);
            hud.Configure(mode); hud.Show();
            return hud;
        }

        protected override void Build()
        {
            // world pins sit below every panel
            PinLayer = Wp15Ui.Rect("Pins", Back); Wp15Ui.Fill(PinLayer);

            // Objectives (top-left)
            var obj = Wp15Ui.Panel("Objectives", Safe, Wp15Anchor.TopLeft, 32, 24, 560, 62 + MaxObjectives * 64 + 16, "Objectives", T.firm, false);
            for (int i = 0; i < MaxObjectives; i++)
            {
                var row = Wp15Ui.Rect("Obj" + i, obj.transform, Wp15Anchor.TopLeft, 22, 72 + i * 64, 516, 56); objRow[i] = row;
                objTick[i] = Wp15Ui.Image("Tick", row, Wp15Anchor.Left, 0, 0, 40, 40, Wp15Atlas.Get("ring"), T.textMuted);
                objText[i] = Wp15Ui.Text(row, "", Wp15Anchor.Left, 56, 0, 460, 56, 26, T.text);
                row.gameObject.SetActive(false);
            }
            Enter(obj, Wp15Enter.SlideRight, 0f);

            // Timer + score / heat (top-centre)
            var top = Wp15Ui.Panel("TopBar", Safe, Wp15Anchor.Top, 0, 24, 620, 110, null, null, false);
            scoreLeft = Wp15Ui.Text(top.transform, "0", Wp15Anchor.Left, 30, 0, 120, 110, T.h1, T.firm, true, TextAlignmentOptions.Center);
            timer = Wp15Ui.Text(top.transform, "", Wp15Anchor.Center, 0, -10, 260, 70, T.h1, T.text, true, TextAlignmentOptions.Center);
            heat = Wp15Ui.Meter(top.transform, Wp15Anchor.Bottom, 0, 18, 260, 12, 0, T.rival);
            scoreRight = Wp15Ui.Text(top.transform, "0", Wp15Anchor.Right, 30, 0, 120, 110, T.h1, T.rival, true, TextAlignmentOptions.Center);
            Enter(top, Wp15Enter.SlideDown, .05f);

            var pause = Wp15Ui.IconButton(Safe, "menu", "Pause", Wp15Anchor.TopRight, 32, 24);
            pause.Clicked += () => PausePressed?.Invoke();
            Enter(pause, Wp15Enter.Pop, .1f);

            // Feed (left, under objectives)
            var feed = Wp15Ui.Rect("Feed", Safe, Wp15Anchor.TopLeft, 32, 62 + MaxObjectives * 64 + 60, 560, MaxFeed * 62);
            for (int i = 0; i < MaxFeed; i++)
            {
                var row = Wp15Ui.Image("Feed" + i, feed, Wp15Anchor.TopLeft, 0, i * 62, 560, 54, Wp15Atlas.Get("pill"), new Color(T.ink0.r, T.ink0.g, T.ink0.b, .72f));
                row.pixelsPerUnitMultiplier = 72f / 54f; feedRow[i] = row.rectTransform;
                feedPlate[i] = Wp15Ui.Image("Dot", row.transform, Wp15Anchor.Left, 14, 0, 22, 22, Wp15Atlas.Get("circle"), T.firm);
                feedText[i] = Wp15Ui.Text(row.transform, "", Wp15Anchor.Left, 48, 0, 500, 54, 24, T.text);
                row.gameObject.SetActive(false);
            }

            // Selection card (bottom-left)
            var sel = Wp15Ui.Panel("Selection", Safe, Wp15Anchor.BottomLeft, 32, 32, 560, 220, null, null, false); selCard = sel.rectTransform;
            var frame = Wp15Ui.Image("PortraitFrame", sel.transform, Wp15Anchor.Left, 20, 0, 170, 170, Wp15Atlas.Get("frame"), T.firm);
            selPortrait = Wp15Ui.Image("Portrait", frame.transform, Wp15Anchor.Center, 0, 0, 150, 150, Wp15Atlas.Icon("user"), T.textMuted);
            selCount = Wp15Ui.Badge(frame.transform, "1", T.rival).GetComponentInChildren<TextMeshProUGUI>();
            selName = Wp15Ui.Text(sel.transform, "", Wp15Anchor.TopLeft, 214, 24, 320, 50, T.h3, T.text, true);
            selDetail = Wp15Ui.Text(sel.transform, "", Wp15Anchor.TopLeft, 214, 74, 320, 36, 24, T.textMuted);
            Wp15Ui.Icon(sel.transform, "medkit", Wp15Anchor.TopLeft, 214, 124, 28, T.firm);
            selHealth = Wp15Ui.Meter(sel.transform, Wp15Anchor.TopLeft, 252, 132, 280, 14, 1, T.firm);
            Wp15Ui.Icon(sel.transform, "rep", Wp15Anchor.TopLeft, 214, 166, 28, T.reward);
            selMorale = Wp15Ui.Meter(sel.transform, Wp15Anchor.TopLeft, 252, 174, 280, 14, 1, T.reward);
            sel.gameObject.SetActive(false);

            // Minimap slot (bottom-right)
            var map = Wp15Ui.Panel("Minimap", Safe, Wp15Anchor.BottomRight, 32, 32, 360, 300, null, null, false);
            MinimapSlot = Wp15Ui.Rect("Slot", map.transform); Wp15Ui.Fill(MinimapSlot, 10, 10, 10, 10);
            Enter(map, Wp15Enter.SlideLeft, .1f);
        }

        void Configure(Wp15HudMode mode)
        {
            Mode = mode;
            var ids = mode == Wp15HudMode.Police ? PoliceCommands : HooliganCommands;
            if (commands != null) foreach (var c in commands) if (c) Destroy(c.gameObject);
            var barRt = (RectTransform)Safe.Find("Commands");
            if (!barRt) { barRt = Wp15Ui.Rect("Commands", Safe, Wp15Anchor.Bottom, 0, 32, ids.Length * 160, 170); Wp15Ui.Row(barRt, 16, TextAnchor.LowerCenter); }
            commands = new Wp15Button[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                int k = i; string id = ids[i];
                commands[i] = Wp15Ui.CommandTile(barRt, id, Label(id), CommandColor(id));
                Wp15Ui.Size(commands[i], 144, 144);
                commands[i].Clicked += () => { SelectCommand(k); CommandPressed?.Invoke(k, id); };
            }
            Wp15Motion.StaggerIn(Rects(commands), new Vector2(0, -180), .15f);
            var accent = mode == Wp15HudMode.Police ? T.police : T.firm;
            scoreLeft.color = accent; heat.SetColor(mode == Wp15HudMode.Police ? T.reward : T.rival);
        }

        static RectTransform[] Rects(Wp15Button[] b) { var r = new RectTransform[b.Length]; for (int i = 0; i < b.Length; i++) r[i] = (RectTransform)b[i].transform; return r; }

        static string Label(string id) => id.Length > 0 ? char.ToUpperInvariant(id[0]) + id.Substring(1) : id;

        Color CommandColor(string id)
        {
            switch (id)
            {
                case "move": case "escort": return T.cmdMove;
                case "attack": case "arrest": return T.cmdAttack;
                case "guard": case "contain": case "separate": return T.cmdGuard;
                case "patrol": case "backup": case "intervene": return T.cmdPatrol;
                case "regroup": case "disperse": case "support": return T.cmdRegroup;
                case "retreat": case "stop": return T.cmdRetreat;
                default: return T.cmdSpecial;
            }
        }

        // ---------------- live-mode wiring (23 Dec, Wp15HudBridge) ----------------

        /// <summary>
        /// Replaces the command bar with the live mode's own commands (rows of <paramref name="perRow"/>).
        /// Each tile's GameObject gets <c>name</c> (so tutorials find "Button PATROL") and its uGUI Button gets
        /// <c>tutorialId</c> as a TutorialAnchor (so "rts.cmd0".. keep working). Pressing raises CommandPressed.
        /// </summary>
        public void SetCommands(Wp15Command[] list, int perRow = 6, float tile = 144f)
        {
            if (commands != null) foreach (var c in commands) if (c) Destroy(c.gameObject);
            var old = (RectTransform)Safe.Find("Commands"); if (old) { old.name = "Commands (old)"; Destroy(old.gameObject); }
            lastPerRow = perRow; lastTile = tile;
            int cols = Mathf.Clamp(Mathf.Min(perRow, list.Length), 1, 12), rowsN = Mathf.CeilToInt(list.Length / (float)cols);
            float step = tile + 16f, rowH = tile + 12f;
            var barRt = Wp15Ui.Rect("Commands", Safe, Wp15Anchor.Bottom, 0, 32, cols * step, rowsN * rowH);
            commands = new Wp15Button[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                int k = i; var c = list[i];
                int row = i / cols, col = i % cols, inRow = Mathf.Min(cols, list.Length - row * cols);
                var b = Wp15Ui.CommandTile(barRt, c.icon, c.label ?? Label(c.icon), CommandColor(c.icon), tile);
                if (!string.IsNullOrEmpty(c.name)) b.name = c.name;
                var rt = (RectTransform)b.transform;
                float x = (cols - inRow) * step * .5f + col * step + 8f;
                Wp15Ui.Place(rt, Wp15Anchor.TopLeft, x, row * rowH, tile, tile);
                if (!string.IsNullOrEmpty(c.tutorialId) && b.button) TutorialAnchor.Tag(b.button, c.tutorialId);
                b.Clicked += () => { SelectCommand(k); CommandPressed?.Invoke(k, list[k].icon); };
                commands[i] = b;
            }
            Wp15Motion.StaggerIn(Rects(commands), new Vector2(0, -180), .05f, .03f);
        }

        /// <summary>23 Dec progression: only the tiles <paramref name="visible"/> allows stay, the rest are hidden (not greyed) and
        /// the row closes up, centred like SetCommands. A tile that just came back flies in and pulses.</summary>
        public void FilterCommands(Func<int, bool> visible)
        {
            if (commands == null || commands.Length == 0) return;
            var barRt = (RectTransform)Safe.Find("Commands"); if (!barRt) return;
            int n = 0; for (int i = 0; i < commands.Length; i++) if (commands[i] && visible(i)) n++;
            int cols = Mathf.Clamp(Mathf.Min(lastPerRow, Mathf.Max(1, n)), 1, 12), rowsN = Mathf.Max(1, Mathf.CeilToInt(n / (float)cols));
            float step = lastTile + 16f, rowH = lastTile + 12f;
            barRt.sizeDelta = new Vector2(cols * step, rowsN * rowH);
            int j = 0;
            for (int i = 0; i < commands.Length; i++)
            {
                var b = commands[i]; if (!b) continue;
                bool on = visible(i), was = b.gameObject.activeSelf;
                if (!on) { if (was) b.gameObject.SetActive(false); continue; }
                int row = j / cols, col = j % cols, inRow = Mathf.Min(cols, n - row * cols); j++;
                var rt = (RectTransform)b.transform;
                Wp15Ui.Place(rt, Wp15Anchor.TopLeft, (cols - inRow) * step * .5f + col * step + 8f, row * rowH, lastTile, lastTile);
                if (!was) { b.gameObject.SetActive(true); Wp15Motion.SlideIn(rt, new Vector2(0, -160), 0f, .3f); Wp15Motion.Punch(rt, 1.12f); if (b.button) { Wp15HudGate.LastRevealed = b.button; Wp15HudGate.LastRevealedAt = Time.unscaledTime; } }
            }
        }
        int lastPerRow = 6; float lastTile = 144f;

        /// <summary>Which WP15 panels show. Live modes keep their own objectives / feed / minimap / roster (developer rule 19 Dec).</summary>
        public void ShowPanels(bool objectives, bool topBar, bool feed, bool selection, bool minimap, bool pause)
        {
            Toggle("Objectives", objectives); Toggle("TopBar", topBar); Toggle("Feed", feed); Toggle("Minimap", minimap); Toggle("IconBtn_Pause", pause);
            if (!selection) Toggle("Selection", false);
        }
        public void ShowCommands(bool on) => Toggle("Commands", on);
        public bool CommandsShown { get { var c = Safe.Find("Commands"); return c && c.gameObject.activeSelf; } }
        public int CommandCount => commands != null ? commands.Length : 0;
        public Wp15Button Command(int index) => commands != null && index >= 0 && index < commands.Length ? commands[index] : null;
        public void SetCommandLabel(int index, string text) { var b = Command(index); if (b) b.SetLabel(text); }
        public void SetCommandArmed(int index, bool on) { var b = Command(index); if (b) b.Select(on); }
        void Toggle(string child, bool on) { var t = Safe.Find(child); if (t && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

        // ---------------- state in ----------------

        public void SelectCommand(int index)
        {
            selectedCommand = index;
            for (int i = 0; i < commands.Length; i++) commands[i].Select(i == index);
        }

        public void SetCommandEnabled(int index, bool on) { if (index >= 0 && index < commands.Length) commands[index].Interactable = on; }

        public void SetObjectives(string[] lines, bool[] done)
        {
            for (int i = 0; i < MaxObjectives; i++)
            {
                bool show = lines != null && i < lines.Length && !string.IsNullOrEmpty(lines[i]);
                objRow[i].gameObject.SetActive(show); if (!show) continue;
                UiText.Set(objText[i], lines[i]); SetObjectiveDone(i, done != null && i < done.Length && done[i], false);
            }
        }

        public void SetObjectiveDone(int i, bool isDone, bool animate = true)
        {
            if (i < 0 || i >= MaxObjectives) return;
            objTick[i].sprite = Wp15Atlas.Get(isDone ? "circle" : "ring"); objTick[i].color = isDone ? T.firm : T.textMuted;
            objText[i].color = isDone ? T.textMuted : T.text;
            if (isDone && animate) Wp15Motion.Punch(objTick[i].rectTransform, 1.4f);
        }

        /// <summary>Newest line on top; the oldest drops off. kind colours the dot: 0 info, 1 good, 2 bad, 3 police.</summary>
        public void PushFeed(string line, int kind = 0)
        {
            int slot = feedHead; feedHead = (feedHead + 1) % MaxFeed;
            UiText.Set(feedText[slot], line);
            feedPlate[slot].color = kind == 1 ? T.firm : kind == 2 ? T.rival : kind == 3 ? T.police : T.textMuted;
            feedAt[slot] = Time.unscaledTime; feedRow[slot].gameObject.SetActive(true);
            // re-stack newest first
            for (int n = 0; n < MaxFeed; n++)
            {
                int s = (slot - n + MaxFeed) % MaxFeed;
                feedRow[s].anchoredPosition = new Vector2(0, -n * 62);
            }
            Wp15Motion.SlideIn(feedRow[slot], new Vector2(-120, 0), 0f, .22f);
        }

        public void SetTimer(float secondsLeft) { timeLeft = secondsLeft; lastSecond = -1; }
        public void SetScore(int left, int right) { scoreLeft.SetText("{0}", left); scoreRight.SetText("{0}", right); }
        public void SetHeat(float v) => heat.Set(v);

        /// <summary>Selection card. count > 1 shows the group badge. Pass null name to hide the card.</summary>
        public void SetSelection(string name, string detail, Sprite portrait, int count, float health, float morale)
        {
            bool show = !string.IsNullOrEmpty(name);
            if (show && !selCard.gameObject.activeSelf) { selCard.gameObject.SetActive(true); Wp15Motion.SlideIn(selCard, new Vector2(0, -160), 0f, .22f); }
            else if (!show) { selCard.gameObject.SetActive(false); return; }
            UiText.Set(selName, name); UiText.Set(selDetail, detail ?? "");
            selPortrait.sprite = portrait ? portrait : Wp15Atlas.Icon("user"); selPortrait.color = portrait ? Color.white : T.textMuted;
            selCount.transform.parent.gameObject.SetActive(count > 1); selCount.SetText("{0}", count);
            selHealth.Set(health); selMorale.Set(morale);
            selHealth.SetColor(health < .3f ? T.rival : T.firm);
        }

        protected override void Update()
        {
            base.Update();
            if (timeLeft >= 0f)
            {
                timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);   // game time: pauses with the match
                int s = Mathf.CeilToInt(timeLeft);
                if (s != lastSecond)
                {
                    lastSecond = s; timer.SetText("{0}:{1:00}", s / 60, s % 60);
                    timer.color = s <= 10 ? T.rival : T.text;
                    if (s <= 10 && s > 0) Wp15Motion.Punch(timer.rectTransform, 1.12f, .2f);
                }
            }
        }
    }

    /// <summary>
    /// Screen-space marker that follows a world target (objective, rally point, selected group).
    /// Clamps to the screen edge and turns into the police "one objective arrow" when the target is off-screen.
    /// Allocation-free: reuses its RectTransform, one WorldToScreenPoint per frame.
    /// </summary>
    public sealed class Wp15WorldPin : MonoBehaviour
    {
        public Transform target; public Vector3 offset = new Vector3(0, 2.2f, 0); public Camera cam; public float edge = 90f;
        RectTransform rt, arrow, body; Canvas canvas;

        public static Wp15WorldPin Create(RectTransform layer, Transform target, string iconId, Color color, Camera cam = null)
        {
            var root = Wp15Ui.Rect("Pin_" + iconId, layer); root.anchorMin = root.anchorMax = Vector2.zero; root.sizeDelta = new Vector2(84, 84);
            var pin = root.gameObject.AddComponent<Wp15WorldPin>();
            pin.target = target; pin.cam = cam; pin.rt = root;
            var plate = Wp15Ui.IconPlate(root, iconId, color, Wp15Anchor.Center, 0, 0, 72); pin.body = plate.rectTransform;
            var arrow = Wp15Ui.Image("Arrow", root, Wp15Anchor.Center, 0, 0, 120, 120, Wp15Atlas.Get("tri"), color); pin.arrow = arrow.rectTransform;
            arrow.transform.SetAsFirstSibling(); arrow.gameObject.SetActive(false);
            Wp15Motion.Pop(root, 0f, .4f);
            return pin;
        }

        void LateUpdate()
        {
            if (!target) { gameObject.SetActive(false); return; }
            if (!cam) cam = Camera.main; if (!cam) return;
            if (!canvas) canvas = GetComponentInParent<Canvas>(); if (!canvas) return;
            Vector3 sp = cam.WorldToScreenPoint(target.position + offset);
            bool behind = sp.z < 0f; if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
            float scale = canvas.scaleFactor; var size = new Vector2(Screen.width, Screen.height) / scale;
            var p = new Vector2(sp.x, sp.y) / scale;
            bool off = behind || p.x < edge || p.y < edge || p.x > size.x - edge || p.y > size.y - edge;
            if (off)
            {
                var c = size * .5f; var d = p - c; if (d.sqrMagnitude < 1f) d = Vector2.up;
                float k = Mathf.Min((c.x - edge) / Mathf.Max(1f, Mathf.Abs(d.x)), (c.y - edge) / Mathf.Max(1f, Mathf.Abs(d.y)));
                p = c + d * k;
                arrow.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            }
            if (arrow.gameObject.activeSelf != off) arrow.gameObject.SetActive(off);
            rt.anchoredPosition = p;
        }
    }

    /// <summary>One live command tile: atlas icon id, label, GameObject name and tutorial id (both optional).</summary>
    public struct Wp15Command
    {
        public string icon, label, name, tutorialId;
        public Wp15Command(string icon, string label, string name = null, string tutorialId = null) { this.icon = icon; this.label = label; this.name = name; this.tutorialId = tutorialId; }
    }

    /// <summary>A result button with its own action and tutorial id (ResultModal choices, police report).</summary>
    public struct Wp15ResultChoice
    {
        public string label, icon, tutorialId; public Wp15Accent accent; public Action action;
        public Wp15ResultChoice(string label, Wp15Accent accent, Action action, string tutorialId = null, string icon = null) { this.label = label; this.accent = accent; this.action = action; this.tutorialId = tutorialId; this.icon = icon; }
    }

    public sealed class Wp15ResultSpec
    {
        public string body;                       // free text under the subtitle (used when there are no stats rows)
        public Wp15ResultChoice[] choices;        // when set: these buttons replace Replay / Double / Continue
        public Action onClosedByChoice;           // runs after any choice closes the popup
        public bool victory; public string title, subtitle; public Wp15HudMode mode;
        public int stars = -1;                    // 0..3 star rating; -1 = auto (victory: 3 with 3+ rewards, else 2; defeat: none)
        public (string label, string value)[] stats;
        public Wp15RewardItem[] rewards;
        public Action onContinue, onReplay, onDouble;   // onDouble = optional rewarded-ad "Double rewards"
    }

    /// <summary>Screen 11: result modal (victory / defeat) on the popup host.</summary>
    public static class Wp15Result
    {
        public static void Show(Wp15ResultSpec s)
        {
            var T = Wp15Theme.Current;
            var panel = Wp15Popups.Frame("ResultPopup", 1300, 820, 40);
            var accent = s.victory ? (s.mode == Wp15HudMode.Police ? Wp15Accent.Police : Wp15Accent.Firm) : Wp15Accent.Rival;
            Wp15Ui.Ribbon(panel.transform, s.title ?? (s.victory ? "Victory" : "Defeat"), accent, Wp15Anchor.Top, 0, -48, 760, 100, 64);
            if (s.victory)
            {   // 23 Dec premium: star rating above the banner + confetti shower
                int st = s.stars >= 0 ? Mathf.Clamp(s.stars, 0, 3) : s.rewards != null && s.rewards.Length >= 3 ? 3 : 2;
                Wp15Premium.Stars(panel.transform, Wp15Anchor.Top, 0, -150, st, 3, 84);
                Wp15Premium.Confetti(panel.transform);
            }
            if (s.victory) Wp15Fx.WinMoment(); else HooliganManager.Haptics.Heavy();   // 24 Dec flair: flash + slow-mo punch on a win
            if (s.victory) Wp15Motion.Shake(panel.rectTransform, 12f, .22f, .3f);
            else Wp15Motion.ScreenShake(panel.transform, 14f, .3f, .25f);   // 23 Dec juice: defeat thud
            var crest = Wp15Ui.Image("Crest", panel.transform, Wp15Anchor.TopLeft, 70, 90, 220, 244, Wp15Atlas.Crest(s.mode == Wp15HudMode.Police ? "police" : "firm"), s.victory ? Color.white : new Color(1, 1, 1, .5f));
            if (s.victory) Wp15Motion.Burst(crest.rectTransform, T.Accent(accent), 16, .32f);
            if (!string.IsNullOrEmpty(s.subtitle)) Wp15Ui.Text(panel.transform, s.subtitle, Wp15Anchor.TopLeft, 330, 90, 900, 50, T.h3, T.textMuted);
            var stats = Wp15Ui.Rect("Stats", panel.transform, Wp15Anchor.TopLeft, 330, 160, 900, 260); Wp15Ui.Column(stats, 10);
            int n = s.stats != null ? s.stats.Length : 0; var rows = new RectTransform[n];
            for (int i = 0; i < n; i++)
            {
                var row = Wp15Ui.Rect("Stat" + i, stats); Wp15Ui.Size(row, 900, 52); rows[i] = row;
                Wp15Ui.Text(row, s.stats[i].label, Wp15Anchor.Left, 0, 0, 560, 52, 28, T.textMuted);
                var valueText = Wp15Ui.Text(row, s.stats[i].value, Wp15Anchor.Right, 0, 0, 320, 52, 34, T.text, true, TextAlignmentOptions.MidlineRight);
                Wp15Motion.TryCountUp(valueText, s.stats[i].value, .3f + i * Wp15Motion.Stagger, .55f);
            }
            Wp15Motion.StaggerIn(rows, new Vector2(80, 0), .25f);
            if (n == 0 && !string.IsNullOrEmpty(s.body)) { var bt = Wp15Ui.Text(panel.transform, s.body, Wp15Anchor.TopLeft, 330, 160, 900, 270, 30, T.text, false, TextAlignmentOptions.TopLeft); bt.enableAutoSizing = true; bt.fontSizeMin = 20; }
            if (s.rewards != null && s.rewards.Length > 0)
            {
                var rw = Wp15Ui.Rect("Rewards", panel.transform, Wp15Anchor.Top, 0, 450, 1160, 150); Wp15Ui.Row(rw, 24, TextAnchor.MiddleCenter);
                var pops = new RectTransform[s.rewards.Length];
                for (int i = 0; i < s.rewards.Length; i++)
                {
                    var chip = Wp15Ui.Image("Reward" + i, rw, Wp15Atlas.Get("pillFrame"), new Color(.1f, .14f, .2f, .95f)); Wp15Ui.Size(chip, 260, 96);
                    Wp15Ui.Image("Icon", chip.transform, Wp15Anchor.Left, -6, 0, 100, 100, Wp15Atlas.Get(s.rewards[i].sprite), Color.white);
                    var amountText = Wp15Ui.Text(chip.transform, s.rewards[i].amount, Wp15Anchor.Left, 100, 0, 150, 96, 36, T.text, true);
                    if (Wp15Motion.TryCountUp(amountText, s.rewards[i].amount, .55f + i * .1f)) Wp15Motion.Burst(chip.rectTransform, T.reward, 10, 1.2f + i * .1f, 160f);
                    Wp15Juice.FlyReward(chip.rectTransform, s.rewards[i].sprite, 1.35f + i * .15f);   // 24 Dec flair: icons fly into the currency pill
                    pops[i] = chip.rectTransform;
                }
                Wp15Motion.StaggerPop(pops, .5f, .1f, .4f);
                if (s.victory && s.rewards.Length >= 3) Wp15Motion.ScreenShake(panel.transform, 8f, .2f, 1.25f);   // big reward
            }
            var buttons = Wp15Ui.Rect("Buttons", panel.transform, Wp15Anchor.Bottom, 0, 44, 1200, 96); Wp15Ui.Row(buttons, 24, TextAnchor.MiddleCenter);
            if (s.choices != null && s.choices.Length > 0)
            {
                int count = Mathf.Min(s.choices.Length, 4); float w = count >= 4 ? 270 : 340;
                for (int i = 0; i < count; i++)
                {
                    var c = s.choices[i];
                    var b = Wp15Ui.Button(buttons, c.label, c.icon, c.accent, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, w);
                    if (!string.IsNullOrEmpty(c.tutorialId) && b.button) TutorialAnchor.Tag(b.button, c.tutorialId);
                    var act = c.action; b.Clicked += () => { Wp15Popups.Close(); s.onClosedByChoice?.Invoke(); act?.Invoke(); };
                }
                return;
            }
            if (s.onReplay != null) Wp15Ui.Button(buttons, "Replay", "regroup", Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, 340).Clicked += () => { Wp15Popups.Close(); s.onReplay(); };
            if (s.onDouble != null) { var d = Wp15Ui.Button(buttons, "Double rewards", "ad", Wp15Accent.Reward, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, 420); d.Clicked += () => { Wp15Popups.Close(); s.onDouble(); }; d.gameObject.AddComponent<Wp15Breathe>(); }
            Wp15Ui.Button(buttons, "Continue", "play", accent == Wp15Accent.Rival ? Wp15Accent.Steel : accent, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, 380).Clicked += () => { Wp15Popups.Close(); s.onContinue?.Invoke(); };
        }
    }
}
