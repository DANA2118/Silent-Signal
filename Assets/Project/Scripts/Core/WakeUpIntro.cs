using System.Collections;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>Chapter 1 opening: the original blink overlay paired with the survivor's wake-up animation.</summary>
    public class WakeUpIntro : MonoBehaviour
    {
        public float duration = 6.5f;
        public float wakeAnimationDelay = 1.8f;
        public float cameraBlendDuration = 0.8f;

        static bool played;
        static readonly int BeginWakeUp = Animator.StringToHash("BeginWakeUp");
        static readonly int LyingIdleState = Animator.StringToHash("LyingIdle");
        static readonly int WakeUpState = Animator.StringToHash("WakeUp");
        static readonly int LocomotionState = Animator.StringToHash("Locomotion");
        float alpha;
        bool active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { played = false; }

        // black -> half open -> shut -> open (times, opacity of the black overlay)
        static readonly float[] T = { 0f, 0.8f, 1.7f, 2.3f, 3.6f };
        static readonly float[] A = { 1f, 1f, 0.5f, 0.9f, 0f };

        static float Blink(float t)
        {
            if (t >= T[T.Length - 1]) return 0f;
            for (int i = 0; i < T.Length - 1; i++)
                if (t < T[i + 1]) return Mathf.Lerp(A[i], A[i + 1], Mathf.InverseLerp(T[i], T[i + 1], t));
            return 0f;
        }

        void OnEnable() { GameEvents.OnChapterStarted += OnChapterStarted; }
        void OnDisable() { GameEvents.OnChapterStarted -= OnChapterStarted; }

        void OnChapterStarted(ChapterId chapter)
        {
            if (chapter != ChapterId.Beach || played) return;
            played = true;
            StartCoroutine(PlayIntro());
        }

        IEnumerator PlayIntro()
        {
            IChapterPlayer player = ChapterPlayerLookup.Find();
            if (player == null || player.ViewPivot == null || player.CharacterAnimator == null)
                yield break;

            Animator animator = player.CharacterAnimator;
            Transform pivot = player.ViewPivot;
            Transform root = player.RootTransform;
            Transform originalParent = pivot.parent;
            Vector3 normalLocalPosition = pivot.localPosition;
            Quaternion normalLocalRotation = pivot.localRotation;
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);

            active = true;
            alpha = 1f;
            player.SetControlEnabled(false);
            animator.applyRootMotion = false;
            animator.ResetTrigger(BeginWakeUp);
            animator.CrossFadeInFixedTime(LyingIdleState, 0.05f, 0, 0f);
            animator.Update(0f);

            // Follow the animated head so the camera rises with the body. A small forward offset keeps
            // the camera at the eye line without disabling any of the survivor's skinned mesh renderers.
            if (head != null)
            {
                pivot.SetParent(head, false);
                pivot.localPosition = new Vector3(0f, 0.045f, 0.13f);
                pivot.localRotation = Quaternion.identity;
            }

            float elapsed = 0f;
            bool wakeTriggered = false;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                alpha = Blink(elapsed);
                if (!wakeTriggered && elapsed >= wakeAnimationDelay)
                {
                    animator.SetTrigger(BeginWakeUp);
                    wakeTriggered = true;
                }

                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                bool wakeFinished = wakeTriggered && state.shortNameHash == WakeUpState && state.normalizedTime >= 0.98f;
                if (elapsed >= duration && (wakeFinished || state.shortNameHash == LocomotionState)) break;
                yield return null;
            }

            // Let the configured WakeUp -> Locomotion exit transition finish before restoring input.
            if (wakeTriggered)
            {
                float transitionWait = 0f;
                while (transitionWait < 1.25f && animator.GetCurrentAnimatorStateInfo(0).shortNameHash != LocomotionState)
                {
                    transitionWait += Time.deltaTime;
                    yield return null;
                }
            }
            else
            {
                animator.CrossFadeInFixedTime(LocomotionState, 0.2f);
            }

            Vector3 animatedWorldPosition = pivot.position;
            Quaternion animatedWorldRotation = pivot.rotation;
            pivot.SetParent(root, true);
            float blend = 0f;
            while (blend < cameraBlendDuration)
            {
                blend += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, blend / Mathf.Max(0.01f, cameraBlendDuration));
                pivot.position = Vector3.Lerp(animatedWorldPosition, root.TransformPoint(normalLocalPosition), k);
                pivot.rotation = Quaternion.Slerp(animatedWorldRotation, root.rotation * normalLocalRotation, k);
                yield return null;
            }

            pivot.SetParent(originalParent != null ? originalParent : root, false);
            pivot.localPosition = normalLocalPosition;
            pivot.localRotation = normalLocalRotation;
            animator.CrossFadeInFixedTime(LocomotionState, 0.15f);
            player.ResetMotion();
            player.SetControlEnabled(true);
            alpha = 0f;
            active = false;
        }

        void OnGUI()
        {
            if (!active || alpha <= 0.001f) return;
            GUI.depth = -1000;
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
