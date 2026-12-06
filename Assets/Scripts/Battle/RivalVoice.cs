using UnityEngine;

/// <summary>
/// Story without screens: every rival firm has a named top boy, so feed lines read as a feud
/// ("Big Tel's DOCKERS want CHURCH STREET back") instead of anonymous system messages.
/// The name is stable per firm name, so the same rival keeps the same face all campaign.
/// </summary>
public static class RivalVoice
{
    static readonly string[] Leaders =
    {
        "Big Tel", "Mad Dog Riley", "Gaz Kowalski", "Scouse Pete", "Tommy Vance",
        "Little Stevie", "Danny the Driver", "Mickey Shaw", "Fat Col", "Johnno Price"
    };

    public static string Leader(string firm)
    {
        if (string.IsNullOrEmpty(firm)) return Leaders[0];
        int hash = 17;
        foreach (char c in firm.ToUpperInvariant()) hash = unchecked(hash * 31 + c);
        return Leaders[Mathf.Abs(hash % Leaders.Length)];
    }

    /// <summary>"Big Tel's DOCKERS"</summary>
    public static string Crew(string firm) => $"{Leader(firm)}'s {firm}";

    static readonly string[] Taunts =
    {
        "\"That corner was never yours.\"", "\"We're coming back for it.\"", "\"Enjoy it while it lasts.\"",
        "\"You've made an enemy today.\"", "\"Count your lads tonight.\""
    };

    /// <summary>One quote from the rival leader, varied by how many times it has been called.</summary>
    public static string Taunt(string firm, int seed) => $"{Leader(firm)}: {Taunts[Mathf.Abs(seed) % Taunts.Length]}";
}
