using System;
using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.Audio
{
    /// <summary>
    /// WP17 music data (Resources/Presentation/MusicProfile.asset). Per state a list of tracks; with several tracks the
    /// director plays them in a shuffled order and crossfades to the next one before the current one ends.
    /// </summary>
    [CreateAssetMenu(menuName = "Hooligan/Music profile")]
    public sealed class MusicProfile : ScriptableObject
    {
        [Serializable] public class Track
        {
            public MusicState state; public AudioClip clip; [Range(0, 1.5f)] public float gain = 1f;
            [Tooltip("Playback pitch: below 1 is slower and darker.")] [Range(.5f, 1.5f)] public float pitch = 1f;
            [Tooltip("Optional second layer played under this track (e.g. music under the stadium bed).")] public AudioClip underlay;
            [Range(0, 1.5f)] public float underlayGain = .35f; [Range(.5f, 1.5f)] public float underlayPitch = 1f;
        }
        public List<Track> tracks = new List<Track>();
        [Tooltip("Played once over the Result state on a win / a loss; the music ducks under it.")]
        public AudioClip victoryStinger, defeatStinger;
        [Range(0, 1.5f)] public float stingerGain = 1f;
        [Range(0, 1)] public float baseGain = .55f;
        [Range(.2f, 6)] public float crossfadeSeconds = 2.5f;
        [Range(0, 1)] public float duckLevel = .4f, stingerDuckLevel = .2f;
        [Range(.05f, 3)] public float duckRelease = .8f;
        [Tooltip("Fade-in when a scene starts new music.")] [Range(0, 6)] public float sceneFadeIn = 2f;
        [Header("24 Dec playlists (filled by the editor from Assets/Audio/Music/Frontend and /Gameplay)")]
        [Tooltip("Login, GDPR, menu, mode select, loading, shop: epic sports tracks, random order, never the same twice in a row.")]
        public List<AudioClip> frontendPlaylist = new List<AudioClip>();
        [Tooltip("Gameplay (city, matchday, police): slow strategy tracks, random order, low volume.")]
        public List<AudioClip> gameplayPlaylist = new List<AudioClip>();
        [Range(0, 1)] public float frontendVolume = .5f;
        [Tooltip("Absolute music level in gameplay (before the player's music volume): low so SFX lead.")] [Range(0, 1)] public float gameplayVolume = .2f;
        [Tooltip("Extra duck in gameplay while sound effects play (0.5 = -6 dB).")] [Range(0, 1)] public float gameplaySfxDuck = .5f;
    }
}
