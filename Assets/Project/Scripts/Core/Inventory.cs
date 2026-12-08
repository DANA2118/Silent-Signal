using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    public class Inventory : MonoBehaviour
    {
        public static Inventory Instance { get; private set; }
        readonly HashSet<ItemId> items = new HashSet<ItemId>();

        void Awake() { Instance = this; }

        public static bool Has(ItemId id)
        {
            return Instance != null && Instance.items.Contains(id);
        }

        public static void Add(ItemId id)
        {
            if (Instance == null || id == ItemId.None) return;
            if (Instance.items.Add(id)) GameEvents.ItemCollected(id);
        }

        public static void Remove(ItemId id)
        {
            if (Instance != null) Instance.items.Remove(id);
        }

        public static void Clear()
        {
            if (Instance != null) Instance.items.Clear();
        }

        public static void GiveAll()
        {
            foreach (ItemId id in System.Enum.GetValues(typeof(ItemId))) Add(id);
        }

        public static string ListText()
        {
            if (Instance == null || Instance.items.Count == 0) return "";
            var names = new List<string>();
            foreach (var i in Instance.items) names.Add(i.ToString());
            return string.Join(", ", names);
        }
    }
}
