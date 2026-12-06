# Supplied character installation and police intervention

26 November 2026. This records implementation and verification, not client
acceptance or a claim of physical Android performance.

## Character assets

`NewCharacterPipeline.Build()` imports the supplied models and motions, generates
mobile mesh variants, standalone Avatars, materials and the shared controller,
and activates the role registries. `Activate()` repairs legacy registry entries
without rebuilding the meshes. Saved portrait indices and original source files
remain intact. Crew appearance selection is deterministic by name; new role
registries also serve rivals, pedestrians, police and recruitment previews.

The original Mixamo bone postprocessor must not rename the supplied humanoids
after Unity generates their Avatars. Their bone namespaces are valid; Mecanim
retargets across them. If rebuilding, run the deformation checks rather than
accepting `avatar.isValid` alone. The earlier import produced T-poses on three
models despite reporting valid Avatars. The corrected native run exercises idle,
walk, run, seven strikes, hits, falls and gestures on all seven rigs.

`NewCharacterKitBuilder.Build()` reads the existing UVs and bone influence to
generate clothing masks. `FactionCharacter.shader` applies the firm colour only
inside those masks; it preserves face and skin textures. `CrewKit.HomeColor` is
green and `PoliceColor` is blue; `RivalColor` reserves those identities and avoids
duplicate nearby palette colours. Runtime tint uses MaterialPropertyBlock.

`NewCharacterCrowdBuilder.Build()` replaces all 160 existing spectator pose
assets using the new local models. These are instanced poses without hundreds
of individual Animators/NavMeshAgents. Interactive actors retain real skinning,
reduced near/far mesh variants and camera visibility culling. Simulation remains
active independently of visual culling. Contact timers do not require animation
events to run offscreen.

Crowd rendering uses `Hooligan/Supplied Instanced Supporter`. The clothing mask
is stored in UV0; vertex alpha is reserved for authored cutout transparency.
Opaque materials keep opaque geometry. Mesh replacement clears and uploads GPU
buffers, since copying serialized mesh data alone can leave a stale editor
preview. `new-crowd-preview` refreshes those buffers and writes a green/red kit
contact sheet without rebuilding the rigs. Interactive characters keep their
textured material masks and full animation controller.

## Police stop behaviour

`PoliceIntervention` represents a local 32-metre ceasefire. It cancels pending
strikes and targeting on entry and gates both attack and damage paths. Incoming
rivals stop inside the area and cannot hit a protected member from outside it.
The stopped group waits; unrelated city activity continues. Guards/patrols retain
their duty and can resume after release. No rival is deleted or visually hidden
to simulate the ceasefire.

Heat-response police gather the nearby crew around the confronted member. Fight
and Pay open automatically on a priority WorldChoiceBar. An unaffordable payment
keeps the options open. Choosing Fight permits only the affected crew and actual
response detail to exchange damage. Rivals remain excluded. After payment,
protection continues while the departing vehicle or remaining officers are on
site. The van returns to the patrol collection instead of disappearing.

Ordinary Gameplay patrol officers use `RequestPatrolStop` instead of the old
direct-attack scan. Only a nearby fighting crew member can trigger that request;
a fight in another district cannot turn a nearby innocent into a target. If the
officer is already on scene, the world decision opens immediately while a real
backup van approaches. Payment parks that van before officers begin boarding.
A patrol stop ends with its involved group; it does not inherit the max-heat
response's continuing search for other crew around the city.

Matchday pursuit uses the same ceasefire. At contact the player chooses Cooperate
or Pay £100. Cooperation applies the existing custody period; payment releases
the member and reduces heat. The officer's continued presence maintains the
local ceasefire. Multiple officers do not open duplicate stops on the same held
crew. These are NPC police systems in M2, not playable M3 Police management.

## Reproducing checks

Use the existing project-local editor bridge, in Edit Mode:

- `replace-character-assets`: regenerate role assets and activate registries.
- `activate-new-characters`: update every legacy registry to the new prefabs.
- `character-faction-materials`: rebuild clothing masks/materials.
- `replace-crowd-assets`: rebuild spectator poses.
- `new-character-checks`: rig deformation, material colour, spawn and navigation.
- `police-intervention-checks`: group/single-member and Matchday police regression.
- `rts-controls-playtest`: broader selection, orders, combat and city regression.
- `compact-build-android`: build and measure the compact Android APK.

Automated play checks use an isolated JSON save and restore their save override,
installation preference and simulation clock. Do not run editor asset mutations
or refresh scripts during a play check. Compilation/domain reload interrupts its
coroutine and invalidates the observation. Read completed RESULT lines, not a
bridge acknowledgement, to determine whether a suite passed.

The original broader RTS fixture still asserted seven superseded requirements:
legacy statistics placement, attack guidance in a hidden old label, Dwarf Walk,
a Matchday board, same-frame pointer availability, touch-only building hiding
and an expanded minimap. The current fixture checks the approved reference HUD,
command guidance, supplied walk, automatic Matchday, consumed-pointer frame,
building visibility and fixed minimap instead. Its initial report is preserved
in `Artifacts/Recovery/rts-controls-before-current-scope-checks.txt`.

Device profiling, full natural campaign balance and store validation remain
separate tasks. APK size is reported from the built file, not inferred from asset
import sizes.
