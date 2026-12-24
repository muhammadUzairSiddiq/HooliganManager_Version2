#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 25 Dec import rules for the downloaded music and SFX (applied on first import and on Tools/Hooligan/Reimport game audio):
    /// Music/Frontend: Vorbis q 0.5, Streaming, stereo. Music/Gameplay: Vorbis q 0.5, Streaming, forced mono (quiet bed under the SFX).
    /// Resources/Audio/Sfx/Pixabay: mono Vorbis q 0.6; short clips (under 300 KB) Decompress On Load, longer ones Compressed In Memory.
    /// </summary>
    public sealed class AudioImportRules : AssetPostprocessor
    {
        const string Front = "Assets/Audio/Music/Frontend/", Game = "Assets/Audio/Music/Gameplay/", Sfx = "Assets/Resources/Audio/Sfx/Pixabay/";

        void OnPreprocessAudio()
        {
            var imp = (AudioImporter)assetImporter; string p = assetPath.Replace('\\', '/');
            bool front = p.StartsWith(Front), game = p.StartsWith(Game), sfx = p.StartsWith(Sfx);
            if (!front && !game && !sfx) return;
            var s = imp.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = sfx ? .6f : .5f;
            if (sfx)
            {
                long size = 0; try { size = new FileInfo(p).Length; } catch { }
                s.loadType = size > 300 * 1024 ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                imp.forceToMono = true; imp.preloadAudioData = false;
            }
            else { s.loadType = AudioClipLoadType.Streaming; imp.forceToMono = game; imp.preloadAudioData = false; }
            imp.defaultSampleSettings = s;
        }

        [MenuItem("Tools/Hooligan/Reimport game audio")]
        public static void Reimport()
        {
            foreach (var f in new[] { Front, Game, Sfx })
                if (AssetDatabase.IsValidFolder(f.TrimEnd('/'))) AssetDatabase.ImportAsset(f.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            HooliganManager.Frontend.EditorTools.MusicPlaylistImport.Rebuild();
        }
    }
}
#endif
