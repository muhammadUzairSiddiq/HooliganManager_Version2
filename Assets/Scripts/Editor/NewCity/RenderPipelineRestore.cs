using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 26 Dec: Play mode swaps in runtime copies of the URP asset. If a destroyed copy stays in Quality Settings, the player build stops with
    /// "UniversalRenderPipelineAsset has been destroyed". Checked when the editor loads, after Play and before every build (ahead of URP's own check).
    /// </summary>
    [InitializeOnLoad]
    public sealed class RenderPipelineRestore : IPreprocessBuildWithReport
    {
        const string ProjectAsset = "Assets/NewCity/Settings/NewCity_High_RPAsset.asset";
        public int callbackOrder => int.MinValue;
        public void OnPreprocessBuild(BuildReport report) => Check();

        static RenderPipelineRestore()
        {
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Check(); };
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) Check(); };
        }

        static void Check()
        {
            var now = QualitySettings.renderPipeline;
            if (now && AssetDatabase.Contains(now)) return;
            var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(ProjectAsset);
            if (!asset) { Debug.LogError("[RenderPipelineRestore] not found: " + ProjectAsset); return; }
            QualitySettings.renderPipeline = asset;
            Debug.Log("[RenderPipelineRestore] Quality Settings pointed to a destroyed or temporary URP asset; set back to " + asset.name);
        }
    }
}