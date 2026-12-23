#if UNITY_EDITOR
using System;
using System.Linq;
using HooliganManager.Audio;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 24 Dec music playlists: any clip added to / removed from Assets/Audio/Music/Frontend or /Gameplay is written into
    /// Resources/Presentation/MusicProfile (frontendPlaylist / gameplayPlaylist), so MusicDirector picks it up without manual
    /// wiring. Empty folders leave the playlists empty and the director falls back to the per-state tracks.
    /// Menu Tools/Hooligan/Rebuild music playlists rebuilds on demand.
    /// </summary>
    public sealed class MusicPlaylistImport : AssetPostprocessor
    {
        public const string Frontend = "Assets/Audio/Music/Frontend", Gameplay = "Assets/Audio/Music/Gameplay";
        const string ProfilePath = "Assets/Resources/Presentation/MusicProfile.asset";

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool Hit(string p) => p.Replace('\\', '/').StartsWith("Assets/Audio/Music/", StringComparison.OrdinalIgnoreCase);
            if (imported.Any(Hit) || deleted.Any(Hit) || moved.Any(Hit) || movedFrom.Any(Hit)) EditorApplication.delayCall += Rebuild;
        }

        [MenuItem("Tools/Hooligan/Rebuild music playlists")]
        public static void Rebuild()
        {
            var profile = AssetDatabase.LoadAssetAtPath<MusicProfile>(ProfilePath);
            if (!profile) { Debug.LogWarning("[MusicPlaylists] no MusicProfile at " + ProfilePath); return; }
            var front = Clips(Frontend); var game = Clips(Gameplay);
            if (front.SequenceEqual(profile.frontendPlaylist) && game.SequenceEqual(profile.gameplayPlaylist)) return;
            Undo.RecordObject(profile, "Music playlists");
            profile.frontendPlaylist = front.ToList(); profile.gameplayPlaylist = game.ToList();
            EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile);
            Debug.Log($"[MusicPlaylists] frontend {front.Length}, gameplay {game.Length}");
        }

        static AudioClip[] Clips(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return new AudioClip[0];
            return AssetDatabase.FindAssets("t:AudioClip", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c).ToArray();
        }
    }
}
#endif
