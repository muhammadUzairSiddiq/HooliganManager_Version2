using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Matchday street dressing around the stadium approach: catering van, merch stalls,
/// programme kiosk, bunting, floodlights, signs, cones and bins (Blender props from
/// Tools/Blender/build_matchday_props.py, Resources/HooliganProps).
/// Low-end mobile budget: ~3k triangles in total, no colliders, no shadows from small
/// props, shared materials, static-batched once, shown only on a live Matchday.
/// </summary>
public sealed class MatchdayDressing : MonoBehaviour
{
    // (prop, local offset from the stadium approach, yaw in degrees relative to facing the approach)
    static readonly (string name, Vector3 offset, float yaw)[] Layout =
    {
        ("MatchdayBurgerVan",      new Vector3(-14f, 0, -16f),  90f),
        ("MatchdayMerchStall",     new Vector3(-6f,  0, -17f),   0f),
        ("MatchdayMerchStall",     new Vector3( 6f,  0, -17f),   0f),
        ("MatchdayProgrammeKiosk", new Vector3( 14f, 0, -15f),   0f),
        ("MatchdayBunting",        new Vector3(-6f,  0, -13.5f), 0f),
        ("MatchdayBunting",        new Vector3( 6f,  0, -13.5f), 0f),
        ("MatchdayFloodlight",     new Vector3(-19f, 0, -10f),  30f),
        ("MatchdayFloodlight",     new Vector3( 19f, 0, -10f), -30f),
        ("MatchdayStadiumSign",    new Vector3(-10f, 0, -24f),   0f),
        ("MatchdayStadiumSign",    new Vector3( 10f, 0, -24f),   0f),
        ("MatchdayWheelieBin",     new Vector3(-10.5f,0, -17.5f),0f),
        ("MatchdayWheelieBin",     new Vector3( 10.5f,0, -17.5f),0f),
        ("MatchdayTrafficCone",    new Vector3(-3f,  0, -21f),   0f),
        ("MatchdayTrafficCone",    new Vector3( 0f,  0, -21f),   0f),
        ("MatchdayTrafficCone",    new Vector3( 3f,  0, -21f),   0f),
        ("MatchdayWaterBarrier",   new Vector3(-17f, 0, -20f),  90f),
        ("MatchdayWaterBarrier",   new Vector3( 17f, 0, -20f),  90f),
    };

    StadiumMatchdayActivity owner;
    GameObject root;
    float nextCheck;
    public int PlacedProps { get; private set; }
    public int Triangles { get; private set; }
    public bool Shown => root && root.activeSelf;

    public static MatchdayDressing Ensure(StadiumMatchdayActivity activity)
    {
        var dressing = activity.GetComponent<MatchdayDressing>();
        if (!dressing) dressing = activity.gameObject.AddComponent<MatchdayDressing>();
        dressing.owner = activity;
        return dressing;
    }

    void Update()
    {
        if (Time.unscaledTime < nextCheck || !owner) return;
        nextCheck = Time.unscaledTime + 1f;
        bool want = owner.HasStarted && CityGameplay.HomeMode;
        if (want && !root) Build();
        if (root && root.activeSelf != want) root.SetActive(want);
    }

    void Build()
    {
        root = new GameObject("Matchday street dressing");
        root.transform.SetParent(transform, false);
        var centre = owner.StadiumApproach;
        var renderers = new List<GameObject>();
        foreach (var (name, offset, yaw) in Layout)
        {
            var prefab = Resources.Load<GameObject>("HooliganProps/" + name);
            if (!prefab) continue;
            var world = transform.TransformPoint(offset);
            // Only dress open, walkable pavement: skip spots inside buildings or off the map.
            if (!NavMesh.SamplePosition(world, out var hit, 2.5f, NavMesh.AllAreas)) continue;
            world = hit.position;
            var face = centre - world; face.y = 0;
            var rotation = (face.sqrMagnitude > .01f ? Quaternion.LookRotation(face) : transform.rotation) * Quaternion.Euler(0, yaw, 0);
            var prop = Instantiate(prefab, world, rotation, root.transform);
            prop.name = name;
            CordonBarrier.Prepare(prop);
            foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>(true))
            {
                // Only the large props cast shadows; small clutter would cost a shadow pass for nothing.
                bool large = name.Contains("Van") || name.Contains("Stall") || name.Contains("Kiosk");
                renderer.shadowCastingMode = large ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = large;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh) Triangles += filter.sharedMesh.triangles.Length / 3;
            }
            renderers.Add(prop);
            PlacedProps++;
        }
        // One combine: the whole dressing draws in a handful of batches by material.
        if (renderers.Count > 0) StaticBatchingUtility.Combine(renderers.ToArray(), root);
    }

    /// <summary>Road cordon dressing: cones at both ends of the barrier line, a floodlight by the stack.</summary>
    public static void DressCordon(Transform props, IList<Transform> barriers, Vector3 stackLocal)
    {
        if (!props || barriers == null || barriers.Count == 0) return;
        var first = props.InverseTransformPoint(barriers[0].position);
        var last = props.InverseTransformPoint(barriers[barriers.Count - 1].position);
        var along = last - first; along.y = 0;
        along = along.sqrMagnitude > .01f ? along.normalized : Vector3.right;
        Place(props, "MatchdayTrafficCone", first - along * 1.8f, 0f, false);
        Place(props, "MatchdayTrafficCone", last + along * 1.8f, 0f, false);
        Place(props, "MatchdayPoliceTape", (first + last) * .5f + Vector3.Cross(Vector3.up, along) * 2.2f,
            Quaternion.LookRotation(along).eulerAngles.y + 90f, false);
        Place(props, "MatchdayFloodlight", stackLocal + Vector3.right * 2.8f, 0f, true);
    }

    static void Place(Transform parent, string name, Vector3 local, float yaw, bool shadows)
    {
        var prefab = Resources.Load<GameObject>("HooliganProps/" + name);
        if (!prefab) return;
        var prop = Instantiate(prefab, parent, false);
        prop.name = name;
        prop.transform.localPosition = new Vector3(local.x, 0, local.z);
        prop.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        CordonBarrier.Prepare(prop);
        foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>(true))
        {
            renderer.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
    }
}
