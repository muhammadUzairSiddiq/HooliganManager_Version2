using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Live instances of a component type, kept by the component's OnEnable/OnDisable. Replaces scene-wide
/// FindObjectsByType searches in per-frame code: the city holds ~25k objects, so each search cost a
/// visible frame spike (profiled in Artifacts/Recovery/perf-probe.txt).
/// </summary>
public static class SceneRegistry<T> where T : Component
{
    static readonly List<T> items = new List<T>();
    static T[] snapshot = new T[0];
    static bool dirty;

    public static void Add(T item) { if (item && !items.Contains(item)) { items.Add(item); dirty = true; } }
    public static void Remove(T item) { if (items.Remove(item)) dirty = true; }
    public static int Count => items.Count;

    /// <summary>Current members as an array; reallocated only when membership changed.</summary>
    public static T[] Snapshot()
    {
        if (dirty)
        {
            items.RemoveAll(item => !item);
            snapshot = items.ToArray();
            dirty = false;
        }
        return snapshot;
    }
}
