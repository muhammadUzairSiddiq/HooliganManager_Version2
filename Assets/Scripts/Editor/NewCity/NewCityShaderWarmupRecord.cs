#if UNITY_EDITOR
// Bridge: shader-warmup:record / shader-warmup:save.
// The editor tracks every shader variant the Game view actually used since the last clear (Project Settings > Graphics > Shader Preloading).
// Flow for unity-lane, after the tests: `shader-warmup:record` (clears the tracker), then play the real flows
//   `wp9-fight` (A1 fight), `wp9-matchday` (A2 matchday), `wp10-a1` (Police A1), then `shader-warmup:save`.
// Save merges the tracked variants into Assets/Resources/ShaderWarmup.shadervariants (keeps what shader-warmup:build authored).
// Uses ShaderUtil internals by reflection; if the names change the report says so instead of throwing.
using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.EditorTools
{
    public static class NewCityShaderWarmupRecord
    {
        public static bool Handles(string c) => c == "shader-warmup:record" || c == "shader-warmup:save";
        const string Main = "Assets/Resources/ShaderWarmup.shadervariants";
        const string Temp = "Assets/ShaderWarmupRecorded.shadervariants";

        static MethodInfo M(string n) => typeof(ShaderUtil).GetMethod(n, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        public static void Run(string command)
        {
            var sb = new StringBuilder("SHADER WARMUP " + command + " " + DateTime.Now.ToString("s") + "\n");
            try
            {
                if (command.EndsWith(":record"))
                {
                    var clear = M("ClearCurrentShaderVariantCollection");
                    if (clear == null) sb.AppendLine("FAIL ShaderUtil.ClearCurrentShaderVariantCollection not found in this Unity version");
                    else { clear.Invoke(null, null); sb.AppendLine("tracker cleared. Now run wp9-fight, wp9-matchday, wp10-a1 (about 60 s each in Play mode), then shader-warmup:save."); }
                }
                else
                {
                    var save = M("SaveCurrentShaderVariantCollection"); var count = M("GetCurrentShaderVariantCollectionVariantCount");
                    if (save == null) { sb.AppendLine("FAIL ShaderUtil.SaveCurrentShaderVariantCollection not found"); Finish(sb); return; }
                    if (count != null) sb.AppendLine("tracked variants: " + count.Invoke(null, null));
                    if (File.Exists(Temp)) AssetDatabase.DeleteAsset(Temp);
                    save.Invoke(null, new object[] { Temp });
                    AssetDatabase.ImportAsset(Temp);
                    var rec = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(Temp);
                    var main = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(Main);
                    if (!rec) { sb.AppendLine("FAIL nothing recorded (was the Game view rendering?)"); Finish(sb); return; }
                    Directory.CreateDirectory("Assets/Resources");
                    if (!main) { main = new ShaderVariantCollection(); AssetDatabase.CreateAsset(main, Main); }
                    int before = main.variantCount, merged = 0;
                    var so = new SerializedObject(rec); var shaders = so.FindProperty("m_Shaders");
                    for (int i = 0; i < shaders.arraySize; i++)
                    {
                        var e = shaders.GetArrayElementAtIndex(i);
                        var shader = e.FindPropertyRelative("first").objectReferenceValue as Shader; if (!shader) continue;
                        var vars = e.FindPropertyRelative("second.variants");
                        for (int j = 0; j < vars.arraySize; j++)
                        {
                            var v = vars.GetArrayElementAtIndex(j);
                            var kw = v.FindPropertyRelative("keywords").stringValue.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                            var pass = (PassType)v.FindPropertyRelative("passType").intValue;
                            try { if (main.Add(new ShaderVariantCollection.ShaderVariant(shader, pass, kw))) merged++; } catch (ArgumentException) { }
                        }
                    }
                    EditorUtility.SetDirty(main); AssetDatabase.SaveAssets();
                    AssetDatabase.DeleteAsset(Temp);
                    sb.AppendLine("merged " + merged + " new variants into " + Main + ": " + before + " -> " + main.variantCount);
                }
            }
            catch (Exception e) { sb.AppendLine("FAIL " + e.GetType().Name + ": " + e.Message); }
            Finish(sb);
        }
        static void Finish(StringBuilder sb) { Directory.CreateDirectory("Artifacts/NewCity"); File.WriteAllText("Artifacts/NewCity/shader-warmup-record.txt", sb.ToString()); }
    }
}
#endif
