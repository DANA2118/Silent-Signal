using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>Art used by the later story sections and the island dressing: the Poly Haven / Sketchfab kit
    /// (looked up by id), station materials and a few existing project models. Filled by
    /// Silent Signal > Story > Link Story Art; lives in Settings/Resources/StoryArt.asset.</summary>
    [CreateAssetMenu(menuName = "Silent Signal/Story Art")]
    public class StoryArt : ScriptableObject
    {
        [System.Serializable]
        public class Model
        {
            public string id;
            public GameObject prefab;
        }

        public List<Model> models = new List<Model>();

        /// <summary>An animated animal: its model and the clips imported with it (Art/Models/Animals).</summary>
        [System.Serializable]
        public class Animal
        {
            public string id;
            public GameObject prefab;
            public List<AnimationClip> clips = new List<AnimationClip>();

            /// <summary>First clip whose name contains any of the keys (in order of preference).</summary>
            public AnimationClip Clip(params string[] keys)
            {
                foreach (string k in keys)
                    foreach (AnimationClip c in clips)
                        if (c != null && c.name.ToLowerInvariant().Contains(k.ToLowerInvariant())) return c;
                return null;
            }
        }

        public List<Animal> animals = new List<Animal>();

        public Animal GetAnimal(string id)
        {
            foreach (Animal a in animals)
                if (a.id == id && a.prefab != null) return a;
            return null;
        }

        [Header("Station materials")]
        public Material concreteWall;
        public Material concreteFloor;
        public Material corrugatedRoof;
        public Material oldPlanks;
        public Material rustedMetal;
        public Material metalPlate;

        [Header("Existing project models")]
        public GameObject rescueBoat;
        public GameObject fieldCrate;
        public GameObject readingPaper;

        [Header("Recorded ambience")]
        public AudioClip wind;
        public AudioClip forest;

        static StoryArt loaded;

        public static StoryArt Load()
        {
            if (loaded == null) loaded = Resources.Load<StoryArt>("StoryArt");
            if (loaded == null) loaded = CreateInstance<StoryArt>();
            return loaded;
        }

        public GameObject Get(string id)
        {
            foreach (Model m in models)
                if (m.id == id) return m.prefab;
            return null;
        }

        public bool Has(string id) => Get(id) != null;
    }
}
