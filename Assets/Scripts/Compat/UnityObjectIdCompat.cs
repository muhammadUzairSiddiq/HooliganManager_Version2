using UnityEngine;

/// <summary>
/// Unity 6000.7 made Object.GetInstanceID() a compile error (use GetEntityId).
/// Game code only needs a per-session int for hashing, seeding and set membership,
/// so StableId() returns that on any editor version.
/// </summary>
public static class UnityObjectIdCompat
{
    public static int StableId(this Object obj)
    {
        if (ReferenceEquals(obj, null)) return 0;
#if UNITY_6000_7_OR_NEWER
        return obj.GetEntityId().GetHashCode();
#else
        return obj.GetInstanceID();
#endif
    }
}
