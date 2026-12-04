using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    public class ObjectiveManager : MonoBehaviour
    {
        public static ObjectiveId Current { get; private set; }

        static readonly Dictionary<ObjectiveId, string> Texts = new Dictionary<ObjectiveId, string>
        {
            { ObjectiveId.FindRouteInland, "Find a route inland toward the tower" },
            { ObjectiveId.FindMapPiece, "Find the missing map section" },
            { ObjectiveId.CrossValley, "Cross the valley by the marked route" },
            { ObjectiveId.ReachLab, "Reach the research laboratory" },
            { ObjectiveId.RecoverMapAndCard, "Recover the full map and the base access card" },
            { ObjectiveId.RestorePower, "Restore the island's power network" },
            { ObjectiveId.ReachBase, "Follow the lit path to the communication base" },
            { ObjectiveId.SendDistress, "Repair the radio and send the distress call" },
            { ObjectiveId.ContactEstablished, "CONTACT ESTABLISHED" },
            { ObjectiveId.SurveyIslandRoute, "Follow the survey markers to the relay, then return to the cove" },
        };

        public static string CurrentText
        {
            get { string t; return Texts.TryGetValue(Current, out t) ? t : ""; }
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
