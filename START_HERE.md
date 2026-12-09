# THE SILENT SIGNAL - START HERE

## How to play / test (everyone, always the same)
1. Pull `main`, open in Unity 6000.6.4f1.
2. Menu: **Silent Signal > Project > Open Game For Editing**.
3. Press Play. (Default Play mode starts from the Main Menu.)
   Controls: WASD, Shift run, Space jump, E interact, M notebook.

## The ONLY scenes that matter
| Scene | What it is |
|---|---|
| Scenes/Menus/MainMenu | Title screen. START loads IslandSurvival |
| Scenes/Chapters/IslandSurvival | The game: player + IslandSurvivalEpisode (story logic) |
| Scenes/Chapters/Ch01_Env | The island (loaded automatically). DO NOT move/rebuild it: story uses fixed coordinates |
| Scenes/_Legacy/* | Old chapter-layer work. Ignore. |

## Code map
| Script | Job |
|---|---|
| IslandSurvivalEpisode | Story flow: crate -> clues -> notebook -> spillway -> tunnel |
| IslandSurveyNotebook | The notebook / map UI (M) |
| IslandTunnelRoute, IslandSpillwayEntrance | Tunnel entrance and traversal |
| FirstPersonController (+ FirstPersonBodyFix) | Player movement and first-person camera |
| GameEvents, ObjectiveManager, Inventory | Event bus, objectives, items |
| Story/StationSeven | Climb to the summit (old cable, scree, cairns), Station Seven hub, power panel, coax link, tuning |
| Story/RescueEnding | Distress call, grid-reference picker, storm lantern, dusk, driftwood beacon, rescue boat, ending |
| Story/NaturalClues | Re-dresses the survey clues as natural objects (cairns, pump pipe, outfall, log bridge) |
| Story/IslandDressing | Sparse island set dressing: tide-line wrack, whale/seal/goat bones, scrub, dead wood, cable drums |
| Story/StoryKit, StoryProps, StoryRoute, RescueBoat, StoryArt | Shared helpers: ground sampling, kit spawning, cairns/tubes/bones, A* routes, the RIB |
| Audio/SynthAudio | Procedural sound effects (levers, sparks, static, fire, diesel, horn, creaks, scree) |
| Editor: Silent Signal > Story > Link Story Art / Optimise Nature Kit | Rebuild StoryArt.asset after adding models; decimate the Poly Haven kit |

All Story scripts install at runtime when IslandSurvival loads. They make no scene edits.

## Who owns what
- Danuka: player, systems  |  Manditha: world, art, effects  |  Dhanitha: puzzles, interiors, audio

## Rules
- Never edit the same scene at once. Tell the team before touching IslandSurvival or Ch01_Env.
- Move/rename files only inside Unity (keeps links).

## Credits
tunnel.glb by pierre391 (CC BY 4.0). Add every third-party asset to Credits.md.
