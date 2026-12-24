#if UNITY_EDITOR
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>25 Dec (perf-lane, foliage owner). Bridge foliage-debug:N sets the global _HCFoliageDebug used by HC_FoliagePass:
    /// 0 off, 1 atlas albedo unlit (texture only), 2 vertex tint, 3 solid green (shader runs), 4 ambient SH only, 5 world normal, 6 UV.
    /// Works in Play mode and edit mode (global shader float). Tells texture from lighting: if 1 is clean the atlas is fine and the fault is lighting/vertex data; if 1 is noise the atlas import is the fault.</summary>
    public static class NewCityFoliageDiag
    {
        public static bool Handles(string c) => c.StartsWith("foliage-debug");
        public static void Run(string command)
        {
            int n = 0; int i = command.IndexOf(':'); if (i > 0) int.TryParse(command.Substring(i + 1), out n);
            Shader.SetGlobalFloat("_HCFoliageDebug", n);
            Debug.Log("[foliage-debug] mode " + n);
            System.IO.Directory.CreateDirectory("Artifacts/NewCity");
            System.IO.File.WriteAllText("Artifacts/NewCity/foliage-debug.txt", "mode " + n + " " + System.DateTime.Now.ToString("HH:mm:ss") + "\n");
        }
    }
}
#endif
