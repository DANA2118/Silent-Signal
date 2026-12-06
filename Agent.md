# Silent Signal — Main Story and Gameplay Script

## Story at a glance

A storm wrecks the survivor’s boat on an unfamiliar island. The abandoned Station Seven once sent research reports to the mainland. The survivor follows the scientists’ survey clues through a tunnel, climbs to their communications hub, restores its radio, and calls for rescue.

**Playable now:** The wreck, field crate, three survey clues, entrance deduction, bridge doorway, and walk through the tunnel. The current game ends at the inland landing overlooking the tunnel roof.

**Planned:** The climb to the top of the island, power puzzle, communications repair, distress call, and rescue. The tunnel leads out onto island terrain. The communications hub belongs at the summit, in a later section of the story.

## 1. Shipwreck Beach

The survivor wakes beside his stranded boat. He has no idea where he is or whether anyone knows he is missing. The first objective points him to the **field crate** near the wreck.

Inside the crate are a scientist’s note and the first island survey. The note explains that Station Seven was an isolated research station where scientists studied the island’s soil and plants. They used a radio and ridge antenna to send their findings to the mainland.

> SCIENTIST’S NOTE: “Station Seven was our only link to the mainland. The radio and antenna are at the top of the island. I marked three ways in. Check the other survey records before you choose a door.”

> SURVIVOR: “If I can get that radio working, someone might hear me.”

The player aims at the crate and presses **E** to search it. The note and survey open in the notebook. **M** reopens the notebook throughout the story.

## 2. The Three Survey Clues

The player explores three separate locations for records that together explain how to get inland.

| Record | Location | What it reveals |
|---|---|---|
| Island survey | Field crate beside the wreck | Shows the Ridge, Pump, and Spillway entrances. None is verified yet. |
| Damage report | Survey post west of the wreck | A landslide washed away the trail to the Ridge Door. |
| Pump log | Box along the pump service path, farther inland | The service tunnel behind the Pump Door flooded and is impassable. |

Use **E** to take the report and log. After getting the first survey, the player can collect the remaining two records in either order. Trail markers give a direction. The player still has to move through the terrain and look for the records.

Once all three records are in the notebook, the player chooses an entrance. A wrong choice points back to the relevant record and allows another try. The **Spillway** is the only usable route. The Ridge and Pump doors are map clues, so players can rule them out without walking to them.

## 3. The Bridge Tunnel

Verifying the Spillway gives the player a new landmark: **the red doorway at the end of the bridge-like path**. Press **E** at the doorway, then walk through the actual tunnel using `Assets/Project/Scenes/tunnel.glb` by pierre391 (CC BY 4.0).

The tunnel ends on higher ground inside the island. From the landing, the player can look back over the tunnel roof. Ahead, the ridge antenna gives them a destination. This landing is the handoff from the currently playable opening to the next section.

## 4. Climb to Station Seven

**Planned.** The survivor follows an old service trail uphill. Use the antenna silhouette, maintenance signs, and changes in the terrain to help players stay oriented. Include a sheltered route around the roughest part of the slope. If a hazard or shortcut is added here, give the player a way to spot it before committing and a route around it.

At the summit, the player finds the communications hub beside the antenna. A maintenance card explains that the main supply failed. The backup supply can run the hub and antenna together once nonessential equipment is switched off.

> SURVIVOR: “The antenna’s still here. Let’s see if it has power.”

## 5. Restore Power to the Hub and Antenna

**Planned.** The player reads a simple power diagram in the hub. A panel has three labeled switches: **Work Lights**, **Communications Hub**, and **Antenna**. Work Lights start on. The backup supply can support two circuits at once.

The player switches **Work Lights off**, then switches **Communications Hub on** and **Antenna on**. Emergency marker lights stay on so the room remains navigable. Two indicator lamps show whether the hub and antenna are powered. If an extra circuit would overload the supply, the panel identifies the problem and lets the player retry. The radio can’t transmit with either required circuit off.

## 6. Repair the Communications Link

**Planned.** With both circuits powered, the radio display lights up but reports **No antenna link**. A short cable lies loose on the repair table. The player picks it up with **E** and plugs it into the matching marked port on the table. The maintenance diagram and port symbols provide the clue.

The wrong port gives an on-screen hint and leaves the cable recoverable. The correct connection changes the radio status to **Ready**. The player reads the channel log and selects the fictional **Rescue Watch** channel. Other channels may carry weather or station noise, but the player can retune and try again.

## 7. Call the Mainland and Reach Rescue

**Planned.** The survivor transmits the distress call. A rescue operator answers and asks where a boat can land. The player finds the **wreck cove’s grid reference** in the island notebook and sends it. Use the same grid reference on the map and in the radio prompt.

> SURVIVOR: “Mayday. This is Station Seven. My boat wrecked, and I’m stranded on the island. Can anyone hear me?”
>
> RESCUE WATCH: “Station Seven, we hear you. Give us a landing point.”
>
> SURVIVOR: “There’s a cove beside the wreck. I’m sending the survey reference now.”
>
> RESCUE WATCH: “Received. Head back to the cove and light the signal lamp. We’ll look for you there.”

The player follows the marked return route to the cove and lights the signal lamp. An answering light offshore confirms that the boat has found them. The ending triggers when the player reaches the landing and meets the rescue crew.

## Guidance for future changes

- Keep **Start** on the first-person shipwreck story. The older chapter scenes are available in the editor for development.
- Keep the island survey tied to the actual Unity terrain. Update its map pins when playable landmarks move.
- Keep the red bridge doorway, imported tunnel, and inland landing as the route to the summit.
- Entering the tunnel, collecting a clue, or reaching the summit should continue the story. The ending belongs at the rescue landing.
