using System.Reflection;
using UnityEditor;

/// <summary>
/// Unity 6000.7 removed UnityStats.batches. Read it by reflection when present, otherwise report
/// draw calls (the closest remaining counter) so the perf/capture logs keep the same format.
/// </summary>
public static class UnityStatsCompat
{
    static readonly PropertyInfo batchesProp =
        typeof(UnityStats).GetProperty("batches", BindingFlags.Public | BindingFlags.Static);

    public static int Batches => batchesProp != null ? (int)batchesProp.GetValue(null) : UnityStats.drawCalls;
}
