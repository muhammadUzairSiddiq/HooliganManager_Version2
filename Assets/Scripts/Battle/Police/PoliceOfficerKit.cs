using UnityEngine;

/// <summary>
/// Per-officer uniform and weapon (client, 09 Dec 2026: "gun ke sth running animation he but gun hi nhi he").
/// - Uniform: the officer's type tints the faction-cloth shader (vest = upper kit, trousers = lower kit).
/// - ARMED officers carry the carbine (Resources/PoliceArt/Carbine): two-handed along the right->left hand line
///   while the rifle-run clip plays, low-ready in the right hand when walking/idle, slung on the back during
///   hands-on actions (cuffing, barriers, car doors).
/// - TRAFFIC officers carry a lit traffic baton in the right hand.
/// </summary>
public sealed class PoliceOfficerKit : MonoBehaviour
{
    public PoliceRoles.Role Role {get;private set;}
    public Transform Weapon {get;private set;}
    public string WeaponPose {get;private set;}="";
    AgentController officer;Animator animator;Transform rightHand,leftHand,chest;Renderer body;
    static readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
    float repaint;

    public static PoliceOfficerKit Ensure(AgentController a)
    {
        if(!a)return null;var kit=a.GetComponent<PoliceOfficerKit>();if(!kit)kit=a.gameObject.AddComponent<PoliceOfficerKit>();return kit;
    }

    void Start()
    {
        officer=GetComponent<AgentController>();Role=PoliceRoles.For(officer);
        animator=GetComponentInChildren<Animator>();
        if(animator&&animator.isHuman)
        {rightHand=animator.GetBoneTransform(HumanBodyBones.RightHand);leftHand=animator.GetBoneTransform(HumanBodyBones.LeftHand);chest=animator.GetBoneTransform(HumanBodyBones.UpperChest)??animator.GetBoneTransform(HumanBodyBones.Chest);}
        string prop=Role==PoliceRoles.Role.Armed?"PoliceArt/Carbine":Role==PoliceRoles.Role.Traffic?"PoliceArt/TrafficBaton":null;
        var prefab=prop!=null?Resources.Load<GameObject>(prop):null;
        if(prefab&&rightHand)
        {
            Weapon=Instantiate(prefab,transform).transform;Weapon.name=prefab.name;
            foreach(var c in Weapon.GetComponentsInChildren<Collider>())Destroy(c);
            float s=GameplayTuning.Current.characterScale/Mathf.Max(.01f,transform.lossyScale.x);Weapon.localScale=Vector3.one*s;
        }
        Paint();
    }

    /// <summary>Re-tint after anything else (PaintShirt) resets the kit block.</summary>
    void Paint()
    {
        foreach(var r in GetComponentsInChildren<Renderer>(true))
        {
            if(Weapon&&r.transform.IsChildOf(Weapon))continue;
            var slots=r.sharedMaterials;
            for(int i=0;i<slots.Length;i++)
            {
                if(!slots[i]||!slots[i].name.StartsWith("FactionCloth"))continue;
                r.GetPropertyBlock(block,i);
                block.SetColor("_BaseColor",PoliceRoles.Upper(Role));block.SetColor("_Color",PoliceRoles.Upper(Role));
                block.SetFloat("_LowerKit",1f);block.SetColor("_LowerColor",PoliceRoles.Lower(Role));
                r.SetPropertyBlock(block,i);
            }
        }
    }

    void LateUpdate()
    {
        if(Time.time>repaint){repaint=Time.time+1.5f;Paint();}
        if(!Weapon||!rightHand)return;
        bool visible=rightHand.gameObject.activeInHierarchy&&(!officer||!PolicePatrolVehicle.IsMounted(officer));
        if(!body)body=System.Array.Find(GetComponentsInChildren<Renderer>(true),r=>!Weapon||!r.transform.IsChildOf(Weapon));if(body&&!body.enabled)visible=false;
        if(Weapon.gameObject.activeSelf!=visible)Weapon.gameObject.SetActive(visible);
        if(!visible)return;
        var up=transform.up;var fwd=transform.forward;
        bool action=officer&&officer.Anim!=null&&officer.Anim.InAction;
        if(Role==PoliceRoles.Role.Armed)
        {
            bool rifleRun=animator&&animator.GetCurrentAnimatorStateInfo(0).IsName("Police Run");
            if(action&&chest)
            {
                // Slung across the back while the hands are busy.
                WeaponPose="slung";
                Weapon.position=chest.position-fwd*.22f*GameplayTuning.Current.characterScale;
                Weapon.rotation=Quaternion.LookRotation(Quaternion.AngleAxis(-55,fwd)*up,-fwd);
            }
            else if(rifleRun&&leftHand)
            {
                // The clip holds a rifle: grip in the right hand, handguard in the left.
                WeaponPose="two-hand";
                var along=leftHand.position-rightHand.position;if(along.sqrMagnitude<.0001f)along=fwd;
                Weapon.position=rightHand.position;Weapon.rotation=Quaternion.LookRotation(along.normalized,Vector3.ProjectOnPlane(up,along).normalized);
            }
            else
            {
                WeaponPose="low-ready";
                var aim=Vector3.Slerp(fwd,-up,.5f).normalized;
                Weapon.position=rightHand.position;Weapon.rotation=Quaternion.LookRotation(aim,Vector3.ProjectOnPlane(up,aim).normalized);
            }
        }
        else
        {
            WeaponPose=action?"stowed":"in-hand";
            if(action&&chest){Weapon.position=transform.position+up*.95f*GameplayTuning.Current.characterScale*.5f+transform.right*.18f*GameplayTuning.Current.characterScale;Weapon.rotation=Quaternion.LookRotation(-up,fwd);}
            else{Weapon.position=rightHand.position;Weapon.rotation=Quaternion.LookRotation(Vector3.Slerp(fwd,-up,.65f),fwd);}
        }
    }
}
