using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>Chapter 7 win condition. Needs: radio relay online, access card, 3 radio components, signal puzzle solved.
    /// Then it plays the distress call, the reply, the ending screen and returns to the menu.</summary>
    public class FinalConsole : MonoBehaviour, IInteractable
    {
        public string signalPuzzleId = "signal_matching";
        bool sent;

        public string Prompt
        {
            get
            {
                if (sent) return "";
                string miss = Missing();
                return miss == "" ? "Send distress call" : "Console offline. Missing: " + miss;
            }
        }

        string Missing()
        {
            var list = new List<string>();
            if (!NetworkState.RadioRelay) list.Add("radio relay power");
            if (!Inventory.Has(ItemId.AccessCard)) list.Add("access card");
            int parts = 0;
            if (Inventory.Has(ItemId.RadioComponent1)) parts++;
            if (Inventory.Has(ItemId.RadioComponent2)) parts++;
            if (Inventory.Has(ItemId.RadioComponent3)) parts++;
            if (parts < 3) list.Add("radio components " + parts + "/3");
            if (!PuzzleBase.IsSolved(signalPuzzleId)) list.Add("signal puzzle");
            return string.Join(", ", list);
        }

        public void Interact()
        {
            if (sent) return;
            string miss = Missing();
            if (miss != "") { GameEvents.Toast("Missing: " + miss); return; }
            StartCoroutine(Transmit());
        }

        IEnumerator Transmit()
        {
            sent = true;
            AudioManager.PlayVO(null, "PROTAGONIST: Mayday. This is Station Seven. I am stranded on the island. Can anyone hear me?");
            yield return new WaitForSeconds(5.5f);
            AudioManager.PlayVO(null, "RESCUE OPERATOR: Station Seven, we hear you. Your location is confirmed. Rescue is on its way. Stay at the station.");
            yield return new WaitForSeconds(6.5f);
            ObjectiveManager.Advance(ObjectiveId.ContactEstablished);
            GameEvents.ContactEstablished();
            yield return new WaitForSeconds(10f);
            GameServices.ResetRun();
            SceneLoader.LoadChapter(ChapterId.MainMenu);
        }
    }
}
