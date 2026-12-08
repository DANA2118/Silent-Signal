# Silent Signal — Main Story and Gameplay Script

## Story at a glance

A storm wrecks the survivor’s boat on an unfamiliar island. The abandoned Station Seven once sent research reports to the mainland. The survivor follows the scientists’ survey clues through a tunnel, climbs to their communications hub, restores its radio, and calls for rescue.

**Playable now:** The whole story, from the wreck to the rescue. The scripts in `Scripts/Story` build sections 4–7 at runtime.

**Planned:** The climb to the top of the island, power puzzle, communications repair, distress call, and rescue. The tunnel leads out onto island terrain. The communications hub belongs at the summit, in a later section of the story.

## 1. Shipwreck Beach

The survivor wakes on the sand of the south-east beach, beside his stranded boat at the edge of the shallows. He has no idea where he is or whether anyone knows he is missing. The first objective points him to the **field crate** near the wreck.

Inside the crate are a scientist’s note and the first island survey. The note explains that Station Seven was an isolated research station where scientists studied the island’s soil and plants. They used a radio and ridge antenna to send their findings to the mainland.

> SCIENTIST’S NOTE: “Station Seven was our only link to the mainland. The radio and antenna are at the top of the island. I marked three ways in. Check the other survey records before you choose a door.”

> SURVIVOR: “If I can get that radio working, someone might hear me.”

The player aims at the crate and presses **E** to search it. The note and survey open in the notebook. **M** reopens the notebook throughout the story.

## 2. The Three Survey Clues

The player explores three separate locations for records that together explain how to get inland.

| Record | Location | What it reveals |
|---|---|---|
| Island survey | Field crate beside the wreck | Shows the Ridge, Pump, and Spillway entrances. None is verified yet. |
| Damage report | Survey cairn north-east up the beach from the wreck | A landslide washed away the trail to the Ridge Door. |
| Pump log | Box along the pump service path, farther inland | The service tunnel behind the Pump Door flooded and is impassable. |

Use **E** to take the report and log. After getting the first survey, the player can collect the remaining two records in either order. Trail markers give a direction. The player still has to move through the terrain and look for the records.

Once all three records are in the notebook, the player chooses an entrance. A wrong choice points back to the relevant record and allows another try. The **Spillway** is the only usable route. The Ridge and Pump doors are map clues, so players can rule them out without walking to them.

## 3. The Bridge Tunnel

Verifying the Spillway gives the player a new landmark: **the red doorway at the end of the bridge-like path**. Press **E** at the doorway, then walk through the actual tunnel using `Assets/Project/Scenes/tunnel.glb` by pierre391 (CC BY 4.0).

The tunnel climbs under the hill into the stone house's cellar. The player steps out of its east-wall door onto the yard, at ground level. Ahead, the ridge antenna gives them a destination. A few seconds after arriving, the objective becomes the climb.

## 4. Climb to Station Seven

The survivor follows an **old armoured power cable**, half buried and exposed where rain has washed the soil, up from the landing to the summit. Sunken concrete cable markers and a few stone cairns mark the turns, and the antenna stays in view. The mast creaks and its guy wires whistle louder as the player climbs. The hazard is a patch of **loose scree** on the steep shoulder beside the route. It is visible from the path. Stepping onto it slides the player back with a rattle of stones and the thought "Stay on the firm ground by the cable".

At the summit meadow, the player finds the fenced radio tower (the environment's tower model, moved there at runtime onto a level concrete pad) with the communications hub just outside its fence: a weathered concrete hut with a storm-torn corrugated roof and its door hanging open. A maintenance card explains that the main supply failed. The backup supply can run the hub and antenna together once nonessential equipment is switched off.

> SURVIVOR: “The antenna’s still here. Let’s see if it has power.”

## 5. Restore Power to the Hub and Antenna

The player reads a power diagram pinned beside the panel. Reading the card, the diagram and the channel log adds each to a **Station Seven** tab in the notebook. The panel has three stamped lever switches: **Work Lights**, **Communications Hub**, and **Antenna**. Work Lights start on. The backup supply can support two circuits at once.

The player switches **Work Lights off**, then switches **Communications Hub on** and **Antenna on**. Emergency marker lights stay on so the room remains navigable. Two indicator lamps show whether the hub and antenna are powered. If a third circuit is thrown, the breaker buzzes and sparks, the OVERLOAD lamp flashes, and the lever drops back. The radio can’t transmit with either required circuit off.

## 6. Repair the Communications Link

With both circuits powered, the radio display lights up but reports **No antenna link**. A short cable lies loose on the repair table. The player picks it up with **E** and plugs it into one of three sockets on the patch plate above the bench, stamped with a triangle, a ground symbol and a wave. The diagram names the triangle as the antenna feed.

The wrong port gives an on-screen hint and leaves the cable recoverable. The correct connection changes the radio status to **Ready**. The player reads the channel log and turns the tuning dial to the fictional **Rescue Watch** channel, CH 16. Other channels may carry weather or station noise, but the player can retune and try again.

## 7. Call the Mainland and Reach Rescue

The survivor transmits on the handset. A rescue operator answers and asks where a boat can land. The notebook map carries a survey grid (columns A–H west to east, rows 1–8 north to south). The player reads the wreck cove's square from it and sends it with a letter/number picker. `IslandSurveyNotebook.GridReference` computes both, so they always match. A wrong square gets: “Say again, Station Seven. That reference puts you in open water.”

> SURVIVOR: “Mayday. This is Station Seven. My boat wrecked, and I’m stranded on the island. Can anyone hear me?”
>
> RESCUE WATCH: “Station Seven, we hear you. Give us a landing point.”
>
> SURVIVOR: “There’s a cove beside the wreck. I’m sending the survey reference now.”
>
> RESCUE WATCH: “Received. Head back to the cove and light the signal beacon. We’ll look for you there.”

The player takes the hub's **storm lantern** and follows the cairns down the return route as dusk falls. A **driftwood beacon** has stood on the cove since the start of the game, and the survivor remarks on it early on. The lantern lights it: flames, embers, a smoke column. Far out, a searchlight flashes three times and a horn sounds. A coastguard rescue boat runs in to the cove. The ending triggers when the player reaches the water's edge: the crew's line, the "RESCUE CREW ARRIVED" screen, then the main menu.

New voice lines 11–34 are text-only in `VoiceLines.asset` and listed in `VoiceScript.md`, ready to record.

## Guidance for future changes

- Keep **Start** on the first-person shipwreck story. The older chapter scenes are available in the editor for development.
- Keep the island survey tied to the actual Unity terrain. Update its map pins when playable landmarks move.
- Keep the red bridge doorway, imported tunnel, and inland landing as the route to the summit.
- Entering the tunnel, collecting a clue, or reaching the summit should continue the story. The ending belongs at the rescue landing.
