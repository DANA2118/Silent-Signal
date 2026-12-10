using UnityEngine;

namespace SilentSignal
{
    /// <summary>Hand numbers you can edit in the Inspector, also while playing (changes to an asset are kept).
    /// Open it from Silent Signal > Hands > Interaction Tester.</summary>
    public class HandTuning : ScriptableObject
    {
        [Header("Holding paper")]
        [Tooltip("How far below the page's middle the thumbs sit (0 = middle, 1 = bottom edge)")]
        [Range(0f, 1f)] public float paperGripLow = 0.5f;
        [Tooltip("Thumb distance in from the side edge (m)")]
        [Range(0f, 0.06f)] public float paperEdgeInset = 0.016f;
        [Tooltip("Fingers point inward (0) or more upward (1.5)")]
        [Range(-0.5f, 1.5f)] public float paperFingerTilt = 0.45f;
        [Tooltip("Thumb height off the paper (m)")]
        [Range(-0.01f, 0.03f)] public float paperThumbGap = 0.009f;
        [Range(0f, 40f)] public float paperFingerCurl = 4f;
        [Range(0f, 60f)] public float paperThumbAcross = 40f;

        [Header("Reading")]
        [Range(0.25f, 0.7f)] public float readDistance = 0.45f;
        [Range(0.1f, 0.45f)] public float readDrop = 0.27f;
        [Tooltip("Seconds the page stays in his hands before the text panel")]
        [Range(0f, 8f)] public float readPause = 0.9f;

        [Header("Field crate lid")]
        [Range(0.1f, 0.35f)] public float crateGripHalfWidth = 0.19f;
        [Range(0f, 0.6f)] public float crateSwingLeft = 0.34f;
        [Range(0f, 0.4f)] public float crateLiftUp = 0.14f;

        static HandTuning cached;
        public static HandTuning Get
        {
            get
            {
                if (cached == null) cached = Resources.Load<HandTuning>("HandTuning");
                if (cached == null) cached = CreateInstance<HandTuning>();
                return cached;
            }
        }
    }
}
