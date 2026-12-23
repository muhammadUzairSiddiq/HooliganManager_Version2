using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum CityNewsChannel { General, Crew, Arrival, Raid, Mission, Police, Economy }

[Serializable]
public sealed class CityNewsRecord
{
    public string message,uniqueKey,place;
    public CityNewsChannel channel;
    public bool critical;
    public long utcTicks;
    public int clockSeconds,repeats=1;
}

/// <summary>Bounded campaign-owned news, independent of command targeting and pause.</summary>
public sealed class CityNewsFeed:MonoBehaviour
{
    public const int MaximumEntries=64;
    public const string ExpandedPreferenceKey="City.NewsFeed.Expanded.v1";
    public static CityNewsFeed Instance{get;private set;}
    public static bool IsExpanded=>Instance&&Instance.expanded&&Instance.panel&&Instance.panel.gameObject.activeInHierarchy;
    public RectTransform HeaderTarget=>header?header.GetComponent<RectTransform>():null;
    public RectTransform ToggleTarget=>HeaderTarget;
    public RectTransform PanelBounds=>panel;
    public int EntryCount=>data?.CityNews?.Count??0;
    public int VisibleRowCount=>rows.Count;
    public int UnreadCount=>unread;
    public IReadOnlyList<CityNewsRecord> Entries=>data?.CityNews;
    public bool ExpandedInRail => expanded;
    const int Width = ReferenceHudSkin.RailWidth;
    const int HeaderHeight = ReferenceHudSkin.HeaderHeight;
    const int ExpandedHeight = ReferenceHudSkin.NewsHeight;
    const int MessageWidth = Width - 111;
    RectTransform panel;
    Button header;
    TextMeshProUGUI headerLabel, toggleLabel;
    GameObject body;
    ScrollRect scroll;
    PlayerData data;
    readonly List<Row> rows=new List<Row>(MaximumEntries);
    readonly List<CityNewsRecord> visibleHistory = new(MaximumEntries);
    readonly HashSet<int> casualties=new HashSet<int>();
    readonly Queue<int> casualtyOrder=new Queue<int>();
    readonly Vector3[] corners=new Vector3[4];
    string session=Guid.NewGuid().ToString("N");
    bool expanded,dirty,savePending,scrollLatest;
    float nextRefresh,nextSave;
    int unread;
    sealed class Row{public GameObject root;public TextMeshProUGUI clock,text;public RawImage icon;}

    public static CityNewsFeed Ensure()
    {
        if(Instance)return Instance;
        if(!CityGameplay.Instance)return null;
        return new GameObject("City News Feed").AddComponent<CityNewsFeed>();
    }
    void Awake()
    {
        if(Instance&&Instance!=this){Destroy(gameObject);return;}Instance=this;
        expanded=!HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled&&PlayerPrefs.GetInt(ExpandedPreferenceKey,1)!=0;   // 23 Dec simple HUD: starts collapsed, the newest lines show as toasts
        scrollLatest=expanded;Build();BindCampaign();
    }
    void OnDestroy(){Flush();if(Instance==this)Instance=null;}
    void OnDisable(){Flush();}
    void BindCampaign()
    {
        var current=GameManager.Data;if(ReferenceEquals(data,current))return;
        Flush();savePending=false;data=current;casualties.Clear();casualtyOrder.Clear();unread=0;
        if(data!=null){data.CityNews??=new List<CityNewsRecord>();data.CityNews.RemoveAll(r=>r==null||string.IsNullOrWhiteSpace(r.message));while(data.CityNews.Count>MaximumEntries)data.CityNews.RemoveAt(0);}
        dirty=true;
    }
    /// <summary>Last posted lines (newest last) for QA fixtures; not saved.</summary>
    public static readonly System.Collections.Generic.List<string> Recent=new System.Collections.Generic.List<string>();
    public static bool Post(string message,CityNewsChannel channel=CityNewsChannel.General,bool critical=false,string uniqueKey=null)
    {if(!string.IsNullOrWhiteSpace(message)){Recent.Add(message);if(Recent.Count>40)Recent.RemoveAt(0);}var feed=Ensure();return feed&&feed.Add(message,channel,critical,uniqueKey);}
    bool Add(string message,CityNewsChannel channel,bool critical,string uniqueKey)
    {
        if(string.IsNullOrWhiteSpace(message))return false;
        if(!PoliceCityMode.Active&&!PlayerProgression.IsUnlocked(PlayerProgression.F.Feed))return false;   // progression: the event feed opens at level 5
        BindCampaign();if(data==null)return false;
        message=message.Trim();if(message.Length>400)message=message.Substring(0,397)+"...";
        var history=data.CityNews;
        if(!string.IsNullOrEmpty(uniqueKey))for(int i=history.Count-1;i>=0;i--)if(history[i].uniqueKey==uniqueKey)return false;
        long now=DateTime.UtcNow.Ticks;
        if(string.IsNullOrEmpty(uniqueKey)&&history.Count>0)
        {
            var latest=history[history.Count-1];
            if(latest.message==message&&latest.channel==channel&&now-latest.utcTicks<TimeSpan.TicksPerSecond*8)
            {latest.repeats=Mathf.Min(999,latest.repeats+1);latest.utcTicks=now;MarkChanged();return true;}
        }
        history.Add(new CityNewsRecord{message=message,channel=channel,critical=critical,uniqueKey=uniqueKey,utcTicks=now,clockSeconds=(int)Time.timeSinceLevelLoad,place=PoliceCityMode.Active?"POLICE":CityGameplay.HomeMode?"HOME":"AWAY"});
        if(HooliganManager.UIKit.Wp15.Wp15FeedToasts.City)HooliganManager.UIKit.Wp15.Wp15FeedToasts.City.Push(Compact(message),critical);
        while(history.Count>MaximumEntries)history.RemoveAt(0);
        MarkChanged();return true;
    }
    void MarkChanged(){dirty=savePending=true;unread=Mathf.Min(999,unread+1);nextSave=Time.unscaledTime+1;}
    public static void ReportCasualty(AgentController member)
    {
        if(!member||member.Data==null)return;var feed=Ensure();if(!feed)return;feed.BindCampaign();
        int actorId=member.StableId();if(feed.casualties.Contains(actorId))return;
        if(feed.casualties.Count>=128)feed.casualties.Remove(feed.casualtyOrder.Dequeue());
        feed.casualties.Add(actorId);feed.casualtyOrder.Enqueue(actorId);
        // The existing game treats a fallen member as recoverable; report the
        // actual downed state without inventing irreversible roster deletion.
        feed.Add(member.Data.AgentName+" is down. Their current order has ended; check crew recovery before sending another team.",CityNewsChannel.Crew,true,"casualty:"+feed.session+":"+member.Data.AgentId);
    }
    public static CityNewsChannel ClassifyChannel(string message)
    {
        if(string.IsNullOrWhiteSpace(message))return CityNewsChannel.General;
        string m=message.ToUpperInvariant();
        if(m.Contains("RAID")||m.Contains("LOOT"))return CityNewsChannel.Raid;
        if(m.Contains("ARRIV")||m.Contains("TRAIN")||m.Contains("STATION WAVE"))return CityNewsChannel.Arrival;
        if(m.Contains("POLICE")||m.Contains("ARREST")||m.Contains("OFFICER")||m.Contains("PATROL"))return CityNewsChannel.Police;
        if(m.Contains("MATCHDAY")||m.Contains("MISSION")||m.Contains("STADIUM")||m.Contains("ESCORT"))return CityNewsChannel.Mission;
        if(m.Contains("SUPPL")||m.Contains("TRADE")||m.Contains("INCOME")||m.Contains("SHOP")||m.Contains("BUILT"))return CityNewsChannel.Economy;
        if(m.Contains("CREW")||m.Contains("MEMBER")||m.Contains("RECRUIT")||m.Contains("RECOVER"))return CityNewsChannel.Crew;
        return CityNewsChannel.General;
    }
    public void Toggle()=>SetVisible(!expanded);
    public void SetVisible(bool visible)
    {
        expanded=visible;PlayerPrefs.SetInt(ExpandedPreferenceKey,visible?1:0);
        if(visible)scrollLatest=true;
        AgentSelectionManager.ConsumeUiPointer();dirty=true;
    }
    public bool TryGetScreenBounds(out Rect bounds)
    {
        bounds=default;if(!panel||!panel.gameObject.activeInHierarchy)return false;
        panel.GetWorldCorners(corners);bounds=Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);return true;
    }
    void Update()
    {
        BindCampaign();
        bool suppressed=!GuidedCityTutorial.AllowsFeature("news")||LiveMiniMap.IsExpanded||GameFeedback.SettingsOpen||GamePopup.AnyOpen||
            (ModernCityHud.Instance&&(ModernCityHud.Instance.SheetOpen||ModernCityHud.Instance.OrdersOpen))||
            (SquadBoard.Instance&&SquadBoard.Instance.IsOpen);
        if(panel.gameObject.activeSelf==suppressed)panel.gameObject.SetActive(!suppressed);
        if(dirty&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.1f;Render();}
        if(savePending&&Time.unscaledTime>=nextSave)Flush();
    }
    void Flush()
    {if(!savePending||data==null||!ReferenceEquals(data,GameManager.Data))return;savePending=false;GameManager.Save();}
    void Build()
    {
        var canvasObject=new GameObject("CityNewsFeedCanvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvasObject.transform.SetParent(transform,false);
        var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=14100;
        LandscapeUI.ConfigureLandscapeScaler(canvasObject.GetComponent<CanvasScaler>());
        var safe=LandscapeUI.Rect("SafeArea",canvas.transform,0,0,1600,900);LandscapeUI.Stretch(safe);
        var frame=LandscapeUI.Rect("Landscape",safe,0,0,1600,900);var viewport=safe.gameObject.AddComponent<LandscapeViewport>();viewport.frame=frame;viewport.Fit();
        var card = LandscapeUI.Panel("NewsFeed",frame,ReferenceHudSkin.RailX,ReferenceHudSkin.NewsTop,Width,ExpandedHeight,true);
        panel = card.rectTransform; HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(panel.gameObject, HooliganManager.UIKit.Wp15.Wp15HudGate.Feed);   // 23 Dec progression: event feed from its level
        ReferenceHudSkin.RailFrame(card);
        ReferenceHudSkin.Header(panel, HeaderHeight);
        header=LandscapeUI.Button("NewsToggle",panel,"EVENT FEED",4,1,Width-8,HeaderHeight-2);
        ((Image)header.targetGraphic).color=Color.clear;
        TutorialAnchor.Tag(header,"city.news");
        header.onClick.AddListener(Toggle);
        headerLabel=header.GetComponentInChildren<TextMeshProUGUI>();
        LandscapeUI.Place(headerLabel.rectTransform, 8, 0, Width-64, HeaderHeight-2);
        headerLabel.alignment=TextAlignmentOptions.Left;
        headerLabel.fontSizeMin=18;headerLabel.fontSizeMax=23;
        ReferenceHudSkin.Type(headerLabel);
        toggleLabel=LandscapeUI.Text("ToggleMark",header.transform,"−",Width-48,0,32,HeaderHeight-2,24,
            LandscapeUI.Muted,true,TextAlignmentOptions.Center);
        body=LandscapeUI.Rect("NewsBody",panel,6,HeaderHeight+5,Width-12,ExpandedHeight-HeaderHeight-12).gameObject;
        scroll=LandscapeUI.Scroll("NewsHistory",body.transform,0,0,Width-12,ExpandedHeight-HeaderHeight-12);
        var layout=scroll.content.GetComponent<VerticalLayoutGroup>();
        layout.padding=new RectOffset(3,3,0,2);layout.spacing=4;
        layout.childControlHeight=true;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        if(HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled)HooliganManager.UIKit.Wp15.Wp15FeedToasts.City=HooliganManager.UIKit.Wp15.Wp15FeedToasts.Attach(panel,HeaderHeight,Width,()=>!expanded,()=>SetVisible(true));
        body.AddComponent<UiWorldTapBlocker>();header.gameObject.AddComponent<UiWorldTapBlocker>();
    }
    void Render()
    {
        dirty=false;body.SetActive(expanded);panel.sizeDelta=new Vector2(Width,expanded?ExpandedHeight:HeaderHeight);
        bool atLatest=scrollLatest||scroll.verticalNormalizedPosition<=.025f||rows.Count==0;var savedPosition=scroll.content.anchoredPosition;
        visibleHistory.Clear();
        var history=data?.CityNews;
        if(history!=null)
            foreach(var entry in history)
                if(!IsOldOrderPrompt(entry.message))visibleHistory.Add(entry);
        int count=visibleHistory.Count;
        while(rows.Count<count)rows.Add(CreateRow());
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i];row.root.SetActive(i<count);if(i>=count)continue;var entry=visibleHistory[i];
            string message=Compact(entry.message);row.text.text=message;row.text.richText=false;
            float height=Mathf.Clamp(row.text.GetPreferredValues(message,MessageWidth,0).y+14,59,96);
            var layout=row.root.GetComponent<LayoutElement>();
            layout.minHeight=60;
            layout.preferredHeight=height;
            row.clock.text=$"{entry.clockSeconds/60:00}:{entry.clockSeconds%60:00}";
            int glyph = entry.channel switch { CityNewsChannel.Police => 8, CityNewsChannel.Raid => 9,
                CityNewsChannel.Crew => 10, CityNewsChannel.Arrival => 10, CityNewsChannel.Mission => 6,
                CityNewsChannel.Economy => 1, _ => 3 };
            ReferenceHudSkin.SetStatusIcon(row.icon, glyph);
            var textRect=row.text.rectTransform;textRect.anchorMin=Vector2.zero;textRect.anchorMax=Vector2.one;textRect.offsetMin=new Vector2(42,5);textRect.offsetMax=new Vector2(-63,-6);
        }
        if(expanded&&atLatest){unread=0;scrollLatest=false;Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=0;}
        else scroll.content.anchoredPosition=savedPosition;
        headerLabel.text="EVENT FEED"+(unread>0?"  ·  "+unread+" NEW":"");
        toggleLabel.text=expanded?"−":"+";
    }
    Row CreateRow()
    {
        var image=LandscapeUI.Image("NewsEntry",scroll.content,0,0,Width-18,66,null,new Color32(5,17,27,255));
        LandscapeUI.LayoutSize(image.gameObject,Width-18,66);
        LandscapeUI.Image("RowSeparator",image.transform,0,0,Width-18,1,null,new Color32(40,59,72,255));
        var clock=LandscapeUI.Text("Timestamp",image.transform,"",Width-75,6,48,23,16,LandscapeUI.Muted,false,TextAlignmentOptions.Right);
        var text=LandscapeUI.Text("Message",image.transform,"",42,6,MessageWidth,54,19,LandscapeUI.White,false);
        ReferenceHudSkin.Type(clock);
        ReferenceHudSkin.Type(text);
        text.enableAutoSizing=false;
        text.alignment=TextAlignmentOptions.TopLeft;
        var icon=ReferenceHudSkin.StatusIcon(image.transform, 10, 2, 7, 38);
        return new Row{root=image.gameObject,clock=clock,text=text,icon=icon};
    }

    /// <summary>One readable headline per entry: "DISTRICT · WHAT HAPPENED", first sentence only, capped length.</summary>
    internal static string Compact(string message)
    {
        if (string.IsNullOrEmpty(message)) return message;
        var text = message.Trim();
        int first = text.IndexOf(" · ", StringComparison.Ordinal);
        if (first > 0)
        {
            int second = text.IndexOf(" · ", first + 3, StringComparison.Ordinal);
            if (second > 0) text = text.Substring(0, second);
        }
        int stop = text.IndexOfAny(new[] { '.', '!', '?' });
        if (stop > 18 && stop < text.Length - 1) text = text.Substring(0, stop + 1);
        return text.Length > 72 ? text.Substring(0, 69).TrimEnd() + "..." : text;
    }

    static bool IsOldOrderPrompt(string message)
    {
        return message.StartsWith("ATTACK READY",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("MOVE READY",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("SCOUT READY",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("GUARD READY",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("PATROL READY",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("TAP A RIVAL GROUP TO ATTACK",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("SELECT A CREW MEMBER FIRST",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("PATROL · tap point",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("GUARD · drag an area",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("HOME TERRITORY · select crew",StringComparison.OrdinalIgnoreCase) ||
            message.StartsWith("Away trip started. Move from the arrival point",StringComparison.OrdinalIgnoreCase);
    }
}
