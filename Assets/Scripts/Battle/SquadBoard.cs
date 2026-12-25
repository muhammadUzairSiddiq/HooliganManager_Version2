using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>City squad sheet and the paid recovery ward beside the hospital.</summary>
public sealed class SquadBoard : MonoBehaviour
{
    public static SquadBoard Instance { get; private set; }
    GameObject _root;
    RectTransform _list;
    string _tab = "active";
    bool _ward;
    public bool IsOpen=>_root&&_root.activeInHierarchy;
    public void Close(){if(_root)_root.SetActive(false);}

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void ShowSquad() { _ward = false; _tab = "active"; Open(); }
    public void ShowWard() { _ward = true; _tab = "injured"; Open(); }

    void Open()
    {
        var hud = FindFirstObjectByType<LandscapeBattleHUD>();
        if (!hud || !hud.frame) return;
        if (!_root) Build(hud.frame);
        CityUiSheets.Open(this,Close);
        _root.SetActive(true);
        _root.transform.SetAsLastSibling();
        Refresh();
    }

    void Build(Transform frame)
    {
        var panel = LandscapeUI.Panel("SquadBoard", frame, 280, 120, 1040, 680, true);
        _root = panel.gameObject;
        var over = _root.AddComponent<Canvas>(); over.overrideSorting = true; over.sortingOrder = 19000; _root.AddComponent<UnityEngine.UI.GraphicRaycaster>();   // 25 Dec: above the minimap (it covered the board's corner)
        LandscapeUI.Text("Title", panel.transform, "SQUAD", 24, 16, 520, 36, 28, null, true);
        LandscapeUI.Button("Close", panel.transform, "CLOSE", 880, 14, 136, 42)
            .onClick.AddListener(() => _root.SetActive(false));
        var hint = LandscapeUI.Text("FocusHint", panel.transform, "DOUBLE-TAP A MEMBER TO RECENTER THE CAMERA", 24, 108, 820, 22, 15, LandscapeUI.Muted, true);
        hint.alignment = TextAlignmentOptions.Left;
        string[] tabs = { "active", "injured", "fallen", "upgrades" };
        string[] labels = { "ACTIVE", "RECOVERING", "FALLEN", "UPGRADES" };
        for (int i = 0; i < tabs.Length; i++)
        {
            string tab = tabs[i];
            LandscapeUI.Button("Tab" + tab, panel.transform, labels[i], 24 + i * 168, 62, 160, 40, "dark")
                .onClick.AddListener(() => { _ward = false; _tab = tab; Refresh(); });
        }
        _list = LandscapeUI.Scroll("Roster", panel.transform, 16, 136, 1008, 526).content;
    }

    void Refresh()
    {
        if (!_list) return;
        var title = _root.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
        if (title) title.text = _ward ? "RECOVERY WARD" : "SQUAD";
        foreach (var t in new[] { "active", "injured", "fallen", "upgrades" }) _root.transform.Find("Tab" + t)?.GetComponent<LandscapeButtonPolish>()?.SetSelected((_ward ? "injured" : _tab) == t);
        LandscapeUI.Clear(_list);
        var d = GameManager.Data;
        if (d?.RecruitedAgents == null) return;
        int rows = 0;   // (childCount still holds the rows Clear is about to destroy)
        foreach (var agent in d.RecruitedAgents)
        {
            if (agent == null) continue;
            if (_ward || _tab == "injured")
            {
                if (!agent.NeedsCare) continue;
            }
            else if (_tab == "fallen")
            {
                if (!agent.IsDown) continue;
            }
            else if (_tab == "active")
            {
                if (!agent.IsAlive || agent.CurrentHp < agent.MaxHp) continue;
            }
            AddRow(agent, d); rows++;
        }
        if (rows == 0)
            LandscapeUI.Text("Empty", _list, _tab == "upgrades" ? "NO CREW TO TRAIN" : _ward || _tab == "injured" ? "Everyone is fit. Hurt lads show up here." : _tab == "fallen" ? "Nobody is down." : "No fit lads right now.", 12, 12, 900, 48, 22, LandscapeUI.Muted);
    }

    void AddRow(AgentData agent, PlayerData d)
    {
        float rowH = _tab == "upgrades" && !_ward ? 188 : 112;
        var row = LandscapeUI.Panel("Member", _list, 0, 0, 980, rowH, true);
        LandscapeUI.LayoutSize(row.gameObject, 980, rowH);
        string state = agent.IsDown ? "DOWN" : agent.CurrentHp < agent.MaxHp ? "INJURED" : "FIT";
        Color stateColor = agent.IsDown ? LandscapeUI.Red : agent.CurrentHp < agent.MaxHp ? LandscapeUI.Gold : LandscapeUI.Green;
        LandscapeUI.Text("Name", row.transform, agent.AgentName.ToUpperInvariant(), 16, 8, 360, 28, 22, null, true);
        var focusHint = LandscapeUI.Text("FocusLine", row.transform, "DOUBLE-TAP RECENTERS ON " + agent.AgentName.ToUpperInvariant(), 16, rowH - 28, 700, 20, 13, LandscapeUI.Muted, true);
        focusHint.raycastTarget = false;
        var hit = LandscapeUI.Button("FocusHit", row.transform, "", 8, 4, 720, 56, "dark");
        var hitImage = hit.targetGraphic as Image;
        if (hitImage) hitImage.color = new Color(1f, 1f, 1f, 0.01f);
        var tapped = agent;
        hit.onClick.AddListener(() => TapMember(tapped));
        LandscapeUI.Text("State", row.transform, state + "   LV " + agent.FightLevel + "   WINS " + agent.FightWins, 16, 36, 420, 22, 16, stateColor, true);
        LandscapeUI.Text("Hp", row.transform, $"HP {Mathf.Max(0, agent.CurrentHp):0}/{agent.MaxHp:0}   POW {agent.Strength:0}   SPD {agent.Speed:0.0}", 440, 12, 320, 22, 16, LandscapeUI.Muted);
        LandscapeUI.Text("Mind", row.transform, $"STA {agent.Stamina:0}/{Mathf.Max(1f, agent.MaxStamina):0}   INT {agent.Intelligence}", 440, 36, 320, 22, 16, LandscapeUI.Muted);
        if (agent.NeedsCare)
        {
            int cost = SquadCare.RecoveryCost(agent, d);
            var pay = LandscapeUI.Button("Recover", row.transform, "RECOVER  £" + cost.ToString("N0"), 760, 22, 200, 48, "green");
            pay.interactable = d.Money >= cost;
            var who = agent;
            pay.onClick.AddListener(() => { if (SquadCare.Recover(who, SquadCare.RecoveryCost(who, GameManager.Data))) Refresh(); });
        }
        if (_tab != "upgrades" || _ward) return;
        string[] stats = { "health", "power", "speed", "stamina", "intel" };
        string[] names = { "HEALTH", "POWER", "SPEED", "STAMINA", "INTEL" };
        int[] ranks = { agent.HealthRank, agent.PowerRank, agent.SpeedRank, agent.StaminaRank, agent.IntelRank };
        for (int i = 0; i < stats.Length; i++)
        {
            int cost = SquadCare.UpgradeCost(ranks[i]);
            string label = ranks[i] >= 8 ? names[i] + " MAX" : names[i] + "  £" + cost.ToString("N0");
            var button = LandscapeUI.Button(stats[i], row.transform, label, 16 + i * 190, 72, 180, 76, "dark");
            button.interactable = ranks[i] < 8 && d.Money >= cost;
            string stat = stats[i];
            var who = agent;
            button.onClick.AddListener(() => { if (SquadCare.Upgrade(who, stat)) Refresh(); });
        }
    }

    static AgentData _rowTap;
    static float _rowTapAt;

    void TapMember(AgentData data)
    {
        bool second = data != null && _rowTap == data && Time.unscaledTime - _rowTapAt <= 0.35f;
        _rowTap = data;
        _rowTapAt = Time.unscaledTime;
        if (!second) return;
        var body = LiveBody(data);
        if (!body) return;
        if (_root) _root.SetActive(false);
        CameraPanTouchOnly.Instance?.FocusOn(body.transform.position);
    }

    static AgentController LiveBody(AgentData data)
    {
        var battle = BattleManager.instance;
        if (battle == null || data == null) return null;
        foreach (var agent in battle.PlayerAgents)
            if (agent && agent.Data == data) return agent;
        return null;
    }
}

/// <summary>Screen pin for the recovery yard beside the hospital.</summary>
public sealed class RecoveryWardPin : MonoBehaviour
{
    public Vector3 Point;
    RectTransform _pin, _frame;

    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam) return;
        if (!_pin)
        {
            _frame = WorldButtonLayer.Frame();
            if (!_frame) return;
            var button = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled ? HooliganManager.UIKit.Wp15.Wp15SimpleHud.IconPin(_frame, "RecoveryWardPin", "RECOVERY WARD", LandscapeUI.Gold) : LandscapeUI.Button("RecoveryWardPin", _frame, "RECOVERY WARD", 0, 0, 230, 48);   // 23 Dec: icon pin, no text plate (client rule)
            button.onClick.AddListener(() =>
            {
                var board = SquadBoard.Instance ?? FindFirstObjectByType<CityGameplay>()?.gameObject.AddComponent<SquadBoard>();
                board.ShowWard();
                CameraPanTouchOnly.Instance?.FocusOn(Point);
            });
            _pin = button.transform as RectTransform;
            if (!HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled) CityMissionHUD.Style(_pin);
            var label = button.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
            if (label) { label.color = Color.white; label.fontSize = 18f; }
        }
        Vector3 projected = cam.WorldToScreenPoint(transform.position + Vector3.up * 4f);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_frame, projected, null, out var local);
        float x = local.x - _frame.rect.xMin, y = _frame.rect.yMax - local.y;
        float pw = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled ? 72f : 230f, ph = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled ? 72f : 48f;
        var pinRect = new Rect(x - pw * .5f, y - ph * .5f, pw, ph);
        bool visible = projected.z > 0.1f && x > 250f && x < _frame.rect.width - 190f && y > 100f && y < _frame.rect.height - 80f
            && !WorldButtonLayer.ChoiceCovers(pinRect) && !HooliganManager.UIKit.Wp15.Wp15SimpleHud.ModalOpen;
        _pin.gameObject.SetActive(visible);
        if (visible) LandscapeUI.Place(_pin, pinRect.x, pinRect.y, pw, ph);
    }

    void OnDestroy() { if (_pin) Destroy(_pin.gameObject); }
}
