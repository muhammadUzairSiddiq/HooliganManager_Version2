#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 26 Dec: what one frame really draws. Reads the Frame Debugger (internal API, by reflection): every event with its pass, shader, draw calls and meshes, grouped.
    /// Used by the Police playtest when the file .utmp/frame-list exists; writes Artifacts/NewCity/frame-list-&lt;name&gt;.txt.
    /// </summary>
    public static class NewCityFrameList
    {
        public const string Flag = ".utmp/frame-list";
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        static string MeshName(object id)
        {
            try
            {
                var find = typeof(EditorUtility).GetMethods(All).FirstOrDefault(m => (m.Name == "EntityIdToObject" || m.Name == "InstanceIDToObject") && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == id.GetType());
                return (find?.Invoke(null, new[] { id }) as UnityEngine.Object)?.name ?? "?";
            }
            catch { return "?"; }
        }

        static int Guid(Type util)
        {
            var m = util.GetMethod("GetRemotePlayerGUID", All); if (m != null && m.GetParameters().Length == 0) return Convert.ToInt32(m.Invoke(null, null));
            return UnityEditorInternal.ProfilerDriver.connectedProfiler;
        }

        public static IEnumerator Dump(string name)
        {
            var asm = typeof(EditorWindow).Assembly; string ns = "UnityEditorInternal.FrameDebuggerInternal.";
            var util = asm.GetType(ns + "FrameDebuggerUtility") ?? asm.GetType("UnityEditorInternal.FrameDebuggerUtility"); var dataType = asm.GetType(ns + "FrameDebuggerEventData") ?? asm.GetType("UnityEditorInternal.FrameDebuggerEventData");
            var sb = new StringBuilder(); string path = $"Artifacts/NewCity/frame-list-{name}.txt";
            if (util == null || dataType == null) { File.WriteAllText(path, "no frame debugger types"); yield break; }
            var enable = util.GetMethods(All).First(m => m.Name == "SetEnabled"); var args = enable.GetParameters();
            object[] On(bool on) => args.Select(p => p.ParameterType == typeof(bool) ? (object)on : p.ParameterType == typeof(int) ? (object)Guid(util) : null).ToArray();
            int Count() => (int)util.GetProperty("count", All).GetValue(null);
            var view = EditorWindow.GetWindow(asm.GetType("UnityEditor.GameView"));
            EditorApplication.isPaused = true; yield return .2f; enable.Invoke(null, On(true));
            for (int i = 0; i < 20 && (i < 5 || Count() == 0); i++) { view.Repaint(); yield return .15f; }
            int n = Count(); var limit = util.GetProperty("limit", All);
            var events = (Array)util.GetMethod("GetFrameEvents", All).Invoke(null, null); var get = util.GetMethod("GetFrameEventData", All); var title = util.GetMethod("GetFrameEventInfoName", All);
            var rows = new List<(string pass, string shader, string what, int dc, int tris)>();
            for (int i = 0; i < n; i++)
            {
                limit.SetValue(null, i + 1); object data = Activator.CreateInstance(dataType, true); bool ok = false;
                for (int k = 0; k < 6 && !ok; k++) { view.Repaint(); yield return null; try { ok = (bool)get.Invoke(null, new[] { (object)i, data }); } catch (Exception e) { sb.AppendLine("ERR " + (e.InnerException ?? e).Message); break; } }
                object F(string f) => dataType.GetField(f, All)?.GetValue(data);
                object ev = events.GetValue(i); var obj = ev.GetType().GetField("m_Obj", All)?.GetValue(ev) as UnityEngine.Object; var mesh = F("m_Mesh") as Mesh;
                string t = title != null ? title.Invoke(null, new object[] { i }) as string : ""; string type = ev.GetType().GetField("m_Type", All)?.GetValue(ev)?.ToString();
                string meshes = mesh ? mesh.name : ""; if (F("m_MeshEntityIds") is Array ids && ids.Length > 0) meshes += " [" + ids.Length + "] " + string.Join(",", ids.Cast<object>().Select(MeshName));
                if (F("m_ShaderInfo") is object info && info.GetType().GetField("m_Textures", All)?.GetValue(info) is Array tex && tex.Length > 0)
                    foreach (var x in tex) { string tn = x.GetType().GetField("m_Name", All)?.GetValue(x) as string; if (tn == "_MainTex" || tn == "_BaseMap") meshes += " tex " + (x.GetType().GetField("m_TextureName", All)?.GetValue(x) ?? (x.GetType().GetField("m_Value", All)?.GetValue(x) as Texture)?.name); }
                int dc = Convert.ToInt32(F("m_DrawCallCount") ?? 0), tri = Convert.ToInt32(F("m_IndexCount") ?? 0) / 3;
                string root = ""; if ((obj is GameObject g ? g : (obj as Component) ? (obj as Component).gameObject : null) is GameObject go && go) { var p = go.transform; root = p.name; for (int u = 0; u < 3 && p.parent; u++) { p = p.parent; root = p.name + "/" + root; } }
                rows.Add(((F("m_PassName") + " " + F("m_PassLightMode")).Trim(), F("m_RealShaderName") as string ?? F("m_OriginalShaderName") as string ?? "?", $"{type} | {t} | {root} | {meshes} | cause {F("m_BatchBreakCause")}", dc, tri));
            }
            enable.Invoke(null, On(false)); EditorApplication.isPaused = false;
            sb.AppendLine($"{name}: {n} events, {rows.Sum(r => r.dc)} draw calls, {rows.Sum(r => r.tris) / 1000}k tris  {DateTime.Now:s}").AppendLine();
            foreach (var g in rows.GroupBy(r => (r.pass, r.shader)).OrderByDescending(g => g.Sum(r => r.dc))) sb.AppendLine($"{g.Sum(r => r.dc),4} dc  {g.Count(),4} events  {g.Sum(r => r.tris) / 1000,5}k  {g.Key.pass}  ·  {g.Key.shader}");
            sb.AppendLine(); int no = 0; foreach (var r in rows) sb.AppendLine($"{no++,4} {r.dc,3} dc {r.tris,7} | {r.pass} | {r.shader} | {r.what}");
            sb.AppendLine().AppendLine("methods: " + string.Join("; ", util.GetMethods(All).Where(m => m.DeclaringType == util).Select(m => m.ToString()))).AppendLine("fields: " + string.Join(", ", dataType.GetFields(All).Select(f => f.Name)));
            File.WriteAllText(path, sb.ToString()); yield return .5f;
        }
    }
}
#endif
