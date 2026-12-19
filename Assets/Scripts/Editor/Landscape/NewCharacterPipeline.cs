#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityMeshSimplifier;
using Object = UnityEngine.Object;

/// <summary>Builds mobile-ready role prefabs from the supplied Mixamo FBXs. Source art stays editable.</summary>
public static class NewCharacterPipeline
{
    public const string Output = "Assets/Generated/NewRoleCharacters";
    const string Source = "Assets/NEW ANIMATIONS & Characters";
    const string Previous = "Assets/Floreswa/Models/Animation Clips/male03_2@";
    const string Report = "Artifacts/Recovery/new-character-import.txt";

    readonly struct ClipSpec
    {
        public readonly string Name, File;
        public readonly bool Loop;
        public readonly float Contact;
        public ClipSpec(string name, string file, bool loop, float contact)
        {
            Name = name;
            File = file;
            Loop = loop;
            Contact = contact;
        }
    }

    [MenuItem("Hooligan/Characters/Build supplied characters")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build character assets in Edit Mode.");
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Artifacts/Recovery");
        AssetDatabase.Refresh();
        var report = new List<string>();
        try
        {
            var clips = ImportMotions(report);
            var controller = BuildController(clips);
            var roles = RoleCharacterModels.Current;
            var gangs = new[] { "Gang Guy SHANON", "Gang Guy Ninja", "Gang Guy Olivia" };
            var locals = new[] { "Local Guy James", "local Guy Megan", "Local Guy Remy" };
            var police = new[] { "Swat" };
            var gangRegistry = BuildRegistry("Gangs", gangs, controller, clips, roles.gangs, report);
            var civilianRegistry = BuildRegistry("Locals", locals, controller, clips, roles.civilians, report);
            var policeRegistry = BuildRegistry("Police", police, controller, clips, roles.police, report);

            roles.gangs = gangRegistry;
            roles.civilians = civilianRegistry;
            roles.police = policeRegistry;
            EditorUtility.SetDirty(roles);

            // Existing scenes and menus reference older registry GUIDs directly.
            // Preserve those GUIDs and entry counts used by saved portrait indices.
            Activate();
            NewCharacterKitBuilder.Build();
            AssetDatabase.SaveAssets();
            report.Add("SUCCESS · Three gang rigs, three local rigs and one police rig.");
        }
        catch (Exception ex)
        {
            report.Add(ex.ToString());
            throw;
        }
        finally
        {
            File.WriteAllLines(Report, report);
            EditorUtility.ClearProgressBar();
        }
    }

    public static void Activate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Activate character registries in Edit Mode.");
        var roles = RoleCharacterModels.Current;
        if (!roles || !roles.gangs || !AssetDatabase.GetAssetPath(roles.gangs).StartsWith(Output + "/", StringComparison.Ordinal))
            throw new InvalidOperationException("Build the supplied characters before activating them.");
        foreach (var guid in AssetDatabase.FindAssets("t:CharacterPortraitRegistry"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith(Output + "/", StringComparison.Ordinal)) continue;
            var registry = AssetDatabase.LoadAssetAtPath<CharacterPortraitRegistry>(path);
            if (!registry || registry.entries.Count == 0) continue;
            var replacement = path.IndexOf("police", StringComparison.OrdinalIgnoreCase) >= 0 ? roles.police :
                path.IndexOf("civilian", StringComparison.OrdinalIgnoreCase) >= 0 || path.IndexOf("local", StringComparison.OrdinalIgnoreCase) >= 0 ? roles.civilians : roles.gangs;
            for (int i = 0; i < registry.entries.Count; i++)
            {
                var authored = replacement.entries[i % replacement.entries.Count];
                var entry = registry.entries[i];
                entry.modelPrefab = authored.modelPrefab; entry.optimizedModelPrefab = authored.optimizedModelPrefab;
                entry.animatorController = authored.animatorController; entry.sourceModelAssetPath = authored.sourceModelAssetPath;
            }
            EditorUtility.SetDirty(registry);
        }
        AssetDatabase.SaveAssets();
    }

    static Dictionary<string, (AnimationClip clip, float contact)> ImportMotions(List<string> report)
    {
        var specs = new List<ClipSpec>();
        void New(string state, bool loop = false, float contact = 0, string sourceName = null) =>
            specs.Add(new ClipSpec(state, Source + "/Ch38_nonPBR@" + (sourceName ?? state) + ".fbx", loop, contact));
        void Other(string state, string file, bool loop = false) =>
            specs.Add(new ClipSpec(state, Source + "/" + file + ".fbx", loop, 0));
        void Old(string state, string file, bool loop = true) =>
            specs.Add(new ClipSpec(state, Previous + file + ".fbx", loop, 0));

        New("Walking", true); New("Running", true);
        New("Punching", contact: .34f); New("Cross Punch", contact: .30f);
        New("Punch Combo", contact: .23f); New("Quad Punch", contact: .19f);
        New("Kicking", contact: .40f); New("Mma Kick", contact: .46f);
        New("Mma Kick 2", contact: .45f, sourceName: "Mma Kick (1)");
        New("Hit To Body"); New("Rib Hit"); New("Shoulder Hit And Fall");
        New("Dying"); New("Dying Backwards"); New("Falling Back Death");
        New("Clapping", true); New("Taunt", true); New("Taunt Gesture", true); New("Disappointed");
        Other("Cheering", "Supporters Cheering", true);
        Other("Police Run", "PoliceONLY run forward with rifle", true);
        Other("Disappoint", "Disappoint");
        Other("Fence Entry", "VeryNear from FENCE Entry");
        Old("Bouncing Fight Idle", "Bouncing Fight Idle");
        Old("Walking 2", "Dwarf Walk");
        Old("Unarmed Run Forward", "Running");
        Old("Head Hit", "Head Hit", false);
        Old("Rallying", "Rallying"); Old("Standing Fist Pump", "Standing Fist Pump");
        Old("Happy Hand Gesture", "Happy Hand Gesture"); Old("Cheering 2", "Cheering");

        var clips = new Dictionary<string, (AnimationClip clip, float contact)>();
        foreach (var spec in specs)
        {
            bool supplied = spec.File.StartsWith(Source + "/", StringComparison.Ordinal);
            if (supplied) ConfigureMotion(spec);
            var imported = AssetDatabase.LoadAllAssetsAtPath(spec.File).OfType<AnimationClip>()
                .FirstOrDefault(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (!imported || !imported.humanMotion)
                throw new InvalidOperationException("Humanoid motion could not be loaded: " + spec.File);
            var clip = Object.Instantiate(imported);
            clip.name = spec.Name;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = spec.Loop;
            settings.loopBlend = spec.Loop;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            clip = SaveAsset(clip, Output + "/" + spec.Name + ".anim");
            clips.Add(spec.Name, (clip, spec.Contact));
            report.Add($"CLIP {spec.Name}: {clip.length:0.00} seconds, humanoid, loop={spec.Loop}, strike at {spec.Contact:0.00}");
        }
        var aliases = new Dictionary<string, string>
        {
            ["Idle"] = "Relaxed Idle", ["Ready Idle"] = "Bouncing Fight Idle", ["Happy Idle"] = "Happy Hand Gesture",
            ["Police Watch"] = "Relaxed Idle", ["Right Punching"] = "Punching", ["Left Punching"] = "Punch Combo",
            ["Right Cross Punch"] = "Cross Punch", ["Right Hook Punch"] = "Quad Punch",
            ["Falling Back Death From Right Punch"] = "Falling Back Death",
            ["Falling Forward Death From Left Punch"] = "Dying", ["Dwarf Walk"] = "Walking 2",
            ["Task Chant"] = "Rallying", ["Task Watch"] = "Relaxed Idle", ["Task Talk"] = "Happy Hand Gesture",
            ["Task Treat"] = "Relaxed Idle", ["Task Pickup"] = "Relaxed Idle"
        };
        // The previously shipped neutral idle keyframes still animate compatible bone paths.
        // Prefer the verified humanoid idle when the legacy neutral clip has generic bindings.
        const string idlePath = "Assets/Models/Character/animations/Idle.anim";
        var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(idlePath);
        if (idle && idle.humanMotion)
        {
            var clip = Object.Instantiate(idle);
            clip.name = "Relaxed Idle";
            AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            var setup = AnimationUtility.GetAnimationClipSettings(clip);
            setup.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, setup);
            clips["Relaxed Idle"] = (SaveAsset(clip, Output + "/Relaxed Idle.anim"), 0);
        }
        else clips["Relaxed Idle"] = clips["Bouncing Fight Idle"];
        foreach (var alias in aliases) clips.Add(alias.Key, clips[alias.Value]);
        return clips;
    }

    static void ConfigureMotion(ClipSpec spec)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(spec.File);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.animationCompression = ModelImporterAnimationCompression.Optimal;
        importer.humanDescription = AutoHumanoid();
        importer.SaveAndReimport();
        var settings = importer.defaultClipAnimations;
        foreach (var clip in settings)
        {
            clip.name = spec.Name;
            clip.loopTime = spec.Loop;
            clip.loopPose = spec.Loop;
            clip.lockRootPositionXZ = true;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.events = Array.Empty<AnimationEvent>();
        }
        importer.clipAnimations = settings;
        importer.SaveAndReimport();
    }

    static AnimatorController BuildController(Dictionary<string, (AnimationClip clip, float contact)> clips)
    {
        string path = Output + "/New RTS Humanoid.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = controller.layers[0].stateMachine;
        foreach (var child in machine.states) machine.RemoveState(child.state);
        int i = 0;
        foreach (var entry in clips)
        {
            var state = machine.AddState(entry.Key, new Vector3(250 + i % 5 * 220, 80 + i / 5 * 66));
            state.motion = entry.Value.clip;
            state.writeDefaultValues = true;
            if (entry.Key == "Idle") machine.defaultState = state;
            i++;
        }
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static CharacterPortraitRegistry BuildRegistry(string name, string[] models, AnimatorController controller,
        Dictionary<string, (AnimationClip clip, float contact)> clips, CharacterPortraitRegistry fallback, List<string> report)
    {
        var registry = AssetDatabase.LoadAssetAtPath<CharacterPortraitRegistry>(Output + "/" + name + ".asset");
        if (!registry)
        {
            registry = ScriptableObject.CreateInstance<CharacterPortraitRegistry>();
            AssetDatabase.CreateAsset(registry, Output + "/" + name + ".asset");
        }
        var entries = new List<CharacterPortraitRegistry.Entry>();
        foreach (string model in models)
        {
            EditorUtility.DisplayProgressBar("Building mobile character variants", model, entries.Count / (float)models.Length);
            string path = Source + "/" + model + ".fbx";
            string tag = model.Replace(" ", "_");
            var textures = ExtractDiffuseTextures(path, tag, report);
            ConfigureModel(path);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance = Object.Instantiate(source);
            try
            {
                instance.name = model;
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                instance.transform.localScale = Vector3.one;
                var animator = instance.GetComponent<Animator>();
                if (!animator || !animator.avatar || !animator.avatar.isHuman || !animator.avatar.isValid)
                    throw new InvalidOperationException("Invalid humanoid avatar: " + path);
                var avatar = Object.Instantiate(animator.avatar);
                avatar.name = tag + " Avatar";
                animator.avatar = SaveAsset(avatar, Output + "/" + tag + "_Avatar.asset");
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullCompletely;

                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (skins.Length == 0) throw new InvalidOperationException("No skinned geometry: " + path);
                Bounds bounds = skins[0].bounds;
                int sourceTriangles = skins.Sum(skin => TriangleCount(skin.sharedMesh));
                int nearTriangles = 0, farTriangles = 0;
                var lod0 = new List<Renderer>();
                var lod1 = new List<Renderer>();
                for (int i = 0; i < skins.Length; i++)
                {
                    var skin = skins[i];
                    var original = skin.sharedMesh;
                    if (!original) continue;
                    bounds.Encapsulate(skin.bounds);
                    int triangles = TriangleCount(original);
                    float nearRatio = Mathf.Min(1, Mathf.Max(220f / triangles, 6600f / sourceTriangles));
                    float farRatio = Mathf.Min(nearRatio, Mathf.Max(90f / triangles, 1550f / sourceTriangles));
                    var near = Reduce(original, nearRatio, tag + "_" + i + "_Near");
                    var far = Reduce(original, farRatio, tag + "_" + i + "_Far");
                    var mats = skin.sharedMaterials.Select(mat => MakeMaterial(tag, mat, textures)).ToArray();
                    skin.sharedMesh = near;
                    skin.sharedMaterials = mats;
                    skin.quality = SkinQuality.Bone2;
                    skin.updateWhenOffscreen = false;
                    lod0.Add(skin);
                    nearTriangles += TriangleCount(near);

                    var low = new GameObject(skin.name + " · Distance");
                    low.transform.SetParent(skin.transform, false);
                    var distant = low.AddComponent<SkinnedMeshRenderer>();
                    distant.sharedMesh = far;
                    distant.sharedMaterials = mats;
                    distant.bones = skin.bones;
                    distant.rootBone = skin.rootBone;
                    distant.localBounds = skin.localBounds;
                    distant.quality = SkinQuality.Bone2;
                    distant.updateWhenOffscreen = false;
                    distant.shadowCastingMode = ShadowCastingMode.Off;
                    lod1.Add(distant);
                    farTriangles += TriangleCount(far);
                }
                var lod = instance.GetComponent<LODGroup>();
                if (!lod) lod = instance.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(.077f, lod0.ToArray()), new LOD(.012f, lod1.ToArray()) });
                lod.fadeMode = LODFadeMode.None;
                lod.RecalculateBounds();
                var profile = instance.AddComponent<CharacterVisualProfile>();
                profile.baseScale = 1.8f / Mathf.Max(.1f, bounds.size.y);
                profile.deathSeconds = Mathf.Max(clips["Dying"].clip.length, clips["Dying Backwards"].clip.length);
                profile.attackSeconds = new[] { "Right Punching", "Left Punching", "Right Cross Punch", "Right Hook Punch" }
                    .Select(state => clips[state].clip.length).ToArray();
                instance.AddComponent<CharacterMotionSet>().Motions = clips.Select(entry => new CharacterMotionSet.Motion
                {
                    state = entry.Key, seconds = entry.Value.clip.length, contact = entry.Value.contact
                }).ToArray();
                var prefab = PrefabUtility.SaveAsPrefabAsset(instance, Output + "/" + tag + ".prefab");
                var portrait = fallback && fallback.entries.Count > 0 ? fallback.entries[0].portrait : null;
                entries.Add(new CharacterPortraitRegistry.Entry
                {
                    modelPrefab = prefab, optimizedModelPrefab = prefab, animatorController = controller,
                    sourceModelAssetPath = path, portrait = portrait
                });
                report.Add($"MODEL {model}: {sourceTriangles:N0} original -> {nearTriangles:N0} near / {farTriangles:N0} distance triangles");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
        registry.entries = entries;
        EditorUtility.SetDirty(registry);
        return registry;
    }

    static void ConfigureModel(string path)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = false;
        importer.isReadable = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importBlendShapes = false;
        importer.skinWeights = ModelImporterSkinWeights.Custom;
        importer.maxBonesPerVertex = 2;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        importer.humanDescription = AutoHumanoid();
        importer.SaveAndReimport();
    }

    static HumanDescription AutoHumanoid() => new HumanDescription
    {
        human = Array.Empty<HumanBone>(), skeleton = Array.Empty<SkeletonBone>(),
        upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f,
        armStretch = .05f, legStretch = .05f
    };

    static Mesh Reduce(Mesh original, float ratio, string name)
    {
        Mesh mesh;
        if (ratio > .96f) mesh = Object.Instantiate(original);
        else
        {
            var simplifier = new MeshSimplifier();
            simplifier.Initialize(original);
            simplifier.SimplifyMesh(ratio);
            mesh = simplifier.ToMesh();
        }
        mesh.name = name;
        mesh.bindposes = original.bindposes;
        mesh.RecalculateBounds();
        MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
        return SaveAsset(mesh, Output + "/" + name + ".asset");
    }

    static int TriangleCount(Mesh mesh)
    {
        if (!mesh) return 0;
        int triangles = 0;
        for (int i = 0; i < mesh.subMeshCount; i++) triangles += (int)mesh.GetIndexCount(i) / 3;
        return triangles;
    }

    static T SaveAsset<T>(T src, string path) where T : Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!existing)
        {
            AssetDatabase.CreateAsset(src, path);
            return src;
        }
        EditorUtility.CopySerialized(src, existing);
        Object.DestroyImmediate(src);
        return existing;
    }

    static Material MakeMaterial(string character, Material original, Dictionary<string, Texture2D> textures)
    {
        string sourceName = original ? original.name : "Default";
        string key = sourceName.ToLowerInvariant();
        string path = Output + "/" + character + "_" + string.Concat(sourceName.Select(c => char.IsLetterOrDigit(c) ? c : '_')) + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.name = (key.Contains("topmat") || CrewKit.IsShirtRenderer(key) ? "FactionCloth_" : "") + sourceName;
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", .15f);
        Texture2D texture = FindDiffuse(key, textures);
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_MainTex", texture);
        bool cutout = texture && (key.Contains("hair") || key.Contains("eyelash"));
        material.SetFloat("_AlphaClip", cutout ? 1 : 0);
        material.SetFloat("_Cutoff", .41f);
        material.SetFloat("_Cull", cutout ? (float)CullMode.Off : (float)CullMode.Back);
        material.SetOverrideTag("RenderType", cutout ? "TransparentCutout" : "Opaque");
        material.renderQueue = cutout ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
        if (cutout) material.EnableKeyword("_ALPHATEST_ON");
        else material.DisableKeyword("_ALPHATEST_ON");
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D FindDiffuse(string material, Dictionary<string, Texture2D> textures)
    {
        if (textures.Count == 1) return textures.Values.First();
        string exact = material.Replace("mat", "").Replace("soldier_", "");
        string slot = material.Contains("hair") || (material.EndsWith("body1") && material.StartsWith("ch")) ? "_1002_" : "_1001_";
        foreach (var pair in textures)
            if (pair.Key.Contains("_" + exact + "_") || pair.Key.Contains(slot)) return pair.Value;
        if (material.Contains("head")) return textures.FirstOrDefault(pair => pair.Key.Contains("_head_")).Value;
        if (material.Contains("body")) return textures.FirstOrDefault(pair => pair.Key.Contains("_body_")).Value;
        return textures.Values.FirstOrDefault();
    }

    static Dictionary<string, Texture2D> ExtractDiffuseTextures(string path, string character, List<string> report)
    {
        var textures = new Dictionary<string, Texture2D>();
        using var input = new BinaryReader(File.OpenRead(path));
        input.BaseStream.Position = 23;
        bool wide = input.ReadUInt32() >= 7500;
        var objects = Children(input, input.BaseStream.Length, wide).First(node => node.name == "Objects");
        input.BaseStream.Position = objects.content;
        foreach (var node in Children(input, objects.end, wide))
        {
            if (node.name != "Video") continue;
            string filename = null;
            byte[] bytes = null;
            input.BaseStream.Position = node.content;
            foreach (var part in Children(input, node.end, wide))
            {
                if (part.name != "RelativeFilename" && part.name != "Content") continue;
                input.BaseStream.Position = part.properties;
                byte property = input.ReadByte();
                int length = input.ReadInt32();
                if (length <= 0 || input.BaseStream.Position + length > part.end) continue;
                if (property == 'S' && part.name == "RelativeFilename")
                    filename = Path.GetFileName(System.Text.Encoding.UTF8.GetString(input.ReadBytes(length)).Replace('\\', '/'));
                if (property == 'R' && part.name == "Content" &&
                    filename != null && filename.IndexOf("diffuse", StringComparison.OrdinalIgnoreCase) >= 0)
                    bytes = input.ReadBytes(length);
            }
            if (filename == null || bytes == null || textures.ContainsKey(filename.ToLowerInvariant())) continue;
            int maximum = filename.IndexOf("1001", StringComparison.Ordinal) >= 0 || filename.Contains("Body") ? 1024 : 512;
            string texturePath = Output + "/" + character + "_" + filename;
            SaveResizedTexture(bytes, texturePath, maximum);
            textures.Add(filename.ToLowerInvariant(), AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            report.Add($"TEXTURE {character} / {filename}: {maximum}px atlas with Android ASTC compression.");
        }
        if (textures.Count == 0) throw new InvalidOperationException("No embedded diffuse atlas found in " + path);
        return textures;
    }

    static IEnumerable<(string name, long properties, long content, long end)> Children(BinaryReader input, long parentEnd, bool wide)
    {
        long header = wide ? 25 : 13;
        while (input.BaseStream.Position + header <= parentEnd)
        {
            long end = wide ? (long)input.ReadUInt64() : input.ReadUInt32();
            if (wide) input.ReadUInt64(); else input.ReadUInt32();
            long propertyBytes = wide ? (long)input.ReadUInt64() : input.ReadUInt32();
            int length = input.ReadByte();
            if (end == 0 || end > parentEnd || end < input.BaseStream.Position) yield break;
            string name = System.Text.Encoding.ASCII.GetString(input.ReadBytes(length));
            long properties = input.BaseStream.Position;
            yield return (name, properties, properties + propertyBytes, end);
            input.BaseStream.Position = end;
        }
    }

    static void SaveResizedTexture(byte[] bytes, string path, int max)
    {
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        var before = RenderTexture.active;
        RenderTexture target = null;
        Texture2D resized = null;
        try
        {
            if (!source.LoadImage(bytes)) throw new InvalidOperationException("Can't decode embedded image " + path);
            float scale = Mathf.Min(1, max / (float)Mathf.Max(source.width, source.height));
            int width = Mathf.Max(2, Mathf.RoundToInt(source.width * scale));
            int height = Mathf.Max(2, Mathf.RoundToInt(source.height * scale));
            target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            resized = new Texture2D(width, height, TextureFormat.RGBA32, false);
            resized.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            File.WriteAllBytes(path, resized.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = before;
            if (target) RenderTexture.ReleaseTemporary(target);
            if (resized) Object.DestroyImmediate(resized);
            Object.DestroyImmediate(source);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.maxTextureSize = max;
        importer.mipmapEnabled = true;
        importer.alphaIsTransparency = true;
        var android = importer.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = max;
        android.format = TextureImporterFormat.ASTC_6x6;
        importer.SetPlatformTextureSettings(android);
        importer.SaveAndReimport();
    }
}
#endif
