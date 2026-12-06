#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Foot-sliding fix (owner report 05 Dec 2026). Measures each character's walk/run clips: the planted
/// foot's horizontal speed relative to the hips is the ground speed the clip was authored for. The value
/// is stored on the prefab's CharacterMotionSet so AgentAnimController can play the clip at
/// (actual speed / authored speed) and the feet stay planted. Bridge command: bake-stride-speeds.
/// </summary>
public static class StrideSpeedBaker
{
    const string Report = "Artifacts/Recovery/stride-speeds.txt";

    [MenuItem("Hooligan/Recovery/Bake locomotion stride speeds")]
    public static void Run()
    {
        var rows = new List<string>();
        var done = new HashSet<string>();
        var registries = new List<CharacterPortraitRegistry>();
        var roles = RoleCharacterModels.Current;
        if (roles) registries.AddRange(new[] { roles.civilians, roles.gangs, roles.police });
        foreach (var guid in AssetDatabase.FindAssets("t:CharacterPortraitRegistry"))
        {
            var registry = AssetDatabase.LoadAssetAtPath<CharacterPortraitRegistry>(AssetDatabase.GUIDToAssetPath(guid));
            if (registry && !registries.Contains(registry)) registries.Add(registry);
        }
        foreach (var registry in registries.Where(r => r && r.entries != null))
        foreach (var entry in registry.entries)
        {
            foreach (var prefab in new[] { entry.modelPrefab, entry.optimizedModelPrefab })
            {
                if (!prefab) continue;
                string path = AssetDatabase.GetAssetPath(prefab);
                if (string.IsNullOrEmpty(path) || !done.Add(path)) continue;
                if (!prefab.GetComponent<CharacterMotionSet>()) { rows.Add($"SKIP {path}: no CharacterMotionSet"); continue; }
                var controller = entry.animatorController as UnityEditor.Animations.AnimatorController;
                if (!controller) { rows.Add($"SKIP {path}: no animator controller"); continue; }
                Bake(path, controller, rows);
            }
        }
        rows.Add("UTC " + System.DateTime.UtcNow.ToString("o"));
        Directory.CreateDirectory("Artifacts/Recovery");
        File.WriteAllLines(Report, rows);
        AssetDatabase.SaveAssets();
        Debug.Log("Stride speeds baked: " + Report);
    }

    static void Bake(string path, UnityEditor.Animations.AnimatorController controller, List<string> rows)
    {
        var states = controller.layers[0].stateMachine.states.Select(s => s.state).ToArray();
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        var contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = probe.GetComponent<Animator>();
            var set = contents.GetComponent<CharacterMotionSet>();
            if (!animator || !animator.avatar || !animator.avatar.isHuman) { rows.Add($"SKIP {path}: not a humanoid"); return; }
            var motions = set.Motions.ToArray();
            bool changed = false;
            for (int i = 0; i < motions.Length; i++)
            {
                string name = motions[i].state ?? "";
                if (!name.Contains("Walk") && !name.Contains("Run")) continue;
                var clip = states.FirstOrDefault(s => s.name == name)?.motion as AnimationClip;
                if (!clip) { rows.Add($"   {path} {name}: no clip"); continue; }
                float speed = Measure(probe, animator, clip, out string detail);
                rows.Add($"{(speed > 0 ? "OK  " : "FAIL")} {Path.GetFileNameWithoutExtension(path)} {name}: groundSpeed={speed:0.000} local u/s {detail}");
                if (speed <= 0) continue;
                motions[i].groundSpeed = speed;
                changed = true;
            }
            // Running/walking states the motion set does not list yet (fallback names) are added for lookup.
            foreach (var state in states)
            {
                if (!(state.name.Contains("Walk") || state.name.Contains("Run")) || motions.Any(m => m.state == state.name)) continue;
                if (!(state.motion is AnimationClip clip)) continue;
                float speed = Measure(probe, animator, clip, out string detail);
                if (speed <= 0) continue;
                motions = motions.Append(new CharacterMotionSet.Motion { state = state.name, seconds = clip.length, groundSpeed = speed }).ToArray();
                rows.Add($"ADD  {Path.GetFileNameWithoutExtension(path)} {state.name}: groundSpeed={speed:0.000} {detail}");
                changed = true;
            }
            if (changed)
            {
                set.Motions = motions;
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
            Object.DestroyImmediate(probe);
        }
    }

    /// <summary>Median horizontal speed of the lower (planted) foot relative to the hips.</summary>
    static float Measure(GameObject probe, Animator animator, AnimationClip clip, out string detail)
    {
        var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        var right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        detail = "";
        if (!hips || !left || !right || clip.length <= 0) { detail = "missing bones"; return 0; }
        const int samples = 120;
        float dt = clip.length / samples;
        var root = probe.transform;
        var leftRel = new Vector3[samples + 1];
        var rightRel = new Vector3[samples + 1];
        var leftY = new float[samples + 1];
        var rightY = new float[samples + 1];
        float hipsY = 0;
        for (int i = 0; i <= samples; i++)
        {
            clip.SampleAnimation(probe, i * dt);
            Vector3 h = root.InverseTransformPoint(hips.position), l = root.InverseTransformPoint(left.position), r = root.InverseTransformPoint(right.position);
            leftRel[i] = new Vector3(l.x - h.x, 0, l.z - h.z);
            rightRel[i] = new Vector3(r.x - h.x, 0, r.z - h.z);
            leftY[i] = l.y; rightY[i] = r.y; hipsY += h.y;
        }
        hipsY /= samples + 1;
        float lowest = Mathf.Min(leftY.Min(), rightY.Min());
        float band = Mathf.Max(.02f, hipsY * .045f);
        var speeds = new List<float>();
        for (int i = 0; i < samples; i++)
        {
            bool leftPlanted = leftY[i] <= rightY[i];
            float y = leftPlanted ? leftY[i] : rightY[i];
            if (y - lowest > band) continue;
            var a = leftPlanted ? leftRel[i] : rightRel[i];
            var b = leftPlanted ? leftRel[i + 1] : rightRel[i + 1];
            speeds.Add((b - a).magnitude / dt);
        }
        if (speeds.Count < 6) { detail = $"too few planted samples ({speeds.Count})"; return 0; }
        speeds.Sort();
        float median = speeds[speeds.Count / 2];
        detail = $"planted={speeds.Count}/{samples} hips={hipsY:0.00} length={clip.length:0.00}s";
        return median;
    }
}
#endif
