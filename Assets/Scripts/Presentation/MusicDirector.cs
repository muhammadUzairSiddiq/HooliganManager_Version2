using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.Audio
{
    public enum MusicState { Menu, City, Matchday, Police, Result }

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

    /// <summary>
    /// WP17 music director: one owner of background music. State comes from the game (scene, Police mode, matchday) and
    /// is crossfaded between two sources. Volume, mute and master volume are the player's existing settings
    /// (<c>GameFeedback.MusicVolume / MusicMuted / MasterVolume</c>, PlayerPrefs, already persisted and shown in the settings
    /// sheet), so nothing new is saved. SFX ducks the music through <see cref="Duck"/>; win/loss through <see cref="Result"/>.
    /// Only active when Resources/Presentation/MusicProfile exists: without it <see cref="Handles"/> is false and
    /// GameFeedback keeps playing its own tracks.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MusicDirector : MonoBehaviour
    {
        public static MusicDirector Instance { get; private set; }
        /// <summary>True when the director owns the music (a profile with at least one track is loaded).</summary>
        public static bool Handles => Instance && Instance.profile && (Instance.profile.tracks.Count > 0 || Instance.profile.frontendPlaylist.Count > 0 || Instance.profile.gameplayPlaylist.Count > 0);
        public MusicState State { get; private set; } = MusicState.Menu;
        public string NowPlaying => active.clip ? active.clip.name : "-";
        public float CurrentGain { get; private set; }

        MusicProfile profile;
        readonly AudioSource[] src = new AudioSource[2];
        AudioSource active;   // 22 Dec: one AudioSource pair only; a stinger borrows the idle one
        AudioClip pendingStinger; AudioSource stingerSource;
        int activeIndex;
        float fade = 1, duckUntil, duckLevel = 1, stingerUntil, nextCheck, resultUntil, current;
        MusicState? forced;
        readonly Dictionary<MusicState, List<MusicProfile.Track>> byState = new Dictionary<MusicState, List<MusicProfile.Track>>();
        readonly Dictionary<MusicState, int> cursor = new Dictionary<MusicState, int>();
        MusicProfile.Track playing;
        AudioSource under; float underVol, sceneFade, bedGain = 1; string lastScene;
        StadiumCrowdAudio crowdRef; float outScale = 1f;   // crowd lookup cached (was a scene search every 0.4 s); outScale keeps the outgoing track from popping to full volume when a new track interrupts a crossfade
        bool crowdLive;   // a positional StadiumCrowdAudio already plays stadium_ambience: drop the matchday bed (same clip twice phases)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Instance) return;
            var go = new GameObject("Music Director");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MusicDirector>();
        }

        void Awake()
        {
            profile = Resources.Load<MusicProfile>("Presentation/MusicProfile");
            for (int i = 0; i < src.Length; i++) src[i] = MakeSource("Music " + i, true);
            active = src[0];
            under = MakeSource("Music underlay", true); under.loop = true;
            if (!profile) return;
            foreach (var t in profile.tracks)
            {
                if (t == null || !t.clip) continue;
                if (!byState.TryGetValue(t.state, out var list)) byState[t.state] = list = new List<MusicProfile.Track>();
                list.Add(t);
            }
        }

        AudioSource MakeSource(string label, bool music)
        {
            var child = new GameObject(label); child.transform.SetParent(transform, false);
            var s = child.AddComponent<AudioSource>();
            s.playOnAwake = false; s.ignoreListenerPause = true; s.dopplerLevel = 0; s.spatialBlend = 0; s.volume = 0; s.priority = music ? 32 : 16;
            return s;
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Lower the music for an important sound (a short effect, an alert). Overlapping calls extend, never stack.</summary>
        public static void Duck(float seconds, float level = -1f)
        {
            if (!Instance || !Instance.profile) return;
            float l = level >= 0 ? level : Instance.profile.duckLevel;
            Instance.duckLevel = Mathf.Min(Time.unscaledTime < Instance.duckUntil ? Instance.duckLevel : 1f, l);
            Instance.duckUntil = Mathf.Max(Instance.duckUntil, Time.unscaledTime + seconds);
        }

        /// <summary>A win or loss: plays the stinger once, ducks the music under it, and holds the Result state for <paramref name="holdSeconds"/>.</summary>
        public static void Result(bool victory, float holdSeconds = 8f)
        {
            if (!Instance || !Instance.profile) return;
            var clip = victory ? Instance.profile.victoryStinger : Instance.profile.defeatStinger;
            if (clip) Instance.pendingStinger = clip;   // started in Update on the idle source of the pair
            Instance.resultUntil = Time.unscaledTime + holdSeconds;
        }

        /// <summary>Force a state (for scripted scenes, tests); null returns to automatic.</summary>
        public static void Force(MusicState? state) { if (Instance) { Instance.forced = state; Instance.nextCheck = 0; } }

        // ------------------------------------------------------------------ state

        MusicState Resolve()
        {
            if (forced.HasValue) return forced.Value;
            if (Time.unscaledTime < resultUntil && byState.ContainsKey(MusicState.Result)) return MusicState.Result;
            var scene = SceneManager.GetActiveScene().name;
            bool game = scene == GameManager.SCENE_GAME || scene.StartsWith("NewCity");
            if (!game) return MusicState.Menu;
            if (NewCity.Police.PoliceMode.Active) return MusicState.Police;
            if (StadiumMatchdayActivity.IsMatchdayActive) return MusicState.Matchday;
            return MusicState.City;
        }

        static bool Gameplay(MusicState s) => s == MusicState.City || s == MusicState.Matchday || s == MusicState.Police;
        List<AudioClip> playingList; float sfxDuck = 1f;
        readonly Dictionary<List<AudioClip>, AudioClip> lastOf = new Dictionary<List<AudioClip>, AudioClip>();

        /// <summary>24 Dec: random playlist track (never the same twice in a row); null when that playlist is empty.</summary>
        MusicProfile.Track PickPlaylist(MusicState state)
        {
            var list = state == MusicState.Menu ? profile.frontendPlaylist : Gameplay(state) ? profile.gameplayPlaylist : null;
            if (list == null) return null;
            int count = 0; for (int i = 0; i < list.Count; i++) if (list[i]) count++;
            if (count == 0) return null;
            if (playing != null && playingList == list && active.clip == playing.clip && active.isPlaying) return playing;
            lastOf.TryGetValue(list, out var last);
            AudioClip pick = null;
            for (int tries = 0; tries < 8 && (!pick || (pick == last && count > 1)); tries++) pick = list[UnityEngine.Random.Range(0, list.Count)];
            if (!pick) for (int i = 0; i < list.Count && !pick; i++) pick = list[i];
            lastOf[list] = pick;
            float vol = state == MusicState.Menu ? profile.frontendVolume : profile.gameplayVolume;
            var t = new MusicProfile.Track { state = state, clip = pick, gain = vol / Mathf.Max(.01f, profile.baseGain), pitch = 1f, underlay = null };
            playingList = list;
            return t;
        }

        MusicProfile.Track Pick(MusicState state)
        {
            var fromList = PickPlaylist(state); if (fromList != null) return fromList;
            playingList = null;
            if (!byState.TryGetValue(state, out var list) || list.Count == 0)
                if (!byState.TryGetValue(MusicState.City, out list) || list.Count == 0) return null;   // fall back to the city loops
            cursor.TryGetValue(state, out int i);
            // keep the current track while it still belongs to the state
            if (playing != null && list.Contains(playing) && active.clip == playing.clip && active.isPlaying) return playing;
            var t = list[i % list.Count]; cursor[state] = i + 1;
            return t;
        }

        void StartTrack(MusicProfile.Track track)
        {
            if (track == null || !track.clip) return;
            activeIndex = 1 - activeIndex; active = src[activeIndex];
            if (active == stingerSource) stingerSource = null;
            outScale = fade >= 1f ? 1f : Mathf.SmoothStep(0f, 1f, fade);   // the track that was fading in leaves from where it was
            active.Stop(); active.clip = track.clip; active.time = 0; active.pitch = Mathf.Max(.5f, track.pitch);
            active.loop = false;   // 24 Dec: never a hard loop cut; Update crossfades into the same (or next) track before the end
            active.volume = 0; active.Play(); playing = track; fade = 0;
        }

        void Update()
        {
            if (!profile || (byState.Count == 0 && profile.frontendPlaylist.Count == 0 && profile.gameplayPlaylist.Count == 0)) return;
            float now = Time.unscaledTime;
            if (now >= nextCheck)
            {
                nextCheck = now + .4f;
                var wanted = Resolve();
                if (wanted != MusicState.Matchday) crowdRef = null; else if (!crowdRef) crowdRef = FindAnyObjectByType<StadiumCrowdAudio>();
                var crowd = crowdRef;
                crowdLive = crowd && crowd.isActiveAndEnabled;
                bool changed = wanted != State || !active.clip;
                string scene = SceneManager.GetActiveScene().name;
                if (changed && scene != lastScene) sceneFade = 0;   // new scene, new music: gentle fade-in
                lastScene = scene;
                State = wanted;
                if (changed) StartTrack(Pick(State));
            }
            // several tracks: move on before the current one ends
            if (active.clip && !active.loop && active.isPlaying && (active.clip.length - active.time) / Mathf.Max(.5f, active.pitch) < profile.crossfadeSeconds && fade >= 1)
            {
                playing = null; StartTrack(Pick(State));
            }
            // the playing track died (audio focus lost / interruption): start the next one instead of staying silent
            else if (active.clip && !active.loop && !active.isPlaying && fade >= 1 && Application.isFocused && active != stingerSource) { playing = null; StartTrack(Pick(State)); }
            fade = Mathf.Clamp01(fade + Time.unscaledDeltaTime / Mathf.Max(.1f, profile.crossfadeSeconds));
            sceneFade = Mathf.Clamp01(sceneFade + Time.unscaledDeltaTime / Mathf.Max(.05f, profile.sceneFadeIn));
            // ducking: fast down, slow release
            float duckTarget = now < stingerUntil ? profile.stingerDuckLevel : now < duckUntil ? duckLevel : 1f;
            float rate = duckTarget < current ? 1f / .08f : 1f / Mathf.Max(.05f, profile.duckRelease);
            current = Mathf.MoveTowards(current, duckTarget, rate * Time.unscaledDeltaTime);
            if (now >= duckUntil) duckLevel = 1f;

            if (pendingStinger && fade >= 1)
            {   // the idle source of the pair plays the sting (no third AudioSource)
                var idle = src[1 - activeIndex]; idle.Stop(); idle.clip = pendingStinger; idle.loop = false; idle.pitch = 1; idle.time = 0; idle.Play();
                stingerSource = idle; stingerUntil = now + pendingStinger.length + .5f; pendingStinger = null;
            }
            float user = GameFeedback.MusicMuted ? 0f : GameFeedback.MusicVolume;   // master volume is applied by AudioListener.volume (GameFeedback)
            // gameplay: a further -6 dB while sound effects play, so SFX are the focus (fast down, slow release)
            float sfxTarget = Gameplay(State) && HooliganManager.UIKit.Wp15.Wp15Sfx.AnyPlaying ? profile.gameplaySfxDuck : 1f;
            sfxDuck = Mathf.MoveTowards(sfxDuck, sfxTarget, Time.unscaledDeltaTime / (sfxTarget < sfxDuck ? .12f : .9f));
            float baseGain = user * profile.baseGain * current * sfxDuck;
            CurrentGain = baseGain;
            bool dropBed = crowdLive && State == MusicState.Matchday && playing != null && playing.underlay;
            bedGain = Mathf.MoveTowards(bedGain, dropBed ? 0f : 1f, Time.unscaledDeltaTime / Mathf.Max(.1f, profile.crossfadeSeconds));
            for (int i = 0; i < src.Length; i++)
            {
                var s = src[i]; if (!s.clip) continue;
                if (s == stingerSource) { if (s.isPlaying) { s.volume = (GameFeedback.MusicMuted && GameFeedback.SfxMuted ? 0f : Mathf.Max(GameFeedback.MusicVolume, .3f)) * profile.stingerGain; continue; } stingerSource = null; s.clip = null; continue; }
                bool isActive = s == active;
                float trackGain = isActive && playing != null ? playing.gain * bedGain : 1f;
                float curve = Mathf.SmoothStep(0, 1, fade);
                s.volume = baseGain * trackGain * (isActive ? curve * Mathf.SmoothStep(0, 1, sceneFade) : (1f - curve) * outScale);
                if (!isActive && fade >= 1 && s.isPlaying) { s.Stop(); s.clip = null; }
            }
            // underlay: a second layer under the current track (fades out, swaps clip, fades back in)
            var wantUnder = playing != null ? playing.underlay : null;
            float underTarget = wantUnder && under.clip == wantUnder ? playing.underlayGain : 0f;
            underVol = Mathf.MoveTowards(underVol, underTarget, Time.unscaledDeltaTime / Mathf.Max(.1f, profile.crossfadeSeconds));
            if (under.clip != wantUnder && underVol <= .001f)
            {
                under.Stop(); under.clip = wantUnder;
                if (wantUnder) { under.pitch = Mathf.Max(.5f, playing.underlayPitch); under.time = 0; under.Play(); }
            }
            under.volume = baseGain * underVol * Mathf.SmoothStep(0, 1, sceneFade);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
