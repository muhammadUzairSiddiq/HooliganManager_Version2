using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Police officer types (client, 09 Dec 2026: "different type of police bnao, uniform alag, task alag,
/// traffic police, patrolling police"). Each type has its own uniform tint, kit and strengths:
///  PATROL  · yellow hi-vis vest, black trousers · talks people down, arrests, escorts.
///  TRAFFIC · orange hi-vis, lit traffic baton  · closes roads, drives the car, calms crowds.
///  ARMED   · charcoal tactical kit, carbine    · runs with the rifle, fast takedowns.
/// </summary>
public static class PoliceRoles
{
    public enum Role{Patrol,Traffic,Armed}

    /// <summary>Fixed roles for the named cast and the reinforcements; anyone else is spread across the three types.</summary>
    static readonly Dictionary<string,Role> named=new Dictionary<string,Role>
    {
        {"Sgt Doyle",Role.Patrol},{"PC Rowe",Role.Patrol},{"PC Okoro",Role.Traffic},
        {"PC Haines",Role.Armed},{"PC Shah",Role.Armed},{"PC Byrne",Role.Traffic},
        {"Officer Morgan",Role.Patrol},{"Officer Ellis",Role.Traffic},{"Officer Taylor",Role.Armed},
    };
    /// <summary>The three reinforcements every story career gets (the city is too big for three officers).</summary>
    public static readonly (string name,int portrait)[] Reinforcements={("PC Haines",3),("PC Shah",4),("PC Byrne",5)};

    public static Role For(AgentData data)
    {
        if(data==null)return Role.Patrol;
        if(!string.IsNullOrEmpty(data.AgentName)&&named.TryGetValue(data.AgentName,out var role))return role;
        int h=0;foreach(char c in data.AgentName??"")h=h*31+c;
        return (Role)(Mathf.Abs(h)%3);
    }
    public static Role For(AgentController a)=>a?For(a.Data):Role.Patrol;

    public static string Label(Role r)=>r==Role.Armed?"ARMED":r==Role.Traffic?"TRAFFIC":"PATROL";
    /// <summary>Vest / upper kit tint. HDR so a dark tactical vest still reads as fluorescent hi-vis.</summary>
    public static Color Upper(Role r)=>r==Role.Armed?new Color(.2f,.22f,.27f):r==Role.Traffic?new Color(2.1f,1.05f,.08f):new Color(1.9f,1.75f,.12f);
    public static Color Lower(Role r)=>r==Role.Armed?new Color(.12f,.14f,.2f):new Color(.05f,.055f,.08f);
    /// <summary>The marker/HUD colour of the type.</summary>
    public static Color Badge(Role r)=>r==Role.Armed?new Color(.55f,.6f,.7f):r==Role.Traffic?new Color(1f,.55f,.1f):new Color(1f,.9f,.15f);
}

static class PoliceRolesBoot
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    static void Hook(){AgentAnimController.PoliceRifleRun=a=>PoliceRoles.For(a)==PoliceRoles.Role.Armed;}
}
