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
| VO_Ch01_09_Mayday | Mayday. This is Station Seven. I am stranded on the island. Can anyone hear me? | Into a radio handset: urgent and strained, words clipped by fatigue. Slightly louder. |
| VO_Ch01_10_RescueOperator | Station Seven, we hear you. Your location is confirmed. Rescue is on its way. Stay at the station. | A **different** voice: a calm, professional radio operator (any gender). Clear and measured. Record it clean; the game adds the radio sound. |

Add the voice's source to `Credits.md`: the tool and voice name, or the performer.
