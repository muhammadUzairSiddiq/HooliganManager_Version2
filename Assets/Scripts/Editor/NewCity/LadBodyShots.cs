using System.IO;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>24 Dec, bridge "lad-bodies": head and shoulders of all 50 LadLooks street bodies on one sheet, to compare with the avatars. Edit mode, preview scene only.</summary>
    static class LadBodyShots
    {
        public static string Run()
        {
            const int S = 230, C = 10; var sheet = new Texture2D(S * C, S * 5, TextureFormat.RGB24, false); var log = new System.Text.StringBuilder(); var pru = new PreviewRenderUtility();
            try
            {
                pru.camera.fieldOfView = 16; pru.camera.nearClipPlane = .1f; pru.camera.farClipPlane = 60; pru.camera.clearFlags = CameraClearFlags.SolidColor; pru.camera.backgroundColor = new Color(.35f, .4f, .45f); pru.ambientColor = new Color(.5f, .5f, .55f);
                pru.lights[0].intensity = 1.15f; pru.lights[0].transform.rotation = Quaternion.Euler(30, -38, 0); pru.lights[1].intensity = .5f; pru.lights[1].transform.rotation = Quaternion.Euler(18, 160, 0);
                for (int i = 0; i < LadLooks.Count; i++)
                {
                    var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Characters/" + LadLooks.BodyName(i) + ".prefab")); go.hideFlags = HideFlags.HideAndDontSave;
                    LadLooks.Dress(go, i); pru.AddSingleGO(go);
                    foreach (var g in go.GetComponentsInChildren<LODGroup>()) { g.fadeMode = LODFadeMode.None; g.ForceLOD(0); }
                    var head = go.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head); var hat = head.Find("Hat");
                    if (hat) { var r = hat.GetComponent<Renderer>(); log.AppendLine($"{i} head {head.position} hat {r.bounds} scale {hat.lossyScale} det {hat.localToWorldMatrix.determinant}"); }
                    var f = head.position + Vector3.up * .03f; pru.camera.transform.position = f + Quaternion.Euler(6, 20, 0) * Vector3.back * 2.1f; pru.camera.transform.LookAt(f);
                    pru.BeginStaticPreview(new Rect(0, 0, S, S)); pru.camera.Render(); var t = pru.EndStaticPreview(); sheet.SetPixels32(i % C * S, (4 - i / C) * S, S, S, t.GetPixels32());
                    Object.DestroyImmediate(t); Object.DestroyImmediate(go);
                }
            }
            finally { pru.Cleanup(); }
            File.WriteAllBytes("Artifacts/NewCity/Captures/lad_bodies.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet); File.WriteAllText("Artifacts/NewCity/lad-bodies.txt", log.ToString());
            return "lad-bodies";
        }
    }
}
