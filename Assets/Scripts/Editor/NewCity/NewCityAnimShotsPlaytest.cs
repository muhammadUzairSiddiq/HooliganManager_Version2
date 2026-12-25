using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 24 Dec animation audit: bridge command <c>anim-shots</c>. Every WP6b role (Hooligan crew, rival, fan, civilian, steward, police foot, riot,
    /// handler, mounted) on its own stage, filmed at close zoom: idle, walking, running, then each action state / trigger / bool its controller has.
    /// The gait uses the same <see cref="GaitBlend"/> rule as the game (blend value, damping, stride-matched rate), so what is filmed is what ships.
    /// Measured while walking and running: foot slide (m/s of the planted foot over the ground), T-pose frames (both arms horizontal while idle/walking/running).
    /// Output: Artifacts/NewCity/Anims/anim-shots.txt (table, tile order) + anim-&lt;role&gt;.png contact sheets (tile 1 idle, 2 walk 1.4, 3 run 3.5, then actions).
    /// Slide limit used for PASS: 0.30 m/s walking, 0.45 m/s running (planted foot, world space); T-pose frames must be 0.
    /// </summary>
    [UnityEditor.InitializeOnLoad]   // 25 Dec: without it the runner was never created after the Play-mode domain reload
    public static class NewCityAnimShotsPlaytest
    {
        const string Folder = "Artifacts/NewCity/Anims/";
        const string Prefabs = "Assets/NewCity/Art/Prefabs/Characters/";
        const int TileW = 480, TileH = 270, Cols = 4;
        static readonly NewCityPlayRunner runner;
        static readonly List<string> rows = new List<string>();
        static int pass, fail;
        static GameObject stage; static Camera cam;

        static readonly (string role, string prefab)[] Roles =
        {
            ("hooligan-crew", "WP6b_Remy_Home"), ("rival", "WP6b_Josh_Rival"), ("fan-home", "WP6b_Megan_Home"), ("civilian", "WP6b_Brian_Neutral"),
            ("steward", "WP6b_Brian_Steward"), ("police-foot", "WP6b_Police_Foot"), ("police-riot", "WP6b_Police_Riot"), ("police-handler", "WP6b_Police_Handler"),
            ("police-mounted", "Police_Horse_Mounted"),
        };

        static NewCityAnimShotsPlaytest()
        {
            runner = new NewCityPlayRunner("HM.NewCityAnimShots", Run, error =>
            {
                Time.timeScale = 1f;
                if (error != null) { rows.Add("ERROR " + error); fail++; }
                rows.Insert(0, $"RESULT {pass} PASS / {fail} FAIL");
                Directory.CreateDirectory(Folder);
                File.WriteAllLines(Folder + "anim-shots.txt", rows);
                if (stage) UnityEngine.Object.Destroy(stage);
            }) { TimeoutSeconds = 600 };
        }

        public static void Begin() { rows.Clear(); pass = fail = 0; Directory.CreateDirectory(Folder); runner.Begin(); }

        static void Check(bool ok, string text) { rows.Add((ok ? "PASS " : "FAIL ") + text); if (ok) pass++; else fail++; }

        static IEnumerator Run()
        {
            yield return 1f;
            stage = new GameObject("AnimShotsStage") { transform = { position = new Vector3(2000f, 0f, 2000f) } };
            var ground = GameObject.CreatePrimitive(PrimitiveType.Quad); ground.transform.SetParent(stage.transform, false);
            ground.transform.localRotation = Quaternion.Euler(90, 0, 0); ground.transform.localScale = new Vector3(400, 400, 1);
            UnityEngine.Object.Destroy(ground.GetComponent<Collider>());
            var lightGo = new GameObject("Sun"); lightGo.transform.SetParent(stage.transform, false);
            lightGo.transform.rotation = Quaternion.Euler(50, -30, 0); var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.2f;
            var camGo = new GameObject("Cam"); camGo.transform.SetParent(stage.transform, false);
            cam = camGo.AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .62f, .7f); cam.fieldOfView = 32f; cam.nearClipPlane = .1f; cam.farClipPlane = 80f;
            foreach (var (role, prefab) in Roles)
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + prefab + ".prefab");
                if (!asset) { Check(false, role + ": prefab " + prefab + " missing"); continue; }
                yield return Role(role, asset);
            }
        }

        static IEnumerator Role(string role, GameObject asset)
        {
            var go = UnityEngine.Object.Instantiate(asset, stage.transform);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.Euler(0, 90, 0);
            var anims = go.GetComponentsInChildren<Animator>(true);
            foreach (var a in anims) { a.cullingMode = AnimatorCullingMode.AlwaysAnimate; a.applyRootMotion = false; }
            var an = anims.FirstOrDefault(a => a.runtimeAnimatorController && a.runtimeAnimatorController.name != "AC_Rider") ?? anims.FirstOrDefault();
            if (!an) { Check(false, role + ": no Animator"); UnityEngine.Object.Destroy(go); yield break; }
            string ctrl = an.runtimeAnimatorController ? an.runtimeAnimatorController.name : "none";
            bool human = ctrl == "AC_Fan" || ctrl == "AC_Police";
            rows.Add($"== {role}: prefab {asset.name}, controller {ctrl}");
            var tiles = new List<Texture2D>(); var names = new List<string>();
            void Tile(string label) { tiles.Add(Render(an)); names.Add(label); }
            yield return 0.3f;
            // idle
            Set(an, human, 0f, false); yield return 1f; Tile("idle");
            // walk then run; foot slide and T-pose are measured on the steady part
            foreach (var (label, v, limit) in new[] { ("walk 1.4 m/s", 1.4f, .30f), ("run 3.5 m/s", 3.5f, .45f) })
            {
                var root = go.transform; var start = root.localPosition; float t0 = Time.time, slideSum = 0; int slideN = 0, tpose = 0; Vector3? lf = null, rf = null; float lastT = Time.time;
                bool moving = false;
                while (Time.time - t0 < 3.4f)
                {
                    float dt = Time.time - lastT; lastT = Time.time;
                    if (dt > 0) root.position += root.forward * v * dt;
                    moving = Set(an, human, v, moving);
                    if (Time.time - t0 > 1.2f && dt > 0)
                    {
                        var l = an.GetBoneTransform(HumanBodyBones.LeftFoot); var r = an.GetBoneTransform(HumanBodyBones.RightFoot);
                        if (l && r)
                        {
                            var lp = l.position; var rp = r.position;
                            if (lf.HasValue)
                            {   // the planted foot is the lower one; its world velocity is the slide
                                bool leftLow = lp.y < rp.y; var cur = leftLow ? lp : rp; var prev = leftLow ? lf.Value : rf.Value;
                                var d = cur - prev; d.y = 0; slideSum += d.magnitude / dt; slideN++;
                            }
                            lf = lp; rf = rp;
                        }
                        if (TPose(an)) tpose++;
                    }
                    if (Time.time - t0 > 2.4f && names.Count == (v < 2 ? 1 : 2)) Tile(label);
                    root.position = new Vector3(root.position.x, stage.transform.position.y, root.position.z);
                    yield return 0f;
                }
                float slide = slideN > 0 ? slideSum / slideN : -1f;
                Check(slide >= 0f && slide <= limit, $"{role} {label}: planted-foot slide {slide:0.00} m/s (limit {limit:0.00}, {slideN} samples)");
                Check(tpose == 0, $"{role} {label}: T-pose frames {tpose}");
                root.localPosition = start;
                moving = Set(an, human, 0f, true); yield return 0.8f;
            }
            // actions: every trigger, then every bool, then the named Mixamo / state clips that are not parameters
            var triggers = an.parameters.Where(p => p.type == AnimatorControllerParameterType.Trigger).Select(p => p.name).ToList();
            var bools = an.parameters.Where(p => p.type == AnimatorControllerParameterType.Bool).Select(p => p.name).ToList();
            foreach (var t in triggers)
            {
                an.SetTrigger(t); yield return 0.55f; Tile("trigger " + t); yield return 1.4f; an.ResetTrigger(t);
                Set(an, human, 0f, true); an.Play("Locomotion", 0, 0f); yield return 0.3f;
            }
            foreach (var b in bools)
            {
                an.SetBool(b, true); yield return 0.9f; Tile("bool " + b); an.SetBool(b, false); yield return 0.7f;
            }
            foreach (var s in new[] { "Punching", "Cross Punch", "Mma Kick", "Head Hit", "Hit To Body", "Cheering", "Victory", "Clapping", "Standing Fist Pump", "Rallying", "Bouncing Fight Idle", "Fall", "MX_Writhe_Ground" })
            {
                if (!an.HasState(0, Animator.StringToHash(s))) continue;
                an.CrossFadeInFixedTime(s, .15f); yield return 0.7f; Tile("state " + s); an.Play("Locomotion", 0, 0f); yield return 0.4f;
            }
            Sheet(role, tiles, names);
            rows.Add($"   tiles: {string.Join(" | ", names.Select((n, i) => (i + 1) + "=" + n))}");
            foreach (var ts in tiles) UnityEngine.Object.Destroy(ts);
            UnityEngine.Object.Destroy(go);
            yield return 0.2f;
        }

        /// <summary>The game's gait rule (GaitBlend) on a bare Animator; the horse (and the mounted rider) keeps its own Speed.</summary>
        static bool Set(Animator an, bool human, float v, bool wasMoving)
        {
            bool has = an.parameters.Any(p => p.name == "Speed");
            if (!has) return false;
            if (!human) { an.SetFloat("Speed", v); return v > .1f; }
            bool moving = GaitBlend.Moving(v, wasMoving);
            an.SetFloat("Speed", GaitBlend.Param(v, moving), GaitBlend.Damp, Time.deltaTime);
            an.speed = moving ? GaitBlend.Rate(v) : 1f;
            return moving;
        }

        static bool TPose(Animator an)
        {
            var lu = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); var ll = an.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var ru = an.GetBoneTransform(HumanBodyBones.RightUpperArm); var rl = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (!lu || !ll || !ru || !rl) return false;
            float l = (ll.position - lu.position).normalized.y, r = (rl.position - ru.position).normalized.y;
            return l > -.2f && r > -.2f;   // both arms out sideways or up: the bind pose, not a walk
        }

        static Texture2D Render(Animator an)
        {
            var hips = an.GetBoneTransform(HumanBodyBones.Hips); var focus = hips ? hips.position + Vector3.up * .25f : an.transform.position + Vector3.up;
            var fwd = an.transform.forward; var side = Quaternion.Euler(0, -40, 0) * fwd;
            cam.transform.position = focus + side * 4.6f + Vector3.up * .5f; cam.transform.LookAt(focus);
            var rt = new RenderTexture(TileW, TileH, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(TileW, TileH, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, TileW, TileH), 0, 0); tex.Apply();
            RenderTexture.active = prev; rt.Release(); UnityEngine.Object.Destroy(rt);
            return tex;
        }

        static void Sheet(string role, List<Texture2D> tiles, List<string> names)
        {
            if (tiles.Count == 0) return;
            int rowsN = (tiles.Count + Cols - 1) / Cols;
            var sheet = new Texture2D(TileW * Cols, TileH * rowsN, TextureFormat.RGB24, false);
            var fill = new Color[sheet.width * sheet.height]; for (int i = 0; i < fill.Length; i++) fill[i] = new Color(.1f, .1f, .12f); sheet.SetPixels(fill);
            for (int i = 0; i < tiles.Count; i++)
                sheet.SetPixels((i % Cols) * TileW, (rowsN - 1 - i / Cols) * TileH, TileW, TileH, tiles[i].GetPixels());
            sheet.Apply();
            File.WriteAllBytes(Folder + "anim-" + role + ".png", sheet.EncodeToPNG());
            UnityEngine.Object.Destroy(sheet);
        }
    }
}
