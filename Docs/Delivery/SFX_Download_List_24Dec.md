# SFX download list (24 Dec, ui-juice-lane)

The SFX pass 2 (commit with `Wp15SfxEvents`) uses only clips already in the project. Four sounds have no clip, so they are
synthesized in code (`Wp15SfxSynth`): siren whoop, radio chirp, whistle, glass. Several more are borrowed from the nearest
clip (footsteps for scuffles, metalLatch for the van door and bins, stadium_cheer for chants). Real clips would sound better.

Rules for every file: CC0 or royalty-free with commercial use, mono, 44.1 or 48 kHz, OGG or WAV, trimmed with no silence at
the start, under 3 s unless noted. Drop them in `Assets/Resources/Audio/Sfx/` and point the hook in `Wp15Sfx.Clips` at the file
(`"Sfx/<name>"`). One code line per clip.

| # | Hook | Wanted clip | Now uses | Priority |
|---|---|---|---|---|
| 1 | `siren` | UK police siren "whoop" / yelp burst, 0.8-1.5 s (2-3 variants) | synthesized sweep | high |
| 2 | `radio` | police radio squelch + chirp (key-up / key-down), 0.3-0.6 s (3 variants) | synthesized beeps + noise | high |
| 3 | `whistle` | referee / police pea whistle, short + long blast, 0.5-1 s | synthesized tone | high |
| 4 | `cuff` | handcuffs ratchet click, 0.3-0.6 s (2 variants) | metalClick pitched up | high |
| 5 | `van.door` | van sliding door slam / rear door shut, 0.5-1 s | metalLatch pitched down + chop | medium |
| 6 | `chant` / `chant.burst` | English football terrace chant, short burst 2-4 s, no words a brand owns (3-4 variants: clapping chant, "oi oi", generic sing-song) | stadium_cheer slices | high |
| 7 | `roar` | stadium crowd roar swell (goal / kick-off), 3-5 s | stadium_cheer slice with fade-in | high |
| 8 | `scuffle.a/b` | crowd scuffle / shoving loop, feet on pavement, clothing, grunts, 4-8 s seamless loop | footstep00/01 pitched down | medium |
| 9 | `scuffle.hit` | body thud / punch on clothing (4 variants) | impact pitched down | medium |
| 10 | `glass` | glass bottle smash on pavement, 0.5-1 s (3 variants) | synthesized | medium |
| 11 | `bin` / `bin.thud` | wheelie bin / metal bin knocked over, 0.5-1.5 s (2 variants) | chop + metalLatch | medium |
| 12 | (new) | men shouting / war cry, short (3-4 variants) for ATTACK | impact | low |
| 13 | (new) | police van engine pull-away + tyre, 1-2 s | none | low |
| 14 | (new) | thrown bottle whoosh, 0.3 s | none | low |

Import settings for new SFX (android-lane owns the import rules): short clips Decompress On Load, Vorbis q 0.6-0.7, mono;
anything over 3 s Compressed In Memory.
