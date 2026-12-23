#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Audio.EditorTools
{
    /// <summary>
    /// WP17 build-size rules for music: every clip under Assets/Resources/Audio/Music/ imports as Vorbis q0.5 at 44.1 kHz stereo, streamed,
    /// not preloaded, loaded in the background (no memory spike, no extra CPU: the decoder runs only for the playing source).
    /// Force To Mono is off. Stingers (name contains "sting") are
    /// short: Compressed In Memory, Vorbis. Android and iOS get the same settings explicitly.
    /// </summary>
    public sealed class MusicImportRules : AssetPostprocessor
    {
        public const string Folder = "Assets/Resources/Audio/Music/";   // also covers Music/Frontend/ and Music/Gameplay/
        static bool IsMusic(string p) => p.StartsWith(Folder) || p == "Assets/Resources/Audio/menu_music.wav" || p == "Assets/Resources/Audio/gameplay_music.wav";

        void OnPreprocessAudio()
        {
            if (!IsMusic(assetPath)) return;
            var importer = (AudioImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool sting = name.Contains("sting");
            importer.forceToMono = false;   // 24 Dec preset: Vorbis q0.5, streaming, 44.1 kHz, mono off
            importer.loadInBackground = true;
            importer.ambisonic = false;
            var s = new AudioImporterSampleSettings
            {
                loadType = sting ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = .5f,
                sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate,
                sampleRateOverride = 44100,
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
