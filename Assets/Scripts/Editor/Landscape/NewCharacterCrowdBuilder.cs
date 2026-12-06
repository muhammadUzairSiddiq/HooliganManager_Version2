#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Replaces the existing instanced spectator poses with the supplied local rigs.</summary>
public static class NewCharacterCrowdBuilder
{
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build crowd assets in Edit Mode.");
        const string folder = "Assets/Resources/FloreswaCrowd";
        Directory.CreateDirectory(folder);
        var library = AssetDatabase.LoadAssetAtPath<CrowdPoseLibrary>(folder + "/Poses.asset");
        if (!library) { library = ScriptableObject.CreateInstance<CrowdPoseLibrary>(); AssetDatabase.CreateAsset(library, folder + "/Poses.asset"); }
        var variants = new List<CrowdPoseLibrary.Variant>();
        var pixels = new Dictionary<Texture, Texture2D>();
        var report = new List<string>();
        string[] actions = { "Cheering", "Clapping", "Taunt", "Taunt Gesture", "Rallying", "Standing Fist Pump", "Happy Hand Gesture", "Cheering 2", "Clapping", "Walking" };
        try
        {
            for (int action = 0; action < actions.Length; action++)
            {
                var entry = RoleCharacterModels.Current.civilians.entries[action % 3];
                var instance = Object.Instantiate(entry.optimizedModelPrefab);
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                instance.transform.localScale = Vector3.one;
                try
                {
                    var controller = entry.animatorController as UnityEditor.Animations.AnimatorController;
                    var animator = instance.GetComponent<Animator>();
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    var clip = (AnimationClip)controller.layers[0].stateMachine.states.First(s => s.state.name == actions[action]).state.motion;
                    var variant = new CrowdPoseLibrary.Variant { name = instance.name + " / " + actions[action], duration = clip.length, poses = new Mesh[16] };
                    var skins = instance.GetComponent<LODGroup>().GetLODs()[1].renderers.Cast<SkinnedMeshRenderer>().ToArray();
                    float scale = instance.GetComponent<CharacterVisualProfile>().baseScale;
                    for (int pose = 0; pose < variant.poses.Length; pose++)
                    {
                        EditorUtility.DisplayProgressBar("Replacing supporters", variant.name, (action * 16 + pose) / 160f);
                        animator.Play(Animator.StringToHash(actions[action]), 0, pose / (float)variant.poses.Length);
                        animator.Update(0);
                        var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var colors = new List<Color>(); var kitMasks = new List<Vector2>(); var indices = new List<int>();
                        foreach (var skin in skins)
                        {
                            var baked = new Mesh(); skin.BakeMesh(baked);
                            var v = baked.vertices; var n = baked.normals; var uv = baked.uv;
                            for (int sub = 0; sub < baked.subMeshCount; sub++)
                            {
                                var material = skin.sharedMaterials[Mathf.Min(sub, skin.sharedMaterials.Length - 1)];
                                bool cloth = material.name.StartsWith("FactionCloth", StringComparison.Ordinal);
                                var texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : material.mainTexture;
                                if (texture && !pixels.ContainsKey(texture)) pixels.Add(texture, ReadPixels(texture));
                                var mask = material.HasProperty("_FactionMask") ? material.GetTexture("_FactionMask") : null;
                                if (mask && !pixels.ContainsKey(mask)) pixels.Add(mask, ReadPixels(mask));
                                var remap = new Dictionary<int, int>();
                                foreach (int index in baked.GetTriangles(sub))
                                {
                                    if (!remap.TryGetValue(index, out int mapped))
                                    {
                                        mapped = vertices.Count; remap[index] = mapped;
                                        vertices.Add(skin.transform.TransformPoint(v[index]) * scale);
                                        normals.Add(skin.transform.TransformDirection(n[index]).normalized);
                                        Color color = texture && uv.Length == v.Length ? pixels[texture].GetPixelBilinear(uv[index].x, uv[index].y) : material.color;
                                        if (!material.HasProperty("_AlphaClip") || material.GetFloat("_AlphaClip") < .5f) color.a = 1;
                                        float tint = !cloth ? 0 : mask && uv.Length == v.Length ? pixels[mask].GetPixelBilinear(uv[index].x, uv[index].y).r : 1;
                                        kitMasks.Add(new Vector2(tint, 0));
                                        colors.Add(color);
                                    }
                                    indices.Add(mapped);
                                }
                            }
                            Object.DestroyImmediate(baked);
                        }
                        var mesh = new Mesh { name = "Supporter_" + action + "_" + pose };
                        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors); mesh.SetUVs(0, kitMasks); mesh.SetTriangles(indices, 0); mesh.RecalculateBounds();
                        if (mesh.vertexCount > 1100)
                        {
                            var simplifier = new UnityMeshSimplifier.MeshSimplifier();
                            var options = UnityMeshSimplifier.SimplificationOptions.Default;
                            options.PreserveBorderEdges = options.PreserveUVSeamEdges = options.PreserveUVFoldoverEdges = false;
                            simplifier.SimplificationOptions = options;
                            simplifier.Initialize(mesh); simplifier.SimplifyMesh(Mathf.Min(.9f, 800f / mesh.vertexCount));
                            var reduced = simplifier.ToMesh(); reduced.name = mesh.name;
                            Object.DestroyImmediate(mesh); mesh = reduced;
                        }
                        string path = folder + "/" + mesh.name + ".asset";
                        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        if (old) { old.Clear(false); EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); mesh = old; }
                        else AssetDatabase.CreateAsset(mesh, path);
                        mesh.UploadMeshData(false);
                        EditorUtility.SetDirty(mesh);
                        variant.poses[pose] = mesh;
                    }
                    variants.Add(variant);
                    int clothing = variant.poses[0].uv.Count(mask => mask.x > .5f);
                    int natural = variant.poses[0].vertexCount - clothing;
                    if (clothing == 0 || natural == 0) throw new InvalidOperationException("Crowd must retain both faction clothing and natural face/skin colours: " + variant.name);
                    report.Add(variant.name + ": 16 instanced poses, peak " + variant.poses.Max(p => p.vertexCount) + " vertices; " + clothing + " clothing / " + natural + " authored-colour vertices in pose 0.");
                }
                finally { Object.DestroyImmediate(instance); }
            }
            library.variants = variants.ToArray(); EditorUtility.SetDirty(library); AssetDatabase.SaveAssets();
            Preview(library);
            report.Add("SUCCESS: all 160 spectator poses replaced in place; no per-spectator Animator or NavMeshAgent.");
        }
        catch (Exception ex) { report.Add(ex.ToString()); throw; }
        finally
        {
            foreach (var texture in pixels.Values) Object.DestroyImmediate(texture);
            EditorUtility.ClearProgressBar(); File.WriteAllLines("Artifacts/Recovery/new-supporter-crowd.txt", report);
        }
    }

    public static void PreviewCurrent()
    {
        var library = Resources.Load<CrowdPoseLibrary>("FloreswaCrowd/Poses");
        foreach (var variant in library.variants) foreach (var mesh in variant.poses)
        {
            // CopySerialized can leave an already rendered asset's GPU buffers stale.
            // Reset through the mesh setters before previewing a changed vertex layout.
            var vertices = mesh.vertices; var normals = mesh.normals; var colors = mesh.colors;
            var uv = mesh.uv; var triangles = mesh.triangles;
            mesh.Clear(false); mesh.vertices = vertices; mesh.normals = normals; mesh.colors = colors;
            mesh.uv = uv; mesh.triangles = triangles; mesh.RecalculateBounds(); mesh.UploadMeshData(false);
        }
        Preview(library);
    }

    static void Preview(CrowdPoseLibrary library)
    {
        const int w = 240, h = 340;
        var sheet = new Texture2D(w * 3, h * 2, TextureFormat.RGB24, false);
        for (int row = 0; row < 2; row++) for (int column = 0; column < 3; column++)
        {
            var preview = new PreviewRenderUtility();
            var material = new Material(Shader.Find("Hooligan/Supplied Instanced Supporter"));
            try
            {
                material.SetColor("_BaseColor", row == 0 ? CrewKit.HomeColor : new Color(.92f, .12f, .16f));
                var instance = new GameObject("New supporter preview", typeof(MeshFilter), typeof(MeshRenderer));
                instance.GetComponent<MeshFilter>().sharedMesh = library.variants[column].poses[4];
                instance.GetComponent<MeshRenderer>().sharedMaterial = material;
                preview.AddSingleGO(instance);
                instance.transform.rotation = Quaternion.Euler(0, 165, 0);
                preview.camera.orthographic = true; preview.camera.orthographicSize = 1.08f;
                preview.camera.transform.position = new Vector3(0, 1, -4); preview.camera.transform.LookAt(new Vector3(0, .95f, 0));
                preview.camera.nearClipPlane = .01f; preview.camera.farClipPlane = 20;
                preview.camera.clearFlags = CameraClearFlags.SolidColor; preview.camera.backgroundColor = new Color(.09f, .12f, .15f);
                preview.BeginStaticPreview(new Rect(0, 0, w, h)); preview.Render(true);
                var image = preview.EndStaticPreview(); sheet.SetPixels(column * w, (1 - row) * h, w, h, image.GetPixels()); Object.DestroyImmediate(image);
            }
            finally { preview.Cleanup(); Object.DestroyImmediate(material); }
        }
        sheet.Apply(); File.WriteAllBytes("Artifacts/Recovery/supplied-supporter-colours.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
    }

    static Texture2D ReadPixels(Texture texture)
    {
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            Graphics.Blit(texture, target); RenderTexture.active = target;
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); copy.Apply(); return copy;
        }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
    }
}
#endif
