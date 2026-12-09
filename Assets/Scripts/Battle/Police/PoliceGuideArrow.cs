using TMPro;
using UnityEngine;

/// <summary>
/// One big bobbing arrow + short instruction in the world over the current objective (client, 09 Dec 2026:
/// "na kch smjh araha he kiya krna he na koi guidance"). The chapter director points it every half second.
/// </summary>
public sealed class PoliceGuideArrow : MonoBehaviour
{
    TextMeshPro label;Transform arrow;Vector3 target;Transform follow;bool shown;
    public string Text=>label?label.text:"";
    public bool Shown=>shown;
    public Vector3 Target=>follow?follow.position:target;

    public static PoliceGuideArrow Create(Transform parent)
    {
        var go=new GameObject("Police guide arrow");go.transform.SetParent(parent,false);
        var g=go.AddComponent<PoliceGuideArrow>();
        var a=new GameObject("Arrow");a.transform.SetParent(go.transform,false);
        a.AddComponent<MeshFilter>().sharedMesh=Cone();
        var r=a.AddComponent<MeshRenderer>();r.sharedMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color")){color=new Color(1f,.85f,.1f)};
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        g.arrow=a.transform;
        var l=new GameObject("Label");l.transform.SetParent(go.transform,false);
        g.label=l.AddComponent<TextMeshPro>();g.label.alignment=TextAlignmentOptions.Center;g.label.fontSize=7;g.label.fontStyle=FontStyles.Bold;
        g.label.color=new Color(1f,.9f,.2f);g.label.outlineWidth=.25f;g.label.outlineColor=Color.black;g.label.rectTransform.sizeDelta=new Vector2(30,6);
        go.SetActive(false);return g;
    }
    public void Point(Vector3 at,string text){follow=null;target=at;Show(text);}
    public void Point(Transform at,string text){follow=at;Show(text);}
    public void Hide(){shown=false;gameObject.SetActive(false);}
    void Show(string text){shown=true;if(!gameObject.activeSelf)gameObject.SetActive(true);label.text=text;}

    void LateUpdate()
    {
        float s=GameplayTuning.Current.characterScale;
        var basePos=(follow?follow.position:target)+Vector3.up*(2.4f*s);
        float bob=Mathf.Sin(Time.unscaledTime*4f)*.35f*s;
        arrow.position=basePos+Vector3.up*bob;arrow.localScale=Vector3.one*s*.9f;arrow.rotation=Quaternion.Euler(0,Time.unscaledTime*90f,0);
        label.transform.position=basePos+Vector3.up*(2.4f*s);
        var cam=Camera.main;if(cam)label.transform.rotation=cam.transform.rotation;
    }

    /// <summary>Downward cone (tip at the origin).</summary>
    static Mesh Cone()
    {
        const int seg=16;var v=new Vector3[seg+2];var t=new int[seg*6];
        v[0]=Vector3.zero;v[seg+1]=Vector3.up*1.1f;
        for(int i=0;i<seg;i++){float a=i*Mathf.PI*2/seg;v[i+1]=new Vector3(Mathf.Cos(a)*.55f,1.1f,Mathf.Sin(a)*.55f);}
        for(int i=0;i<seg;i++){int n=(i+1)%seg;t[i*6]=0;t[i*6+1]=n+1;t[i*6+2]=i+1;t[i*6+3]=seg+1;t[i*6+4]=i+1;t[i*6+5]=n+1;}
        var m=new Mesh{name="GuideCone",vertices=v,triangles=t};m.RecalculateNormals();m.RecalculateBounds();return m;
    }
}
