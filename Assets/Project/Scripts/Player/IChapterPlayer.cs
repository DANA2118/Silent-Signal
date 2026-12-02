using UnityEngine;

namespace SilentSignal
{
    /// <summary>Small common surface used by chapter systems that work with either player rig.</summary>
    public interface IChapterPlayer
    {
        Transform RootTransform { get; }
        Transform ViewPivot { get; }
        Animator CharacterAnimator { get; }
        void Teleport(Vector3 position, Quaternion rotation);
        void ResetMotion();
        void SetControlEnabled(bool enabled);
    }

    public static class ChapterPlayerLookup
    {
        public static MonoBehaviour FindComponent()
        {
            FirstPersonController rig = Object.FindAnyObjectByType<FirstPersonController>();
            if (rig != null) return rig;
            return Object.FindAnyObjectByType<PlayerController>();
        }

        public static IChapterPlayer Find()
        {
            MonoBehaviour component = FindComponent();
            return component as IChapterPlayer;
        }

        public static IChapterPlayer From(MonoBehaviour component)
        {
            return component as IChapterPlayer;
        }
    }
}
