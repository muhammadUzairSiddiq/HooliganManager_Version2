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
        Wp15Meter heat, selHealth, selMorale; Image selPortrait; RectTransform selCard; Wp15PortraitFrame selFrame; bool policeHud;
        readonly TextMeshProUGUI[] objText = new TextMeshProUGUI[MaxObjectives]; readonly Image[] objTick = new Image[MaxObjectives];
        readonly RectTransform[] objRow = new RectTransform[MaxObjectives];
        readonly TextMeshProUGUI[] feedText = new TextMeshProUGUI[MaxFeed]; readonly Image[] feedPlate = new Image[MaxFeed];
        readonly RectTransform[] feedRow = new RectTransform[MaxFeed]; readonly float[] feedAt = new float[MaxFeed];
        int feedHead; float timeLeft = -1f; int lastSecond = -1;

        public static Wp15RtsHud Create(Wp15HudMode mode, Transform parent = null)
        {
            var hud = Create<Wp15RtsHud>(mode == Wp15HudMode.Police ? "WP15 Police HUD" : "WP15 Hooligan HUD", 20, parent);
            hud.Configure(mode); hud.Show();
            Wp15Result.MarkStart();   // the result screen measures time and rewards from here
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
            if (Wp15PortraitFrame.Use)
            {   // 24 Dec theme: rounded team frame (green crew / steel-blue police), portrait on the bottom edge, gold glow while selected
                frame.enabled = false; selPortrait.enabled = false;
                selFrame = Wp15PortraitFrame.Build(frame.rectTransform, Wp15PortraitTeam.Crew);   // team set in Configure
                selCount.transform.parent.SetAsLastSibling();
            }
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
            policeHud = mode == Wp15HudMode.Police; if (selFrame) selFrame.SetTeam(policeHud ? Wp15PortraitTeam.Police : Wp15PortraitTeam.Crew);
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
            var old = (RectTransform)Safe.Find("Commands"); if (old) { old.name = "Commands (old)"; old.gameObject.SetActive(false); if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject); }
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
            lastFilter = visible; CancelInvoke(nameof(Reflow)); if (isActiveAndEnabled) Invoke(nameof(Reflow), 1.2f);   // the tiles' entry motion can put them back on their old spots (gap between MOVE and STOP)
            Lay(visible);
        }
        /// <summary>Top edge of the command tiles (canvas units from the bottom): cards and edge avatars stay above it.</summary>
        public static float CommandsTop = 180f;
        const float MinimapReach = 665f; float laidWidth = -1f;
        Func<int, bool> lastFilter;
        void Reflow() { if (lastFilter != null) Lay(lastFilter); }
        void Lay(Func<int, bool> visible)
        {
            var barRt = (RectTransform)Safe.Find("Commands"); if (!barRt) return;
            int n = 0; for (int i = 0; i < commands.Length; i++) if (commands[i] && visible(i)) n++;
            int cols = Mathf.Clamp(Mathf.Min(lastPerRow, Mathf.Max(1, n)), 1, 12), rowsN = Mathf.Max(1, Mathf.CeilToInt(n / (float)cols));
            float step = lastTile + 16f, rowH = lastTile + 12f;
            barRt.sizeDelta = new Vector2(cols * step, rowsN * rowH);
            CommandsTop = 32f + rowsN * rowH; laidWidth = Safe.rect.width;
            // 25 Dec: on 16:9 the wide first row ran under the minimap: slide the bar left just enough (MinimapReach = its width + margin on this canvas)
            float over = cols * step * .5f + MinimapReach - Safe.rect.width * .5f;
            barRt.anchoredPosition = new Vector2(-Mathf.Max(0f, over), barRt.anchoredPosition.y);
            int j = 0;
            for (int i = 0; i < commands.Length; i++)
            {
                var b = commands[i]; if (!b) continue;
                bool on = visible(i), was = b.gameObject.activeSelf;
                if (!on) { if (was) b.gameObject.SetActive(false); continue; }
                int row = j / cols, col = j % cols, inRow = Mathf.Min(cols, n - row * cols); j++;
                var rt = (RectTransform)b.transform;
                Wp15Ui.Place(rt, Wp15Anchor.TopLeft, (cols - inRow) * step * .5f + col * step + 8f, row * rowH, lastTile, lastTile);
                if (!was) { b.gameObject.SetActive(true); Wp15Motion.SlideIn(rt, new Vector2(0, -160), 0f, .3f); Wp15Motion.PopNew(rt); Wp15HudFx.GlowOnce(rt, Wp15Glass.Gold, 36f, .25f); if (b.button) { Wp15HudGate.LastRevealed = b.button; Wp15HudGate.LastRevealedAt = Time.unscaledTime; } }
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
            if (selFrame) { selFrame.Set(portrait, Wp15Atlas.Icon(policeHud ? "helmet" : "crest")); selFrame.SetSelected(true); }
            selCount.transform.parent.gameObject.SetActive(count > 1); selCount.SetText("{0}", count);
            selHealth.Set(health); selMorale.Set(morale);
            selHealth.SetColor(health < .3f ? T.rival : T.firm);
        }

        protected override void Update()
        {
            base.Update();
            if (lastFilter != null && Mathf.Abs(Safe.rect.width - laidWidth) > 2f) Lay(lastFilter);   // 25 Dec: laid out before the canvas had its size = the row sat under the squad panel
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

    /// <summary>Screen 11: match result, 24 Dec approved mockup 07 (units = px x 1.25). Full screen: left = verdict eyebrow, big
    /// Victory / Defeat, stars and a big 3D trophy (broken flag on a defeat); right = glass scorecard (2-column stat rows with 3D
    /// icons, reward tiles, career level bar, Menu / Replay / Double + the big primary button). Choices replace the buttons.</summary>
    public static class Wp15Result
    {
        static string StatIcon(string label)
        {
            string l = (label ?? "").ToLowerInvariant();
            if (l.Contains("time")) return "clock";
            if (l.Contains("heat") || l.Contains("police")) return "heat";
            if (l.Contains("arrest")) return "arrest";
            if (l.Contains("lad") || l.Contains("crew") || l.Contains("officer") || l.Contains("fans")) return "crew";
            if (l.Contains("injur") || l.Contains("hurt")) return "medkit";
            if (l.Contains("cash") || l.Contains("money") || l.Contains("£")) return "cur_cash";
            if (l.Contains("rep")) return "rep";
            if (l.Contains("intel")) return "cur_intel";
            if (l.Contains("calm") || l.Contains("order")) return "settle";
            return "flag";
        }

        // ---- start baseline (taken when a mission HUD is created) so the result can show real time and rewards
        static float startTime = -1f; static int startCash, startRep, startIntel; static bool hasStart;
        public static void MarkStart()
        {
            startTime = Time.time; var d = GameManager.Data; hasStart = d != null;
            if (d != null) { startCash = d.Money; startRep = d.Reputation; startIntel = d.CityIntel; }
        }

        /// <summary>
        /// Mockup 07 always shows a 2x2 scorecard and a rewards row. Callers that only pass text (the Matchday / Away ResultModal) or fewer
        /// stats get the missing cells from the live game: objective, time since the HUD came up, lads home (alive / fielded) and police heat;
        /// rewards = what the save gained since then (cash, rep, intel). Police results keep their own four stats.
        /// </summary>
        static void AutoFill(Wp15ResultSpec s, bool police)
        {
            if (string.IsNullOrEmpty(s.subtitle) && !string.IsNullOrEmpty(s.body)) s.subtitle = s.body.Split('\n')[0];
            if (police) return;
            var list = new System.Collections.Generic.List<(string label, string value)>();
            if (s.stats != null) list.AddRange(s.stats);
            bool Has(string key) { foreach (var st in list) if ((st.label ?? "").ToLowerInvariant().Contains(key)) return true; return false; }
            if (list.Count < 4 && !Has("objective")) list.Insert(0, ("Objectives", s.victory ? "Done" : "Failed"));
            if (list.Count < 4 && !Has("time"))
            {
                float t = startTime >= 0 ? Time.time - startTime : Time.timeSinceLevelLoad; int sec = Mathf.Max(0, Mathf.RoundToInt(t));
                list.Add(("Time", $"{sec / 60:00}:{sec % 60:00}"));
            }
            var bm = BattleManager.instance;
            if (list.Count < 4 && !Has("lad") && !Has("crew") && bm != null && bm.PlayerAgents != null && bm.PlayerAgents.Count > 0)
            {
                int alive = 0; foreach (var a in bm.PlayerAgents) if (a && a.IsAlive) alive++;
                list.Add(("Lads home", $"{alive} / {bm.PlayerAgents.Count}"));
            }
            var d = GameManager.Data;
            if (list.Count < 4 && !Has("heat") && d != null) list.Add(("Police heat", d.PoliceHeat <= 3 ? "Low" : d.PoliceHeat <= 6 ? "Medium" : "High"));
            s.stats = list.ToArray();
            if ((s.rewards == null || s.rewards.Length == 0) && hasStart && d != null)
            {
                int cash = d.Money - startCash, rep = d.Reputation - startRep, intel = d.CityIntel - startIntel;
                if (cash > 0 || rep > 0 || intel > 0 || s.victory)
                    s.rewards = new[]
                    {
                        new Wp15RewardItem("cur_cash", (cash >= 0 ? "+" : "") + cash.ToString("N0")),
                        new Wp15RewardItem("icon_rep", (rep >= 0 ? "+" : "") + rep.ToString("N0") + " rep"),
                        new Wp15RewardItem("cur_intel", (intel >= 0 ? "+" : "") + intel.ToString("N0") + " intel"),
                    };
            }
        }

        /// <summary>Motion pass 2: the trophy drops in from above, lands with an overshoot bounce and a gold burst (edit mode: in place).</summary>
        public static void TrophyDrop(RectTransform trophy, float delay)
        {
            if (!trophy) return;
            if (!Application.isPlaying || Wp15Motion.Reduced) return;
            Wp15Motion.SlideIn(trophy, new Vector2(0, 520), delay, .45f);
            Wp15Motion.FadeTo(Wp15Ui.Group(trophy), 0f, 1f, .12f, delay);
            Wp15Motion.Burst(trophy, Wp15Glass.Gold, 18, delay + .42f);
            Wp15Motion.Shake(trophy, 5f, .16f, delay + .42f);
        }

        public static void Show(Wp15ResultSpec s)
        {
            var T = Wp15Theme.Current;
            bool police = s.mode == Wp15HudMode.Police;
            Color verdict = s.victory ? (police ? Wp15Theme.Hex(0x9CC6FF) : Wp15Theme.Hex(0x7CF0AE)) : Wp15Theme.Hex(0xFF9BA1);
            Color verdictDeep = s.victory ? (police ? Wp15Theme.Hex(0x1A55B8) : Wp15Theme.Hex(0x0A5A2D)) : Wp15Theme.Hex(0x6E0F16);
            var safe = Wp15Popups.FullScreen("ResultScreen", new Color(.02f, .03f, .06f, .55f));
            var screen = safe.parent;
            // fully modal: an opaque blurred snapshot of the world (camera only, so the overlay HUD is not in it) under the dim
            Wp15Backdrop.Create(screen, new Color(.8f, .82f, .86f, 1f)).transform.SetAsFirstSibling();
            AutoFill(s, police);

            // left side wash in the verdict colour
            var wash = Wp15Ui.Image("Wash", screen, Wp15Atlas.Get("glow"), new Color(verdictDeep.r, verdictDeep.g, verdictDeep.b, .75f));
            { var w = wash.rectTransform; w.anchorMin = new Vector2(-.35f, -.2f); w.anchorMax = new Vector2(.55f, 1.2f); w.offsetMin = w.offsetMax = Vector2.zero; }
            wash.raycastTarget = false; wash.transform.SetSiblingIndex(2);   // backdrop, dim, wash

            // 24 Dec developer: no characters. Big 3D emblem: trophy on a win, broken flag on a defeat, over gold rays
            {
                if (s.victory)
                {
                    var rays = Wp15Ui.Image("Rays", safe, Wp15Anchor.TopLeft, 70, 400, 820, 820, Wp15Atlas.Get("rays"), new Color(1f, .84f, .47f, .22f));
                    rays.raycastTarget = false; rays.gameObject.AddComponent<Wp15Spin>().degreesPerSecond = 8f;
                }
                var halo = Wp15Ui.Image("Halo", safe, Wp15Anchor.TopLeft, 180, 510, 600, 600, Wp15Atlas.Get("glow"), s.victory ? new Color(1f, .78f, .35f, .45f) : new Color(.85f, .2f, .25f, .3f));
                halo.raycastTarget = false;
                var hero = Wp15Ui.Image("Emblem", safe, Wp15Anchor.TopLeft, 230, 560, 500, 500, Wp15Atlas.Icon(s.victory ? "trophy" : "flag_broken"), Color.white);
                hero.preserveAspect = true;
                var sh = hero.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .6f); sh.effectDistance = new Vector2(0, -30);
                if (s.victory) { TrophyDrop(hero.rectTransform, .1f); hero.gameObject.AddComponent<Wp15Breathe>().amount = .03f; }
            }

            // verdict
            var eb = Wp15Ui.Text(safe, (s.subtitle ?? (police ? "Police" : "Matchday")).ToUpperInvariant(), Wp15Anchor.TopLeft, 120, 100, 850, 36, 29, verdict);
            eb.characterSpacing = 18; eb.fontStyle = FontStyles.Bold; eb.enableAutoSizing = true; eb.fontSizeMin = 20; eb.textWrappingMode = TextWrappingModes.NoWrap;
            var title = Wp15Ui.Text(safe, s.title ?? (s.victory ? "Victory" : "Defeat"), Wp15Anchor.TopLeft, 110, 140, 880, 190, 170, Color.white, true);
            title.enableAutoSizing = true; title.fontSizeMin = 90; title.textWrappingMode = TextWrappingModes.NoWrap;
            { var lip = title.gameObject.AddComponent<Shadow>(); lip.effectColor = verdictDeep; lip.effectDistance = new Vector2(0, -8); }
            Wp15Motion.Punch(title.rectTransform, 1.15f);
            if (s.victory)
            {
                int st = s.stars >= 0 ? Mathf.Clamp(s.stars, 0, 3) : s.rewards != null && s.rewards.Length >= 3 ? 3 : 2;
                Wp15Premium.Stars(safe, Wp15Anchor.TopLeft, 120, 345, st, 3, 90);
                Wp15Premium.Confetti(screen);
                Wp15Fx.WinMoment();
                Wp15Motion.Burst(title.rectTransform, verdict, 16, .32f);
            }
            else { HooliganManager.Haptics.Heavy(); Wp15Motion.ScreenShake(safe, 14f, .3f, .25f); }

            // scorecard
            const float cw = 1300, ch = 1150;
            var card = Wp15Ui.Panel("Panel", safe, Wp15Anchor.TopRight, 60, 100, cw, ch);
            Wp15Motion.Open(card.rectTransform, Wp15Ui.Group(card.rectTransform), .08f, .9f);
            Wp15Ui.Text(card.transform, "Scorecard", Wp15Anchor.TopLeft, 60, 48, 800, 64, 55, T.text, true);
            var hair = Wp15Glass.Hairline(card.transform, .5f); Wp15Ui.FillWidth(hair.rectTransform, 60, 60, 140, 2);
            float y = 172;
            int n = s.stats != null ? s.stats.Length : 0;
            if (n > 0)
            {
                // 2-column grid placed by hand: a GridLayoutGroup had not run yet when StaggerIn read each cell's home position,
                // so every cell slid back to (0,0) and the labels / values were drawn on top of each other (Play capture 24 Dec)
                int rowsN = Mathf.Min((n + 1) / 2, 3); const float cellW = (cw - 120 - 20) / 2f, cellH = 130;
                var rows = new RectTransform[Mathf.Min(n, 6)];
                for (int i = 0; i < rows.Length; i++)
                {
                    var row = Wp15Ui.Image("Stat" + i, card.transform, Wp15Anchor.TopLeft, 60 + (i % 2) * (cellW + 20), y + (i / 2) * (cellH + 20), cellW, cellH, Wp15Glass.Row, new Color(1, 1, 1, .06f), false);
                    row.type = Image.Type.Sliced; rows[i] = row.rectTransform;
                    string ic = StatIcon(s.stats[i].label);
                    Wp15Ui.Image("Icon", row.transform, Wp15Anchor.Left, 10, 0, 110, 110, ic.StartsWith("cur_") ? Wp15Atlas.Get(ic) : Wp15Atlas.Icon(ic), Color.white).preserveAspect = true;
                    var lt = Wp15Ui.Text(row.transform, s.stats[i].label, Wp15Anchor.Left, 136, 0, 260, 110, 35, Wp15Glass.Body); lt.fontStyle = FontStyles.Bold; lt.enableAutoSizing = true; lt.fontSizeMin = 22;
                    var vt = Wp15Ui.Text(row.transform, s.stats[i].value, Wp15Anchor.Right, 30, 0, 200, 110, 50, ic == "heat" ? Wp15Glass.GoldLight : T.text, true, TextAlignmentOptions.MidlineRight);
                    vt.enableAutoSizing = true; vt.fontSizeMin = 28;
                    Wp15Motion.TryCountUp(vt, s.stats[i].value, .3f + i * Wp15Motion.Stagger, .55f);
                }
                Wp15Motion.StaggerIn(rows, new Vector2(80, 0), .25f);
                y += rowsN * 150 + 30;
            }
            else if (!string.IsNullOrEmpty(s.body))
            {
                var bt = Wp15Ui.Text(card.transform, s.body, Wp15Anchor.TopLeft, 60, y, cw - 120, 280, 35, Wp15Glass.Body, false, TextAlignmentOptions.TopLeft);
                bt.enableAutoSizing = true; bt.fontSizeMin = 22; y += 310;
            }
            if (s.rewards != null && s.rewards.Length > 0)
            {
                var rl = Wp15Ui.Text(card.transform, "REWARDS", Wp15Anchor.TopLeft, 60, y, 600, 32, 23, Wp15Glass.Gold); rl.characterSpacing = 18; rl.fontStyle = FontStyles.Bold;
                y += 50;
                var rw = Wp15Ui.Rect("Rewards", card.transform); Wp15Ui.FillWidth(rw, 60, 60, y, 210);
                { var hl = Wp15Ui.Row(rw, 20, TextAnchor.MiddleLeft, true); hl.childControlWidth = true; hl.childForceExpandWidth = true; }
                var pops = new RectTransform[s.rewards.Length];
                for (int i = 0; i < s.rewards.Length; i++)
                {
                    var tile = Wp15Popups.RewardTile(rw, s.rewards[i].sprite, s.rewards[i].amount, 300, 210);
                    var at = tile.GetComponentInChildren<TextMeshProUGUI>();
                    if (Wp15Motion.TryCountUp(at, s.rewards[i].amount, .55f + i * .1f)) Wp15Motion.Burst(tile, T.reward, 10, 1.2f + i * .1f, 160f);
                    Wp15Juice.FlyReward(tile, s.rewards[i].sprite, 1.35f + i * .15f);
                    pops[i] = tile;
                }
                for (int i = 0; i < pops.Length; i++) Wp15Flip.In(pops[i], .5f + i * .12f);   // motion pass 2: reward tiles flip in
                if (s.victory && s.rewards.Length >= 3) Wp15Motion.ScreenShake(safe, 8f, .2f, 1.25f);
                y += 240;
            }
            {   // career level bar
                var pm = police ? PlayerProgression.Mode.Police : PlayerProgression.Mode.Hooligan;
                bool trip = !police && !CityGameplay.HomeMode;   // 25 Dec: Home counts 1-7, a trip counts its own five Away levels
                int max = trip ? AwayTrips.Count : PlayerProgression.LevelCount(pm), lv = Mathf.Clamp(trip ? AwayTrips.Level(GameManager.Data) : PlayerProgression.Level(pm), 1, max);
                var lvText = Wp15Ui.Text(card.transform, $"Lv {lv}", Wp15Anchor.TopLeft, 60, y, 120, 44, 35, Wp15Glass.GoldLight, true);
                float fillTo = Mathf.Clamp01(lv / (float)max);
                var bar = Wp15Ui.Meter(card.transform, Wp15Anchor.TopLeft, 190, y + 14, cw - 520, 18, fillTo, Wp15Glass.Gold);
                if (Application.isPlaying && !Wp15Motion.Reduced)
                {   // motion pass 2: the XP bar fills with a count-up; a full bar flashes (level up)
                    bar.Animate(fillTo, .9f, 1f);
                    if (s.victory && lv > 1) Wp15Motion.CountUp(lvText, lv - 1, lv, .5f, 1.3f, "Lv {0:0}");
                    if (s.victory && fillTo >= .999f)
                    {
                        var fl = Wp15Ui.Image("LevelFlash", bar.transform, Wp15Atlas.Get("glow"), new Color(1f, .9f, .55f, .9f)); fl.raycastTarget = false; Wp15Ui.Fill(fl.rectTransform, -60, -40, -60, -40);
                        var fg = Wp15Ui.Group(fl); fg.alpha = 0f; Wp15Motion.FadeTo(fg, 0f, 1f, .12f, 1.9f); Wp15Motion.FadeTo(fg, 1f, 0f, .45f, 2.05f);
                        Wp15Motion.Burst((RectTransform)bar.transform, Wp15Glass.Gold, 16, 1.9f, 260f);
                    }
                }
                Wp15Ui.Text(card.transform, $"Level {lv} / {max}", Wp15Anchor.TopRight, 60, y, 250, 44, 30, Wp15Glass.GoldLight, true, TextAlignmentOptions.MidlineRight);
            }

            // buttons
            var buttons = Wp15Ui.Rect("Buttons", card.transform); Wp15Ui.FillWidth(buttons, 60, 60, ch - 50 - T.buttonLarge, T.buttonLarge);
            { var hl = Wp15Ui.Row(buttons, 30, TextAnchor.MiddleCenter, true); hl.childControlWidth = true; hl.childForceExpandWidth = true; }
            Wp15Button Add(string label, string icon, Wp15Accent accent, float flex, bool primary)
            {
                var b = Wp15Ui.Button(buttons, label, icon, accent, primary ? Wp15ButtonSize.Large : Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, 350);
                b.gameObject.AddComponent<LayoutElement>().flexibleWidth = flex;
                if (primary) b.Primary();
                return b;
            }
            Wp15Accent main = s.victory ? (police ? Wp15Accent.Police : Wp15Accent.Firm) : Wp15Accent.Firm;
            if (s.choices != null && s.choices.Length > 0)
            {
                int count = Mathf.Min(s.choices.Length, 4);
                for (int i = 0; i < count; i++)
                {
                    var c = s.choices[i]; bool last = i == count - 1;
                    var b = Add(c.label, c.icon, c.accent, last ? 2f : 1f, last);
                    if (!string.IsNullOrEmpty(c.tutorialId) && b.button) TutorialAnchor.Tag(b.button, c.tutorialId);
                    var act = c.action; b.Clicked += () => { Wp15Popups.Close(); s.onClosedByChoice?.Invoke(); act?.Invoke(); };
                }
                return;
            }
            if (s.onReplay != null) Add("Replay", "regroup", Wp15Accent.Steel, 1f, false).Clicked += () => { Wp15Popups.Close(); s.onReplay(); };
            if (s.onDouble != null) { var d = Add("Double", "ad", Wp15Accent.Reward, 1.2f, false); d.Clicked += () => { Wp15Popups.Close(); s.onDouble(); }; d.gameObject.AddComponent<Wp15Breathe>(); }
            Add("Continue", "play", main, 2f, true).Clicked += () => { Wp15Popups.Close(); s.onContinue?.Invoke(); };
        }
    }
}
