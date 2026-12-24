using HooliganManager.NewCity;
using HooliganManager.NewCity.Police;
using UnityEngine;

/// <summary>
/// 24 Dec in-game unit icons: one rendered head-and-shoulders portrait per spawned character prefab
/// (Assets/Resources/UnitPortraits/{prefab name}.png, built by the editor bridge "portraits"). Menus stay character-free.
/// </summary>
public static class UnitPortraits
{
    static readonly System.Collections.Generic.Dictionary<string, Sprite> cache = new System.Collections.Generic.Dictionary<string, Sprite>();

    public static Sprite Get(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName)) return null;
        if (!cache.TryGetValue(prefabName, out var s)) cache[prefabName] = s = Resources.Load<Sprite>("UnitPortraits/" + prefabName);
        return s;
    }

    /// <summary>The portrait of the body this unit really wears (Josh Home lead / one Home fan per name / rival kit for enemies), or null.</summary>
    public static Sprite For(AgentController member)
    {
        if (!member || !NewCityHooligan.Active) return null;
        var own = LadLooks.Avatar(member.Data); if (own) return own;   // 24 Dec: the same avatar as on the Crew page
        var body = NewCityHooligan.CrewMember(member.Data != null ? member.Data.AgentName : member.name);
        return body ? Get(body.name) : null;
    }

    /// <summary>Police team rows: one portrait per unit type (foot / riot / mounted rider / dog handler).</summary>
    public static Sprite ForPoliceUnit(UnitType unit)
    {
        switch (unit)
        {
            case UnitType.Riot: return Get(NewCityHooligan.PoliceRiot);
            case UnitType.Mounted: return Get("WP6b_Police_Rider");
            case UnitType.Dog: return Get(NewCityHooligan.PoliceHandler);
            default: return Get(NewCityHooligan.PoliceFoot);
        }
    }
}
