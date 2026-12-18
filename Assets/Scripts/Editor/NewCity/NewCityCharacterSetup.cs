#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// WP6 Unity setup for the new-city characters, police horse and street vegetation.
    /// Never opens or edits a scene: prefabs are built in a preview scene.
    /// Bridge: write one command into .utmp/wp6-command.txt; the report goes to Artifacts/NewCity/wp6-unity-check.txt.
    /// Commands: wp6-check (report only) | wp6-import (import settings, then report) | wp6-build (import settings,
    /// Animator Controllers, prefabs, then report). Contract: Docs/Recovery/New_City/WP6_Characters.md.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityCharacterSetup
    {
        public const string CommandPath = ".utmp/wp6-command.txt";
        public const string ReportPath = "Artifacts/NewCity/wp6-unity-check.txt";
        const string CharRoot = "Assets/NewCity/Art/Characters/";
        const string NatureRoot = "Assets/NewCity/Art/Models/Nature/";
        const string AnimsPath = CharRoot + "Animations/HM_Anims.fbx";
        const string HorsePath = CharRoot + "Police_Horse.fbx";
        const string ControllerRoot = CharRoot + "Controllers/";
        const string PrefabCharRoot = "Assets/NewCity/Art/Prefabs/Characters/";
        const string PrefabNatureRoot = "Assets/NewCity/Art/Prefabs/Nature/";
        const string SeatName = "Point_RiderSeat";
        const int MaxBones = 60;
        const int MaxTrisLod0 = 8000;
        // Game camera: 35 deg vertical FOV at 60 m, so the screen is 2 * 60 * tan(17.5 deg) = 37.8 m tall.
        const float GameViewHeight = 37.8f;

        static readonly string[] Fans = { "Fan_Home_A", "Fan_Home_B", "Fan_Home_C", "Fan_Home_F", "Fan_Rival_A", "Fan_Rival_B" };
        static readonly string[] Police = { "Police_Patrol", "Police_Patrol_F", "Police_Riot", "Steward" };
        const string Rider = "Police_Mounted";
        static IEnumerable<string> Looks => Fans.Concat(Police).Append(Rider);
        static readonly string[] NatureNames = { "Tree_Street_Plane", "Tree_Street_Lime", "Tree_Street_Tall", "Tree_Young", "Bush_Round", "Hedge_Block", "Planter_Tree", "Planter_Bush" };
        static readonly HashSet<string> SolidNature = new HashSet<string> { "Planter_Tree", "Planter_Bush" };

        // Clip import rules. Loop = loop time. InPlace = bake XZ into pose (no horizontal root motion at all).
        // Every humanoid clip bakes rotation and height into the pose (based on the original root), so nothing
        // drifts or sinks; prefabs also have Apply Root Motion off.
        static readonly HashSet<string> LoopClips = new HashSet<string> {
            "Idle", "Idle_Talk", "Idle_FoldArms", "Idle_Phone", "Idle_No", "Crouch_Idle", "Sit_Idle",
            "Walk", "Walk_Patrol", "Run", "Sprint", "Chant", "Celebrate", "Push", "Shield_Idle", "Arrest_Kneel", "Ride_Idle",
            "Horse_Idle", "Horse_WalkSlow", "Horse_Walk", "Horse_Gallop" };
        static readonly HashSet<string> MovingClips = new HashSet<string> { "Walk", "Walk_Patrol", "Run", "Sprint", "Hit_Knockback", "Shield_Charge" };

        static NewCityCharacterSetup() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(CommandPath)) return;
            string command;
            try { command = File.ReadAllText(CommandPath).Trim(); File.Delete(CommandPath); }
            catch (IOException) { return; }
            Directory.CreateDirectory("Artifacts/NewCity");
            try
            {
                if (command == "wp6-check") { }
                else if (command == "wp6-import") ApplyImportSettings();
                else if (command == "wp6-build") { ApplyImportSettings(); BuildControllersAndPrefabs(); }
                else if (command == "wp6-capture") Capture();
                else throw new ArgumentException("Unknown command " + command);
                File.WriteAllText(ReportPath, $"{DateTime.Now:s} OK {command}\n" + Report());
            }
            catch (Exception e)
            {
                File.WriteAllText(ReportPath, $"{DateTime.Now:s} FAILED {command}: {e}\n");
                Debug.LogException(e);
            }
        }

        [MenuItem("Hooligan/New City/WP6 Characters/Apply Import Settings + Build Prefabs")]
        static void MenuBuild() { ApplyImportSettings(); BuildControllersAndPrefabs(); File.WriteAllText(ReportPath, $"{DateTime.Now:s} OK menu\n" + Report()); }

        // ---------------------------------------------------------------- import settings

        public static void ApplyImportSettings()
        {
            foreach (var look in Looks) SetupCharacterImporter(CharRoot + look + ".fbx");
            SetupClipImporter(AnimsPath, ModelImporterAnimationType.Human);
            SetupClipImporter(HorsePath, ModelImporterAnimationType.Generic);
            foreach (var n in NatureNames) SetupNatureImporter(NatureRoot + n + ".fbx");
        }

        static ModelImporter Importer(string path) =>
            AssetImporter.GetAtPath(path) as ModelImporter ?? throw new FileNotFoundException("No model importer for " + path);

        static void CommonMesh(ModelImporter mi)
        {
            mi.isReadable = false;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.addCollider = false;
            mi.meshCompression = ModelImporterMeshCompression.Low;
            mi.optimizeMeshPolygons = true;
            mi.optimizeMeshVertices = true;
        }

        static void CommonAnim(ModelImporter mi)
        {
            mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            mi.animationRotationError = 0.5f;
            mi.animationPositionError = 0.5f;
            mi.animationScaleError = 0.5f;
            mi.resampleCurves = true;
        }

        static void SetupCharacterImporter(string path)
        {
            var mi = Importer(path);
            CommonMesh(mi);
            CommonAnim(mi);
            mi.generateSecondaryUV = false;
            mi.skinWeights = ModelImporterSkinWeights.Standard;   // 4 bones per vertex
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;   // clips come from HM_Anims.fbx
            // Optimize Game Objects: the 53 bone transforms are not created in the scene (less CPU per character).
            // Nothing attaches to character bones: shield and baton are skinned into the mesh.
            mi.optimizeGameObjects = true;
            mi.extraExposedTransformPaths = Array.Empty<string>();
            mi.SaveAndReimport();
        }

        static void SetupClipImporter(string path, ModelImporterAnimationType type)
        {
            var mi = Importer(path);
            CommonMesh(mi);
            CommonAnim(mi);
            mi.generateSecondaryUV = false;
            mi.animationType = type;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            bool horse = path == HorsePath;
            if (horse)
            {
                mi.skinWeights = ModelImporterSkinWeights.Standard;
                // The FBX root node carries the 180 deg turn that makes the horse face +Z: keep it.
                if (!mi.preserveHierarchy) { mi.preserveHierarchy = true; mi.SaveAndReimport(); }
                mi.optimizeGameObjects = true;
                var seat = mi.transformPaths.FirstOrDefault(p => p == SeatName || p.EndsWith("/" + SeatName));
                if (seat == null) throw new InvalidOperationException($"{SeatName} not found in {path}");
                mi.extraExposedTransformPaths = new[] { seat };   // the rider parents to it
            }
            else mi.optimizeGameObjects = false;

            var source = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            var clips = new List<ModelImporterClipAnimation>();
            foreach (var c in source)
            {
                string name = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                if (name.StartsWith("__preview__")) continue;
                c.name = name;
                c.loopTime = LoopClips.Contains(name);
                c.loopPose = c.loopTime && !horse;
                c.lockRootRotation = true;            // Bake Into Pose: rotation
                c.keepOriginalOrientation = true;
                // The clip rig faces -Z (Blender -Y); turn every humanoid clip so characters face +Z (transform.forward).
                c.rotationOffset = horse ? 0f : 180f;
                c.lockRootHeightY = true;             // Bake Into Pose: Y
                c.keepOriginalPositionY = true;
                c.heightFromFeet = false;
                c.lockRootPositionXZ = !MovingClips.Contains(name);   // in-place clips: no XZ root motion
                c.keepOriginalPositionXZ = true;
                clips.Add(c);
            }
            mi.clipAnimations = clips.ToArray();
            mi.SaveAndReimport();
        }

        static void SetupNatureImporter(string path)
        {
            var mi = Importer(path);
            CommonMesh(mi);   // colliders stay off in the FBX; the planters get a box collider on the prefab
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.SaveAndReimport();
        }

        // ---------------------------------------------------------------- controllers

        static Dictionary<string, AnimationClip> LoadClips(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__"))
                .GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());

        sealed class ControllerBuilder
        {
            public readonly AnimatorController Controller;
            readonly Dictionary<string, AnimationClip> clips;
            readonly AnimatorStateMachine sm;
            public AnimatorState Locomotion;

            public ControllerBuilder(string path, Dictionary<string, AnimationClip> clips)
            {
                this.clips = clips;
                // Rebuild in place so the controller keeps its GUID (prefabs and scenes keep their references).
                Controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (Controller)
                {
                    foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path).Where(o => o && o != Controller).ToArray())
                    { AssetDatabase.RemoveObjectFromAsset(sub); UnityEngine.Object.DestroyImmediate(sub, true); }
                    Controller.layers = new AnimatorControllerLayer[0];
                    Controller.parameters = new AnimatorControllerParameter[0];
                    Controller.AddLayer("Base Layer");
                }
                else Controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                sm = Controller.layers[0].stateMachine;
                // Crowd desync: the spawner sets CycleOffset (0..1) and AnimSpeed (about 0.9..1.1) per instance.
                Param("CycleOffset", AnimatorControllerParameterType.Float);
                Param("AnimSpeed", AnimatorControllerParameterType.Float, 1f);
            }

            public void Param(string name, AnimatorControllerParameterType type, float def = 0f)
            {
                if (Controller.parameters.Any(p => p.name == name)) return;
                Controller.AddParameter(new AnimatorControllerParameter { name = name, type = type, defaultFloat = def });
            }

            public AnimationClip Clip(string name) =>
                clips.TryGetValue(name, out var c) ? c : throw new InvalidOperationException($"Clip {name} missing");

            AnimatorState Configure(AnimatorState s, bool desync)
            {
                s.writeDefaultValues = true;
                s.speedParameter = "AnimSpeed";
                s.speedParameterActive = true;
                if (desync) { s.cycleOffsetParameter = "CycleOffset"; s.cycleOffsetParameterActive = true; }
                return s;
            }

            /// <summary>Speed blend: [(clip or null for the idle tree, speed)]. idleStyles: clips chosen by IdleStyle (int as float).</summary>
            public AnimatorState BuildLocomotion(string[] idleStyles, params (string clip, float speed)[] moves)
            {
                Param("Speed", AnimatorControllerParameterType.Float);
                var state = Controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
                tree.blendType = BlendTreeType.Simple1D;
                tree.blendParameter = "Speed";
                tree.useAutomaticThresholds = false;
                if (idleStyles.Length > 1)
                {
                    Param("IdleStyle", AnimatorControllerParameterType.Float);
                    var idle = tree.CreateBlendTreeChild(0f);
                    idle.name = "Idles";
                    idle.blendType = BlendTreeType.Simple1D;
                    idle.blendParameter = "IdleStyle";
                    idle.useAutomaticThresholds = false;
                    for (int i = 0; i < idleStyles.Length; i++) idle.AddChild(Clip(idleStyles[i]), i);
                }
                else tree.AddChild(Clip(idleStyles[0]), 0f);
                foreach (var (clip, speed) in moves) tree.AddChild(Clip(clip), speed);
                sm.defaultState = state;
                Locomotion = Configure(state, true);
                return state;
            }

            public AnimatorState State(string clip, bool desync = false)
            {
                var s = sm.AddState(clip);
                s.motion = Clip(clip);
                return Configure(s, desync);
            }

            static AnimatorStateTransition Fast(AnimatorStateTransition t, float duration = 0.12f)
            {
                t.hasExitTime = false; t.duration = duration; t.hasFixedDuration = true; t.canTransitionToSelf = false;
                return t;
            }

            /// <summary>One-shot from any state on a trigger of the same name, back to `back` at the end.</summary>
            public AnimatorState OneShot(string clip, AnimatorState back = null)
            {
                Param(clip, AnimatorControllerParameterType.Trigger);
                var s = State(clip);
                Fast(sm.AddAnyStateTransition(s)).AddCondition(AnimatorConditionMode.If, 0, clip);
                if (back != null) ExitTo(s, back);
                return s;
            }

            public void ExitTo(AnimatorState from, AnimatorState to)
            {
                var t = from.AddTransition(to);
                t.hasExitTime = true; t.exitTime = 0.9f; t.duration = 0.15f; t.hasFixedDuration = true;
            }

            /// <summary>Looping state entered from `from` while bool `param` is true, back when false.</summary>
            public AnimatorState Hold(string clip, string param, AnimatorState from)
            {
                Param(param, AnimatorControllerParameterType.Bool);
                var s = State(clip, true);
                Fast(from.AddTransition(s), 0.2f).AddCondition(AnimatorConditionMode.If, 0, param);
                Fast(s.AddTransition(from), 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0, param);
                return s;
            }

            /// <summary>Trigger transition from one state only (e.g. shield bash from the shield stance).</summary>
            public AnimatorState From(AnimatorState from, string clip, AnimatorState back)
            {
                Param(clip, AnimatorControllerParameterType.Trigger);
                var s = State(clip);
                Fast(from.AddTransition(s)).AddCondition(AnimatorConditionMode.If, 0, clip);
                ExitTo(s, back);
                return s;
            }

            /// <summary>Knock-down: trigger Fall from any state, stays down until trigger GetUp.</summary>
            public void KnockDown()
            {
                var fall = OneShot("Fall");
                Param("GetUp", AnimatorControllerParameterType.Trigger);
                var up = State("GetUp");
                Fast(fall.AddTransition(up), 0.2f).AddCondition(AnimatorConditionMode.If, 0, "GetUp");
                ExitTo(up, Locomotion);
            }
        }

        static AnimatorController BuildFanController(Dictionary<string, AnimationClip> clips)
        {
            var b = new ControllerBuilder(ControllerRoot + "AC_Fan.controller", clips);
            var loco = b.BuildLocomotion(new[] { "Idle", "Idle_Talk", "Idle_FoldArms", "Idle_Phone", "Idle_No", "Crouch_Idle", "Sit_Idle" },
                ("Walk", 1.4f), ("Run", 3.5f), ("Sprint", 6f));
            b.Hold("Chant", "Chanting", loco);
            b.Hold("Push", "Pushing", loco);
            foreach (var c in new[] { "Cheer", "Celebrate", "Throw", "Punch_Jab", "Punch_Cross", "Punch_Hook", "Hit_Chest", "Hit_Head", "Hit_Knockback", "Point" })
                b.OneShot(c, loco);
            b.KnockDown();
            return b.Controller;
        }

        static AnimatorController BuildPoliceController(Dictionary<string, AnimationClip> clips)
        {
            var b = new ControllerBuilder(ControllerRoot + "AC_Police.controller", clips);
            var loco = b.BuildLocomotion(new[] { "Idle", "Idle_FoldArms", "Idle_Talk", "Idle_Phone" },
                ("Walk_Patrol", 1.4f), ("Run", 3.5f), ("Sprint", 6f));
            var shield = b.Hold("Shield_Idle", "Shield", loco);
            b.From(shield, "Shield_Bash", shield);
            b.From(shield, "Shield_Charge", shield);
            b.Hold("Arrest_Kneel", "Arresting", loco);
            b.Hold("Push", "Pushing", loco);
            foreach (var c in new[] { "Baton_Strike", "Baton_Swing", "Point", "Interact", "Hit_Chest", "Hit_Head", "Hit_Knockback", "Punch_Jab" })
                b.OneShot(c, loco);
            b.KnockDown();
            return b.Controller;
        }

        static AnimatorController BuildRiderController(Dictionary<string, AnimationClip> clips)
        {
            var b = new ControllerBuilder(ControllerRoot + "AC_Rider.controller", clips);
            var s = b.State("Ride_Idle", true);
            b.Controller.layers[0].stateMachine.defaultState = s;
            b.Locomotion = s;
            b.OneShot("Point", s);
            return b.Controller;
        }

        static AnimatorController BuildHorseController(Dictionary<string, AnimationClip> clips)
        {
            var b = new ControllerBuilder(ControllerRoot + "AC_Horse.controller", clips);
            var loco = b.BuildLocomotion(new[] { "Horse_Idle" }, ("Horse_WalkSlow", 0.8f), ("Horse_Walk", 1.7f), ("Horse_Gallop", 6f));
            b.OneShot("Horse_Jump", loco);
            return b.Controller;
        }

        // ---------------------------------------------------------------- prefabs

        public static void BuildControllersAndPrefabs()
        {
            foreach (var dir in new[] { ControllerRoot, PrefabCharRoot, PrefabNatureRoot }) Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            var humanClips = LoadClips(AnimsPath);
            var horseClips = LoadClips(HorsePath);
            var fan = BuildFanController(humanClips);
            var police = BuildPoliceController(humanClips);
            var rider = BuildRiderController(humanClips);
            var horse = BuildHorseController(horseClips);
            foreach (var c in new[] { fan, police, rider, horse }) EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewPreviewScene();   // never touches the open scenes
            try
            {
                foreach (var look in Fans) SaveCharacter(scene, look, fan);
                foreach (var look in Police) SaveCharacter(scene, look, police);
                var riderPrefab = SaveCharacter(scene, Rider, rider);
                var horsePrefab = SaveCharacter(scene, "Police_Horse", horse);
                SaveMounted(scene, horsePrefab, riderPrefab);
                foreach (var n in NatureNames) SaveNature(scene, n);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            AssetDatabase.SaveAssets();
        }

        static GameObject SaveCharacter(UnityEngine.SceneManagement.Scene scene, string look, AnimatorController controller)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CharRoot + look + ".fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            var animator = go.GetComponent<Animator>(); if (!animator) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;                          // movement comes from the game code
            animator.cullingMode = AnimatorCullingMode.CullCompletely; // nothing is evaluated off screen
            animator.updateMode = AnimatorUpdateMode.Normal;
            var renderers = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in renderers)
            {
                bool lod2 = r.name.EndsWith("_LOD2");
                r.updateWhenOffscreen = false;
                r.skinnedMotionVectors = false;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.shadowCastingMode = lod2 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.quality = lod2 ? SkinQuality.Bone2 : SkinQuality.Auto;
            }
            EnsureLods(go, renderers);
            var path = PrefabCharRoot + look + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        static void SaveMounted(UnityEngine.SceneManagement.Scene scene, GameObject horsePrefab, GameObject riderPrefab)
        {
            var horse = (GameObject)PrefabUtility.InstantiatePrefab(horsePrefab, scene);
            var seat = horse.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == SeatName)
                ?? throw new InvalidOperationException("Seat not exposed on the horse prefab");
            var rider = (GameObject)PrefabUtility.InstantiatePrefab(riderPrefab, scene);
            // World placement: the seat sits on a scaled bone, so keep the rider at world scale 1, facing the horse's forward.
            rider.transform.SetPositionAndRotation(seat.position, horse.transform.rotation);
            rider.transform.SetParent(seat, true);
            horse.name = "Police_Horse_Mounted";
            PrefabUtility.SaveAsPrefabAsset(horse, PrefabCharRoot + "Police_Horse_Mounted.prefab");
            UnityEngine.Object.DestroyImmediate(horse);
        }

        static void SaveNature(UnityEngine.SceneManagement.Scene scene, string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(NatureRoot + name + ".fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            // Foliage and bark use the matte vertex-colour character material (one shader for all moving and green
            // things, SRP-batcher friendly); the library M_Grass/M_Concrete are textured ground/stone materials.
            var flat = AssetDatabase.LoadAssetAtPath<Material>(CharRoot + "Materials/M_Character.mat");
            bool allFlat = !SolidNature.Contains(name);
            foreach (var r in renderers)
            {
                // WP6c: the leaf-card crowns need their alpha-cutout atlas; M_Foliage is never swapped (it would turn the cards into solid squares)
                r.sharedMaterials = r.sharedMaterials.Select(m => m && m.name == "M_Foliage" ? m : allFlat || (m && m.name == "M_Grass") ? flat : m).ToArray();
                r.shadowCastingMode = r.name.EndsWith("_LOD2") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            if (SolidNature.Contains(name))
            {
                var lod0 = renderers.Where(r => r.name.EndsWith("_LOD0")).ToArray();
                var b = lod0[0].bounds;
                foreach (var r in lod0) b.Encapsulate(r.bounds);
                var box = go.AddComponent<BoxCollider>();
                box.center = go.transform.InverseTransformPoint(b.center);
                box.size = b.size;
            }
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            EnsureLods(go, renderers);
            PrefabUtility.SaveAsPrefabAsset(go, PrefabNatureRoot + name + ".prefab");
            UnityEngine.Object.DestroyImmediate(go);
        }

        /// <summary>
        /// One LODGroup on the prefab root. Transitions are set from the object's size so that at the game camera
        /// (60 m, 35 deg) it shows LOD1, LOD2 from about 2.5x that distance, culled only past about 6x.
        /// </summary>
        static void EnsureLods(GameObject go, Renderer[] renderers)
        {
            var byLod = new Renderer[3][];
            for (int i = 0; i < 3; i++) byLod[i] = renderers.Where(r => r.name.EndsWith("_LOD" + i)).ToArray();
            if (byLod.Any(l => l.Length == 0)) throw new InvalidOperationException($"{go.name}: missing _LOD0/1/2 renderers");
            var group = go.GetComponentInChildren<LODGroup>(true);
            if (group && group.gameObject != go) UnityEngine.Object.DestroyImmediate(group);
            group = go.GetComponent<LODGroup>(); if (!group) group = go.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.None;
            var bounds = byLod[0][0].bounds;
            foreach (var r in byLod[0]) bounds.Encapsulate(r.bounds);
            float atGame = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) / GameViewHeight;
            group.SetLODs(new[]
            {
                new LOD(atGame * 1.5f, byLod[0]),
                new LOD(atGame * 0.4f, byLod[1]),
                new LOD(atGame * 0.16f, byLod[2]),
            });
            group.RecalculateBounds();
        }

        // ---------------------------------------------------------------- capture (preview scene, prefabs posed by their controllers)

        const string CaptureRoot = "Artifacts/NewCity/Art/characters/";
        static readonly List<string> captureLog = new List<string>();

        static GameObject Place(UnityEngine.SceneManagement.Scene scene, string prefabPath, Vector3 pos, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) ?? throw new FileNotFoundException(prefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return go;
        }

        static void Pose(GameObject go, float time, Action<Animator> setup = null)
        {
            foreach (var a in go.GetComponentsInChildren<Animator>(true))   // parent (horse) first, then the rider
            {
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                a.Rebind();
                setup?.Invoke(a);
                a.Update(0f);
                a.Update(time);
                var fwd = a.isHuman ? a.bodyRotation * Vector3.forward : a.transform.forward;
                captureLog.Add($"{go.name}/{a.name}: pos {a.transform.position}, scale {a.transform.lossyScale.x:0.000}, body forward dot root forward {Vector3.Dot(fwd, go.transform.forward):0.00}, initialized {a.isInitialized}, state {(a.isInitialized ? a.GetCurrentAnimatorClipInfo(0).Select(c => c.clip.name + " " + c.weight.ToString("0.00")).FirstOrDefault() : "-")}");
            }
        }

        static void Shoot(UnityEngine.SceneManagement.Scene scene, string file, Vector3 pos, Vector3 lookAt, float fov, int w, int h)
        {
            var camGo = new GameObject("CaptureCamera");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.cameraType = CameraType.Game;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.68f, 0.74f);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos));
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            cam.Render();
            var previous = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(CaptureRoot + file, tex.EncodeToPNG());
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        public static void Capture()
        {
            captureLog.Clear();
            Directory.CreateDirectory(CaptureRoot);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var sun = new GameObject("Sun");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sun, scene);
                var light = sun.AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = 1.6f; light.shadows = LightShadows.Soft;
                light.color = new Color(1f, 0.96f, 0.9f);
                sun.transform.rotation = Quaternion.Euler(48f, 150f, 0f);
                var fill = new GameObject("Fill");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fill, scene);
                var fl = fill.AddComponent<Light>();
                fl.type = LightType.Directional; fl.intensity = 0.55f; fl.shadows = LightShadows.None;
                fl.color = new Color(0.75f, 0.82f, 1f);
                fill.transform.rotation = Quaternion.Euler(30f, -40f, 0f);
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ground, scene);
                ground.transform.localScale = new Vector3(12, 1, 12);
                var pave = AssetDatabase.LoadAssetAtPath<Material>("Assets/NewCity/Art/Materials/M_Pavement.mat");
                if (pave) ground.GetComponent<Renderer>().sharedMaterial = pave;

                // Row 1: every look in its own slot, each posed by its controller.
                var looks = Looks.ToArray();
                string[] idleStyle = { "Idle", "Idle_Talk", "Idle_FoldArms", "Idle_Phone" };
                for (int i = 0; i < looks.Length; i++)
                {
                    var go = Place(scene, PrefabCharRoot + looks[i] + ".prefab", new Vector3((i - (looks.Length - 1) / 2f) * 1.25f, 0, 0), 180f);
                    int k = i;
                    Pose(go, 0.6f + 0.13f * i, a => { a.SetFloat("IdleStyle", k % 4); if (looks[k] == "Police_Riot") a.SetBool("Shield", true); });
                }
                // Row 2: mounted officer (walk), loose horse (gallop), nature set.
                var mounted = Place(scene, PrefabCharRoot + "Police_Horse_Mounted.prefab", new Vector3(-6f, 0, 5f), 150f);
                Pose(mounted, 0.5f, a => { if (a.parameters.Any(p => p.name == "Speed")) a.SetFloat("Speed", 1.7f); });
                var horse = Place(scene, PrefabCharRoot + "Police_Horse.prefab", new Vector3(-1.5f, 0, 6f), 150f);
                Pose(horse, 0.3f, a => a.SetFloat("Speed", 6f));
                float x = 2.5f;
                foreach (var n in NatureNames)
                {
                    Place(scene, PrefabNatureRoot + n + ".prefab", new Vector3(x, 0, n.StartsWith("Tree") ? 12f : 7f), 0f);
                    x += n.StartsWith("Tree") ? 4.5f : 3f;
                }
                // Close 3/4 view of the lineup (LOD0), wide view, then the game camera (50 deg pitch, 35 deg FOV, 60 m).
                Shoot(scene, "unity_looks_close.png", new Vector3(3.5f, 2.2f, -8.5f), new Vector3(0, 0.95f, 0), 40f, 2400, 1000);
                Shoot(scene, "unity_set_wide.png", new Vector3(10f, 9f, -20f), new Vector3(4f, 2f, 5f), 40f, 2400, 1200);
                var gameTarget = new Vector3(2f, 0, 4f);
                var dir = Quaternion.Euler(50f, -25f, 0f) * Vector3.forward;
                Shoot(scene, "unity_game_camera.png", gameTarget - dir * 60f, gameTarget, 35f, 2400, 1080);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            File.WriteAllLines(CaptureRoot + "unity_capture_log.txt", captureLog);
        }

        // ---------------------------------------------------------------- report

        static int Tris(Mesh m)
        {
            if (!m) return 0;
            long n = 0;
            for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s);
            return (int)(n / 3);
        }

        static string Report()
        {
            var sb = new StringBuilder();
            int fails = 0;
            void Check(bool ok, string what) { if (!ok) { fails++; sb.AppendLine("  FAIL " + what); } }

            sb.AppendLine("== Characters (Humanoid, budget LOD0 <= 8000 tris, <= 60 bones, 1 material)");
            foreach (var look in Looks.Append("Police_Horse"))
            {
                string path = CharRoot + look + ".fbx";
                var mi = Importer(path);
                var assets = AssetDatabase.LoadAllAssetsAtPath(path);
                var avatar = assets.OfType<Avatar>().FirstOrDefault();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var mats = smrs.SelectMany(r => r.sharedMaterials).Select(m => m ? m.name : "null").Distinct().ToArray();
                var tris = Enumerable.Range(0, 3).Select(i => smrs.Where(r => r.name.EndsWith("_LOD" + i)).Sum(r => Tris(r.sharedMesh))).ToArray();
                int bones = smrs.Select(r => r.sharedMesh ? r.sharedMesh.bindposeCount : 0).DefaultIfEmpty(0).Max();
                bool horse = look == "Police_Horse";
                sb.AppendLine($"{look}: type {mi.animationType}, avatar {(avatar ? (avatar.isValid ? "valid" : "INVALID") + (avatar.isHuman ? " human" : " generic") : "none")}, " +
                    $"optimizeGO {mi.optimizeGameObjects}, compression {mi.animationCompression}, materials [{string.Join(",", mats)}] per renderer max {smrs.Max(r => r.sharedMaterials.Length)}, " +
                    $"bones {bones}, tris {string.Join("/", tris)}, model LODGroup {(model.GetComponentInChildren<LODGroup>(true) ? "yes" : "no")}");
                Check(avatar && avatar.isValid && avatar.isHuman != horse, look + " avatar");
                Check(mats.Length == 1 && smrs.All(r => r.sharedMaterials.Length == 1), look + " one material");
                Check(bones > 0 && bones <= MaxBones, look + " bones");
                Check(tris[0] > 0 && tris[0] <= MaxTrisLod0 && tris[1] > 0 && tris[2] > 0, look + " tris");
                Check(mi.animationCompression == ModelImporterAnimationCompression.Optimal, look + " compression");
                if (horse) Check(mi.extraExposedTransformPaths.Any(p => p.EndsWith(SeatName)), "horse seat exposed");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabCharRoot + look + ".prefab");
                if (prefab)
                {
                    var an = prefab.GetComponent<Animator>();
                    var lg = prefab.GetComponent<LODGroup>();
                    sb.AppendLine($"  prefab: controller {(an && an.runtimeAnimatorController ? an.runtimeAnimatorController.name : "none")}, rootMotion {(an ? an.applyRootMotion.ToString() : "-")}, culling {(an ? an.cullingMode.ToString() : "-")}, " +
                        $"LODs {(lg ? string.Join("/", lg.GetLODs().Select(l => l.screenRelativeTransitionHeight.ToString("0.000"))) : "none")}" +
                        (horse ? $", seat {(prefab.GetComponentsInChildren<Transform>(true).Any(t => t.name == SeatName) ? "found" : "MISSING")}" : ""));
                    Check(an && an.runtimeAnimatorController && !an.applyRootMotion && lg, look + " prefab");
                }
                else sb.AppendLine("  prefab: not built");
            }
            var mounted = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabCharRoot + "Police_Horse_Mounted.prefab");
            if (mounted)
            {
                var r = mounted.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.gameObject != mounted);
                sb.AppendLine($"Police_Horse_Mounted: rider {(r ? r.name + " under " + r.transform.parent.name + " at " + r.transform.localPosition : "MISSING")}");
                Check(r && r.transform.parent.name == SeatName, "mounted rider on seat");
            }

            foreach (var (path, label) in new[] { (AnimsPath, "Humanoid clips"), (HorsePath, "Horse clips") })
            {
                var mi = Importer(path);
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                var clips = LoadClips(path);
                sb.AppendLine($"== {label}: {clips.Count} clips, type {mi.animationType}, avatar {(avatar ? (avatar.isValid ? "valid" : "INVALID") : "none")}, compression {mi.animationCompression}");
                foreach (var ci in mi.clipAnimations)
                {
                    clips.TryGetValue(ci.name, out var clip);
                    sb.AppendLine($"  {ci.name}: frames {ci.firstFrame:0}-{ci.lastFrame:0}, {(clip ? clip.frameRate : 0):0} fps, {(clip ? clip.length : 0):0.00} s, loop {ci.loopTime}, " +
                        $"bake rot/Y/XZ {ci.lockRootRotation}/{ci.lockRootHeightY}/{ci.lockRootPositionXZ}, humanMotion {(clip ? clip.humanMotion : false)}, loops-in-clip {(clip ? clip.isLooping : false)}");
                    Check(clip, ci.name + " clip imported");
                    Check(ci.loopTime == LoopClips.Contains(ci.name), ci.name + " loop flag");
                }
                Check(mi.animationCompression == ModelImporterAnimationCompression.Optimal, label + " compression");
                Check(path != AnimsPath || clips.Count == 33, "33 humanoid clips");
            }
            foreach (var ac in new[] { "AC_Fan", "AC_Police", "AC_Rider", "AC_Horse" })
            {
                var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerRoot + ac + ".controller");
                sb.AppendLine(c ? $"{ac}: states {string.Join(",", c.layers[0].stateMachine.states.Select(s => s.state.name))}; params {string.Join(",", c.parameters.Select(p => p.name))}; missing motions {c.layers[0].stateMachine.states.Count(s => !s.state.motion)}"
                                : $"{ac}: not built");
            }

            sb.AppendLine("== Nature (static, LOD0/1/2, colliders only on planters)");
            foreach (var n in NatureNames)
            {
                string path = NatureRoot + n + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var mrs = model.GetComponentsInChildren<MeshRenderer>(true);
                var tris = Enumerable.Range(0, 3).Select(i => mrs.Where(r => r.name.EndsWith("_LOD" + i)).Sum(r => Tris(r.GetComponent<MeshFilter>().sharedMesh))).ToArray();
                var mats = mrs.SelectMany(r => r.sharedMaterials).Select(m => m ? m.name : "null").Distinct();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabNatureRoot + n + ".prefab");
                int cols = prefab ? prefab.GetComponentsInChildren<Collider>(true).Length : -1;
                var lg = prefab ? prefab.GetComponent<LODGroup>() : null;
                sb.AppendLine($"{n}: tris {string.Join("/", tris)}, materials [{string.Join(",", mats)}], model colliders {model.GetComponentsInChildren<Collider>(true).Length}, " +
                    $"prefab colliders {cols}, prefab LODs {(lg ? string.Join("/", lg.GetLODs().Select(l => l.screenRelativeTransitionHeight.ToString("0.000"))) : "none")}");
                Check(tris.All(t => t > 0), n + " LODs");
                Check(!mats.Contains("null"), n + " materials");
                if (prefab) Check(SolidNature.Contains(n) ? cols == 1 : cols == 0, n + " colliders");
            }
            sb.Insert(0, fails == 0 ? "RESULT PASS\n" : $"RESULT {fails} FAIL(S)\n");
            return sb.ToString();
        }
    }
}
#endif
