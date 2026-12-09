#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

/// <summary>
/// Authors the Police Mode action clips (Docs/Recovery/Police_Mode_Animations.md) directly in Unity
/// Humanoid muscle space. Muscle clips retarget to every Humanoid rig in the project (Swat officer,
/// gang and local suspects) exactly like Mixamo clips do, with no FBX round trip.
/// Two kinds of clip:
///  - Posed: key poses over a standing base (snapshot of a standing frame) with smooth tangents;
///  - Overlay: a copy of an existing locomotion clip with chosen muscle channels replaced
///    (cuffed walk, carry walk, escort walk ...): the legs keep the real stride.
/// Every clip is added to the shared controller under its state name and rendered to a pose sheet.
/// </summary>
public static class PoliceActionAuthoring
{
    public const string Out = "Assets/Generated/PoliceActions";
    const string ControllerPath = "Assets/Generated/NewRoleCharacters/New RTS Humanoid.controller";
    const string Officer = "Assets/Generated/NewRoleCharacters/Swat.prefab";
    const string Suspect = "Assets/Generated/NewRoleCharacters/Gang_Guy_SHANON.prefab";
    const string Sheets = PoliceStoryEditorBridge.Folder + "/poses";

    // ── data model ───────────────────────────────────────────────────────────
    sealed class Key
    {
        public float t;
        public readonly Dictionary<string, float> m = new();
        public Key(float t) { this.t = t; }
    }
    sealed class Spec
    {
        public string name, overlaySource; public bool loop; public float length;
        public readonly List<Key> keys = new();
        public string partner; public Vector3 partnerOffset; public float partnerYaw; // preview only
        public float[] previewTimes;
    }

    static readonly List<Spec> specs = new();
    static Spec current;

    static Spec Posed(string name, float length, bool loop = false)
    { current = new Spec { name = name, length = length, loop = loop }; specs.Add(current); return current; }
    static Spec Overlay(string name, string sourceState, bool loop = true)
    { current = new Spec { name = name, overlaySource = sourceState, loop = loop }; specs.Add(current); return current; }
    /// <summary>Adds a key at time t built from named pose fragments plus extra muscle values.</summary>
    static void K(float t, params object[] parts)
    {
        var key = new Key(t);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] is Dictionary<string, float> frag) foreach (var kv in frag) key.m[kv.Key] = kv.Value;
            else if (parts[i] is string muscle && i + 1 < parts.Length) { key.m[muscle] = Convert.ToSingle(parts[i + 1]); i++; }
        }
        current.keys.Add(key);
    }
    static Dictionary<string, float> P(params object[] pairs)
    {
        var d = new Dictionary<string, float>();
        for (int i = 0; i + 1 < pairs.Length; i += 2) d[(string)pairs[i]] = Convert.ToSingle(pairs[i + 1]);
        return d;
    }
    static Dictionary<string, float> Mirror(Dictionary<string, float> src)
    {
        var d = new Dictionary<string, float>();
        foreach (var kv in src)
        {
            string k = kv.Key.StartsWith("Left ") ? "Right " + kv.Key.Substring(5) : kv.Key.StartsWith("Right ") ? "Left " + kv.Key.Substring(6) :
                kv.Key.StartsWith("LeftHand.") ? "RightHand." + kv.Key.Substring(9) : kv.Key.StartsWith("RightHand.") ? "LeftHand." + kv.Key.Substring(10) : kv.Key;
            float v = kv.Value;
            if (k.Contains("Left-Right") || k.Contains("Twist Left-Right") || k.Contains("Turn Left-Right") || k == "RootT.x") v = -v;
            d[k] = v;
        }
        return d;
    }
    static Dictionary<string, float> Join(params Dictionary<string, float>[] parts)
    {
        var d = new Dictionary<string, float>();
        foreach (var p in parts) foreach (var kv in p) d[kv.Key] = kv.Value;
        return d;
    }

    // ── public entry points ─────────────────────────────────────────────────
    public static void BuildAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Author in Edit Mode.");
        Directory.CreateDirectory(Out); Directory.CreateDirectory(Sheets);
        specs.Clear(); PoliceActionLibrary.Define();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (!controller) throw new FileNotFoundException(ControllerPath);
        var standBase = Snapshot(StateClip(controller, PoliceActionLibrary.StandBaseState), PoliceActionLibrary.StandBaseTime);
        var report = new List<string>();
        foreach (var spec in specs)
        {
            var clip = spec.overlaySource != null ? BuildOverlay(spec, controller) : BuildPosed(spec, standBase);
            clip = Save(clip, $"{Out}/{spec.name}.anim");
            SetState(controller, spec.name, clip);
            report.Add($"{spec.name}\t{clip.length:0.00}s\tloop={spec.loop}\t{(spec.overlaySource != null ? "overlay of " + spec.overlaySource : spec.keys.Count + " keys")}\thuman={clip.humanMotion}");
        }
        // The officer duty idle was the boxing "Bouncing Fight Idle"; police now stand like police.
        var stand = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Out}/Police Stand.anim");
        if (stand) { SetState(controller, "Police Watch", stand); report.Add("Police Watch -> Police Stand"); }
        EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets();
        foreach (var spec in specs) Render(spec, controller);
        File.WriteAllLines(PoliceStoryEditorBridge.Folder + "/authored-clips.txt", report);
    }

    /// <summary>One sheet per muscle: the value swept -1, -.5, 0, .5, 1 over the standing base.</summary>
    public static void Calibrate()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var standBase = Snapshot(StateClip(controller, PoliceActionLibrary.StandBaseState), PoliceActionLibrary.StandBaseTime);
        Directory.CreateDirectory(Sheets);
        string[] muscles = { "Right Arm Front-Back", "Right Arm Down-Up", "Right Arm Twist In-Out", "Right Forearm Stretch", "Right Shoulder Front-Back",
            "Right Shoulder Down-Up", "Right Forearm Twist In-Out", "Right Upper Leg Front-Back", "Right Upper Leg In-Out", "Right Lower Leg Stretch",
            "Spine Front-Back", "Spine Twist Left-Right", "Head Turn Left-Right", "Right Hand Down-Up" };
        foreach (var muscle in muscles)
        {
            var spec = new Spec { name = "Calib " + muscle, length = 4 };
            var v = new[] { -1f, -.5f, 0f, .5f, 1f };
            for (int i = 0; i < 5; i++) { var k = new Key(i); k.m["Right Arm Down-Up"] = muscle == "Right Arm Down-Up" ? v[i] : -.25f; k.m[muscle] = v[i]; spec.keys.Add(k); }
            // AnimationMode samples saved clip assets reliably; in-memory clips stay on their first pose.
            Directory.CreateDirectory("Assets/Generated/PoliceActions/Calibration");
            var clip = Save(BuildPosed(spec, standBase), $"Assets/Generated/PoliceActions/Calibration/{spec.name}.anim");
            Render(spec, controller, clip);
        }
    }

    public static void PreviewState(string state)
    {
        specs.Clear(); PoliceActionLibrary.Define();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var spec = specs.FirstOrDefault(s => s.name == state) ?? new Spec { name = state };
        Render(spec, controller);
    }

    // Library access (definitions live in PoliceActionLibrary for readability).
    internal static void DefPosed(string name, float length, bool loop = false) => Posed(name, length, loop);
    internal static void DefOverlay(string name, string source, bool loop = true) => Overlay(name, source, loop);
    internal static void Key_(float t, params object[] parts) => K(t, parts);
    internal static Dictionary<string, float> Pose(params object[] pairs) => P(pairs);
    internal static Dictionary<string, float> Mirrored(Dictionary<string, float> d) => Mirror(d);
    internal static Dictionary<string, float> Combine(params Dictionary<string, float>[] d) => Join(d);
    internal static void Partner(string state, Vector3 offset, float yaw) { current.partner = state; current.partnerOffset = offset; current.partnerYaw = yaw; }
    internal static void PreviewAt(params float[] times) => current.previewTimes = times;

    // ── clip construction ───────────────────────────────────────────────────
    static AnimationClip StateClip(AnimatorController controller, string state)
    {
        foreach (var layer in controller.layers)
            foreach (var s in layer.stateMachine.states)
                if (s.state.name == state && s.state.motion is AnimationClip clip) return clip;
        throw new InvalidOperationException("No clip for state " + state);
    }

    /// <summary>All humanoid muscle + root channel values of a clip at time t.</summary>
    static Dictionary<string, float> Snapshot(AnimationClip clip, float t)
    {
        var d = new Dictionary<string, float>();
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.type != typeof(Animator)) continue;
            // IK goal channels are not used (no IK pass); body + fingers + root only.
            if (b.propertyName.Contains("FootT") || b.propertyName.Contains("FootQ") || b.propertyName.Contains("HandT.") || b.propertyName.Contains("HandQ.")) continue;
            var c = AnimationUtility.GetEditorCurve(clip, b); if (c == null) continue;
            d[b.propertyName] = c.Evaluate(Mathf.Clamp(t, 0, clip.length));
        }
        d["RootT.x"] = 0; d["RootT.z"] = 0; d["RootQ.x"] = 0; d["RootQ.y"] = 0; d["RootQ.z"] = 0; d["RootQ.w"] = 1;
        return d;
    }

    static AnimationClip BuildPosed(Spec spec, Dictionary<string, float> baseline)
    {
        var clip = new AnimationClip { name = spec.name, frameRate = 30 };
        spec.keys.Sort((a, b) => a.t.CompareTo(b.t));
        float length = Mathf.Max(spec.length, spec.keys.Count > 0 ? spec.keys[^1].t : .1f);
        // Every channel any key touches is animated; the rest hold the baseline.
        var channels = new HashSet<string>(baseline.Keys);
        foreach (var k in spec.keys) foreach (var m in k.m.Keys) channels.Add(m);
        foreach (var ch in channels)
        {
            var curve = new AnimationCurve();
            float last = baseline.TryGetValue(ch, out var b0) ? b0 : 0;
            if (spec.keys.Count == 0 || spec.keys[0].t > 0) curve.AddKey(0, Value(spec, 0, ch, baseline));
            foreach (var k in spec.keys) curve.AddKey(k.t, Value(spec, spec.keys.IndexOf(k), ch, baseline));
            if (spec.keys.Count == 0 || spec.keys[^1].t < length) curve.AddKey(length, Value(spec, spec.keys.Count - 1, ch, baseline));
            if (spec.loop && curve.length > 1) { var first = curve[0]; first.time = length; first.value = curve[0].value; curve.MoveKey(curve.length - 1, first); }
            for (int i = 0; i < curve.length; i++) AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            for (int i = 0; i < curve.length; i++) AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), ch), curve);
        }
        Finish(clip, spec.loop);
        return clip;
    }

    /// <summary>Value of a channel at key index i: the latest key at or before i that sets it, else baseline.</summary>
    static float Value(Spec spec, int i, string channel, Dictionary<string, float> baseline)
    {
        for (int k = Mathf.Min(i, spec.keys.Count - 1); k >= 0; k--)
            if (spec.keys[k].m.TryGetValue(channel, out var v))
                return channel == "RootT.y" ? baseline["RootT.y"] + v : v; // RootT.y keys are offsets from standing height
        return baseline.TryGetValue(channel, out var b) ? b : 0;
    }

    static AnimationClip BuildOverlay(Spec spec, AnimatorController controller)
    {
        var source = StateClip(controller, spec.overlaySource);
        var clip = new AnimationClip { name = spec.name, frameRate = source.frameRate };
        var replaced = new HashSet<string>(); foreach (var k in spec.keys) foreach (var m in k.m.Keys) replaced.Add(m);
        foreach (var b in AnimationUtility.GetCurveBindings(source))
        {
            if (replaced.Contains(b.propertyName)) continue;
            AnimationUtility.SetEditorCurve(clip, b, AnimationUtility.GetEditorCurve(source, b));
        }
        float length = source.length;
        foreach (var ch in replaced)
        {
            var curve = new AnimationCurve();
            foreach (var k in spec.keys) if (k.m.TryGetValue(ch, out var v)) curve.AddKey(k.t * length, v);
            if (curve.length == 1) curve.AddKey(length, curve[0].value);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), ch), curve);
        }
        var settings = AnimationUtility.GetAnimationClipSettings(source);
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        Finish(clip, spec.loop);
        return clip;
    }

    static void Finish(AnimationClip clip, bool loop)
    {
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = loop; s.loopBlend = loop; s.keepOriginalOrientation = true; s.keepOriginalPositionXZ = true; s.keepOriginalPositionY = true;
        s.loopBlendOrientation = true; s.loopBlendPositionXZ = true; s.loopBlendPositionY = true;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
        clip.EnsureQuaternionContinuity();
    }

    static AnimationClip Save(AnimationClip clip, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing) { EditorUtility.CopySerialized(clip, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(clip); return existing; }
        AssetDatabase.CreateAsset(clip, path); return clip;
    }

    static void SetState(AnimatorController controller, string name, AnimationClip clip)
    {
        var machine = controller.layers[0].stateMachine;
        var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
        if (state == null)
        {
            int n = machine.states.Length;
            state = machine.AddState(name, new Vector3(700 + (n % 6) * 220, 40 + (n / 6) * 60, 0));
        }
        state.motion = clip; state.writeDefaultValues = true;
    }

    // ── pose sheets: a row of frames per clip, officer (and partner) seen 3/4 and from the side ──
    static void Render(Spec spec, AnimatorController controller, AnimationClip direct = null)
    {
        AnimationClip clip = direct;
        if (!clip) try { clip = StateClip(controller, spec.name); } catch { return; }
        AnimationClip partnerClip = null;
        if (spec.partner != null) try { partnerClip = StateClip(controller, spec.partner); } catch { }
        var times = spec.previewTimes ?? new[] { 0f, .25f, .5f, .75f, 1f };
        const int tile = 220;
        var sheet = new Texture2D(tile * times.Length, tile * 2, TextureFormat.RGB24, false);
        var root = new GameObject("PolicePoseStage") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = new Vector3(0, -2000, 0);
        GameObject Spawn(string path, Vector3 local, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab); go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(root.transform, false); go.transform.localPosition = local; go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var animator = go.GetComponentInChildren<Animator>(); if (animator) { animator.runtimeAnimatorController = controller; animator.applyRootMotion = false; }
            return go;
        }
        var actor = Spawn(Officer, Vector3.zero, 0);
        GameObject partner = partnerClip ? Spawn(Suspect, spec.partnerOffset, spec.partnerYaw) : null;
        var lightGo = new GameObject("PoseLight") { hideFlags = HideFlags.HideAndDontSave }; lightGo.transform.SetParent(root.transform, false);
        var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f; lightGo.transform.rotation = Quaternion.Euler(40, -30, 0);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.hideFlags = HideFlags.HideAndDontSave; floor.transform.SetParent(root.transform, false); floor.transform.localScale = Vector3.one * .4f;
        var camGo = new GameObject("PoseCam") { hideFlags = HideFlags.HideAndDontSave }; camGo.transform.SetParent(root.transform, false);
        var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.18f, .2f, .24f); cam.fieldOfView = 30; cam.nearClipPlane = .1f; cam.farClipPlane = 50;
        var rt = new RenderTexture(tile, tile, 24); cam.targetTexture = rt;
        try
        {
            for (int view = 0; view < 2; view++)
            {
                Vector3 center = root.transform.position + Vector3.up * .9f + (partner ? spec.partnerOffset * .5f : Vector3.zero);
                Vector3 dir = view == 0 ? new Vector3(.75f, .45f, 1f).normalized : new Vector3(1f, .15f, 0f).normalized;
                camGo.transform.position = center + dir * 5.2f; camGo.transform.LookAt(center);
                for (int i = 0; i < times.Length; i++)
                {
                    float t = times[i] * clip.length;
                    Sample(actor, clip, t); if (partner) Sample(partner, partnerClip, times[i] * partnerClip.length);
                    // Skinning runs once per editor frame: bake each pose to static meshes so every tile is current.
                    var baked = new List<GameObject>();
                    foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (!smr.sharedMesh) continue;
                        var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                        var b = new GameObject("Baked") { hideFlags = HideFlags.HideAndDontSave };
                        b.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                        b.AddComponent<MeshFilter>().sharedMesh = mesh; b.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                        baked.Add(b); smr.enabled = false;
                    }
                    cam.Render();
                    foreach (var b in baked) { Object.DestroyImmediate(b.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(b); }
                    foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.enabled = true;
                    RenderTexture.active = rt; var tex = new Texture2D(tile, tile, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, tile, tile), 0, 0); tex.Apply();
                    sheet.SetPixels(i * tile, (1 - view) * tile, tile, tile, tex.GetPixels()); Object.DestroyImmediate(tex);
                }
            }
            sheet.Apply();
            File.WriteAllBytes($"{Sheets}/{spec.name}.png", sheet.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = null; cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(sheet);
            Object.DestroyImmediate(root);
        }
    }

    static Dictionary<string, int> muscleIndex;
    static void Sample(GameObject go, AnimationClip clip, float t)
    {
        var animator = go.GetComponentInChildren<Animator>();
        if (!animator) return;
        // Deterministic: evaluate the clip's muscle curves ourselves and apply them as a HumanPose.
        if (!animator.avatar || !animator.avatar.isHuman) return;
        var handler = new HumanPoseHandler(animator.avatar, animator.transform);
        var pose = new HumanPose(); handler.GetHumanPose(ref pose);
        if (muscleIndex == null)
        {
            muscleIndex = new Dictionary<string, int>();
            for (int i = 0; i < HumanTrait.MuscleCount; i++) muscleIndex[HumanTrait.MuscleName[i]] = i;
        }
        float rx = 0, ry = 1, rz = 0, qx = 0, qy = 0, qz = 0, qw = 1;
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.type != typeof(Animator)) continue;
            var c = AnimationUtility.GetEditorCurve(clip, b); if (c == null) continue;
            float v = c.Evaluate(t); string n = b.propertyName;
            switch (n)
            {
                case "RootT.x": rx = v; continue; case "RootT.y": ry = v; continue; case "RootT.z": rz = v; continue;
                case "RootQ.x": qx = v; continue; case "RootQ.y": qy = v; continue; case "RootQ.z": qz = v; continue; case "RootQ.w": qw = v; continue;
            }
            // "LeftHand.Index.1 Stretched" -> "Left Index 1 Stretched"
            if (n.StartsWith("LeftHand.") || n.StartsWith("RightHand.")) n = (n.StartsWith("Left") ? "Left " : "Right ") + n.Substring(n.IndexOf('.') + 1).Replace('.', ' ');
            if (muscleIndex.TryGetValue(n, out int index)) pose.muscles[index] = v;
        }
        pose.bodyPosition = new Vector3(0, ry, 0);
        pose.bodyRotation = new Quaternion(qx, qy, qz, qw).normalized;
        handler.SetHumanPose(ref pose);
        handler.Dispose();
    }
}
#endif
