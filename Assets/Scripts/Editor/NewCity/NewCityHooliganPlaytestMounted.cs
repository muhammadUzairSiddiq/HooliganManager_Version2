#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.NewCity.Police;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 24 Dec "mounted-scale-check" (bridge command "mounted-scale-check" = Wp13 kind "mounted-scale", report Artifacts/NewCity/wp13-mounted-scale.txt,
/// captures Artifacts/NewCity/Captures/WP13_mounted_scale_{near|default|far}.png). Hooligan Home on A1: a mounted officer and a foot officer are spawned
/// side by side, the camera is put at near (26 m), default (54 m) and far (60 m) zoom, and at each zoom the WORLD height of the rider, of the horse alone
/// and of the foot officer is logged. FAIL when the rider / foot-officer ratio differs by more than 3% between zooms (the rider must scale with its horse,
/// never twice: the AC_Rider animator is a child of the horse model, see NewCityHooligan.HasRegisteredAncestor), or when the display scale does not change
/// between near and far. Editor evidence only; run in the bulk round.
/// </summary>
public static partial class NewCityHooliganPlaytest
{
    static float HeightWithout(GameObject root, Transform skip)
    {
        Bounds b = default; bool any = false;
        foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!r || !r.sharedMesh || skip && r.transform.IsChildOf(skip)) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any ? b.size.y : 0f;
    }

    static IEnumerator Wp13MountedScale()
    {
        yield return Until(() => CityAreaStreamer.Instance && Camera.main && Crew().Count > 0, 90);
        var cam = Camera.main; var crew = Crew();
        Check(crew.Count > 0 && cam, "MS1 Hooligan Home is running with a crew and a camera");
        if (crew.Count == 0 || !cam) yield break;
        Time.timeScale = 1f;
        var at = NavPt(Centroid(crew) + new Vector3(6f, 0, 6f));
        var holder = new GameObject("Mounted scale test").transform;
        PoliceBody mounted = null, foot = null;
        try
        {
            mounted = PoliceBody.Spawn("MS mounted", NewCityHooligan.Character("Police_Horse_Mounted"), at, 180f, holder, .45f, PoliceBody.FitMounted);
            foot = PoliceBody.Spawn("MS foot", NewCityHooligan.Character(NewCityHooligan.PoliceFoot), NavPt(at + new Vector3(3f, 0, 0)), 180f, holder);
        }
        catch (System.Exception e) { Check(false, "MS2 spawn failed: " + e.Message); }
        Check(mounted && foot && mounted.Rider && mounted.Model && foot.Model, $"MS2 mounted officer (rider animator {(mounted && mounted.Rider ? "found" : "MISSING")}) and foot officer spawned");
        if (!mounted || !foot || !mounted.Rider) { if (holder) Object.Destroy(holder.gameObject); yield break; }
        Check(mounted.Rider.transform.IsChildOf(mounted.Model), "MS3 the rider is a child of the horse model (so the zoom scale must come from the horse only)");
        yield return 3.0;   // NewCityHooligan.DiscoverDisplayBodies runs once a second: give it two passes to (not) register the rider
        var focus = (mounted.transform.position + foot.transform.position) * .5f;
        var names = new[] { "near", "default", "far" }; var dists = new[] { 26f, 54f, 60f };
        var ratios = new float[3]; var scales = new float[3];
        for (int i = 0; i < 3; i++)
        {
            var rig = CityCameraRig.Instance;
            float pitch = rig ? rig.PitchFor(dists[i]) : CityCameraRig.Design.Pitch.y; float yaw = rig ? rig.Yaw : CityCameraRig.Design.Yaw;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * dists[i], rot);
            NewCityHooligan.RefreshDisplayScale();
            float rider = HooliganManager.NewCity.CharacterSizing.Height(mounted.Rider.gameObject), horse = HeightWithout(mounted.Model.gameObject, mounted.Rider.transform), fo = HooliganManager.NewCity.CharacterSizing.Height(foot.Model.gameObject);
            ratios[i] = fo > .01f ? rider / fo : 0f; scales[i] = NewCityHooligan.DisplayScale;
            rows.Add($"INFO MS {names[i]} ({dists[i]:0} m): display scale x{scales[i]:0.000}; rider {rider:0.00} m, horse alone {horse:0.00} m, foot officer {fo:0.00} m; rider / foot {ratios[i]:0.000}");
            Shot("WP13_mounted_scale_" + names[i], focus, dists[i]);
            yield return 0.5;
        }
        float lo = ratios.Min(), hi = ratios.Max(); bool steady = lo > .01f && (hi - lo) / lo <= .03f;
        Check(steady, $"MS4 rider / foot-officer height ratio is the same at every zoom ({ratios[0]:0.000} / {ratios[1]:0.000} / {ratios[2]:0.000}, spread {(lo > 0 ? (hi - lo) / lo * 100f : 99f):0.0}%, limit 3%)");
        Check(scales[2] > scales[0] + .05f, $"MS5 the zoom display scale really changes between near and far (x{scales[0]:0.00} to x{scales[2]:0.00})");
        if (holder) Object.Destroy(holder.gameObject);
    }
}
#endif
