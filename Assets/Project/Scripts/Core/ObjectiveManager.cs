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
            { ObjectiveId.ClimbToStation, "Follow the old cable up to the antenna" },
            { ObjectiveId.RestoreHubPower, "Restore power to the hub and the antenna" },
            { ObjectiveId.RepairAntennaLink, "Reconnect the radio to the antenna" },
            { ObjectiveId.TuneRescueWatch, "Tune the radio to Rescue Watch" },
            { ObjectiveId.CallRescue, "Send the distress call" },
            { ObjectiveId.SendLandingPoint, "Give Rescue Watch the cove's grid reference" },
            { ObjectiveId.ReturnToCove, "Take the storm lantern and return to the wreck cove" },
            { ObjectiveId.LightSignal, "Light the signal beacon at the cove" },
            { ObjectiveId.MeetRescue, "Meet the rescue boat at the water's edge" },
        };

        public static string CurrentText
        {
            get
            {
                if (Story.Grotto.InVault) return "Find a way out of the vault";
                if (Story.Wildlife.ObjectiveOverride != null) return Story.Wildlife.ObjectiveOverride;
                if (Story.TowerClimb.ObjectiveOverride != null) return Story.TowerClimb.ObjectiveOverride;
                if (Current == ObjectiveId.RestoreHubPower && !Story.MissingTeam.FuseFitted)
                    return Story.MissingTeam.HoldingFuse ? "Fit the fuse in the electrical panel" : "Find the fuse in the station desk drawer";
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

        public static void Advance(ObjectiveId next)
        {
            string completed = next != Current && Texts.TryGetValue(Current, out string text) ? text : null;
            Set(next);
            if (completed != null) GameEvents.ObjectiveCompleted(completed);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = ObjectiveId.None; }
    }
}
