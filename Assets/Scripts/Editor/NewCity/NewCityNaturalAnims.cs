#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec (developer: "still a carrying idle and a carrying walk"): the idle and walk clips hold the arms away from the body with bent elbows, as if
    /// carrying two buckets. Bridge "natural-anims" writes HM_Idle_Natural.anim and HM_Walk_Natural.anim: the same clips with the arm muscles moved so the
    /// arms hang beside the body (the swing of the walk stays), and a before / after sheet Artifacts/NewCity/Anims/idle-walk.png. Edit mode only.
    /// </summary>
    public static class NewCityNaturalAnims
    {
        const string Folder = "Assets/NewCity/Art/Characters/WP6b/Anims/";
        public const string IdlePath = Folder + "HM_Idle_Natural.anim", WalkPath = Folder + "HM_Walk_Natural.anim";
        const string Out = "Artifacts/NewCity/Anims/idle-walk";

        /// <summary>muscle (without Left/Right), wanted average, share of the original movement that stays</summary>
        static readonly (string muscle, float mean, float keep)[] Idle =
        { ("Arm Down-Up", -.73f, .5f), ("Arm Front-Back", .17f, .5f), ("Arm Twist In-Out", .05f, .4f), ("Upper Leg In-Out", .02f, 1f), ("Forearm Stretch", .88f, .4f), ("Forearm Twist In-Out", .0f, .4f), ("Hand Down-Up", 0f, .4f), ("Hand In-Out", 0f, .4f), ("Shoulder Down-Up", -.05f, .5f) };
        static readonly (string muscle, float mean, float keep)[] Walk =
        { ("Arm Down-Up", -.70f, .35f), ("Arm Front-Back", .20f, 1f), ("Arm Twist In-Out", .05f, .4f), ("Forearm Stretch", .82f, .6f), ("Forearm Twist In-Out", .0f, .4f), ("Hand Down-Up", 0f, .4f), ("Hand In-Out", 0f, .4f), ("Shoulder Down-Up", -.05f, .5f) };

        static AnimationClip Find(string fbx, string name) => AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().First(c => !c.name.StartsWith("__") && (name == null || c.name == name || c.name == "HM:" + name || c.name.EndsWith("|" + name)));

        public static string Run()
        {
            var log = new List<string>();
            var idle = Find("Assets/NewCity/Art/Characters/Animations/HM_Anims.fbx", "Idle");
            var walk = Find(Folder + "MX_Walk.fbx", null);
            var idle2 = Make(idle, IdlePath, Idle, log); var walk2 = Make(walk, WalkPath, Walk, log);
            Sheet(new[] { ("IDLE  old", idle), ("IDLE  new", idle2), ("WALK  old", walk), ("WALK  new", walk2) }, log);
            Apply(idle2, walk2, log); Live(log); LiveActions(log);
            File.WriteAllLines(Out + ".txt", log); return "natural-anims";
        }

        /// <summary>The natural clip a controller build uses in place of the old carrying-looking one (null = keep the original).</summary>
        public static AnimationClip For(string name)
        {
            string path = name == "Idle" || name == "Idle_Talk" || name == "Idle_Phone" || name == "Idle_No" ? IdlePath : name == "MX_Walk" ? WalkPath : null;
            var c = path == null ? null : AssetDatabase.LoadAssetAtPath<AnimationClip>(path); return c ? c : null;
        }

        /// <summary>Every standing or walking body uses the two clips. Folded arms, sitting and crouching stay (only their own scenes ask for them).</summary>
        static void Apply(AnimationClip idle, AnimationClip walk, List<string> log)
        {
            foreach (var name in new[] { "AC_Fan", "AC_Police" })
            {
                var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/NewCity/Art/Characters/Controllers/" + name + ".controller"); int n = 0;
                Motion Swap(Motion m) { if (!m) return m; var s = m.name.Substring(m.name.LastIndexOfAny(new[] { '|', ':' }) + 1); var to = s == "Idle" || s == "Idle_Talk" || s == "Idle_Phone" || s == "Idle_No" ? idle : s == "MX_Walk" || s == "Walking" ? walk : m; if (to != m) n++; return to; }
                void Tree(UnityEditor.Animations.BlendTree t) { var c = t.children; for (int i = 0; i < c.Length; i++) if (c[i].motion is UnityEditor.Animations.BlendTree sub) Tree(sub); else c[i].motion = Swap(c[i].motion); t.children = c; EditorUtility.SetDirty(t); }
                foreach (var l in ac.layers) foreach (var s in l.stateMachine.states) if (s.state.name == "Idle" || s.state.name == "MX_Walk" || s.state.name == "Locomotion") { if (s.state.motion is UnityEditor.Animations.BlendTree t) Tree(t); else { s.state.motion = Swap(s.state.motion); EditorUtility.SetDirty(s.state); } }
                var layers = ac.layers; int b = 0;
                foreach (var l in layers) if (l.name == "Upper") { l.defaultWeight = 0f; foreach (var s in l.stateMachine.states) if (s.state.motion && s.state.behaviours.Length == 0) { s.state.AddStateMachineBehaviour<UpperBodyLayer>(); b++; } }
                ac.layers = layers;
                EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets(); log.Add($"{name}: {n} motions replaced, {b} upper-body actions now raise their own layer");
            }
        }

        /// <summary>What the game really shows: the controller itself, standing and walking, with the "Upper" layer as built and switched off.</summary>
        static void Live(List<string> log)
        {
            foreach (var who in new[] { "WP6b_Josh_Home", "WP6b_Megan_Home" })
                foreach (float upper in new[] { -1f })
                    foreach (float speed in new[] { 0f, 1.4f })
                    {
                        var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Characters/" + who + ".prefab")); go.hideFlags = HideFlags.HideAndDontSave;
                        try
                        {
                            var an = go.GetComponentInChildren<Animator>(); an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.applyRootMotion = false; an.Rebind();
                            if (upper >= 0f) an.SetLayerWeight(an.GetLayerIndex("Upper"), upper);
                            an.SetFloat("Speed", speed); an.Update(0f); for (int i = 0; i < 40; i++) an.Update(.033f);
                            Vector3 hip = an.GetBoneTransform(HumanBodyBones.Hips).position, l = an.GetBoneTransform(HumanBodyBones.LeftHand).position, r = an.GetBoneTransform(HumanBodyBones.RightHand).position;
                            log.Add($"LIVE {who} {an.runtimeAnimatorController.name} speed {speed} upper weight {an.GetLayerWeight(1)}: hands above hips {l.y - hip.y:0.00} / {r.y - hip.y:0.00}");
                        }
                        finally { Object.DestroyImmediate(go); }
                    }
        }

        static void LiveActions(List<string> log)
        {
            foreach (var (prefab, clip, hold) in new[] { ("PoliceOfficer", "PA_PoliceRadio", false), ("PoliceOfficer", "PA_PoliceCuff", false), ("PoliceOfficer", "PA_PoliceLineStance", true) })
            {
                var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/NewCity/Art/Characters/Controllers/AC_Police.controller");
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Characters/WP6b_Josh_Home.prefab")); go.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    var an = go.GetComponentInChildren<Animator>(); an.runtimeAnimatorController = ac; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.applyRootMotion = false; an.Rebind(); int u = an.GetLayerIndex("Upper");
                    var layer = ac.layers[u]; var st = layer.stateMachine.states.First(x => x.state.name == clip).state; an.Update(0f); an.Update(.1f);
                    string Hands() => (an.GetBoneTransform(HumanBodyBones.LeftHand).position.y - an.GetBoneTransform(HumanBodyBones.Hips).position.y).ToString("0.00");
                    string s = $"ACTION {clip}: before w {an.GetLayerWeight(u):0.0} hand {Hands()}"; an.CrossFadeInFixedTime(st.nameHash, .15f, u); float max = 0f; bool ended = false;
                    for (int i = 0; i < 400; i++) { an.Update(.033f); max = Mathf.Max(max, an.GetLayerWeight(u)); if (i == 20) s += $" | playing w {an.GetLayerWeight(u):0.0} hand {Hands()}"; if (i > 30 && an.GetLayerWeight(u) == 0f) { ended = true; break; } }
                    log.Add(s + $" | max {max:0.0} | after w {an.GetLayerWeight(u):0.0} hand {Hands()} {(ended ? "back to rest" : hold ? "held" : "NEVER ENDED")}");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        static AnimationClip Make(AnimationClip src, string path, (string muscle, float mean, float keep)[] plan, List<string> log)
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(path); bool fresh = !c; if (fresh) c = new AnimationClip();
            c.ClearCurves(); c.name = Path.GetFileNameWithoutExtension(path); c.frameRate = src.frameRate;
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var curve = AnimationUtility.GetEditorCurve(src, b); string n = b.propertyName;
                foreach (var p in plan)
                {
                    if (n != "Left " + p.muscle && n != "Right " + p.muscle) continue;
                    float avg = 0f; for (int i = 0; i < 40; i++) avg += curve.Evaluate(src.length * i / 40f) / 40f;
                    var k = curve.keys; for (int i = 0; i < k.Length; i++) { k[i].value = p.mean + (k[i].value - avg) * p.keep; k[i].inTangent *= p.keep; k[i].outTangent *= p.keep; }
                    curve = new AnimationCurve(k); log.Add($"{c.name}: {n} {avg:0.00} -> {p.mean:0.00}");
                }

                if (n.StartsWith("LeftHandT") || n.StartsWith("RightHandT") || n.StartsWith("LeftHandQ") || n.StartsWith("RightHandQ")) continue;   // hand goals of the old arms
                AnimationUtility.SetEditorCurve(c, b, curve);
            }
            var s = AnimationUtility.GetAnimationClipSettings(src); AnimationUtility.SetAnimationClipSettings(c, s);
            if (fresh) AssetDatabase.CreateAsset(c, path); EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            log.Add($"{c.name}: len {c.length:0.00} loop {c.isLooping} human {c.isHumanMotion} speed {c.averageSpeed} was {src.averageSpeed}"); return c;
        }

        static void Sheet((string name, AnimationClip clip)[] rows, List<string> log)
        {
            const int W = 230, H = 330; var who = new[] { "WP6b_Brian_Home", "WP6b_Josh_Home", "WP6b_Remy_Home", "WP6b_Megan_Home" };
            int cols = who.Length * 2; var sheet = new Texture2D(W * cols, H * rows.Length, TextureFormat.RGB24, false);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            for (int w = 0; w < who.Length; w++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Characters/" + who[w] + ".prefab"); var scene = EditorSceneManager.NewPreviewScene();
                try
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); var an = go.GetComponentInChildren<Animator>(); an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.applyRootMotion = false;
                    foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.forceMatrixRecalculationPerRender = true; smr.updateWhenOffscreen = true; }
                    var lg = new GameObject("sun"); EditorSceneManager.MoveGameObjectToScene(lg, scene); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(45, 200, 0);
                    var cg = new GameObject("cam"); EditorSceneManager.MoveGameObjectToScene(cg, scene); var cam = cg.AddComponent<Camera>(); cam.scene = scene; cam.enabled = false; cam.fieldOfView = 27f; cam.nearClipPlane = .1f;
                    cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .62f, .7f); cam.targetTexture = rt;
                    for (int r = 0; r < rows.Length; r++)
                    {
                        var g = PlayableGraph.Create(); g.SetTimeUpdateMode(DirectorUpdateMode.Manual); var p = AnimationClipPlayable.Create(g, rows[r].clip); p.SetApplyFootIK(false);
                        AnimationPlayableOutput.Create(g, "o", an).SetSourcePlayable(p);
                        for (int k = 0; k < 2; k++)
                        {
                            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); p.SetTime(rows[r].clip.length * (k == 0 ? .2f : .7f)); g.Evaluate(0f);
                            var focus = new Vector3(0, .92f, 0); cg.transform.position = focus + (k == 0 ? new Vector3(.9f, .7f, 4.4f) : new Vector3(3.6f, .9f, 2.4f)); cg.transform.LookAt(focus); cam.Render();
                            var prev = RenderTexture.active; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), (w * 2 + k) * W, (rows.Length - 1 - r) * H); RenderTexture.active = prev;
                        }
                        var hip = an.GetBoneTransform(HumanBodyBones.Hips).position; var hand = an.GetBoneTransform(HumanBodyBones.LeftHand).position; var side = hand - hip; side.y = 0f;
                        log.Add($"{who[w]} {rows[r].name}: left hand {side.magnitude:0.00} m from the hips, height {hand.y:0.00}"); g.Destroy();
                    }
                    cam.targetTexture = null;
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            rt.Release(); sheet.Apply(); File.WriteAllBytes(Out + ".png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
        }
    }
}
#endif
