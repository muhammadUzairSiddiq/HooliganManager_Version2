# WP17 Music plan (22 Dec, perf-lane)

Developer, 22 Dec: "the music is very poor". Status: audit and shortlist done; **nothing downloaded**. Awaiting approval of the download list. I cannot listen: licence, author, file and format facts were read from the OpenGameArt pages on 22 Dec; whether a track sounds good must be judged by ear on the preview links below.

## 1. What exists in the repo (audit)
- Music clips actually used: `Assets/Resources/Audio/Presentation/UrbanTheme.ogg` (MintoDog, CC0; menu **and** city) and `Espionage.ogg` (brandon75689/HaelDB, OGA-BY 3.0 or CC0, matchday). Wired in `Resources/Presentation/GameFeedbackProfile.asset`: menuMusic = explorationMusic = UrbanTheme, matchdayMusic = Espionage, `musicGain` 0.2, crossfade 1.5 s.
- Player: `Assets/Scripts/Presentation/GameFeedback.cs` (`SelectMusic`, two looping sources, crossfade, 0.35 duck on cues). Two states only: Gameplay scene + `StadiumMatchdayActivity.IsMatchdayActive`, else menu. **No police-mode track, no win/loss stingers, no variety (one loop per state).** Volume/mute/master: PlayerPrefs `HM.Audio.Music`, `HM.Audio.MusicMute`, `HM.MasterVolume`, UI in `AudioSettingsControls` (persisted already).
- Old procedural tracks from 20 Dec are **not** in the repo (only unused legacy `Resources/Audio/menu_music.wav` 0.85 MB and `gameplay_music.wav` 0.73 MB, loaded nowhere by the profile; the generator lived in an old-PC scratchpad). Presentation credits: `GameFeedback.AudioCredits`, `CREDITS-Presentation-Audio.txt`.
- Why it sounds poor: same short loop for menu and city, very low gain (0.2 x user volume), no stingers/police/variety.

## 2. Revised shortlist (22 Dec, developer: no added weight, basic but fitting, listen first, max 5 tracks)
Budget: under ~4 MB of music in the build, one AudioSource pair, no extra CPU. Sizes are estimates: Vorbis 96 kbps stereo = 0.72 MB/min; durations are measured (repo files from the Ogg header, OGA from the browser audio metadata). Nothing downloaded; two of the five are already in the repo.

| # | Plays in | Title | Author | Listen / page | Licence | Source file | Length | Est. build size @96 kbps |
|---|---|---|---|---|---|---|---|---|
| 1 | Menu | Epic Main Menu Theme ~ Loop (seamless) | Cleyton Kauffman | https://opengameart.org/content/epic-main-menu-theme-loop | CC0 | WAV 6.0 MB (no OGG exists) | 0:34 | 0.41 MB |
| 2 | City gameplay | Urban Theme **(in repo)** | MintoDog | https://opengameart.org/content/urban-theme | CC0 | OGG 2.9 MB now (268 kbps) | 1:27 | 1.04 MB (0.70 mono) |
| 3 | Matchday / Away tension | Espionage **(in repo)** | brandon75689 / HaelDB | https://opengameart.org/content/espionage | CC0 elected (OGA-BY 3.0 also offered) | OGG 1.4 MB now (150 kbps) | 1:16 | 0.91 MB (0.61 mono) |
| 4 | Police mode | Suspicious Loop | Hazmat Harry | https://opengameart.org/content/suspicious-loop | CC0 | OGG 1.17 MB (+ `sus_corner_loop.mp3` 1.0 MB) | 0:59 | 0.71 MB |
| 5 | Victory sting (3.8 s) | Win Jingle | Fupi | https://opengameart.org/content/win-jingle | CC0 | OGG 36 KB | 0:04 | 0.04 MB |
| 5b | Defeat sting | Kenney jingles already in repo: `jingles_STEEL00/01/14.ogg` (85 Short Music Jingles, CC0) | Kenney | https://opengameart.org/content/85-short-music-jingles | CC0 | OGG 15-21 KB each (in project) | 1-3 s | 0 (already shipped) |

Total added to the build: about 3.1 MB with all stereo (about 2.5 MB if #2 and #3 go mono). The build **now** carries 4.35 MB of music (Urban 2.92 + Espionage 1.43) plus unused legacy `Resources/Audio/menu_music.wav` and `gameplay_music.wav` (1.6 MB; referenced only by one editor check in `EnhancementChecks.cs` line 82, remove both together). So the net effect is **about 3-4.5 MB smaller than today**.
Option with zero downloads: use Urban Theme for menu and city and drop #1 (saves another 0.41 MB). Fallback police tracks if #4 is not liked (listen first): Stealth Music https://opengameart.org/content/stealth-music (MP3 6 MB: too big, only if re-encoded), j06 Cryptic Tensity https://opengameart.org/content/j06-cryptic-tensity (OGG 1 MB, CC0).
Defeat: no good CC0 defeat sting found on OGA (the only one is a 68 s fantasy "defeat theme"); use a Kenney jingle (audition the three in the Project window) or a short Pixabay sting if the developer prefers (not researched).
Rejected earlier (weight or licence): Epic Boss Battle 21 MB WAV, Determined Pursuit 18.6 MB WAV, Space Ranger 12 MB WAV, EmptyCity, Battle March (CC-BY), Spy Loop (CC-BY original).

## 3. Where each plays (`MusicDirector`)
- Menu / Dashboard / loading: #1. Gameplay or `NewCity*` scene: City -> #2; `StadiumMatchdayActivity.IsMatchdayActive` -> Matchday #3 (also Away: map the A4 area to Matchday state when wired); `PoliceMode.Active` -> Police #4; win/loss -> `MusicDirector.Result(bool)` plays the sting #5/#5b and holds the Result state 8 s (falls back to City track while no Result tracks exist).
- Crossfade 2.5 s (SmoothStep) between the two music sources; one track per state = loop. **One AudioSource pair total**: a sting plays on the idle source of the pair (no third source, no extra decoder).
- Ducking: music to 40 % in ~80 ms for alerts/arrests/rewards (`MusicDirector.Duck(.9f)`), back over 0.8 s; under a sting 20 %.
- Volume: `baseGain` 0.55 x player's music slider (persisted `HM.Audio.Music`, mute `HM.Audio.MusicMute`) x master (AudioListener). Replaces the fixed 0.2 gain; per-track trim in the profile.
- Import (automatic, `MusicImportRules`, files in `Assets/Resources/Audio/Music/`): Vorbis quality 0.4 (~96-112 kbps), **Streaming**, preload off, load in background; name ending `_mono` forces mono; names containing `sting` use Compressed In Memory. The two repo tracks move/copy into that folder (and are re-encoded from 268/150 kbps).

## 4. Implementation (written, compiled offline, not run in Unity)
Scratchpad `...\scratchpad\perf\music\Assets\Scripts\`: `Presentation\MusicDirector.cs` (`MusicState`, `MusicProfile`, `MusicDirector`) and `Editor\Presentation\MusicImportRules.cs`. csc against the 6000.7.1f1 rsp: **0 errors** for both assemblies. Integration (after the developer picks tracks):
1. Copy both files; create `Assets/Resources/Presentation/MusicProfile.asset` (Create > Hooligan > Music profile), tracks per state, stingers.
2. `GameFeedback.SelectMusic()`: first line `if (HooliganManager.Audio.MusicDirector.Handles) return;` (old behaviour remains the fallback).
3. `GameFeedback.Emit`, for Warning/Arrest/Reward/TaskFailed/TaskComplete: `HooliganManager.Audio.MusicDirector.Duck(.9f);`.
4. Result screens: `HooliganManager.Audio.MusicDirector.Result(victory)`.
5. Check: menu -> Home -> A2 -> Police A1 -> result; volume persists after restart; build size report shows music under 4 MB; add used tracks to `GameFeedback.AudioCredits`, `CREDITS-Presentation-Audio.txt`, `Asset_Sources.md`.

## 5. Download list (only after the developer has listened and picked)
Only #1 (WAV 6 MB, converted to ~0.4 MB OGG on import), #4 (OGG 1.2 MB) and #5 (OGG 36 KB). #2, #3, #5b are already in the project.
