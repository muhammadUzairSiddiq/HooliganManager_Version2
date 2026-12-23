using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 22 Dec (developer still sees old 3D world UI and old characters in Play). Scans the live Play-mode world:
    /// (1) world-space UI: TextMeshPro 3D, legacy TextMesh, world-space Canvases with a visible Graphic, SpriteRenderers,
    ///     LineRenderers. Unit selection rings and the order arrow are allowed (name contains "ring" or "arrow").
    /// (2) characters: every active Animator/SkinnedMeshRenderer whose avatar/mesh is not from
    ///     Assets/NewCity/Art/Characters/WP6b/ (Police_Horse/Police_Dog allowed); crowd pose libraries and impostor textures;
    ///     the squad-panel face atlas (old M2Presentation/CrewFaces = old).
    /// Used by frontend-entry (each route) and the wp9/wp13 playtests (at the end), and by the bridge command "world-scan"
    /// (current Play state, appended to Artifacts/NewCity/world-scan.txt).
    /// </summary>
    public static class NewCityWorldScan
    {
        public const string Report = "Artifacts/NewCity/world-scan.txt";
        const string Wp6b = "Assets/NewCity/Art/Characters/WP6b/";
        static readonly string[] AllowedChar = { Wp6b, "Assets/NewCity/Art/Characters/Police_Horse", "Assets/NewCity/Art/Characters/Police_Dog" };

        public struct Result { public int ui, chars; public List<string> lines; }

        static bool Allowed(string path) => string.IsNullOrEmpty(path) || AllowedChar.Any(path.StartsWith) || path.StartsWith("Library/") || path.StartsWith("Resources/unity_builtin");
        static bool Kept(Component c) { var n = c.name.ToLowerInvariant(); return n.Contains("ring") || n.Contains("arrow") || n.Contains("route"); }
        static string Path(Transform t) { var s = t.name; for (var p = t.parent; p && s.Length < 140; p = p.parent) s = p.name + "/" + s; return s; }
        static string Owner(Component c) { var m = c.GetComponentsInParent<MonoBehaviour>(true).FirstOrDefault(x => x && x.GetType().Assembly.GetName().Name.StartsWith("Assembly-CSharp")); return m ? m.GetType().Name : "-"; }

        public static Result Scan()
        {
            var r = new Result { lines = new List<string>() };
            void Ui(Component c, string kind) { if (Kept(c)) return; r.ui++; if (r.lines.Count < 60) r.lines.Add($"  UI   {kind} {Path(c.transform)} (owner {Owner(c)})"); }
            void Ch(string what, string path) { r.chars++; if (r.lines.Count < 60) r.lines.Add($"  CHAR {what} <- {path}"); }

            foreach (var t in Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Exclude)) if (t.enabled && t.renderer && t.renderer.enabled && !string.IsNullOrWhiteSpace(t.text)) Ui(t, "TMP3D \"" + t.text.Trim().Replace("\n", " ").Substring(0, Mathf.Min(24, t.text.Trim().Length)) + "\"");
            foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Exclude)) { var mr = t.GetComponent<MeshRenderer>(); if (mr && mr.enabled) Ui(t, "TextMesh"); }
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                if (c.enabled && c.renderMode == RenderMode.WorldSpace && c.GetComponentsInChildren<Graphic>(false).Any(g => g.enabled && g.color.a > .01f)) Ui(c, "WorldCanvas");
            foreach (var s in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude)) if (s.enabled && s.sprite) Ui(s, "Sprite " + s.sprite.name);
            foreach (var l in Object.FindObjectsByType<LineRenderer>(FindObjectsInactive.Exclude)) if (l.enabled && l.positionCount > 1) Ui(l, "Line");

            var seen = new HashSet<string>();
            foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude))
            {
                if (!a.enabled || !a.avatar) continue;
                var p = AssetDatabase.GetAssetPath(a.avatar); if (Allowed(p)) continue;
                Ch("Animator " + a.name + " avatar", p);
            }
            foreach (var s in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!s.enabled || !s.sharedMesh) continue;
                var p = AssetDatabase.GetAssetPath(s.sharedMesh); if (Allowed(p)) continue;
                Ch("Skinned " + Path(s.transform), p);
            }
            foreach (var crowd in Object.FindObjectsByType<CityCrowd>(FindObjectsInactive.Exclude))
            {
                foreach (var lib in new[] { crowd.poseLibrary }.Concat(crowd.kitLibraries ?? new CrowdPoseLibrary[0]))
                {
                    if (!lib) continue; var p = AssetDatabase.GetAssetPath(lib);
                    if (seen.Add(p)) r.lines.Add("  info crowd library " + p);
                    if (p.Contains("FloreswaCrowd")) Ch("crowd pose library", p);
                }
            }
            foreach (var img in Object.FindObjectsByType<RawImage>(FindObjectsInactive.Exclude))
                if (img.enabled && img.texture && AssetDatabase.GetAssetPath(img.texture).Contains("M2Presentation/CrewFaces")) Ch("squad face " + Path(img.transform), AssetDatabase.GetAssetPath(img.texture));
            return r;
        }

        /// <summary>Bridge "world-scan": scan the current Play state and append to the report.</summary>
        public static void RunNow(string tag)
        {
            Directory.CreateDirectory("Artifacts/NewCity");
            if (!EditorApplication.isPlaying) { File.AppendAllText(Report, $"{System.DateTime.Now:s} {tag}: not in Play mode\n"); return; }
            var r = Scan();
            File.AppendAllLines(Report, new[] { $"{System.DateTime.Now:s} {tag}: world UI {r.ui}, old characters {r.chars}" }.Concat(r.lines));
        }
    }
}
