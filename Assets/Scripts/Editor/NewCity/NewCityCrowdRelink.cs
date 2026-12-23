#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 23 Dec repair (perf-lane). The committed Assets/NewCity/Dressing/Crowd/WP6b_*.asset libraries hold their pose meshes as sub-assets
    /// (12 variants x 16 meshes named "variant name with ' / ' as '_', then _NN") but every Variant.poses entry serialized as {fileID: 0}, so Dresser
    /// warned "null pose mesh" 768x and the crowds had nothing to draw. Bridge: crowd-relink (report) / crowd-relink:apply (re-links poses[i] to the
    /// sub-asset "variant_ii", saves). Idempotent. Afterwards run crowd-atlas-rebake if the library atlas is empty.
    /// </summary>
    public static class NewCityCrowdRelink
    {
        public static bool Handles(string c) => c.StartsWith("crowd-relink");

        public static void Run(string command)
        {
            bool apply = command.EndsWith(":apply");
            var sb = new StringBuilder("crowd-relink " + (apply ? "APPLY" : "report") + "\n");
            foreach (var path in Directory.GetFiles("Assets/NewCity/Dressing/Crowd", "WP6b_*.asset").Select(p => p.Replace('\\', '/')))
            {
                var lib = AssetDatabase.LoadAssetAtPath<CrowdPoseLibrary>(path);
                if (!lib || lib.variants == null) { sb.AppendLine(path + ": not a CrowdPoseLibrary"); continue; }
                var meshes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First(), System.StringComparer.Ordinal);   // unity-lane: duplicate sub-asset names exist (first wins)
                int nullBefore = 0, linked = 0, missing = 0;
                foreach (var v in lib.variants)
                {
                    if (v.poses == null) continue;
                    string stem = v.name.Replace(" / ", "_");
                    for (int i = 0; i < v.poses.Length; i++)
                    {
                        if (!v.poses[i]) nullBefore++;
                        if (meshes.TryGetValue(stem + "_" + i.ToString("00"), out var m)) { if (v.poses[i] != m) { if (apply) v.poses[i] = m; linked++; } }
                        else if (!v.poses[i]) missing++;
                    }
                }
                sb.AppendLine($"{path}: {lib.variants.Length} variants, {meshes.Count} sub-meshes, null before {nullBefore}, relinked {linked}, still missing {missing}, atlas {(lib.atlas ? lib.atlas.name : "NONE")}");
                if (apply) { EditorUtility.SetDirty(lib); AssetDatabase.ForceReserializeAssets(new[] { path }); }
            }
            if (apply) AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/crowd-relink.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }
    }
}
#endif
