using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Rival gang turf. Crew standing inside raises a small world marker.
/// The city keeps running until the player taps that marker.
/// </summary>
public class GangArea : MonoBehaviour
{
    void OnEnable(){SceneRegistry<GangArea>.Add(this);}
    void OnDisable(){SceneRegistry<GangArea>.Remove(this);}
    private string _gangName;
    private float _radius;
    private float _detectRadius;
    private Color _color;
    private TextMeshPro _label;
    private GangScreenChoice _choice;
    private ReferenceTerritoryWash footprint;
    private bool _dismissed;

    public string GangName => _gangName;
    public Color ZoneColor => _color;
    public float Radius => _radius;
    public Bounds GroundBounds => new Bounds(transform.position, new Vector3(_radius * 2, 0, _radius * 2));
    float initialRadius;
    public void SetGrowth(int ticks)
    {
        if(initialRadius<=0)initialRadius=_radius;
        _radius=initialRadius*Mathf.Sqrt(2.5f)+Mathf.Clamp(ticks,0,5)*.9f;
        _detectRadius=Mathf.Max(_detectRadius,_radius*1.7f);
        var ring=transform.Find("ZoneRing");
        if(ring)ring.localScale=Vector3.one*(_radius/Mathf.Max(.1f,initialRadius));
        if (footprint) footprint.SetFootprint(GroundBounds);
    }
    public float DetectRadius => _detectRadius;

    public void Setup(string gangName, Vector3 center, float radius, Color color)
    {
        _gangName = gangName;
        _radius = radius;
        _detectRadius = Mathf.Max(radius * 2.2f, radius * 1.7f * 0.71f + 3.5f);
        _color = CrewKit.RivalColor(SanitizeGangColor(color),gangName);

        transform.position = GroundedCenter(center);
        if (NewCityHooligan.Active) { }   // 24 Dec: no translucent wash and no solid volume over the new city
        else if (gameObject.scene.name == "Gameplay")
            footprint = ReferenceTerritoryWash.Attach(gameObject, ReferenceTerritoryWash.RivalColor);
        else
            ZoneVolumeFactory.Create(transform, _color, radius, height: 2.6f);
        _label = ZoneLabelUtil.Create(transform, _gangName.ToUpperInvariant() + "\n<size=68%>RIVAL TURF</size>", 4.4f, 8.2f);
        _choice = gameObject.AddComponent<GangScreenChoice>();
        MiniMapIconFactory.Register(transform, MiniMapIconFactory.Kind.Gang, _gangName);
        SetGrowth(RivalGrowthSystem.GrowthTicks(GameManager.Data, _gangName));
    }

    private static Color SanitizeGangColor(Color c)
    {
        float lum = c.r * 0.3f + c.g * 0.6f + c.b * 0.1f;
        if (c.a < 0.01f || lum > 0.92f || lum < 0.08f)
            return new Color(0.9f, 0.15f, 0.15f, 1f);
        c.a = 1f;
        return c;
    }

    private Vector3 GroundedCenter(Vector3 center)
    {
        if (Physics.Raycast(center + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f))
            center.y = hit.point.y + 0.02f;
        return center;
    }

    void Update()
    {
        if (_label != null && Camera.main != null)
            _label.transform.rotation = Camera.main.transform.rotation;

        if (_choice == null || BattleManager.instance == null || string.IsNullOrEmpty(_gangName)) return;
        if(ModernCityHud.Instance){_choice.Hide();return;}
        bool offer = CrewInside().Count > 0 && !AlreadyFighting();
        if (!offer)
        {
            _dismissed = false;
            _choice.Hide();
            return;
        }
        if (!_dismissed && !_choice.IsOpen)
            _choice.Show(Confront, MoveOn, () => { _dismissed = true; _choice.Hide(); });
    }

    void Confront()
    {
        var crew = CrewInside();
        _choice.Hide();
        if (crew.Count == 0) return;
        BattleManager.instance?.AttackGang(_gangName, crew);
    }

    void MoveOn()
    {
        var crew = CrewInside();
        _choice.Hide();
        _dismissed = true;
        WalkOut(crew);
    }

    List<AgentController> CrewInside()
    {
        var found = new List<AgentController>();
        float limit = _radius;
        foreach (var agent in BattleManager.instance.PlayerAgents)
        {
            if (!agent || !agent.IsAlive || agent.IsActivityLocked) continue;
            Vector3 delta = agent.transform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude <= limit * limit) found.Add(agent);
        }
        return found;
    }

    bool AlreadyFighting()
    {
        foreach (var enemy in BattleManager.instance.EnemyAgents)
        {
            if (!enemy || !enemy.IsAlive || enemy.firmName != _gangName || !enemy.isHostile) continue;
            return true;
        }
        return false;
    }

    void WalkOut(List<AgentController> crew)
    {
        foreach (var agent in crew)
        {
            if (!agent || !agent.IsAlive) continue;
            Vector3 delta = agent.transform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.04f) delta = Vector3.forward;
            Vector3 dest = transform.position + delta.normalized * (_radius + 4f);
            dest.y = agent.transform.position.y;
            if (UnityEngine.AI.NavMesh.SamplePosition(dest, out var hit, 8f, UnityEngine.AI.NavMesh.AllAreas))
                dest = hit.position;
            agent.CommandMoveTo(dest);
        }
    }
}

/// <summary>Fight / Move On / Close, the same size as the Headquarters button, kept on the gang.</summary>
public sealed class GangScreenChoice : MonoBehaviour
{
    public bool IsOpen { get; private set; }
    Action _onClose;

    public void Show(Action onFight, Action onMove, Action onClose)
    {
        Show(gameObject.name, onFight, onMove, onClose);
    }

    public void Show(string title, Action onFight, Action onMove, Action onClose)
    {
        _onClose = onClose; IsOpen = true;
        WorldChoiceBar.Present(transform, title, () => { IsOpen = false; _onClose?.Invoke(); },
            ("FIGHT", new Color(0.72f, 0.14f, 0.14f), () => { IsOpen = false; onFight?.Invoke(); }),
            ("MOVE ON", new Color(0.16f, 0.38f, 0.62f), () => { IsOpen = false; onMove?.Invoke(); }));
    }

    public void Hide()
    {
        if (!IsOpen) return;
        IsOpen = false; var bar = GetComponent<WorldChoiceBar>(); if (bar) bar.Hide();
    }
}

public sealed class RecruitmentPin : MonoBehaviour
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
            var button = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled ? HooliganManager.UIKit.Wp15.Wp15SimpleHud.IconPin(_frame, "RecruitmentPin", "RECRUITMENT", LandscapeUI.Gold) : LandscapeUI.Button("RecruitmentPin", _frame, "RECRUITMENT", 0, 0, 210, 48);   // 23 Dec: icon pin, no text plate (client rule)
            button.onClick.AddListener(() => RecruitPackagePanel.Instance.Show(Point, "RECRUITMENT"));
            _pin = button.transform as RectTransform;
            if (!HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled) CityMissionHUD.Style(_pin);
            var label = button.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
            if (label) { label.color = Color.white; label.fontSize = 20f; }
        }
        Vector3 projected = cam.WorldToScreenPoint(transform.position + Vector3.up * 4f);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_frame, projected, null, out var local);
        float x = local.x - _frame.rect.xMin, y = _frame.rect.yMax - local.y;
        float pw = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled ? 72f : 210f, ph = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled ? 72f : 48f;
        var pinRect = new Rect(x - pw * .5f, y - ph * .5f, pw, ph);
        bool visible = (!ModernCityHud.Instance||ModernCityHud.InspectWorld)&&projected.z > 0.1f && x > 250f && x < _frame.rect.width - 190f && y > 120f && y < _frame.rect.height - 70f
            && !WorldButtonLayer.ChoiceCovers(pinRect) && !HooliganManager.UIKit.Wp15.Wp15SimpleHud.ModalOpen;
        _pin.gameObject.SetActive(visible);
        if (visible) LandscapeUI.Place(_pin, pinRect.x, pinRect.y, pw, ph);
    }

    void OnDestroy() { if (_pin) Destroy(_pin.gameObject); }
}

/// <summary>Same camera-facing title and buttons used when the crew meets a rival.</summary>
public sealed class WorldChoiceBar : MonoBehaviour
{
    public bool PriorityInteraction;
    /// <summary>When above zero, the title is a wide multi-line card of this width with a dark backing.</summary>
    public float WideTitle;
    public static void DismissCurrent(){if(activeChoice)activeChoice.Close();}
    static WorldChoiceBar activeChoice;
    HooliganManager.UIKit.Wp15.Wp15ChoiceCard _card;
    bool _open;
    bool _allowClose = true;
    Action _onClose;
    public bool IsOpen => _open;

    public static void Present(Transform anchor, string title, params (string label, Color color, Action action)[] options)
    {
        Present(anchor, title, true, null, options);
    }

    public static void Present(Transform anchor, string title, bool closable, params (string label, Color color, Action action)[] options)
    {
        Present(anchor, title, closable, null, options);
    }

    public static void Present(Transform anchor, string title, Action onClose, params (string label, Color color, Action action)[] options)
    {
        Present(anchor, title, true, onClose, options);
    }

    static void Present(Transform anchor, string title, bool closable, Action onClose, params (string label, Color color, Action action)[] options)
    {
        if (!anchor) return;
        var bar = anchor.GetComponent<WorldChoiceBar>() ?? anchor.gameObject.AddComponent<WorldChoiceBar>();
        if(activeChoice&&activeChoice!=bar)activeChoice.Close();
        activeChoice=bar;
        bar._allowClose = closable;
        bar._onClose = onClose;
        bar.Build(title, options);
    }

    void Build(string title, (string label, Color color, Action action)[] options)
    {
        Clear();
        _card = HooliganManager.UIKit.Wp15.Wp15ChoiceCard.Build(title, WideTitle > 0f, Face(), options, _allowClose);
        for (int i = 0; i < _card.Buttons.Count; i++)
        {
            var option = options[i]; var button = _card.Buttons[i];
            if(option.label=="START PATROL")TutorialAnchor.Tag(button,"rts.patrolConfirm");
            if(option.label=="CANCEL")TutorialAnchor.Tag(button,"rts.choiceCancel");
            GetComponent<StadiumMatchdayControl>()?.TagChoice(button,i);
            var act = option.action;
            button.onClick.AddListener(() => { AgentSelectionManager.ConsumeUiPointer(); Hide(); act?.Invoke(); });
        }
        if (_card.CloseButton) _card.CloseButton.onClick.AddListener(() => { AgentSelectionManager.ConsumeUiPointer(); Close(); });
        _open = true;
    }

    /// <summary>Who the card is about: a crew member's own avatar, else the firm / police emblem.</summary>
    Sprite Face()
    {
        var member = GetComponentInParent<AgentController>();
        if (member) { var own = UnitPortraits.For(member); if (own) return own; }
        var person = GetComponentInParent<EnemyController>();
        return person ? HooliganManager.UIKit.Wp15.Wp15Atlas.Icon(person.firmName == "POLICE" ? "helmet" : "user") : null;
    }

    void LateUpdate()
    {
        if (!_open || !_card) return;
        // Docked above the commands (never floats over the street), so it cannot slide under other panels or off the screen.
        bool visible = !HooliganManager.UIKit.ResultModal.IsOpen && (!AgentSelectionManager.BlocksWorldTap()||GuidedCityTutorial.AllowsWorldChoice);
        SetOn(visible);
        if (visible) WorldButtonLayer.CoverChoice(_card.CoverRect());
    }

    public void Hide() { _open = false; _onClose = null; SetOn(false); }

    public void CloseIfOpen() { if (_open) Close(); }
    void Close()
    {
        _open = false;
        SetOn(false);
        var callback = _onClose;
        _onClose = null;
        callback?.Invoke();
    }

    void SetOn(bool on) { if (_card && _card.gameObject.activeSelf != (on && _open)) _card.gameObject.SetActive(on && _open); }

    void Clear()
    {
        if (_card) Destroy(_card.gameObject);
        _card = null;
    }

    void OnDisable() { SetOn(false); }
    void OnDestroy() { Clear(); }
}

/// <summary>Camera-facing choice panel that stays in the world. The city keeps running.</summary>
public sealed class WorldChoicePanel : MonoBehaviour
{
    public bool IsOpen { get; private set; }
    TextMeshPro _title;

    public static WorldChoicePanel Create(Transform parent)
    {
        var root = new GameObject("WorldChoicePanel");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0f, 6.2f, 0f);
        var panel = root.AddComponent<WorldChoicePanel>();
        panel.BuildPlate();
        panel._title = PanelLabel(root.transform, "RIVAL", new Vector3(0f, 1.15f, -0.08f), 5.5f);
        panel._title.name = "Title";
        root.SetActive(false);
        return panel;
    }

    public void Show(string title, Action confront, Action moveOn, Action close)
    {
        if (_title) _title.text = title.ToUpperInvariant();
        ClearButtons();
        AddButton("CONFRONT", new Vector3(-2.15f, -0.15f, -0.12f), new Color(0.72f, 0.14f, 0.14f), confront);
        AddButton("LEAVE", new Vector3(0.15f, -0.15f, -0.12f), new Color(0.16f, 0.38f, 0.62f), moveOn);
        AddButton("CLOSE", new Vector3(2.15f, -0.15f, -0.12f), new Color(0.18f, 0.20f, 0.24f), close);
        IsOpen = true;
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        IsOpen = false;
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam || !IsOpen) return;
        transform.rotation = cam.transform.rotation;
        float distance = Vector3.Distance(cam.transform.position, transform.position);
        float scale = Mathf.Clamp(distance / 32f, 0.85f, 1.45f);
        transform.localScale = Vector3.one * scale;
    }

    void BuildPlate()
    {
        var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plate.name = "Plate";
        plate.transform.SetParent(transform, false);
        plate.transform.localScale = new Vector3(6.6f, 2.7f, 0.08f);
        var collider = plate.GetComponent<Collider>();
        if (collider) collider.enabled = false;
        Paint(plate.GetComponent<Renderer>(), new Color(0.05f, 0.06f, 0.08f, 1f));
    }

    void AddButton(string caption, Vector3 localPos, Color color, Action onPressed)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = caption;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(1.9f, 1.15f, 0.16f);
        Paint(go.GetComponent<Renderer>(), color);
        var box = go.GetComponent<BoxCollider>();
        if (box) box.size = new Vector3(1.15f, 1.35f, 2.4f);
        var button = go.AddComponent<WorldChoiceButton>();
        button.Bind(onPressed);
        PanelLabel(transform, caption, localPos + new Vector3(0f, 0f, -0.2f), 3.4f);
    }

    void ClearButtons()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (child.name == "Plate" || child.name == "Title") continue;
            Destroy(child.gameObject);
        }
    }

    static TextMeshPro PanelLabel(Transform parent, string text, Vector3 localPos, float size)
    {
        var label = ZoneLabelUtil.Create(parent, text, 0f, size);
        label.name = "Caption";
        label.transform.localPosition = localPos;
        label.transform.localRotation = Quaternion.identity;
        var billboard = label.GetComponent<ZoneLabelBillboard>();
        if (billboard) billboard.enabled = false;
        if (label.rectTransform) label.rectTransform.sizeDelta = new Vector2(8f, 2f);
        return label;
    }

    static void Paint(Renderer renderer, Color color)
    {
        if (!renderer) return;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (shader) renderer.material = new Material(shader) { color = color };
    }
}

public sealed class WorldChoiceButton : MonoBehaviour
{
    public bool IsLive => _action != null && gameObject.activeInHierarchy;
    Action _action;
    public void Bind(Action action) { _action = action; }
    public void Press() { if (IsLive) _action(); }
}

/// <summary>Small tappable marker in the city. Showing it does not pause the simulation.</summary>
[DefaultExecutionOrder(-20)]
public sealed class WorldInteractBubble : MonoBehaviour
{
    public bool PriorityInteraction;
    public bool IsLive { get; private set; }
    Action _onTap;
    Transform _ball;
    TextMeshPro _text;
    RectTransform _pin,_frame;
    TextMeshProUGUI _caption;

    public static WorldInteractBubble Create(Transform parent)
    {
        var root = new GameObject("InteractionBubble");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0f, 4.4f, 0f);
        var bubble = root.AddComponent<WorldInteractBubble>();

        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.SetParent(root.transform, false);
        ball.transform.localScale = Vector3.one * 1.25f;
        var renderer = ball.GetComponent<Renderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        if (shader) renderer.material = new Material(shader) { color = new Color(1f, 0.78f, 0.12f, 1f) };
        bubble._ball = ball.transform;

        bubble._text = ZoneLabelUtil.Create(root.transform, "TAP", 1.35f, 5.2f);
        root.SetActive(false);
        return bubble;
    }

    public void Show(string caption, Action onTap)
    {
        _onTap = onTap;
        IsLive = true;
        // Showing an available interaction must never execute its action or open
        // a management board. Use a small, deliberate world button without the
        // former yellow sphere and without a row of decisions at every venue.
        if(_ball)_ball.gameObject.SetActive(false);
        if(_text)_text.gameObject.SetActive(false);
        gameObject.SetActive(true);
        if(!_pin)
        {
            _frame=WorldButtonLayer.Frame();
            var button=LandscapeUI.Button("WorldInteraction",_frame,caption,0,0,184,48,"dark");
            _pin=button.transform as RectTransform;
            _caption=button.GetComponentInChildren<TextMeshProUGUI>();
            HooliganManager.UIKit.Wp15.Wp15ChoiceCard.SkinPin(button,"info");
            button.onClick.AddListener(Activate);
        }
        if(_caption)_caption.text=caption;
    }

    public void Hide()
    {
        if (!IsLive && !gameObject.activeSelf) return;
        IsLive = false;
        if(transform.parent)transform.parent.GetComponent<WorldChoiceBar>()?.Hide();
        _onTap = null;
        gameObject.SetActive(false);
        if(_pin)_pin.gameObject.SetActive(false);
    }

    public void Activate()
    {
        if (IsLive) _onTap?.Invoke();
    }

    void LateUpdate()
    {
        if(!IsLive||!_pin||!_frame||!Camera.main)return;
        var p=Camera.main.WorldToScreenPoint(transform.position);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_frame,p,null,out var local);
        float x=local.x-_frame.rect.xMin,y=_frame.rect.yMax-local.y;
        if (PriorityInteraction && p.z > 0)
        {
            x = Mathf.Clamp(x, 435f, _frame.rect.width - 350f);
            y = Mathf.Clamp(y, 230f, _frame.rect.height - 180f);
        }
        bool chosen=transform.parent&&transform.parent.GetComponent<WorldChoiceBar>()?.IsOpen==true;
        bool visible=(PriorityInteraction||!ModernCityHud.Instance||ModernCityHud.InspectWorld)&&!chosen&&!AgentSelectionManager.BlocksWorldTap()&&p.z>0&&x>110&&x<_frame.rect.width-110&&y>195&&y<_frame.rect.height-130;
        visible=visible&&(PriorityInteraction||!WorldButtonLayer.CoversCrew(new Rect(x-92,y-24,184,48))&&WorldAnnotationBudget.Reserve(Camera.main,transform.position,190,52));
        _pin.gameObject.SetActive(visible);
        if(visible)LandscapeUI.Place(_pin,x-92,y-24,184,48);
    }
    void OnDisable(){if(_pin)_pin.gameObject.SetActive(false);}
    void OnDestroy(){if(_pin)Destroy(_pin.gameObject);}
}
