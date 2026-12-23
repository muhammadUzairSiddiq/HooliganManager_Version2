using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections.Generic;

/// <summary>Hosts late-created gameplay widgets in reserved landscape slots without changing their gameplay logic.</summary>
public sealed class LandscapeBattleHUD : MonoBehaviour
{
    public RectTransform frame, objectiveSlot, heatSlot;
    public TextMeshProUGUI cash, reputation;
    public GameObject result, pause;
    bool objectivePlaced, heatPlaced;
    float nextScan, nextLegacySearch;
    public static LandscapeBattleHUD Instance { get; private set; }
    void Awake() { Instance = this; }
    void OnEnable() { HooliganManager.MobileLifecycle.PushBack(HandleBack); }
    void OnDisable() { HooliganManager.MobileLifecycle.RemoveBack(HandleBack); }
    void OnDestroy() { if (Instance == this) Instance = null; }
    // Last values shown: the strings are rebuilt only when these change (they allocated every frame).
    long shownCash = long.MinValue; int shownReputation = int.MinValue, shownLevel = int.MinValue;
    GameObject legacyLevel, legacyHeat;
    static GameObject adoptedLevel, adoptedHeat;
    /// <summary>Creators of the legacy LevelPanel/HeatBar hand them over, so no name search is needed.</summary>
    public static void AdoptLegacy(GameObject widget)
    {
        if (!widget) return;
        if (widget.name == "LevelPanel") adoptedLevel = widget; else if (widget.name == "HeatBar") adoptedHeat = widget;
    }
    RectTransform battleRoot;
    readonly Dictionary<RectTransform, RectState> authored = new Dictionary<RectTransform, RectState>();

    struct RectState
    {
        public Vector2 position, size;
        public RectState(RectTransform value) { position=value.anchoredPosition; size=value.sizeDelta; }
    }

    void LateUpdate()
    {
        FitResponsiveEdges();
        var d=GameData.instance?.PlayerData;
        long money=(long)(d?.Money??0)+(long)(BattleManager.instance?.sessionMoneyEarned??0);
        if(cash&&money!=shownCash){shownCash=money;cash.text="£"+money.ToString("N0");}
        if(reputation)
        {
            int rep=d?.Reputation??0,level=d?.CurrentLevel??1;
            if(rep!=shownReputation||level!=shownLevel||!reputation.richText)
            {
                shownReputation=rep;shownLevel=level;
                reputation.richText=true;
                reputation.text="<color=#9BADB5>Reputation</color>  <color=#E8BA5A>"+rep+"</color>"
                    +"     <color=#9BADB5>Level</color>  <color=#E8F0F4>"+level+"</color>";
            }
        }
        if(Time.unscaledTime>=nextScan)
        {
            nextScan=Time.unscaledTime+.35f;
            if(CityGameplay.Instance)
            {
                // The city uses the command desk and top heat indicator. Keep legacy
                // gameplay widgets out of the hierarchy's visible layout. Known widgets are
                // re-checked directly; the scene-wide name search runs only every 3 s while
                // one is still unknown (it cost a frame spike every 0.35 s).
                if(!legacyLevel&&adoptedLevel)legacyLevel=adoptedLevel;
                if(!legacyHeat&&adoptedHeat)legacyHeat=adoptedHeat;
                if(legacyLevel&&legacyLevel.activeSelf)legacyLevel.SetActive(false);
                if(legacyHeat&&legacyHeat.activeSelf)legacyHeat.SetActive(false);
                if((!legacyLevel||!legacyHeat)&&Time.unscaledTime>=nextLegacySearch)
                {
                    nextLegacySearch=Time.unscaledTime+3f;
                    if(!legacyLevel){legacyLevel=GameObject.Find("LevelPanel");if(legacyLevel)legacyLevel.SetActive(false);}
                    if(!legacyHeat){legacyHeat=GameObject.Find("HeatBar");if(legacyHeat)legacyHeat.SetActive(false);}
                }
            }
            else
            {
                if(!objectivePlaced) objectivePlaced=Dock("LevelPanel",objectiveSlot,260,118);
                if(!heatPlaced) heatPlaced=Dock("HeatBar",heatSlot,260,40);
            }
        }
    }

    /// <summary>Back owner: MobileLifecycle calls this (registered via PushBack); this HUD no longer reads Escape itself.</summary>
    public bool HandleBack()
    {
        if(GameFeedback.SettingsOpen){GameFeedback.CloseSettings();return true;}
        var controller=BattlePauseMenuController.instance;
        if(!controller)return false;
        if(controller.IsVisible)controller.Hide();else controller.Show();
        return true;
    }

    /// <summary>Re-capture authored positions after runtime HUD builders reposition widgets.</summary>
    public void RefreshAuthoredLayout()
    {
        authored.Clear();
        battleRoot = frame ? frame.Find("BattleHUD") as RectTransform : null;
        if (!battleRoot) return;
        foreach (Transform child in battleRoot)
            if (child is RectTransform rt) authored[rt] = new RectState(rt);
    }

    /// <summary>Preserves the authored layout while using all spare safe-area width/height.</summary>
    void FitResponsiveEdges()
    {
        if (!frame) return;
        if (!battleRoot)
        {
            battleRoot = frame.Find("BattleHUD") as RectTransform;
            if (!battleRoot) return;
            foreach (Transform child in battleRoot)
                if (child is RectTransform rt) authored[rt] = new RectState(rt);
        }

        float width = Mathf.Max(1600f, frame.rect.width);
        float height = Mathf.Max(900f, frame.rect.height);
        battleRoot.anchorMin = battleRoot.anchorMax = battleRoot.pivot = new Vector2(0, 1);
        battleRoot.anchoredPosition = Vector2.zero;
        battleRoot.sizeDelta = new Vector2(width, height);
        float dx = width - 1600f, dy = height - 900f;

        foreach (var pair in authored)
        {
            var rt = pair.Key;
            if (!rt) continue;
            // Runtime command strip is positioned below after responsive pinning.
            if (rt.name == "Move" || rt.name == "Attack") continue;
            var state = pair.Value;
            float horizontal = HorizontalPin(rt.name);
            float vertical = BottomPinned(rt.name) ? 1f : 0f;
            rt.anchoredPosition = state.position + new Vector2(dx * horizontal, -dy * vertical);
            rt.sizeDelta = state.size;
            if (rt.name == "TopBar")
            {
                rt.anchoredPosition = new Vector2(0, state.position.y);
                rt.sizeDelta = new Vector2(width, state.size.y);
            }
        }

        PositionCommand("Move",365,dx,dy);
        PositionCommand("Attack",505,dx,dy);
        PositionCommand("Guard",645,dx,dy);
        PositionCommand("Patrol",785,dx,dy);
        PositionCommand("Talk",645,dx,dy);
        PositionCommand("Capture",925,dx,dy);
        PositionCommand("Actions",925,dx,dy);
        PositionCommand("Retreat",1065,dx,dy);
    }

    void PositionCommand(string name, float x, float dx, float dy)
    {
        var rt = battleRoot.Find(name) as RectTransform;
        if (!rt || !rt.gameObject.activeSelf) return;
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x + dx * .5f, -(812f + dy));
        rt.sizeDelta = new Vector2(name=="Retreat"?140f:130f, 54f);
        rt.localScale = Vector3.one;
    }

    static float HorizontalPin(string name)
    {
        switch (name)
        {
            case "Pause": case "EnemyCount": case "ObjectiveSlot": case "HeatSlot":
            case "CenterCamera": case "CameraSetup": case "RecenterCamera": return 1f;
            case "Cash": case "Reputation": case "CompactHeat": return .58f;
            case "Timer": case "Round": return .78f;
            case "SelectionStatus": case "Talk": case "Capture": case "Actions": case "Retreat": case "Controls": return .5f;
            default: return 0f;
        }
    }

    static bool BottomPinned(string name)
    {
        switch (name)
        {
            case "SelectionStatus": case "Talk": case "Capture": case "Actions": case "Retreat": case "Controls":
            case "Joystick": case "CenterCamera": case "CameraSetup": case "RecenterCamera": return true;
            default: return false;
        }
    }
    static bool Dock(string name, RectTransform slot, float width, float height)
    {
        var go = GameObject.Find(name);
        if (!go || !slot) return false;
        var rt = go.transform as RectTransform;
        if (!rt) return false;
        rt.SetParent(slot, false);
        LandscapeUI.Place(rt, 0, 0, width, height);
        foreach (var graphic in go.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
        if (name == "LevelPanel")
        {
            var title = go.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
            if (title)
            {
                title.fontSize = 20;
                title.enableAutoSizing = true;
                title.fontSizeMax = 20;
                title.fontSizeMin = 16;
            }
            var obj = go.transform.Find("Obj")?.GetComponent<TextMeshProUGUI>();
            if (obj)
            {
                obj.fontSize = 15;
                obj.enableAutoSizing = true;
                obj.fontSizeMax = 15;
                obj.fontSizeMin = 13;
                obj.overflowMode = TextOverflowModes.Ellipsis;
                var le = obj.GetComponent<LayoutElement>();
                if (le) le.preferredHeight = 40;
            }
        }
        return true;
    }
}
