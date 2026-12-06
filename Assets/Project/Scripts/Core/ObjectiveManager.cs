using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    public class ObjectiveManager : MonoBehaviour
    {
        public static ObjectiveId Current { get; private set; }

        static readonly Dictionary<ObjectiveId, string> Texts = new Dictionary<ObjectiveId, string>
        {
            { ObjectiveId.FindRouteInland, "Follow the beach exit to the field camp" },
            { ObjectiveId.FindMapPiece, "Open the field storage box for the first map section" },
            { ObjectiveId.CrossValley, "Cross the valley by the marked route" },
            { ObjectiveId.ReachLab, "Reach the research laboratory" },
            { ObjectiveId.RecoverMapAndCard, "Recover the full map and the base access card" },
            { ObjectiveId.RestorePower, "Restore the island's power network" },
            { ObjectiveId.ReachBase, "Follow the lit path to the communication base" },
            { ObjectiveId.SendDistress, "Repair the radio and send the distress call" },
            { ObjectiveId.ContactEstablished, "CONTACT ESTABLISHED" },
            { ObjectiveId.FindIslandSurvey, "Search the field crate beside the wreck" },
            { ObjectiveId.ReviewIslandSurvey, "Use the clues to choose an entrance in your notebook [M]" },
            { ObjectiveId.FindSurveyClues, "Find the damage report and pump log" },
            { ObjectiveId.ReachSpillway, "Find the red doorway at the end of the bridge" },
            { ObjectiveId.TraverseTunnel, "Follow the tunnel to the inland exit" },
            { ObjectiveId.TunnelExitReached, "Inland exit reached" },
        };

        public static string CurrentText
        {
            get
            {
                if (Current == ObjectiveId.FindMapPiece && Inventory.Has(ItemId.MapPiece1))
                    return "Leave the field camp with the first map section";
                return Texts.TryGetValue(Current, out string text) ? text : "";
            }
        }

        public static void Set(ObjectiveId id)
        {
            Current = id;
            GameEvents.ObjectiveChanged(id);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = ObjectiveId.None; }
    }
}
