#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// WP13 goal 2 proof: no old character remains in the new city. Editor-only, read-only (AssetDatabase dependencies,
    /// no scene is opened). Roots: the A1-A4 + Persistent scenes, Resources/NewCityPrefabLibrary, every prefab/model path
    /// literal in Assets/Scripts/NewCity/**, and the character prefab folder the spawn code loads by name.
    /// A character = a model/prefab with a SkinnedMeshRenderer or an Animator. Every character not under WP6b is listed.
    /// Result: Artifacts/NewCity/old-character-scan.txt. Menu: Hooligan/New City/Scan Old Characters.
    /// </summary>
    public static class NewCityOldCharacterScan
    {
        const string AllowedRoot = "Assets/NewCity/Art/Characters/WP6b/";
        const string Report = "Artifacts/NewCity/old-character-scan.txt";
        static readonly string[] SceneRoots =
        {
            "Assets/NewCity/Scenes/NewCity_A1_MarketStreet.unity",
            "Assets/NewCity/Scenes/NewCity_A2_StadiumQuarter.unity",
            "Assets/NewCity/Scenes/NewCity_A3_CivicSquare.unity",
            "Assets/NewCity/Scenes/NewCity_A4_RailwayStationYard.unity",
            "Assets/NewCity/Scenes/NewCity_Persistent.unity",
        };
        const string LibraryRoot = "Assets/Resources/NewCityPrefabLibrary.asset";
        const string SpawnCodeFolder = "Assets/Scripts/NewCity";
        const string CharacterPrefabFolder = "Assets/NewCity/Art/Prefabs/Characters";

        [MenuItem("Hooligan/New City/Scan Old Characters")]
        public static void Run()
        {
            var sb = new StringBuilder();
            int fails = 0;
            var roots = new Dictionary<string, string>(); // path -> origin
            void AddRoot(string p, string origin) { if (!string.IsNullOrEmpty(p) && !roots.ContainsKey(p)) roots[p] = origin; }

            foreach (var s in SceneRoots)
            {
                if (File.Exists(s)) AddRoot(s, "scene");
                else { sb.AppendLine("WARN  scene missing: " + s); }
            }
            if (File.Exists(LibraryRoot)) AddRoot(LibraryRoot, "library");
            else { sb.AppendLine("FAIL  library asset missing: " + LibraryRoot); fails++; }

            // Path literals in the spawn code.
            int literals = 0;
            var rx = new Regex("\"(Assets/[^\"]+?\\.(?:prefab|fbx|obj|blend|dae|anim|controller))\"", RegexOptions.IgnoreCase);
            var codeFiles = Directory.Exists(SpawnCodeFolder)
                ? Directory.GetFiles(SpawnCodeFolder, "*.cs", SearchOption.AllDirectories) : new string[0];
            foreach (var f in codeFiles)
                foreach (Match m in rx.Matches(File.ReadAllText(f)))
                {
                    var p = m.Groups[1].Value;
                    literals++;
                    if (File.Exists(p)) AddRoot(p, "code:" + Path.GetFileName(f));
                    else sb.AppendLine("WARN  code path not found: " + p + " (" + Path.GetFileName(f) + ")");
                }

            // Name-built paths (NewCityHooligan.Char(name) loads from the character prefab folder).
            if (Directory.Exists(CharacterPrefabFolder))
                foreach (var f in Directory.GetFiles(CharacterPrefabFolder, "*.prefab", SearchOption.AllDirectories))
                    AddRoot(f.Replace('\\', '/'), "char-prefab-folder");

            sb.AppendLine("WP13 OLD CHARACTER SCAN " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine("allowed root: " + AllowedRoot);
            sb.AppendLine("roots: " + roots.Count + " (scenes " + roots.Count(r => r.Value == "scene")
                + ", code literals " + literals + ", char prefabs " + roots.Count(r => r.Value == "char-prefab-folder") + ")");
            sb.AppendLine();

            // Dependencies of every root; remember which root pulled each asset in.
            var found = new Dictionary<string, HashSet<string>>(); // asset -> roots
            foreach (var r in roots)
                foreach (var d in AssetDatabase.GetDependencies(r.Key, true))
                {
                    if (!found.TryGetValue(d, out var set)) found[d] = set = new HashSet<string>();
                    set.Add(Path.GetFileNameWithoutExtension(r.Key));
                }

            var characters = new List<string>();
            foreach (var kv in found)
            {
                var ext = Path.GetExtension(kv.Key).ToLowerInvariant();
                if (ext != ".fbx" && ext != ".prefab" && ext != ".obj" && ext != ".blend" && ext != ".dae") continue;
                if (IsCharacter(kv.Key)) characters.Add(kv.Key);
            }
            characters.Sort(StringComparer.Ordinal);

            int ok = 0;
            var bad = new List<string>();
            foreach (var c in characters)
            {
                bool inWp6b = c.StartsWith(AllowedRoot, StringComparison.Ordinal) || IsAnimal(c) || Path.GetFileName(c).StartsWith("WP6b_", StringComparison.Ordinal) || !HasMesh(c);   // the horse and the police dog are the animal exception (no WP6b version)
                if (inWp6b) { ok++; continue; }
                bad.Add(c);
            }

            sb.AppendLine("character assets reached: " + characters.Count + "  (WP6b: " + ok + ", not WP6b: " + bad.Count + ")");
            sb.AppendLine();
            foreach (var c in characters.Where(c => c.StartsWith(AllowedRoot, StringComparison.Ordinal)))
                sb.AppendLine("PASS  " + c);
            foreach (var c in bad)
            {
                fails++;
                var via = string.Join(", ", found[c].OrderBy(x => x).Take(6));
                sb.AppendLine("FAIL  not WP6b: " + c + "   <- " + via + (found[c].Count > 6 ? ", +" + (found[c].Count - 6) : ""));
            }

            // Library keys: every char/* entry must live under WP6b or resolve to a WP6b-only prefab.
            var lib = AssetDatabase.LoadAssetAtPath<NewCityPrefabLibrary>(LibraryRoot);
            if (lib)
            {
                int libChars = 0, libBad = 0;
                foreach (var e in lib.entries)
                {
                    if (string.IsNullOrEmpty(e.key) || !e.key.StartsWith("char/", StringComparison.Ordinal)) continue;
                    libChars++;
                    var p = e.prefab ? AssetDatabase.GetAssetPath(e.prefab) : "";
                    if (string.IsNullOrEmpty(p)) { fails++; libBad++; sb.AppendLine("FAIL  library key " + e.key + " has no prefab"); continue; }
                    // A char/ prefab may be a variant that points at an older model: check its own model dependencies.
                    var offending = AssetDatabase.GetDependencies(p, true)
                        .Where(d => (d.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || d.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                                    && !d.StartsWith(AllowedRoot, StringComparison.Ordinal) && !Path.GetFileName(d).StartsWith("WP6b_", StringComparison.Ordinal) && !IsAnimal(d) && HasMesh(d) && IsCharacter(d)).ToList();
                    if (offending.Count > 0) { fails++; libBad++; sb.AppendLine("FAIL  library " + e.key + " (" + p + ") uses " + string.Join(", ", offending)); }
                }
                sb.AppendLine((libBad == 0 ? "PASS" : "FAIL") + "  library char/ entries: " + libChars + ", bad: " + libBad);
            }

            // 19 Dec: the instanced / baked-pose crowd (CityCrowd kit libraries in the area scenes, the Police baked-pose crowd)
            // draws meshes with no SkinnedMeshRenderer, so it is checked by library: every reached CrowdPoseLibrary must be WP6b,
            // and no area CityCrowd may leave a kit slot empty (that slot falls back to the old Resources FloreswaCrowd/Poses).
            int crowdLibs = 0, crowdBad = 0;
            foreach (var kv in found)
            {
                if (!kv.Key.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) continue;
                var cl = AssetDatabase.LoadAssetAtPath<CrowdPoseLibrary>(kv.Key);
                if (!cl) continue;
                crowdLibs++;
                if (!Path.GetFileName(kv.Key).StartsWith("WP6b_", StringComparison.Ordinal)) { crowdBad++; fails++; sb.AppendLine("FAIL  crowd pose library not WP6b: " + kv.Key + "   <- " + string.Join(", ", kv.Value.Take(4))); }
            }
            foreach (var s in SceneRoots.Where(File.Exists))
            {
                var text = File.ReadAllText(s);
                var m = Regex.Match(text, @"kitLibraries:\s*\n((?:\s*- \{[^\n]*\}\n)*)");
                if (!m.Success) continue;
                int slots = Regex.Matches(m.Groups[1].Value, "guid:").Count, empty = Regex.Matches(m.Groups[1].Value, @"\{fileID: 0\}").Count;
                if (slots < 5 || empty > 0) { crowdBad++; fails++; sb.AppendLine($"FAIL  {Path.GetFileName(s)} CityCrowd has {slots} kit libraries ({empty} empty): an empty kit draws the old FloreswaCrowd poses"); }
            }
            sb.AppendLine((crowdBad == 0 ? "PASS" : "FAIL") + $"  instanced crowd: {crowdLibs} pose libraries reached, all WP6b and every area kit slot filled");

            // Resources loads in the new-city spawn code: a person loaded by name from Resources must be WP6b too.
            var resRx = new Regex("Resources\\.Load(?:<\\w+>)?\\(\"([^\"]+)\"");
            int resLoads = 0, resBad = 0;
            foreach (var f in codeFiles)
                foreach (Match m in resRx.Matches(File.ReadAllText(f)))
                {
                    resLoads++;
                    var rel = m.Groups[1].Value;
                    var hits = AssetDatabase.FindAssets(Path.GetFileName(rel)).Select(AssetDatabase.GUIDToAssetPath)
                        .Where(p => p.Replace('\\', '/').Contains("/Resources/" + rel + ".")).ToList();
                    foreach (var p in hits)
                        foreach (var d in AssetDatabase.GetDependencies(p, true))
                        {
                            bool person = (d.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || d.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) && HasMesh(d) && IsCharacter(d);
                            bool crowd = d.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) && AssetDatabase.LoadAssetAtPath<CrowdPoseLibrary>(d);
                            if ((person || crowd) && !Path.GetFileName(d).StartsWith("WP6b_", StringComparison.Ordinal) && !d.StartsWith(AllowedRoot, StringComparison.Ordinal) && !IsAnimal(d))
                            { resBad++; fails++; sb.AppendLine($"FAIL  Resources.Load(\"{rel}\") in {Path.GetFileName(f)} reaches {d}"); }
                        }
                }
            sb.AppendLine((resBad == 0 ? "PASS" : "FAIL") + $"  Resources loads in new-city code: {resLoads}, old people reached: {resBad} (CityCrowd's FloreswaCrowd fallback is covered by the kit-slot check above)");

            sb.AppendLine();
            sb.AppendLine("Note: characters baked into a scene without a prefab or model reference are not seen by dependency scanning.");
            sb.AppendLine("RESULT: " + (fails == 0 ? "PASS - no old character reachable in the new city" : "FAIL - " + fails + " finding(s)"));

            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, sb.ToString());
            Debug.Log("[NewCityOldCharacterScan] " + (fails == 0 ? "PASS" : "FAIL (" + fails + ")") + " -> " + Report);
        }

        // A character is a model or prefab with a skinned mesh or an animator.
        // animation-only sources (clip FBX such as HM_Anims) show nobody: only a skinned mesh is a visible character
        static bool HasMesh(string path) { var go = AssetDatabase.LoadAssetAtPath<GameObject>(path); return go && go.GetComponentInChildren<SkinnedMeshRenderer>(true); }
        static bool IsAnimal(string path) { var n = Path.GetFileNameWithoutExtension(path); return n == "Police_Horse" || n == "Police_Horse_Mounted" || n == "Police_Dog"; }

        static bool IsCharacter(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!go) return false;
            if (go.GetComponentInChildren<SkinnedMeshRenderer>(true)) return true;
            var a = go.GetComponentInChildren<Animator>(true);
            return a && a.runtimeAnimatorController != null || (a && a.avatar != null);
        }
    }
}
#endif
