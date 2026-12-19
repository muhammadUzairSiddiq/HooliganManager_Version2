using TMPro;

/// <summary>Allocation-light text updates: assign a TMP/UGUI text only when the value really changed, so the mesh is not regenerated.</summary>
public static class UiText
{
    /// <summary>Sets <paramref name="t"/>.text only if different. Returns true when it changed.</summary>
    public static bool Set(TMP_Text t, string value)
    {
        if (!t) return false;
        value = value ?? "";
        if (string.Equals(t.text, value)) return false;
        t.text = value;
        return true;
    }
}
