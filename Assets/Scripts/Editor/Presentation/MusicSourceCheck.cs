using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using HooliganManager.Audio;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.EditorTools
{
    /// <summary>
    /// 24 Dec (developer: old music played together with the new): edit-mode guard for "exactly one music source".
    /// - No scene or prefab may hold a looping AudioSource whose clip is music: longer than 30 s, or from a music folder
    ///   (Assets/Audio/Music, Resources/Audio/Music, Resources/Audio/Presentation) or the legacy menu_music / gameplay_music.
    ///   Runtime music lives only under the MusicDirector object, which is never in a scene or prefab.
    /// - The MusicProfile playlists are filled and hold only Assets/Audio/Music/Frontend (frontend) and /Gameplay (gameplay) clips.
    /// Scenes and prefabs are read as text (no scene is opened, nothing is changed). Menu: Hooligan > Checks > Music single source.
    /// Batch: -executeMethod HooliganManager.EditorTools.MusicSourceCheck.RunBatch (exit code 1 on failure).
    /// </summary>
    public static class MusicSourceCheck
    {
        const float MusicLength = 30f;
        static readonly Regex Block = new Regex(@"--- !u!82 &\d+[^\n]*\n(?<body>(?:(?!--- !u!).*\n?)*)", RegexOptions.Compiled);
        static readonly Regex Clip = new Regex(@"m_audioClip: \{fileID: \d+, guid: (?<g>[0-9a-f]{32})", RegexOptions.Compiled);
        static readonly Regex Loop = new Regex(@"\n\s*Loop: 1\b", RegexOptions.Compiled);

        [MenuItem("Hooligan/Checks/Music single source")]
        public static void RunMenu()
        {
            var problems = Run();
            if (problems.Count == 0) Debug.Log("MusicSourceCheck: OK (no stray looping music in scenes or prefabs; playlists use only their folders)");
            else foreach (var p in problems) Debug.LogError("MusicSourceCheck: " + p);
        }

        public static void RunBatch()
        {
            var problems = Run();
            foreach (var p in problems) Debug.LogError("MusicSourceCheck: " + p);
            Debug.Log(problems.Count == 0 ? "MusicSourceCheck: OK" : $"MusicSourceCheck: FAILED ({problems.Count})");
            EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
        }

        public static List<string> Run()
        {
            var problems = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Scene t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".unity") && !path.EndsWith(".prefab")) continue;
                string text; try { text = File.ReadAllText(path); } catch { continue; }
                if (!text.Contains("--- !u!82 ")) continue;   // no AudioSource at all
                foreach (Match m in Block.Matches(text))
                {
                    string body = m.Groups["body"].Value;
                    if (!Loop.IsMatch("\n" + body)) continue;
                    var c = Clip.Match(body); if (!c.Success) continue;
                    string clipPath = AssetDatabase.GUIDToAssetPath(c.Groups["g"].Value);
                    if (string.IsNullOrEmpty(clipPath)) continue;
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                    if (IsMusic(clipPath, clip)) problems.Add($"{path}: looping AudioSource plays music clip {clipPath} ({(clip ? clip.length : 0f):0}s) outside MusicDirector");
                }
            }
            var profile = Resources.Load<MusicProfile>("Presentation/MusicProfile");
            if (!profile) problems.Add("Resources/Presentation/MusicProfile is missing");
            else
            {
                CheckList(profile.frontendPlaylist, "Assets/Audio/Music/Frontend/", "frontendPlaylist", problems);
                CheckList(profile.gameplayPlaylist, "Assets/Audio/Music/Gameplay/", "gameplayPlaylist", problems);
            }
            return problems;
        }

        static bool IsMusic(string path, AudioClip clip)
        {
            string p = path.Replace('\\', '/');
            if (p.Contains("/Audio/Music/") || p.Contains("Resources/Audio/Presentation/")) return true;
            string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            if (n == "menu_music" || n == "gameplay_music") return true;
            return clip && clip.length > MusicLength;
        }

        static void CheckList(List<AudioClip> list, string folder, string name, List<string> problems)
        {
            int n = 0;
            foreach (var clip in list)
            {
                if (!clip) continue; n++;
                string p = AssetDatabase.GetAssetPath(clip).Replace('\\', '/');
                if (!p.StartsWith(folder)) problems.Add($"MusicProfile.{name} has {p}; only {folder} is allowed");
            }
            if (n == 0) problems.Add($"MusicProfile.{name} is empty (the old per-state tracks would be used instead)");
        }
    }
}
