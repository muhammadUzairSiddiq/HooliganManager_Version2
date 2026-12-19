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
                bool inWp6b = c.StartsWith(AllowedRoot, StringComparison.Ordinal) || IsAnimal(c);   // the horse and the police dog are the animal exception (no WP6b version)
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
                                    && !d.StartsWith(AllowedRoot, StringComparison.Ordinal) && IsCharacter(d)).ToList();
                    if (offending.Count > 0) { fails++; libBad++; sb.AppendLine("FAIL  library " + e.key + " (" + p + ") uses " + string.Join(", ", offending)); }
                }
                sb.AppendLine((libBad == 0 ? "PASS" : "FAIL") + "  library char/ entries: " + libChars + ", bad: " + libBad);
            }

            sb.AppendLine();
            sb.AppendLine("Note: characters baked into a scene without a prefab or model reference are not seen by dependency scanning.");
            sb.AppendLine("RESULT: " + (fails == 0 ? "PASS - no old character reachable in the new city" : "FAIL - " + fails + " finding(s)"));

            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, sb.ToString());
            Debug.Log("[NewCityOldCharacterScan] " + (fails == 0 ? "PASS" : "FAIL (" + fails + ")") + " -> " + Report);
        }

        // A character is a model or prefab with a skinned mesh or an animator.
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
