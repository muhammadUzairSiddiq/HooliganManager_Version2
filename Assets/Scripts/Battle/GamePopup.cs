using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HooliganManager.UIKit.Wp15;
using static LandscapeUI;

/// <summary>Landscape modal shared by gameplay and HQ. Long lists scroll inside the dialog.</summary>
public class GamePopup : MonoBehaviour
{
    public struct Option
    {
        public string Label; public Color Color; public Action Action; public bool Interactable;
        public Option(string label,Color color,Action action,bool interactable=true) {Label=label;Color=color;Action=action;Interactable=interactable;}
    }
    static GamePopup instance;
    public static GamePopup Instance
    {
        get { if(!instance) {instance=new GameObject("GamePopup").AddComponent<GamePopup>();instance.Build();}return instance; }
    }
    GameObject root;
    GameObject card;
    RectTransform safe;
    public static bool AnyOpen => instance && instance.IsOpen;
    public bool IsOpen => root && root.activeSelf;
    public static void ResetForSceneChange()
    {
        if(!instance) return;
        instance.hideCallback=null;
        instance.Hide();
    }
    Action hideCallback;
    string lastHeading;float lastShownAt=-999f;
    Coroutine autoHide;
    public void Show(string heading,string message,params Option[] options)=>Show(heading,message,null,options);
    public void ShowTimed(string heading,string message,float seconds=1.6f)
    {
        if(CityGameplay.Instance){CityGameplay.Instance.PostEvent(heading+" · "+message);return;}
        Show(heading,message,new Option("OK",PanelColor,null));
        autoHide=StartCoroutine(AutoHide(seconds));
    }
    IEnumerator ShowWhenClosed(string heading,string message,Option[] options)
    {
        float until=Time.unscaledTime+60f;
        while(IsOpen&&Time.unscaledTime<until)yield return new WaitForSecondsRealtime(.4f);
        yield return null;
        Show(heading,message,options);
    }
    IEnumerator AutoHide(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        autoHide=null;
        if(IsOpen) Hide();
    }
    public void Show(string heading,string message,Action onCancel,params Option[] options)
    {
        // Multiplayer-style city flow: routine receipts never seize the whole
        // screen. Commit their continuation immediately and report through the
        // live feed. Major outcomes and genuine multi-choice decisions stay modal.
        if(CityGameplay.Instance&&onCancel==null&&(options==null||options.Length<=1)&&!CriticalGameplayModal(heading))
        {
            CityGameplay.Instance.PostEvent(heading+" · "+message.Replace('\n',' '));
            if(options!=null&&options.Length==1)options[0].Action?.Invoke();
            return;
        }
        // 23 Dec: one modal per event chain, repeats within the merge window go to the feed (GameplayTuning).
        if(CityGameplay.Instance&&onCancel==null&&!CriticalGameplayModal(heading))
        {
            var tune=GameplayTuning.Current;
            bool repeat=heading==lastHeading&&Time.unscaledTime-lastShownAt<tune.popupMergeSeconds&&(options==null||options.Length==0);
            if(repeat)
            {
                CityGameplay.Instance.PostEvent(heading+" · "+message.Replace('\n',' '));
                return;
            }
            // a real decision is never dropped: it waits until the open modal is closed
            if(tune.oneModalPerChain&&IsOpen&&options!=null&&options.Length>1&&isActiveAndEnabled)
            {
                StartCoroutine(ShowWhenClosed(heading,message,options));
                return;
            }
        }
        lastHeading=heading;lastShownAt=Time.unscaledTime;
        if(!root) Build();
        CityUiSheets.Open(this,Hide);
        if(autoHide!=null){StopCoroutine(autoHide);autoHide=null;}
        hideCallback=onCancel;
        if(options==null || options.Length==0) options=new[]{new Option("CLOSE",PanelColor,null)};
        GameAudio.Play("popup");root.SetActive(true);
        BuildCard(heading??string.Empty,message??string.Empty,options);
    }
    public void Hide()
    {
        if(autoHide!=null){StopCoroutine(autoHide);autoHide=null;}
        var cancel=hideCallback;hideCallback=null;
        if(root) root.SetActive(false);
        cancel?.Invoke();
    }
    // 25 Dec (developer: the old RECOVERY box still opened from a button): the view is the WP15 glass card. The API and every rule above are unchanged,
    // so all callers (locations, story, shop, firm select, results) got the new look at once.
    const float CardW=1180f;
    void Build()
    {
        safe=Wp15Ui.CanvasRoot("WP15 GamePopup",transform,30000,out var canvas);
        root=Wp15Ui.Rect("Modal",canvas.transform).gameObject;
        var full=(RectTransform)root.transform;Wp15Ui.Fill(full);full.SetAsFirstSibling();
        var dim=Wp15Ui.Dim(full);dim.gameObject.AddComponent<UiWorldTapBlocker>();
        safe.SetParent(full,false);Wp15Ui.Fill(safe);
        root.SetActive(false);
    }

    static string IconFor(string heading,string body)
    {
        string s=heading.ToUpperInvariant();
        (string word,string icon)[] map={("RECOVERY","medkit"),("TRAIN","rep"),("SQUAD","crew"),("CREW","crew"),("RECRUIT","crew"),("HEAD","flag"),("HQ","flag"),("PUB","crew"),("STADIUM","trophy"),("MATCH","trophy"),
            ("COMPLETE","trophy"),("CAMPAIGN","trophy"),("FUNDS","token"),("SHOP","cart"),("SUPPLIES","cart"),("PURCHASE","cart"),("AD ","ad"),("POLICE","guard"),("ARREST","guard"),("DEFEAT","attack"),("RIVAL","attack"),
            ("INTEL","scout"),("DISTRICT","scout"),("LOCKED","lock"),("FIRM","crew"),("AUDIO","sound"),("CAREER","rep"),("PERFORMANCE","gear")};
        foreach(var m in map)if(s.Contains(m.word)&&Wp15Atlas.Icon(m.icon))return m.icon;
        return "info";
    }

    void BuildCard(string heading,string message,Option[] options)
    {
        if(card)Destroy(card);
        var T=Wp15Theme.Current;
        const float pad=56f,head=150f,gap=22f;
        int n=options.Length;bool list=n>3;
        float w=list||message.Length>260?1400f:CardW,inner=w-pad*2;
        var panel=Wp15Ui.Panel("PopupCard",safe,Wp15Anchor.Center,0,0,w,600);
        card=panel.gameObject;var p=panel.transform;
        var back=Wp15Ui.Image("SheetBacking",p,panel.sprite,Color.white);back.type=UnityEngine.UI.Image.Type.Sliced;back.pixelsPerUnitMultiplier=panel.pixelsPerUnitMultiplier;back.raycastTarget=false;Wp15Ui.Fill(back.rectTransform);
        var plate=Wp15Ui.Image("IconPlate",p,Wp15Anchor.TopLeft,pad-8,30,100,100,Wp15Glass.Round,Color.white);plate.type=UnityEngine.UI.Image.Type.Sliced;
        var icon=Wp15Atlas.Icon(IconFor(heading,message));
        if(icon)Wp15Ui.Image("Icon",plate.transform,Wp15Anchor.Center,0,0,70,70,icon,Color.white).preserveAspect=true;
        var title=Wp15Ui.Text(p,heading,Wp15Anchor.TopLeft,pad+114,30,w-pad*2-114-90,100,50,T.text,true);title.name="Title";title.textWrappingMode=TextWrappingModes.NoWrap;
        var x=Wp15Ui.IconButton(p,"close","Close",Wp15Anchor.TopRight,28,36,84);x.name="CloseX";x.button.onClick.AddListener(Hide);

        var body=Wp15Ui.Text(p,message,Wp15Anchor.TopLeft,0,0,inner-24,100,34,T.text,false,TextAlignmentOptions.TopLeft);body.name="Body";
        body.richText=true;body.enableAutoSizing=false;body.overflowMode=TextOverflowModes.Overflow;
        float textH=string.IsNullOrEmpty(message)?0f:Mathf.Ceil(body.GetPreferredValues(message,inner-24,5000).y)+8f;
        float rowH=T.buttonHeight,rowsH=list?Mathf.Ceil(n/2f)*(rowH+gap)-gap:rowH;
        float maxButtons=list?Mathf.Min(rowsH,(rowH+gap)*4f+rowH*.4f):rowsH;
        float maxText=980f-head-maxButtons-pad*2;
        float bodyH=Mathf.Min(textH,maxText);
        float h=head+bodyH+34f+maxButtons+pad+12f;
        panel.rectTransform.sizeDelta=new Vector2(w,h);
        var view=Wp15Ui.Rect("BodyView",p,Wp15Anchor.TopLeft,pad,head,inner,bodyH);
        if(textH>maxText)
        {
            var sr=Wp15Ui.ScrollList(view,out var content);content.GetComponent<ContentSizeFitter>().enabled=false;content.sizeDelta=new Vector2(0,textH);
            body.transform.SetParent(content,false);sr.verticalNormalizedPosition=1f;
        }
        else body.transform.SetParent(view,false);
        body.rectTransform.sizeDelta=new Vector2(inner-24,textH);

        var area=Wp15Ui.Rect("Options",p,Wp15Anchor.TopLeft,pad,head+bodyH+34f,inner,maxButtons+12f);
        Transform parent=area;
        if(rowsH>maxButtons)
        {
            Wp15Ui.ScrollList(area,out var content);content.GetComponent<ContentSizeFitter>().enabled=false;content.sizeDelta=new Vector2(0,rowsH+16f);parent=content;
        }
        int cols=list?2:Mathf.Max(1,n);
        float bw=cols==1?Mathf.Min(520f,inner):(inner-gap*(cols-1))/cols,x0=cols==1?(inner-bw)*.5f:0f;
        for(int i=0;i<n;i++)
        {
            var captured=options[i];
            var b=Wp15Ui.Button(parent,captured.Label,Wp15ChoiceCard.IconFor(captured.Label),Wp15ChoiceCard.AccentFor(captured.Color),
                Wp15ButtonSize.Medium,Wp15Anchor.TopLeft,x0+(i%cols)*(bw+gap),(i/cols)*(rowH+gap),bw);
            b.name="Option_"+captured.Label;b.button.interactable=captured.Interactable;
            if(b.label){b.label.enableAutoSizing=true;b.label.fontSizeMin=24;b.label.fontSizeMax=38;b.label.textWrappingMode=TextWrappingModes.NoWrap;}
            b.button.onClick.AddListener(()=>{var act=captured.Action;hideCallback=null;Hide();act?.Invoke();});
        }
        Wp15Motion.Open(panel.rectTransform,Wp15Ui.Group(panel.rectTransform),.03f,.86f);
    }

    static bool CriticalGameplayModal(string heading)
    {
        string value=(heading??string.Empty).ToUpperInvariant();
        return value.Contains("DEFEAT")||value.Contains("VICTORY")||value.Contains("ARREST")||
               value.Contains("POLICE RAID")||value.Contains("ESCALATION")||value.Contains("MISSION FAILED")||
               value.Contains("CITY DOMINATED")||value.Contains("GAME OVER");
    }
}
