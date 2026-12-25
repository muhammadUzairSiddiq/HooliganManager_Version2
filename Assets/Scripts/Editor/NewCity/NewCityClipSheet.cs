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
    /// Bridge command <c>clip-sheet:&lt;prefab&gt;:&lt;clip name filter, | separated&gt;</c>: edit-mode contact sheet of the clips a character controller
    /// uses (one row per clip, six times left to right), sampled on the real character prefab. No Play mode. "+" as the first filter
    /// character also adds the Mixamo clips in Assets/Floreswa. Output: Artifacts/NewCity/Anims/clips-&lt;prefab&gt;.png + .txt (row order).
    /// </summary>
    public static class NewCityClipSheet
    {
        const int W = 170, H = 190, Cols = 6;

        public static string Run(string arg)
        {
            int cut = arg.IndexOf((char)58); string prefabName = cut < 0 ? arg : arg.Substring(0, cut), filter = cut < 0 ? "" : arg.Substring(cut + 1);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Characters/" + prefabName + ".prefab");
            if (!prefab) return "no prefab " + prefabName;
            var clips = new Dictionary<string, AnimationClip>();
            bool extra = filter.StartsWith("+"); if (extra) filter = filter.Substring(1);
            var ctrl = prefab.GetComponentInChildren<Animator>().runtimeAnimatorController;
            foreach (var c in ctrl.animationClips) clips[Label(c)] = c;
            if (extra)
                foreach (var f in Directory.GetFiles("Assets/Floreswa/Models/Animation Clips", "*.fbx"))
                    foreach (var c in AssetDatabase.LoadAllAssetsAtPath(f.Replace('\\', '/')).OfType<AnimationClip>().Where(x => !x.name.StartsWith("__"))) clips[Label(c)] = c;
            var want = filter.Split('|').Where(s => s.Length > 0).ToArray();
            var list = clips.Where(k => want.Length == 0 || want.Any(w => k.Key.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0)).OrderBy(k => k.Key).ToList();
            var scene = EditorSceneManager.NewPreviewScene();
            var sheet = new Texture2D(W * Cols, H * Mathf.Max(1, list.Count), TextureFormat.RGB24, false);
            var log = new List<string>();
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); go.transform.rotation = Quaternion.identity;
                var an = go.GetComponentInChildren<Animator>(); an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.applyRootMotion = false;
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.forceMatrixRecalculationPerRender = true; smr.updateWhenOffscreen = true; }   // several poses in one editor frame
                var lg = new GameObject("sun"); EditorSceneManager.MoveGameObjectToScene(lg, scene); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(45, 200, 0);
                var cg = new GameObject("cam"); EditorSceneManager.MoveGameObjectToScene(cg, scene); var cam = cg.AddComponent<Camera>(); cam.scene = scene; cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .62f, .7f); cam.fieldOfView = 30f; cam.nearClipPlane = .1f; cam.farClipPlane = 60f; cam.targetTexture = rt;
                var focus = new Vector3(0, .95f, 0); cg.transform.position = focus + Quaternion.Euler(18, 145, 0) * Vector3.back * -4.7f; cg.transform.position = focus + new Vector3(2.0f, 1.1f, 3.2f); cg.transform.LookAt(focus);
                for (int r = 0; r < list.Count; r++)
                {
                    var clip = list[r].Value;
                    log.Add($"{r + 1} {list[r].Key} len {clip.length:0.00} loop {clip.isLooping} human {clip.isHumanMotion} src {Path.GetFileName(AssetDatabase.GetAssetPath(clip))}");
                    var graph = PlayableGraph.Create(); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    string reach = "";
                    var p = AnimationClipPlayable.Create(graph, clip); p.SetApplyFootIK(false);
                    AnimationPlayableOutput.Create(graph, "o", an).SetSourcePlayable(p);
                    for (int c = 0; c < Cols; c++)
                    {
                        go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
                        p.SetTime(clip.length * c / Cols); graph.Evaluate(0f);
                        cam.Render();
                        var prev = RenderTexture.active; RenderTexture.active = rt;
                        sheet.ReadPixels(new Rect(0, 0, W, H), c * W, (list.Count - 1 - r) * H); RenderTexture.active = prev;
                    }
                    {   // contact frame of a strike: the moment a hand or foot is furthest from the hips (horizontal)
                        var hip = an.GetBoneTransform(HumanBodyBones.Hips); float best = 0f, at = 0f; string limb = "";
                        foreach (var b in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                            for (int k = 0; k <= 40; k++) { p.SetTime(clip.length * k / 40f); graph.Evaluate(0f); var d = an.GetBoneTransform(b).position - hip.position; if (b >= HumanBodyBones.LeftFoot && b <= HumanBodyBones.RightFoot && d.y < -.45f) continue; d.y = 0; if (d.magnitude > best) { best = d.magnitude; at = k / 40f; limb = b.ToString(); } }
                        reach = $" reach {best:0.00} at {at:0.00} {limb}";
                    }
                    log[log.Count - 1] += reach;
                    graph.Destroy();
                }
                cam.targetTexture = null;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); rt.Release(); }
            sheet.Apply(); Directory.CreateDirectory("Artifacts/NewCity/Anims");
            File.WriteAllBytes("Artifacts/NewCity/Anims/clips-" + prefabName + ".png", sheet.EncodeToPNG());
            File.WriteAllLines("Artifacts/NewCity/Anims/clips-" + prefabName + ".txt", log);
            Object.DestroyImmediate(sheet);
            return "clip-sheet " + prefabName + " " + list.Count + " clips";
        }

        static string Label(AnimationClip c)
        {
            string file = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(c));
            return file == "HM_Anims" ? "HM:" + c.name : file;
        }
    }
}
