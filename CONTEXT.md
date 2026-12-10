# Silent Signal: handoff for a new AI chat

## Instructions for the AI
- Read this file first. Open ONLY the scripts related to the task (save tokens; ~22k lines total).
- There is no Unity access: give code changes and exact editor steps; I test in Unity.
- Keep replies concise.

## Project
- Unity 6000.6.4f1, first-person survival story (shipwreck -> Station Seven -> radio rescue).
- Scenes: Menus/MainMenu, Chapters/IslandSurvival (game), Chapters/Ch01_Env (island). _Legacy: ignore.
- Test: Silent Signal > Project > Open Game For Editing > Play.
- Team: Danuka (player, systems), Manditha = me (world, art, effects), Dhanitha (puzzles, interiors, audio).

## Rules
- Do not move/rebuild Ch01_Env (story uses fixed coordinates).
- Story content is built at runtime by Scripts/Story; no scene edits.
- Move/rename files only inside Unity. Tell the team before touching scenes.
- Add third-party assets to Credits.md.

## Code map (Assets/Project/Scripts)
| Area | Files |
|---|---|
| Story flow, notebook | Core/IslandSurvivalEpisode, IslandSurveyNotebook, ObjectiveManager, GameCore |
| Crate, door, tunnel | Core/FieldCrate, Pickup, IslandSpillwayEntrance, IslandTunnelRoute; Story/Grotto, CaveBats |
| Hands and body | Player/Interactor, HandsInteraction, PlayerHands, ArmRig, ArmTwist, HandGrip, PlayerCrouch, PlayerMantle |
| Movement, health | Player/FirstPersonController, FirstPersonBodyFix, PlayerSneak, PlayerHealth, FallDamage, InjuryFeedback |
| Climb, hub, mast | Story/StationSeven, StationSite, TowerClimb, MissingTeam |
| Ending, survival | Story/RescueEnding, RescueBoat, Expedition |
| Animals | Story/Wildlife, Beasts, AnimalBody |
| World dressing | Story/IslandDressing, IslandVegetation, NaturalClues, PaperInk; World/* |
| Audio | Audio/SynthAudio, AudioManager; Player/FallAudio, PlayerFootsteps, VoiceLines |
| Editor tools | Editor/* |

## Script execution order (matters for camera/hand bugs)
WakeUpLookAround 900 -> PlayerCrouch 950 -> FirstPersonBodyFix 1000 -> mantle hands 1100 ->
PlayerHands 1150 -> InjuryFeedback 1200 -> FallAudio 1210 -> ArmTwist 2000 -> Grotto 5000

## State (10 Dec 2026)
- Agent.md says the whole story is playable (its "Planned" paragraph looks out of date). Not re-tested.
- Docs/HandSpecs.md = target hand behaviour. Docs/InteractionInventory.md is an 8 Dec audit and partly
  outdated: crouch/kneel, authored grips, the crate and the bridge door now have code. Check code first.

## Current task (update before each new chat)
- Bug / feature:
- Steps, expected, actual:
- Red Console errors:
- Done last chat:
