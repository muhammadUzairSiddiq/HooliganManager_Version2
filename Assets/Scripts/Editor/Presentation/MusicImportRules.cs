#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Audio.EditorTools
{
    /// <summary>
    /// WP17 build-size rules for music: every clip under Assets/Resources/Audio/Music/ imports as Vorbis ~96 kbps, streamed,
    /// not preloaded, loaded in the background (no memory spike, no extra CPU: the decoder runs only for the playing source).
    /// Clips whose file name ends in "_mono" are forced to mono (about 64 kbps worth). Stingers (name contains "sting") are
    /// short: Compressed In Memory, Vorbis. Android and iOS get the same settings explicitly.
    /// </summary>
    public sealed class MusicImportRules : AssetPostprocessor
    {
        public const string Folder = "Assets/Resources/Audio/Music/";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (AudioImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool sting = name.Contains("sting");
            importer.forceToMono = name.EndsWith("_mono");
            importer.loadInBackground = true;
            importer.ambisonic = false;
            var s = new AudioImporterSampleSettings
            {
                loadType = sting ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = .4f,   // Unity's 0-1 Vorbis quality: about 96-112 kbps stereo
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
            };
            importer.defaultSampleSettings = s;
            importer.SetOverrideSampleSettings("Android", s);
            importer.SetOverrideSampleSettings("iOS", s);
            var so = new SerializedObject(importer);   // preload off (the property is not on the public API in every version)
            var preload = so.FindProperty("m_PreloadAudioData");
            if (preload != null) { preload.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }
}
#endif
