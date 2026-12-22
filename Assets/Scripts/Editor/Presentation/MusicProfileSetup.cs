using System.IO;
using HooliganManager.Audio;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Audio.EditorTools
{
    /// <summary>
    /// 22 Dec WP17 (bridge "music-profile"): builds Assets/Resources/Presentation/MusicProfile.asset from the manager-approved
    /// tracks. Menu = Epic Main Menu Theme (Cleyton Kauffman, CC0), City = Urban Theme, Matchday = Espionage,
    /// Police = Suspicious Loop (Hazmat Harry, CC0), victory sting = Win Jingle (Fupi, CC0), defeat = Kenney STEEL jingle (CC0).
    /// </summary>
    public static class MusicProfileSetup
    {
        const string Out = "Assets/Resources/Presentation/MusicProfile.asset";

        public static string Build()
        {
            AudioClip Clip(string path) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path); if (!c) throw new FileNotFoundException("Music clip missing: " + path); return c; }
            var p = AssetDatabase.LoadAssetAtPath<MusicProfile>(Out);
            bool created = !p;
            if (created) { p = ScriptableObject.CreateInstance<MusicProfile>(); Directory.CreateDirectory(Path.GetDirectoryName(Out)); AssetDatabase.CreateAsset(p, Out); }
            p.tracks.Clear();
            p.tracks.Add(new MusicProfile.Track { state = MusicState.Menu, clip = Clip("Assets/Resources/Audio/Music/Menu_EpicMainMenuTheme.wav") });
            p.tracks.Add(new MusicProfile.Track { state = MusicState.City, clip = Clip("Assets/Resources/Audio/Presentation/UrbanTheme.ogg") });
            p.tracks.Add(new MusicProfile.Track { state = MusicState.Matchday, clip = Clip("Assets/Resources/Audio/Presentation/Espionage.ogg") });
            p.tracks.Add(new MusicProfile.Track { state = MusicState.Police, clip = Clip("Assets/Resources/Audio/Music/Police_SuspiciousLoop.ogg") });
            p.victoryStinger = Clip("Assets/Resources/Audio/Music/Victory_WinJingle_sting.ogg");
            p.defeatStinger = Clip("Assets/Resources/Audio/Presentation/jingles_STEEL14.ogg");
            EditorUtility.SetDirty(p); AssetDatabase.SaveAssets();
            long bytes = 0;
            foreach (var t in p.tracks) bytes += new FileInfo(AssetDatabase.GetAssetPath(t.clip)).Length;
            return $"{(created ? "created" : "updated")} {Out}: {p.tracks.Count} tracks + 2 stingers; source files {bytes / 1048576f:0.0} MB (build size is the Vorbis import, see the build report)";
        }
    }
}
