# M2 reference presentation implementation - 21 November 2026

## Follow-up to the actual gameplay screenshot

The owner rejected the first layout. The picture shows clipped squad controls,
an over-detailed map, missing portrait, solid routes and incorrect command camera
behaviour. These are not accepted as a reference match.

Follow-up source adds a dedicated named squad card/health bar and generated
captain portrait at Resources/M2Presentation/SquadCaptain.png. Built-in image_gen
prompt: realistic fictional adult British football captain,35, dark cap/beard,
olive jacket, painted tactical roster portrait, charcoal backdrop, no text/UI,
square composition readable at80pixels. This is portrait artwork, not a new3D
character model. Existing street character models/animations are retained.

Minimap now uses a dark schematic ground layer built from actual road renderer
bounds, live crew/territory markers, local fixed zoom plus +/- buttons and
tap-to-focus without issuing an order. It no longer renders the entire detailed
city into the corner. Street bounds are an approximation, not authored per-lane
polygons; native projection/readability remains to verify.

Squad routes use a repeating dashed material and a destination pin. Selection
rings use40vertices instead of a four-corner diamond. Objective state uses drawn
green ticks and news uses channel-specific shield/cross/train/check symbols.
Ownership washes include low vertical sides fading to transparent. These do not
add collision or hide streets.

Camera input no longer blocks mouse zoom/right-drag solely because an RTS target
mode is active. Patrol targeting allows camera panning; drawn Guard/box selection
keeps exclusive left-drag ownership. The direct Guard button arms a tapped post,
avoiding an accidental drawn-area mode. Gameplay entry adopts48-degree pitch,
45-degree yaw and42height; visual framing needs comparison in the real city.

The standalone runtime/editor assemblies pass with zero errors and31 existing
runtime warnings. A new disposable native reference-layout-check uses injected
mouse wheel/right-drag and captures the real HUD; its result must be read from
Artifacts/Recovery/reference-layout-check.txt. Until completed and inspected,
neither camera input verification nor visual parity is claimed.

Owner approved implementation of the reset proposal. Playable Police remains M3.
Latest overrides: fixed non-expandable lower-right map; objectives/news upper-left;
selected group lower-left; direct commands bottom-centre; separate role and
Hooligan Home/Away panels. Old expandable-map assertions are now historical.

Implemented source: ReferenceM2Presentation, SimpleShellLayout, LandscapeUI,
CityNewsFeed and LiveMiniMap. New mode roles show Police unavailable for M3;
Away uses the existing earned gate. Actual selection and command APIs remain the
backend. Objective ticks reflect campaign state. The compact camera projection
remains live; no generated image substitutes for the tactical map.

ReferenceTerritoryWash adds feathered transparent ownership colour without
collision. RtsBuildingVisibility now also hides eligible building renderers when
they intersect the line of sight to an on-screen selected member, restoring them
afterwards. This extends existing camera-body passage visibility; road/rail
eligibility rules remain intact. Visual scale/occlusion needs native review.

Generated asset: Assets/Resources/M2Presentation/MainMenuBackground.png, built-in
image_gen, using the supplied closer tactical UI image as style reference. Prompt:
"16:9 landscape main-menu background illustration only, no text/UI/labels; polished
low-poly British football city, isometric aerial view about45degrees; headquarters,
warm brick pub, stadium, train, green crew, trees, parked police; muted natural
greens/warm bricks, navy vignette; menu background, never baked gameplay/minimap."
The original generated PNG is preserved in Codex generated_images. SimpleShellLayout
loads the project copy for the title background. Text/buttons remain actual UI.

Verification: runtime/editor standalone compilation passed zero errors with31
existing runtime warnings before the final camera change; rerun compiler after
that change. A disposable native RedesignPlaytest was requested but retained a
RUNNING report without completed assertions during this pass. It is NOT a pass.
Previous report preserved as redesign-before-reference-layout.txt. Unity MCP was
unreachable at localhost8080; project-local bridge handled refresh. A stop request
was issued to end the incomplete fixture and restore its saved override.

Remaining: native screenshots and target-aspect layout corrections; complete
reference main-menu skin/selection artwork; proper minimap content simplification
and quality checks; viewport-safe anchors beyond the authored1600x900 positions;
retarget tutorial bounds/text to the new hierarchy; simplify business/monetization
entry points and progression safely; verify combat, travel, police lifecycle,
Home/Matchday/Away saves and ordinary end-to-end play on devices. Existing Matchday
backend is retained, not newly certified. No pixel-perfect match,100% functional
M2, release APK, phone performance or store readiness is claimed by this pass.
