# Hooligan Manager — UI Style Guide (24 Dec)

This guide covers the developer's request that "icons are very basic; [we] want realistic, advanced icons like modern mobile RTS/strategy games". It describes genre conventions for mobile strategy and city-builder UI. It is inspiration only: nothing is copied from any game's art or layout.

The reference look is the painted key-art of our own main menu background (warm, soft-lit, slightly stylised realism).

Short research note: the sources below are UI-kit listings and articles, not 2025 teardowns. They agree on four conventions:
- resource and command icons are object illustrations, not glyphs;
- buttons are chunky and tactile with visible depth;
- panels are framed with a material trim;
- speed of use beats decoration on small screens.

Sources:
- [Hypemasters: mobile RTS interface](https://medium.com/hypemasters/mobile-rts-interface-the-story-of-how-hypemasters-rediscovered-the-genre-dc7fbaa5b05c)
- [Unity: mobile UI best practices](https://blog.unity.com/en/games/mobile-ui-design-best-practices-part-1)
- [Construct: professional mobile game buttons](https://construct.net/en/tutorials/design-professional-looking-911)
- [RocketBrush: mobile game UI](https://rocketbrush.com/game-art/game-ui-design-mobile)
- [Game Developer: strategy UI dos and don'ts](https://www.gamedeveloper.com/design/ui-strategy-game-design-dos-and-don-ts)

## Rules

1. **Icons are objects, not glyphs.**
   - Every icon is a small 3D-rendered prop that says what it is: a scarf and a flag for Crew, a trophy for Ranks, a banknote stack for Cash, a cut gem for Gems.
   - One object (or two at most) per icon, seen at three-quarter view from slightly above.
2. **One render setup for the whole set.**
   - Lighting: soft key light from the top-left, a cool rim light from the back-right, a faint warm bounce from below.
   - Shadow: a soft drop shadow baked under the object.
   - Format: transparent background, 256 px masters, kept readable at 64 px (silhouette first, detail second).
   - Source: `Tools/Blender/ui_icons3d.py` renders the atlas into `Assets/Resources/Wp15/wp15_icons3d.png`.
3. **Real materials with a painted finish.**
   - Brushed steel, brass/gold, worn leather, woven cloth (team scarf), glass/gem, paper.
   - Saturated but not neon; slightly rough surfaces so they read like the key-art, not like plastic.
4. **Team colour language.**
   - Hooligan: deep green and gold trim.
   - Police: navy blue and silver trim.
   - Rivals and danger: red.
   - Rewards and premium: gold.
   - Disabled: desaturated steel grey.
   - Colour always has a meaning; it never appears for decoration alone.
5. **Buttons: chunky, tactile, one family** (`Wp15Button`, plus `Wp15HudSkin` for old HUD buttons).
   - A rounded rectangle with a bevelled face, an inner top highlight, and a darker base plate showing 6-8 px of depth.
   - The face sinks 4-6 px when pressed.
   - Colour by role: green for primary/confirm, blue for secondary, red for danger, gold for premium, grey for disabled.
   - The primary call-to-action (PLAY) is the biggest element on the screen and has an idle pulse.
6. **Panels: framed, dark, material.**
   - Dark blue-black glass or leather fill, a 2-4 px metal trim, an inner shadow, and corner brackets on large panels.
   - The content sits inside the frame with at least 24 units of padding.
   - No flat boxes.
7. **Typography.**
   - One heavy rounded display face for headings and buttons: Lilita One (OFL), falling back to Barlow Condensed Bold. One clean sans for body: Barlow (OFL).
   - Button and heading text is white with a dark outline and a soft drop shadow, in Title Case.
   - Never under 28 units at 1920x1080.
8. **Depth hierarchy.** Background art, then dark panels, then bright buttons, then badges and toasts. Each step up is brighter, more saturated and has a stronger shadow.
9. **Less on screen.**
   - At most 4 navigation icons, 2 currencies on the main menu, and one call-to-action per screen.
   - Information comes as a badge on the icon it belongs to, not as an extra panel.
   - News is one toast per session, not a ticker.
10. **Layout.**
    - The 1920x1080 16:9 reference with Expand scaling, everything inside the safe area, and touch targets of at least 120 units.
    - Wider phones get side margins; 4:3 gets extra height.
    - Checked by `ui-fit-audit`.

## Icon list (every id in use, rendered by ui_icons3d.py)

| id | object |
|---|---|
| crew | green-gold scarf on a fist / flag pole |
| flag | team flag on a pole |
| cart / shop | money bag on a crate |
| trophy | gold trophy cup |
| gear | steel gear |
| play | green arrow medallion |
| back, close, check, plus, menu | metal medallion with an embossed symbol |
| lock | steel padlock |
| user | crest shield |
| rep | gold star |
| heat | flame |
| bell | brass bell |
| clock | brass stopwatch |
| globe | globe |
| link | chain link |
| medkit | first-aid case |
| sound | speaker |
| vibrate | phone |
| speed | lightning bolt |
| token | brass token coin |
| ad | film clapper |
| move | boot print / arrow |
| attack | fist |
| guard | shield |
| patrol | lantern / route marker |
| retreat | white flag |
| regroup | horn |
| special | flare |
| stop | stop sign |
| arrest, cell | handcuffs |
| intervene | baton |
| separate | barrier |
| contain, block | police barrier |
| disperse | megaphone |
| support, backup | radio |
| escort | police helmet |
| van | police van |
| cur_cash | banknote stack |
| cur_gems | cut gem |
| cur_supplies | wooden crate |
| cur_intel | folder with a map |

Everything else (crests, frames, panels) stays in the `wp15_style` atlas.
