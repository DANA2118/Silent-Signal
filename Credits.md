# Silent Signal — Credits and Acknowledgements

This is the project's canonical credit record. It consolidates the previous root `Credits.md` and `Docs/Credits.md`. The latter now points here. Attribution is based on the project credit notes, local licence files, package metadata, and the assets currently present in the repository. Items whose origin or licence is not recorded are listed separately and must be verified before external distribution.

## 1. Project team and contributors

| Contributor | Contribution evidenced in project history and handoff notes |
|---|---|
| Danuka Dimal Thakshala | Player rig and first-person systems; project and asset-pipeline setup; player integration; voice-over integration. Examples: [reusable PlayerRig](https://github.com/DANA2118/Silent-Signal/commit/65c8b63), [Chapter 1 player integration](https://github.com/DANA2118/Silent-Signal/commit/0c7e0ea), [voice-over integration](https://github.com/DANA2118/Silent-Signal/commit/5246459). |
| Manditha Madushanka Athukorala | Island environment, world art and effects; runtime island-story chain, hands-on interactions and terrain levelling; wildlife and story-flow work. Examples: [initial environment](https://github.com/DANA2118/Silent-Signal/commit/2fc1b99), [island story chain](https://github.com/DANA2118/Silent-Signal/commit/d8ba8c6), [game flow and wildlife](https://github.com/DANA2118/Silent-Signal/commit/5566a0b). |
| Dhanitha Kolonnage | Puzzle and interior implementation, including the tunnel connection, fuse and station interactions, opening screen, and audio-related changes. Examples: [initial MVP](https://github.com/DANA2118/Silent-Signal/commit/0a19a76), [tunnel connection](https://github.com/DANA2118/Silent-Signal/commit/b8e4130), [fuse interaction fixes](https://github.com/DANA2118/Silent-Signal/commit/717e066). |

These are areas of responsibility supported by the handoff notes and selected commits, not an exhaustive attribution of every shared change. Team-authored C# gameplay and procedural scene construction are original project work unless noted below.

## 2. 3D models and environment assets

### Verified source and licence

| Asset / project path | Creator | Source | Licence | Use in this project |
|---|---|---|---|---|
| `Assets/Project/Scenes/paper.glb` (Paper) | jacques_3D | [Sketchfab — Paper](https://sketchfab.com/3d-models/paper-c0c7eab3aa254a14913384fa43d6109e) | CC BY 4.0 | Paper/note model; a close-up note and notebook page are rendered from it. |
| `Assets/Project/Scenes/old_desk.glb` (Old Desk) | KloWorks | [Sketchfab — Old Desk](https://sketchfab.com/3d-models/old-desk-9a2901fc13894779bc7f0323086d6e23) | CC BY 4.0 | Station desk; the top drawer is separated for interaction. |
| `Assets/Project/Scenes/lowpoly_electric_panel_board.glb` (Lowpoly Electric Panel Board) | aneesh.roofoflights | [Sketchfab — Lowpoly Electric Panel Board](https://sketchfab.com/3d-models/low-poly-electric-panel-board-5075d1d8681348f0bee842e0a5a12d23) | CC BY 4.0 | Station Seven fuse board; a removable fuse holder is added in Unity. |
| `Assets/Project/Art/Models/Props/SmashedBoat_Tysfjord.glb`; `Assets/Project/Art/Models/Props/tysfiord_smashed_boat..glb` | zhenkoest / zhenko | [Sketchfab — Tysfiord, Smashed boat](https://sketchfab.com/3d-models/tysfiord-smashed-boat-81565158ac364dfda85dd51d04c58d1e) | CC BY 4.0 | Wrecked boat scan; the game copy has grass removed and is reduced for use in the beach scene. |
| Poly Haven nature and prop kit: `Assets/Project/Art/Models/Nature/PolyHaven/` — `rock_moss_set_01`, `rock_moss_set_02`, `boulder_01`, `rock_07`, `rock_09`, `stone_01`, `dead_tree_trunk`, `dead_tree_trunk_02`, `tree_stump_01`, `tree_stump_02`, `dry_branches_medium_01`, `root_cluster_01`, `shrub_02`, `shrub_03`, `shrub_04`, `shrub_sorrel_01`, `fern_02`, `nettle_plant`, `weed_plant_02`, `moss_01`, `grass_bermuda_01`, `Barrel_01`, `barrel_03`, `oil_tin`, `ammo_box`, `old_military_crate`, `metal_jerrycan`, `Lantern_01`, `utility_box_01`, `utility_box_02`, `portable_generator`, `modular_electric_cables`, `caged_hanging_light`, `security_light`, `metal_toolbox`, `rusted_spade_01`, `propane_tank`, `ocean_buoy`, `life_jacket`, `lambis_shell`, `portable_searchlight`, `modular_industrial_pipes_01`, `stone_fire_pit`, and `vintage_radio_transceiver` | Poly Haven artists | [Poly Haven models](https://polyhaven.com/models) · [licence](https://polyhaven.com/license) | CC0, as recorded in the existing project credits | Nature dressing, ground clutter, station props, and runtime story props. The imported kit is decimated for the game. |
| Sketchfab props listed below | Individual creators in the table | Individual Sketchfab source pages | CC BY 4.0 except where stated | Imported project props or models; exact active runtime use varies, and unused/test imports may remain in the project. |

| Asset path under `Assets/Project/Art/Models/Props/` | Creator | Source | Licence |
|---|---|---|---|
| `axe_stylized_psxps1.glb` | martlab | [Sketchfab](https://sketchfab.com/3d-models/axe-stylized-psxps1-4d5d9123379d4817b928d0e189154834) | CC BY 4.0 |
| `driftwood.glb` | Megaliths | [Sketchfab](https://sketchfab.com/3d-models/driftwood-8a332a2923284631a482f14cbfa8f596) | CC BY 4.0 |
| `electrical_breaker_panel_box__lp_model.glb` | Nikoleta.Zhecheva | [Sketchfab](https://sketchfab.com/3d-models/electrical-breaker-panel-box-lp-model-4b12b4e00fc14f95beb55d7016eaf28d) | CC BY 4.0 |
| `electronic_fuse.glb` | Zillious | [Sketchfab](https://sketchfab.com/3d-models/electronic-fuse-2c09b1e3e1d6475a99172ebe2f18cd51) | CC BY 4.0 |
| `fishingboat.glb` | Godot2000 | [Sketchfab](https://sketchfab.com/3d-models/fishingboat-cc4200e4018843f28ddca72adc61e887) | CC BY 4.0 |
| `hellraiser_puzzle.glb` | Canary Games | [Sketchfab](https://sketchfab.com/3d-models/hellraiser-puzzle-996fc5d6b18842ff98a24f16bef03fac) | CC BY 4.0 |
| `kelapa_ijo_green_coconut.glb` | RWA | [Sketchfab](https://sketchfab.com/3d-models/kelapa-ijo-green-coconut-30eeeda617d84e939af46ecac2c63175) | CC BY 4.0 |
| `lifebuoy.glb` | Phong Sung | [Sketchfab](https://sketchfab.com/3d-models/lifebuoy-44fc0edc2da24a90bb4aee75d9182eff) | CC BY 4.0 |
| `low_poly_coconut_game_ready.glb` | Arthur.Zim | [Sketchfab](https://sketchfab.com/3d-models/low-poly-coconut-game-ready-0213a71af3314ac0aa5dc93b93a44207) | CC BY 4.0, per existing project credits |
| `low_poly_coconut_palm_tree_3d_model_free.glb` | iGauravRajput | [Sketchfab](https://sketchfab.com/3d-models/low-poly-coconut-palm-tree-3d-model-free-ee101e6d2f154002aa72d9ae5cf75054) | CC BY 4.0 |
| `low_poly_palm_tree.glb` | eucalyp555 | [Sketchfab](https://sketchfab.com/3d-models/low-poly-palm-tree-58f448209beb43659e95ca0e1ad59ac2) | CC BY 4.0 |
| `metal_cabinet_low_poly.glb` | Berk Gedik | [Sketchfab](https://sketchfab.com/3d-models/metal-cabinet-low-poly-1053729ad9d24d71a578622251f76deb) | CC BY 4.0 |
| `military_tent.glb` | Khata | [Sketchfab](https://sketchfab.com/3d-models/military-tent-d0d6d9a9f5ab4939932dd27bbaa5ca7d) | CC BY 4.0 |
| `old_soviet_electrical_junction_box_220v.glb` | uliana | [Sketchfab](https://sketchfab.com/3d-models/old-soviet-electrical-junction-box-220v-fe37bff7b3fa45a7960b7defa30b3f3e) | CC BY 4.0 |
| `opened_coconut_101.glb` | EnviroScan1 | [Sketchfab](https://sketchfab.com/3d-models/opened-coconut-101-c12f2c2d735b4bf9a00f9af51ddb09e) | CC BY 4.0 |
| `riddle_stones_-_mystery_puzzle.glb` and `riddle_stones_-_mystery_puzzle (1).glb` | Samuel Francis Johnson (Oneironauticus) | [Sketchfab](https://sketchfab.com/3d-models/riddle-stones-mystery-puzzle-996fc5d6b18842ff98a24f16bef03fac) | CC BY 4.0 |
| `cave_on_an_alien_planet_skybox.glb` | Jungle Jim | [Sketchfab](https://sketchfab.com/3d-models/cave-on-an-alien-planet-skybox-25aebeb12d8b481190bef3e86c3c2ddf) | CC BY 4.0 |
| `rural_area_old_concrete_electric_utility_pole.glb` | Kuutti Siitonen | [Sketchfab](https://sketchfab.com/3d-models/rural-area-old-concrete-electric-utility-pole-f8b3249e56484746b193389914df9331) | CC BY 4.0 |
| `small_wreck_boat.glb` | Lionel | [Sketchfab](https://sketchfab.com/3d-models/small-wreck-boat-072d9c2e811049528c74a6bf0e4176c) | **CC BY-NC 4.0** |
| `stranded_fishing_bost_broken_woodden_boat.glb` | Metazeon | [Sketchfab](https://sketchfab.com/3d-models/stranded-fishing-bost-broken-woodden-boat-adb7c8cc35ae42f5a289a9d9e368f3aa) | CC BY 4.0 |
| `telephone_pole.glb` | miopass | [Sketchfab](https://sketchfab.com/3d-models/telephone-pole-6ebb62e07e634418a88969fbe741b1ca) | CC BY 4.0 |
| `the_final_storm_prototype_crowbar.glb` | kraymiler | [Sketchfab](https://sketchfab.com/3d-models/the-final-storm-prototype-crowbar-80708e2b35084109aa5dc93b93a44207) | CC BY 4.0 |
| `tropical_coconut_palm_3d_model_free.glb` | iGauravRajput | [Sketchfab](https://sketchfab.com/3d-models/tropical-coconut-palm-3d-model-free-26135b14b3e74b52893d9319cdfe2dba) | CC BY 4.0 |
| `tysfiord_smashed_boat..glb` | zhenkoest | [Sketchfab](https://sketchfab.com/3d-models/tysfiord-smashed-boat-81565158ac364dfda85dd51d04c58d1e) | CC BY 4.0 |
| `vintage_first_aid_kit.glb` | TheThorns | [Sketchfab](https://sketchfab.com/3d-models/vintage-first-aid-kit-e325557d18ba4bf091b2ea430f6e5ba1) | CC BY 4.0 |

The Sketchfab creator names, titles, links, and licence labels above were carried forward from `Docs/Credits.md`; where a source title or URL was incomplete there, it is explicitly marked as reported by the existing project credit rather than independently verified. CC BY 4.0 assets require creator/title/source/licence attribution and a note of modifications. The CC BY-NC 4.0 small wreck boat is non-commercial; obtain permission or replace it before any commercial release.

## 3. Textures and materials

| Asset | Creator | Source | Licence | Use |
|---|---|---|---|---|
| `concrete_wall_006`, `concrete_floor_worn_001`, `corrugated_iron_02`, `old_planks_02`, `green_metal_rust`, `metal_plate` under `Assets/Project/Art/Textures/Station/` | Poly Haven artists | [Poly Haven textures](https://polyhaven.com/textures) · [licence](https://polyhaven.com/license) | CC0, per existing project credits | Station walls/floor, roof, wood and metal materials. |
| `Assets/Project/Resources/Handlee-Regular.ttf` | Joe Prince, Vissol Ltd. | [Font package information](http://www.vissol.co.uk/mavenpro/) | SIL Open Font License 1.1; accompanying text at `Assets/Project/Resources/Handlee-OFL.txt` | Handwritten notebook and in-world paper text. |

## 4. Audio, music and sound effects

The project includes recorded voice-over, breathing, footsteps, environmental ambience, and jump/land recordings under `Assets/Project/Audio/`. The breathing, footsteps, environmental ambience, and jump/land audio were sourced from Pixabay. The voice-over was generated using Google AI Studio. `Assets/Project/Scripts/Audio/SynthAudio.cs` also synthesizes effects in code.

## 5. Fonts, UI and graphical assets

Handlee is credited above. The source/creator/licence for `Assets/Project/UI/Sprites/OpeningScreen.png` and `Assets/Project/Resources/NotebookPaper.png` is not recorded and is listed for verification below. Other runtime UI is primarily drawn by project C# (`MainMenu`, `GameHUD`, `IslandSurveyNotebook`, and story interfaces).

## 6. Unity packages, plugins and third-party libraries

Versions below are from `Packages/manifest.json`; licence statements were checked against the installed package `LICENSE.md` files where available. Package presence does not imply active gameplay use.

| Package | Version | Licence | Observed use/status |
|---|---:|---|---|
| AI Navigation (`com.unity.ai.navigation`) | 2.0.17 | Unity Companion License | Installed; no active NavMesh workflow was confirmed in the inspected Chapter 1 path. |
| Cinemachine (`com.unity.cinemachine`) | 6.6.0 | Unity Companion License | Installed; Unity MCP found one regular Camera and no Cinemachine camera in the loaded Chapter 1 scenes. |
| Unity glTFast (`com.unity.cloud.gltfast`) | 6.21.0 | Apache License 2.0 | Installed for Unity glTF support. |
| Unity Version Control (`com.unity.collab-proxy`) | 2.13.6 | Unity Package Distribution License | Editor package installed; the project uses Git for its recorded history. |
| Rider Editor (`com.unity.ide.rider`) | 3.0.38 | MIT | Editor integration package. |
| Visual Studio Editor (`com.unity.ide.visualstudio`) | 2.0.26 | MIT | Editor integration package. |
| Input System (`com.unity.inputsystem`) | 1.20.1 | Unity Companion License | Active; player code reads `Keyboard.current` and `Mouse.current`. |
| ProBuilder (`com.unity.probuilder`) | 6.1.4 | Unity Companion License | Installed; active use in the playable Chapter 1 path was not confirmed. |
| Universal Render Pipeline (`com.unity.render-pipelines.universal`) | 17.6.0 | Unity Companion License | Active render pipeline. |
| Test Framework (`com.unity.test-framework`) | 1.8.0 | Unity Companion License | Installed; case-level results were not found. |
| Timeline (`com.unity.timeline`) | 6.6.0 | Unity Companion License | Installed; no authored Timeline asset was found in the inspected project paths. |
| uGUI (`com.unity.ugui`) | 2.6.0 | Unity Companion License | Installed; inspected gameplay HUD and notebook use immediate-mode GUI. |
| Visual Effect Graph (`com.unity.visualeffectgraph`) | 17.6.0 | Unity Companion License | Installed; inspected effects use runtime Particle Systems and custom code. |
| Visual Scripting (`com.unity.visualscripting`) | 1.9.12 | Unity Package Distribution License | Installed; no active Chapter 1 graph use was confirmed. |

Unity module dependencies are managed by Unity and are not individually enumerated here. Licence text for the listed packages is available in the installed Unity package cache or from the package documentation in `Packages/manifest.json` and `Packages/packages-lock.json`.

## 7. Development tools

- Unity Editor 6000.6.4f1 (Windows Editor observed); project and editor terms are published by [Unity](https://unity.com/legal/editor-terms-of-service).
- Git and GitHub (`DANA2118/Silent-Signal`) for source control and collaboration.
- Git LFS for binary model, image and audio files; rules are in `.gitattributes`.
- Visual Studio and Rider Unity integration packages are installed; which IDE each contributor used is not established.
- `.gitattributes` incorporates the [gitattributes Unity template](https://github.com/gitattributes/gitattributes/blob/master/Unity.gitattributes), identified in-file as MIT.
- `.gitignore` incorporates the [GitHub Unity ignore template](https://github.com/github/gitignore/blob/main/Unity.gitignore), identified in-file as CC0-1.0.

## 8. AI-assisted tools and services

- OpenAI Codex assisted with project inspection and documentation/workflow tasks in this development collaboration. It did not create or implement the entire game. [OpenAI Codex](https://openai.com/codex/).
- Unity MCP for Unity, package `com.coplaydev.unity-mcp` 10.3.0, was used to inspect loaded scenes and Unity assets. The package metadata identifies Coplay and links to its [repository](https://github.com/CoplayDev/unity-mcp) and [licence file](https://github.com/CoplayDev/unity-mcp/blob/main/LICENSE); the licence was not present in the local package cache during this audit, so confirm it from the upstream file before redistribution. The local package dependency is an editor/development tool, not a game runtime feature.
- No other AI generation service or model is identified in the project documentation or asset metadata inspected for this report.

## Attribution requires verification

The following imported-looking or media assets have no dependable author/source/licence record in the repository files inspected. They are not asserted to be third-party; provenance must be checked against the acquisition records or original source before external release. This list preserves concrete asset paths so each can be resolved.

### Models, environments and characters

- `Assets/Project/Art/Models/Animals/anaconda_-_stylized_3d_model.glb`, `chital_deer_animal_3d_model_free.glb`, `day_23_-_wild_eagle.glb`, `eurasian_robin__free_download.glb`, `giant_elephant_3d_model_free.glb`, `lunamoth_-_stylized_animated_model.glb`, `male_deer_animal_3d_model_free.glb`, `stag.glb`, `wild_boar_from_cotw_game.glb`.
- `Assets/Project/Art/Models/Buildings/radio_communications_tower.glb`.
- `Assets/Project/Art/Models/Characters/giant_elephant_3d_model_free.glb`, `hand.glb`, `Player/Survivor.fbx`.
- `Assets/Project/Art/Models/Environment/bridge.glb`, `dae_diorama_-_forest_loner.glb`, `drakes_island_in_plymouth_sound_uk.glb`, `drakes_island_in_plymouth_sound_uk_8k.glb`, `umanosehorseback_sea_cave.glb`. The duplicate cave skybox model is credited above at its Props path; confirm whether the Environment copy is the same licensed source.
- `Assets/Project/Art/Models/Equipment/map.glb`, `power_cable_vgyiea1aw_raw.glb`, `tactical_headset_-_game_ready.glb`, `vintage_radio_transceiver.glb` (the separate Equipment copy's relationship to the credited Poly Haven model is unverified).
- `Assets/Project/Art/Models/Plants/monster_plant.glb`.
- `Assets/Project/Art/Models/Props/angel.glb`, `animated_knife.glb`, `first_person_hands_rigged.glb`, `fists_2025__first_person_animations.glb`, `fps_arm_rig.glb`, `hands_animation.glb`, `hand_animation_test.glb`, `hand_animation_test (1).glb`, `hand_for_animation_lowpoly_texture.glb`, `inspection_of_hands_animation.glb`, `rigged_wooden_puppet_hand.glb`, `wooden_crate_low_poly_pbr.glb`, `Taking Item.fbx`, `Picking Up.fbx`, `Pulling lever up to down.fbx`.
- `Assets/Project/Scenes/tunnel.glb`: existing project notes name creator pierre391 and CC BY 4.0, but do not include the original source URL/title. Its attribution record is incomplete; the model is used for the inland tunnel route.
- `Assets/Project/Art/Animation/Player/`: `CrouchIdle.fbx`, `CrouchWalk.fbx`, `Fall.fbx`, `Grab.fbx`, `Idle.fbx`, `Jump.fbx`, `Land.fbx`, `LyingIdle.fbx`, `PickupGround.fbx`, `RunForward.fbx`, `WakeUp.fbx`, `Walking Backwards.fbx`, `Walking.fbx`, `WalkLeft.fbx`, `WalkRight.fbx`.

### Textures and interface art

- `Assets/Project/Art/Textures/aarfontein_dawn_2_4k.hdr`, `T_WaterNormal.png`.
- `Assets/Project/Art/Textures/Player/Ch42_1001_Diffuse.png`, `Ch42_1001_Glossiness.png`, `Ch42_1001_MetallicSmoothness.png`, `Ch42_1001_Normal.png`, `Ch42_1001_Specular.png`, `Ch42_1002_Diffuse.png`.
- `Assets/Project/Resources/NotebookPaper.png`; `Assets/Project/UI/Sprites/OpeningScreen.png`.
- `Assets/Project/Art/Textures/Station/` is credited to Poly Haven above; individual maps are the ARM, diffuse, metallic/smoothness, and normal files within the six named texture sets.

### Audio and performer attribution

Breathing, footsteps, environmental ambience, and jump/land audio were sourced from Pixabay, and the voice-over was generated using Google AI Studio. The dialogue directions in `Assets/Project/Audio/VO/Player/Chapter01/VoiceScript.md` identify the Survivor, Radio Operator, and Rescue Crew roles.

- `Assets/Project/Audio/SFX/Environment/OceanWaves.mp3`, `IslandWind.mp3`, `Seabirds.mp3`, `ForestAmbience.mp3`.
- `Assets/Project/Audio/SFX/Player/PlayerBreathing.mp3`, `PlayerJump.mp3`, `PlayerLand.mp3`, `Assets/Project/Audio/SFX/Player/Footsteps/FootstepGrass.mp3`, `FootstepRock.mp3`, `FootstepSand.mp3`.
- `Assets/Project/Audio/VO/Player/Chapter01/PlayerAwakeningDialogue.mp3`, `Player_SearchingForBoat.wav`, `Player_BoatWreckDiscovery.wav`, `Player_FieldCrateDiscovery.wav`, `Player_StationRescueHope.wav`, `Player_SurveyMarkerDiscovery.wav`, `maintenance_box_take_01_charon.wav`.
- `Assets/Project/Audio/VO/Player/Chapter01/VO_Ch01_06_TunnelAir.wav`, `VO_Ch01_07_DontWander.wav`, `VO_Ch01_09_Mayday.wav`, `VO_Ch01_10_RescueOperator.wav`, `VO_Ch01_11_ImThrough.wav`, `VO_Ch01_12_OldCable.wav`, `VO_Ch01_13_CableNotFar.wav`, `VO_Ch01_14_LooseStones.wav`, `VO_Ch01_15_AntennaHere.wav`, `VO_Ch01_16_MainSupplyDead.wav`, `VO_Ch01_17_BreakerTripped.wav`, `VO_Ch01_18_NoAntennaLink.wav`, `VO_Ch01_19_LinkUp.wav`, `VO_Ch01_20_GroundLug.wav`, `VO_Ch01_21_NotAntennaFeed.wav`, `VO_Ch01_22_NeedsPower.wav`, `VO_Ch01_23_WhichChannel.wav`, `VO_Ch01_24_RescueWatch.wav`, `VO_Ch01_25_OnlyStatic.wav`, `VO_Ch01_26_SendingReference.wav`, `VO_Ch01_27_SayAgain.wav`, `VO_Ch01_28_Received.wav`, `VO_Ch01_29_DarkSoon.wav`, `VO_Ch01_30_DriftwoodPile.wav`, `VO_Ch01_30_SignalFire_Take01.wav`, `VO_Ch01_31_AnsweringLight_Take01.wav`, `VO_Ch01_32_ALight.wav`, `VO_Ch01_33_CrewOverHere_Take01.wav`, `VO_Ch01_34_CrewSafe_Take01.wav`.
- `Assets/Project/Audio/VO/Player/Chapter01/VO_Ch01_35_PryBar_Take01.wav`, `VO_Ch01_36_Deer.wav`, `VO_Ch01_37_WaterRefreshed.wav`, `VO_Ch01_38_WildBoarAhead.wav`, `VO_Ch01_39_WetStoneDoor.wav`, `VO_Ch01_40_UndergroundRoom.wav`, `VO_Ch01_41_HatchCarvings.wav`, `VO_Ch01_42_Spillway.wav`, `VO_Ch01_43_BoarSpotted.wav`, `VO_Ch01_44_AbandonedCamp.wav`, `VO_Ch01_45_FuseInstalled.wav`, `VO_Ch01_46_NoAntennaLink_Diagram.wav`, `VO_Ch01_47_FeedPowered.wav`, `VO_Ch01_48_NeedWater.wav`, `VO_Ch01_49_SnakeEncounter.wav`, `VO_Ch01_50_ElectricalShock.wav`, `VO_Ch01_51_ArcingStopped.wav`, `VO_Ch01_52_GlowingValve.wav`, `VO_Ch01_53_GridF7.wav`, `VO_Ch01_54_SameCallThreeNights.wav`, `VO_Ch01_55_BoarPack.wav`, `VO_Ch01_56_RunToCove.wav`.

