# Chapter 1 voice script

The survivor's voice must match `PlayerAwakeningDialogue.mp3` ("Where... where am I?" / "What happened to me?").
Danuka is making these lines with the same voice he used for that file.

**How to deliver:** save each line as its own file, named exactly as below (`.mp3` or `.wav`), into this folder.
Unity links each file to its line automatically, and the game plays it whenever that subtitle shows. In Unity,
check `Settings/Resources/VoiceLines` or run *Silent Signal > Audio > Link Voice Lines*.

- **The game handles:** volume and clarity, ducking the ambience under the voice, and the radio filter on line 10.
- **You record:** clean, dry takes. No music, no effects, about 0.3 s of silence at the start and end.
- **Character:** a man who has just washed up after a shipwreck. He's hurt, exhausted, cold and short of breath,
  and talking to himself, not to an audience. Keep it low and close-mic'd, like the wake-up lines.

| File | Line | Direction |
|---|---|---|
| VO_Ch01_01_BoatWashedUp | The boat... Maybe something from it washed up too. | Quiet, hoarse, still dazed. Half to himself, with a small spark of hope at the end. |
| VO_Ch01_02_MyBoat | My boat... the wheelhouse is smashed in. The radio's crushed under all of it. I can't call anyone from here. | Shocked, breath catching. Slow on "My boat...", flatter and defeated on the radio; the last sentence quiet, the realisation sinking in. |
| VO_Ch01_03_FieldCrate | This crate isn't from my boat. Sealed, like field equipment... Someone works on this island. | Puzzled, then curious. Thinking aloud; dawning hope on the last sentence. |
| VO_Ch01_04_SurveyMarker | A survey marker. There's something pinned to it in a plastic sleeve. | Focused, a little out of breath. Noticing details. |
| VO_Ch01_05_PumpBox | A maintenance box by the old pipes. Whoever ran the pumps kept records. | Thinking aloud, steady. Slightly more confident now. |
| VO_Ch01_06_TunnelAir | Cold air is coming out of that doorway. The tunnel must run under the hill. | Wary, quieter. A shiver in "Cold air". |
| VO_Ch01_07_DontWander | I shouldn't wander off yet. Whatever washed up by the boat might help me. | Tired, reminding himself. Soft, under the breath. |
| VO_Ch01_08_FindStation | If I can find the way into that station, I might be able to call for help. | Determined but weary. Hope is the point of the line. |
| VO_Ch01_09_Mayday | Mayday. This is Station Seven. My boat wrecked, and I'm stranded on the island. Can anyone hear me? | Into a radio handset: urgent and strained, words clipped by fatigue. Slightly louder. |
| VO_Ch01_10_RescueOperator | Station Seven, we hear you. Give us a landing point. | A **different** voice: a calm, professional radio operator (any gender). Clear and measured. Record it clean; the game adds the radio sound. |
| VO_Ch01_11_ImThrough | I'm through. There's the antenna, up on the hill. That's where the radio will be. | Survivor: tired, hurt, close-mic'd. Relief after the tunnel, catching breath; resolve on the last sentence. |
| VO_Ch01_12_OldCable | An old power cable, half buried. It runs uphill... toward the mast. | Survivor: tired, hurt, close-mic'd. Noticing, thinking aloud. |
| VO_Ch01_13_CableNotFar | The cable's still heading for the antenna. Not far now. | Survivor: tired, hurt, close-mic'd. Out of breath from climbing, encouraging himself. |
| VO_Ch01_14_LooseStones | Loose stones. One slip here and I'm back at the bottom. Stay on the firm ground by the cable. | Survivor: tired, hurt, close-mic'd. Startled after a slide, then careful. |
| VO_Ch01_15_AntennaHere | The antenna's still here. Let's see if it has power. | Survivor: tired, hurt, close-mic'd. Hopeful, a little wary. |
| VO_Ch01_16_MainSupplyDead | Main supply's dead. The backup can only carry two circuits... the lights will have to go. | Survivor: tired, hurt, close-mic'd. Reading a card, working it out. |
| VO_Ch01_17_BreakerTripped | The breaker tripped. Too much load. Something has to go off first. | Survivor: tired, hurt, close-mic'd. Frustrated, then thinking. |
| VO_Ch01_18_NoAntennaLink | There. The radio's warming up... 'No antenna link.' | Survivor: tired, hurt, close-mic'd. Brief hope, then reading the display flatly. |
| VO_Ch01_19_LinkUp | Power... and the link's up. | Survivor: tired, hurt, close-mic'd. Quiet satisfaction. |
| VO_Ch01_20_GroundLug | That's the ground lug. The diagram shows the antenna feed on the triangle. | Survivor: tired, hurt, close-mic'd. Wince after a spark; correcting himself. |
| VO_Ch01_21_NotTheFeed | Nothing. That's not the antenna feed. The diagram marks it with a triangle. | Survivor: tired, hurt, close-mic'd. Mild frustration. |
| VO_Ch01_22_ConnectedNeedsPower | Connected. Now it needs power. | Survivor: tired, hurt, close-mic'd. Matter-of-fact. |
| VO_Ch01_23_WhichChannel | Ready. Now which channel would anyone be listening on? | Survivor: tired, hurt, close-mic'd. Thinking aloud. |
| VO_Ch01_24_RescueWatch | Rescue Watch, channel sixteen. Somebody might be listening. | Survivor: tired, hurt, close-mic'd. Hushed hope. |
| VO_Ch01_25_OnlyStatic | Only static on this channel. I need Rescue Watch. | Survivor: tired, hurt, close-mic'd. Disappointed, brief. |
| VO_Ch01_26_SendingReference | There's a cove beside the wreck. I'm sending the survey reference now. | Survivor, into the handset: clear and deliberate, trying to stay calm. |
| VO_Ch01_27_SayAgain | Say again, Station Seven. That reference puts you in open water. | Radio operator (same voice as line 10): calm, patient. Record clean; the game adds the radio sound. |
| VO_Ch01_28_Received | Received. Head back to the cove and light the signal beacon. We'll look for you there. | Radio operator (same voice as line 10): reassuring, clear. |
| VO_Ch01_29_DarkSoon | It'll be dark soon. That storm lantern on the shelf... the driftwood by the wreck will take a flame. Follow the cairns down. | Survivor: tired, hurt, close-mic'd. Planning aloud, urgency rising. |
| VO_Ch01_30_DriftwoodPile | Somebody stacked driftwood here. A signal fire nobody ever lit. | Survivor: tired, hurt, close-mic'd. Early in the game, curious, half to himself. |
| VO_Ch01_31_SeeIt | Come on... see it. Please see it. | Survivor: tired, hurt, close-mic'd. Whispered, desperate, watching the sea. |
| VO_Ch01_32_ALight | A light! Out there... they're answering! | Survivor: tired, hurt, close-mic'd. Breaking into joy, voice cracking. |
| VO_Ch01_33_CrewOverHere | Over here! Wade out to us, we've got you! | A DIFFERENT voice: rescue crew member shouting from a boat over engine noise. Warm, urgent. |
| VO_Ch01_34_CrewSafe | Got you. You're safe now. Let's get you home. | Rescue crew member (same as 33), close now, gentle and steady. |

Add the voice's source to `Credits.md`: the tool and voice name, or the performer.
