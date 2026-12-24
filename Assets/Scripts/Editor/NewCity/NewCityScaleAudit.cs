using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 24 Dec "scale-audit" (developer: "sizes are inconsistent"). Edit mode, no Play mode, no save touched.
    /// Lists every character prefab (Assets/NewCity/Art/Prefabs/Characters), every vehicle model (Assets/NewCity/Art/Models/Vehicles + the
    /// police car in Resources), every crowd pose library and every vehicle placed in the four area scenes, with its WORLD height / length
    /// after the sizing rules (CharacterSizing: adult 1.80 m, mounted 2.50 m; VehicleSizing: car 4.3-4.6, van 5.2-5.5, police car 4.8,
    /// bus 11-12, truck 8-10), and flags anything more than 3% off. Also shows the old size (character scale 1.1) so the change is visible.
    /// Trigger: write "scale-audit" into .utmp/scaleaudit-command.txt (own poller). Report: Artifacts/NewCity/scale-audit.txt (RESULT line first).
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityScaleAudit
    {
        const string Command = ".utmp/scaleaudit-command.txt", Report = "Artifacts/NewCity/scale-audit.txt";
        static readonly CityAreaId[] Areas = { CityAreaId.A1_MarketStreet, CityAreaId.A2_StadiumQuarter, CityAreaId.A3_CivicSquare, CityAreaId.A4_RailwayStationYard };

        static NewCityScaleAudit() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Command)) return;
            string cmd;
            try { cmd = File.ReadAllText(Command).Trim(); File.Delete(Command); } catch (IOException) { return; }
            if (cmd != "scale-audit") return;
            try { Run(); } catch (System.Exception e) { Debug.LogError("[ScaleAudit] " + e); }
        }

        static string Pct(float v, float want) => ((v - want) / want * 100f).ToString("+0.0;-0.0") + "%";

        [MenuItem("Hooligan/New City/Scale audit (characters + vehicles)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[ScaleAudit] edit mode only"); return; }
            var lines = new List<string>(); int flagged = 0, rows = 0;
            CharacterSizing.ClearCache();

            // ---- characters: prefab -> measured height at scale 1 -> scale the rule gives -> world height
            lines.Add("CHARACTERS (target adult " + CharacterSizing.TargetHeight.ToString("0.00") + " m, mounted " + CharacterSizing.MountedHeight.ToString("0.00") + " m)");
            lines.Add("  prefab                         unit height   rule scale   WORLD HEIGHT   vs target   old (x1.1) height");
            var prev = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/NewCity/Art/Prefabs/Characters" }).OrderBy(x => AssetDatabase.GUIDToAssetPath(x)))
                {
                    var path = AssetDatabase.GUIDToAssetPath(g); var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (!asset) continue;
                    string n = asset.name; rows++;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, prev); inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity;
                    bool mounted = n.Contains("Mounted"), horse = n == "Police_Horse", dog = n.ToLowerInvariant().Contains("dog");
                    float unit = CharacterSizing.UnitHeight(inst, asset), target = mounted ? CharacterSizing.MountedHeight : CharacterSizing.TargetHeight;
                    if (unit <= 0f) { lines.Add($"  {n,-30} NOT MEASURABLE (no skinned mesh)   <-- FLAG"); flagged++; Object.DestroyImmediate(inst); continue; }
                    float scale = CharacterSizing.ScaleFor(inst, asset, target), world = unit * scale, old = unit * NewCityHooligan.CharacterScale;
                    bool info = horse || dog;   // the riderless horse and the dog keep their own rules (animals): listed, not judged
                    bool flag = !info && Mathf.Abs(world - target) > target * CharacterSizing.Tolerance;
                    if (flag) flagged++;
                    lines.Add($"  {n,-30} {unit,8:0.00} m   x{scale,-9:0.000}  {world,8:0.00} m   {Pct(world, target),8}   {old,8:0.00} m ({Pct(old, target)}){(info ? "   (animal: not judged)" : "")}{(flag ? "   <-- FLAG" : "")}");
                    Object.DestroyImmediate(inst);
                }

                // ---- vehicle models
                lines.Add(""); lines.Add("VEHICLE MODELS (length = longest horizontal extent; class ranges: car 4.3-4.6, van 5.2-5.5, police car 4.8, bus 11-12, truck 8-10)");
                lines.Add("  model                          class       native     factor   WORLD LENGTH   class target");
                var paths = AssetDatabase.FindAssets("t:Model t:Prefab", new[] { "Assets/NewCity/Art/Models/Vehicles", "Assets/Resources/Vehicles" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToList();
                foreach (var path in paths)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (!asset) continue;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, prev); inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity;
                    inst.name = asset.name;
                    var cls = VehicleSizing.Classify(asset.name); float len = VehicleSizing.Length(inst);
                    bool unknown = cls == VehicleClass.Unknown && len < 5f;
                    float f = VehicleSizing.Factor(cls, len), world = len * f;
                    var shown = cls == VehicleClass.Unknown && len < 5f ? VehicleClass.Car : cls;
                    string note = "";
                    if (shown == VehicleClass.Unknown) note = "   (no class keyword in the name: left as is)";
                    bool flag = false;
                    if (shown != VehicleClass.Unknown)
                    {
                        VehicleSizing.Range(shown, out float min, out float max, out float tgt);
                        flag = world < min * (1f - VehicleSizing.Tolerance) || world > max * (1f + VehicleSizing.Tolerance);
                        lines.Add($"  {asset.name,-30} {shown,-10} {len,6:0.00} m   x{f,-6:0.000} {world,8:0.00} m     {min:0.0}-{max:0.0} (target {tgt:0.00}){(path.Contains("Resources") ? "   (also resized at runtime by span: PolicePatrolVehicle)" : "")}{(flag ? "   <-- FLAG" : "")}{note}");
                    }
                    else lines.Add($"  {asset.name,-30} {shown,-10} {len,6:0.00} m   x1.000 {world,8:0.00} m{note}");
                    rows++; if (flag) flagged++;
                    Object.DestroyImmediate(inst);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(prev); }

            // ---- crowd pose libraries
            lines.Add(""); lines.Add("CROWD POSE LIBRARIES (pose mesh height; the crowd scale makes the FIRST pose 1.80 m, other poses vary with the pose: arms up, crouch)");
            foreach (var g in AssetDatabase.FindAssets("t:CrowdPoseLibrary"))
            {
                var path = AssetDatabase.GUIDToAssetPath(g); var lib = AssetDatabase.LoadAssetAtPath<CrowdPoseLibrary>(path);
                if (!lib || lib.variants == null || lib.variants.Length == 0 || lib.variants[0]?.poses == null || lib.variants[0].poses.Length == 0 || !lib.variants[0].poses[0]) continue;
                float baseH = lib.variants[0].poses[0].bounds.size.y, k = baseH > .3f ? CharacterSizing.TargetHeight / baseH : 0f;
                var hs = lib.variants.Where(v => v?.poses != null).SelectMany(v => v.poses).Where(m => m).Select(m => m.bounds.size.y * k).ToList();
                bool flag = k <= 0f || hs.Count > 0 && (hs.Max() > CharacterSizing.TargetHeight * 1.25f);
                rows++; if (flag) flagged++;
                lines.Add($"  {lib.name,-30} first pose {baseH:0.00} m -> scale x{k:0.000}; poses {(hs.Count > 0 ? hs.Min() : 0):0.00}-{(hs.Count > 0 ? hs.Max() : 0):0.00} m over {hs.Count} meshes{(flag ? "   <-- FLAG (a pose over 25% taller than the standing pose)" : "")}");
            }

            // ---- placed vehicles in the four area scenes
            lines.Add(""); lines.Add("PLACED VEHICLES (area scenes, Dressing/Vehicles and traffic models; class by name, length measured at yaw 0)");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { lines.Add("  skipped: scene save refused"); }
            else
            {
                for (int i = 0; i < Areas.Length; i++)
                {
                    var e = CityAreaCatalog.Get(Areas[i]);
                    if (!File.Exists(e.ScenePath)) { lines.Add($"  {e.Code}: scene missing"); flagged++; continue; }
                    var sc = EditorSceneManager.OpenScene(e.ScenePath, OpenSceneMode.Single);
                    int n = 0, bad = 0; var worst = new List<string>();
                    foreach (var root in sc.GetRootGameObjects())
                        foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(x => x.name == "Vehicles"))
                            foreach (Transform c in t)
                            {
                                var cls = VehicleSizing.Classify(c.name); if (cls == VehicleClass.Unknown) continue;
                                float len = VehicleSizing.Length(c.gameObject); if (len < .5f) continue;
                                VehicleSizing.Range(cls, out float min, out float max, out _); n++;
                                if (len < min * (1f - VehicleSizing.Tolerance) || len > max * (1f + VehicleSizing.Tolerance)) { bad++; if (worst.Count < 8) worst.Add($"{c.name} {len:0.00} m ({cls} {min:0.0}-{max:0.0})"); }
                            }
                    rows += n; flagged += bad;
                    lines.Add($"  {e.Code}: {n} vehicles, {bad} off class{(bad > 0 ? "   <-- FLAG  " + string.Join("; ", worst) + (bad > worst.Count ? "; ..." : "") : "")}");
                }
            }

            lines.Add(""); lines.Add("DISPLAY SCALE (zoom): people x" + NewCityHooligan.DisplayMax.ToString("0.00") + " for EVERY registered body (RegisterDisplay default; crowd follows the same factor), vehicles x" + NewCityHooligan.VehicleMax.ToString("0.00") + " (1.00 = vehicles never scale)"
                + (Mathf.Abs(NewCityHooligan.VehicleMax - 1f) > .001f ? "   <-- FLAG (vehicles must not scale)" : ""));
            if (Mathf.Abs(NewCityHooligan.VehicleMax - 1f) > .001f) flagged++;

            var sb = new StringBuilder();
            sb.AppendLine((flagged == 0 ? "RESULT PASS" : "RESULT FAIL") + $" scale-audit: {rows} rows, {flagged} flagged (over 3% off the target) " + System.DateTime.Now.ToString("s"));
            sb.AppendLine("Rules: CharacterSizing (NewCity/CharacterSizing.cs) fits every body once at creation; VehicleSizing (NewCity/VehicleSizing.cs) fits every vehicle model. After a rule change: BuildAll A1-A4 -> combine -> stream-split -> NavMesh -> stream-layout apply (parked cars are baked into the area scenes).");
            sb.AppendLine();
            foreach (var l in lines) sb.AppendLine(l);
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText(Report, sb.ToString());
            Debug.Log("[ScaleAudit] " + (flagged == 0 ? "PASS" : "FAIL") + $" {rows} rows, {flagged} flagged -> {Report}");
        }
    }
}
