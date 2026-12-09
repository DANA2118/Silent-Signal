using UnityEngine;

namespace SilentSignal
{
    /// <summary>Body timing measured from motion-captured clips (Art/Models/Props: "Pulling lever up to down.fbx"),
    /// replayed through the procedural body: our arms are IK and the camera rides the controller, so whole clips
    /// cannot play on the player, but their timing and amounts can.</summary>
    public static class CapturedMotion
    {
        // Torso pitch (deg, + = forward) through a lever pull, sampled from the clip every ~0.5 s and normalised to 0..1:
        // he sets his weight back as he takes the handle, drives through to ~13 deg at the stiff middle, then settles.
        static readonly AnimationCurve leverLean = new AnimationCurve(
            new Keyframe(0f, -5f), new Keyframe(0.22f, 0f), new Keyframe(0.33f, 7f), new Keyframe(0.43f, 13f),
            new Keyframe(0.57f, 5f), new Keyframe(0.67f, 6f), new Keyframe(0.8f, 0f), new Keyframe(1f, 3f));

        /// <summary>Lean at this much of a lever's travel (0 up, 1 down).</summary>
        public static float LeverLean(float travel) => leverLean.Evaluate(Mathf.Clamp01(travel));
    }
}
