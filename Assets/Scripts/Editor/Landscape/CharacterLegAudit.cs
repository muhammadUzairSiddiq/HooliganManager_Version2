#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Poses every in-game character model in Idle / Walking and reports where its lowest vertex sits
/// relative to the root (feet should be ~0), each renderer's material and shader, and saves a picture.
/// Bridge command: character-leg-audit → Artifacts/Recovery/character-leg-audit.txt (+ .png per model).
/// </summary>
public static class CharacterLegAudit
{
    [MenuItem("Hooligan/Recovery/Audit character legs")]
    public static void Run()
    {
        var rows = new List<string>();
        Directory.CreateDirectory("Artifacts/Recovery/CharacterLegs");
        var registries = new List<CharacterPortraitRegistry>();
        var roles = RoleCharacterModels.Current;
        if (roles) registries.AddRange(new[] { roles.civilians, roles.gangs, roles.police });
        foreach (var guid in AssetDatabase.FindAssets("t:CharacterPortraitRegistry"))
        {
            var registry = AssetDatabase.LoadAssetAtPath<CharacterPortraitRegistry>(AssetDatabase.GUIDToAssetPath(guid));
            if (registry && !registries.Contains(registry)) registries.Add(registry);
        }
        foreach (var registry in registries.Where(r => r && r.entries != null))
        {
            for (int index = 0; index < registry.entries.Count; index++)
            {
                var entry = registry.entries[index];
                var prefab = entry.optimizedModelPrefab ? entry.optimizedModelPrefab : entry.modelPrefab;
                if (!prefab) { rows.Add($"FAIL {registry.name}[{index}] has no model"); continue; }
                var instance = (GameObject)Object.Instantiate(prefab);
                instance.transform.position = Vector3.zero;
                try { Audit(registry.name + "_" + index, entry, instance, rows); }
                finally { Object.DestroyImmediate(instance); }
            }
        }
        rows.Add("UTC " + System.DateTime.UtcNow.ToString("o"));
        File.WriteAllLines("Artifacts/Recovery/character-leg-audit.txt", rows);
        Debug.Log("Character leg audit written: " + rows.Count + " rows");
    }

    static void Audit(string id, CharacterPortraitRegistry.Entry entry, GameObject instance, List<string> rows)
    {
        rows.Add($"== {id}  model={AssetDatabase.GetAssetPath(entry.modelPrefab)}");
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            var mats = string.Join(", ", renderer.sharedMaterials.Select(m => m ? $"{m.name}<{(m.shader ? m.shader.name : "no shader")}{(m.shader && !m.shader.isSupported ? " UNSUPPORTED" : "")}{(m.HasProperty("_Surface") && m.GetFloat("_Surface") > .5f ? " TRANSPARENT" : "")}{(m.HasProperty("_BaseColor") ? $" a={m.GetColor("_BaseColor").a:0.00}" : "")}>" : "NULL"));
            var bounds = renderer is SkinnedMeshRenderer s && s.sharedMesh ? s.sharedMesh.bounds.ToString("0.00") : "";
            rows.Add($"   renderer {renderer.name} enabled={renderer.enabled} active={renderer.gameObject.activeInHierarchy} mats=[{mats}] meshBounds={bounds}");
        }
        var controller = entry.animatorController as UnityEditor.Animations.AnimatorController;
        var states = controller ? controller.layers[0].stateMachine.states.Select(s => s.state).ToArray() : new UnityEditor.Animations.AnimatorState[0];
        foreach (var name in new[] { "Idle", "Walking", "Running" })
        {
            var clip = states.FirstOrDefault(s => s.name == name)?.motion as AnimationClip;
            if (!clip) { rows.Add($"   {name}: no clip"); continue; }
            clip.SampleAnimation(instance, Mathf.Min(clip.length * .4f, .5f));
            float maxY = float.MinValue;
            var mesh = new Mesh();
            foreach (bool distance in new[] { false, true })
            {
                float minY = float.MaxValue, top = float.MinValue;
                var parts = new List<string>();
                foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.name.Contains("Distance") != distance) continue;
                    skin.BakeMesh(mesh, true);
                    float partMin = float.MaxValue;
                    foreach (var v in mesh.vertices)
                    {
                        // BakeMesh(useScale) already applies scale, so only position + rotation are applied here.
                        float y = (skin.transform.position + skin.transform.rotation * v).y - instance.transform.position.y;
                        partMin = Mathf.Min(partMin, y); top = Mathf.Max(top, y);
                    }
                    minY = Mathf.Min(minY, partMin);
                    parts.Add($"{skin.name}:{partMin:0.00}");
                }
                if (parts.Count == 0) continue;
                maxY = Mathf.Max(maxY, top);
                bool grounded = minY > -.15f && minY < .2f;
                rows.Add($"   {(grounded ? "PASS" : "FAIL")} {(distance ? "far" : "near")} {name} clip={clip.name} feet(minY)={minY:0.00} head(maxY)={top:0.00} parts=[{string.Join(" ", parts)}]");
            }
            Object.DestroyImmediate(mesh);
            if (name == "Walking")
            {
                Capture(instance, $"Artifacts/Recovery/CharacterLegs/{id}.png", maxY);
                var near = instance.GetComponentsInChildren<Renderer>(true).Where(r => !r.name.Contains("Distance")).ToArray();
                if (near.Length < instance.GetComponentsInChildren<Renderer>(true).Length)
                {
                    var lod = instance.GetComponent<LODGroup>();
                    if (lod) lod.enabled = false;
                    foreach (var r in near) r.enabled = false;
                    foreach (var r in instance.GetComponentsInChildren<Renderer>(true)) if (r.name.Contains("Distance")) r.enabled = true;
                    Capture(instance, $"Artifacts/Recovery/CharacterLegs/{id}_far.png", maxY);
                    foreach (var r in near) r.enabled = true;
                    if (lod) lod.enabled = true;
                }
                // As players see it: rival kit painted, gameplay distance, on the pale Home lawn.
                CrewKit.PaintShirt(instance.transform, new Color(.85f, .12f, .1f));
                Capture(instance, $"Artifacts/Recovery/CharacterLegs/{id}_painted_lawn.png", maxY, 7f, new Color(.56f, .8f, .45f));
                Capture(instance, $"Artifacts/Recovery/CharacterLegs/{id}_painted_close.png", maxY, 1f, new Color(.56f, .8f, .45f));
                {
                }
            }
        }
    }

    static void Capture(GameObject instance, string path, float height) => Capture(instance, path, height, 1f, new Color(.3f, .55f, .3f));

    static void Capture(GameObject instance, string path, float height, float distance, Color background)
    {
        var cameraObject = new GameObject("LegAuditCamera");
        var light = new GameObject("LegAuditLight").AddComponent<Light>();
        try
        {
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(40, 150, 0);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            float h = Mathf.Max(1f, height);
            // distance > 1 looks down at the gameplay pitch (~42°) from further away.
            camera.transform.position = instance.transform.position + (distance > 1f
                ? new Vector3(0, h * .9f * distance, h * 1.0f * distance)
                : new Vector3(0, h * .55f, h * 2.1f));
            camera.transform.LookAt(instance.transform.position + Vector3.up * h * .45f);
            var texture = new RenderTexture(256, 384, 24);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(256, 384, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 256, 384), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(image);
        }
        finally
        {
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(light.gameObject);
        }
    }
}
#endif
