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

        [Header("Opening Audio")]
        public AudioClip breathingClip;
        public AudioClip awakeningDialogueClip;
        [Range(0f, 1f)] public float breathingVolume = 0.7f;
        [Range(0f, 1f)] public float dialogueVolume = 1f;
        [Min(0.05f)] public float breathingFadeIn = 0.7f;
        [Min(0.05f)] public float breathingFadeOut = 0.9f;
        [Range(0f, 1f)] public float dialogueAmbientVolumeScale = 0.65f;
        [Min(0.05f)] public float dialogueAmbientFadeDuration = 1.25f;

        [Header("Subtitle Timing (seconds from dialogue start)")]
        [Min(0f)] public float firstSentenceStart = 0.5f;
        [Min(0f)] public float firstSentenceEnd = 4.2f;
        [Min(0f)] public float secondSentenceStart = 6.8f;
        [Min(0f)] public float secondSentenceEnd = 8.4f;

        static bool played;
        static readonly int BeginWakeUp = Animator.StringToHash("BeginWakeUp");
        static readonly int LyingIdleState = Animator.StringToHash("LyingIdle");
        static readonly int WakeUpState = Animator.StringToHash("WakeUp");
        static readonly int LocomotionState = Animator.StringToHash("Locomotion");
        float alpha;
        bool active;
        AudioSource breathingSource;
        AudioSource dialogueSource;
        EnvironmentalAudioZone[] environmentalZones;

        void Awake()
        {
            breathingSource = CreateVoiceSource("Awakening Breathing", breathingClip);
            dialogueSource = CreateVoiceSource("Awakening Dialogue", awakeningDialogueClip);
        }

        AudioSource CreateVoiceSource(string sourceName, AudioClip clip)
        {
            var sourceObject = new GameObject(sourceName);
            sourceObject.transform.SetParent(transform, false);
            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.priority = 32;
            source.clip = clip;
            source.volume = 0f;
            return source;
        }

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
        void OnDisable()
        {
            GameEvents.OnChapterStarted -= OnChapterStarted;
            if (breathingSource != null) breathingSource.Stop();
            if (dialogueSource != null) dialogueSource.Stop();
            SetEnvironmentalVolumeScale(1f);
            GameEvents.Subtitle(string.Empty, 0f);
        }

        void OnChapterStarted(ChapterId chapter)
        {
            if (chapter != ChapterId.Beach || played) return;
            played = true;
            StartCoroutine(PlayIntro());
        }

        public void PlayForEpisode()
        {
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
            Transform standingParent = pivot.parent != null ? pivot.parent : root;
            Vector3 normalLocalPosition = pivot.localPosition;
            Quaternion normalLocalRotation = pivot.localRotation;
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);

            active = true;
            alpha = 1f;
            player.SetControlEnabled(false);
            if (breathingClip != null)
            {
                breathingSource.clip = breathingClip;
                breathingSource.volume = 0f;
                breathingSource.Play();
                StartCoroutine(FadeSource(breathingSource, breathingVolume, breathingFadeIn));
            }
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
                pivot.position = Vector3.Lerp(animatedWorldPosition, standingParent.TransformPoint(normalLocalPosition), k);
                pivot.rotation = Quaternion.Slerp(animatedWorldRotation, standingParent.rotation * normalLocalRotation, k);
                yield return null;
            }

            pivot.SetParent(standingParent, false);
            pivot.localPosition = normalLocalPosition;
            pivot.localRotation = normalLocalRotation;
            animator.CrossFadeInFixedTime(LocomotionState, 0.15f);
            player.ResetMotion();
            player.SetControlEnabled(true);
            alpha = 0f;
            active = false;

            if (breathingSource != null && breathingSource.isPlaying)
            {
                yield return FadeSource(breathingSource, 0f, breathingFadeOut);
                breathingSource.Stop();
            }

            if (awakeningDialogueClip != null && dialogueSource != null)
                yield return PlayDialogue();
        }

        IEnumerator FadeSource(AudioSource source, float target, float seconds)
        {
            if (source == null) yield break;
            float start = source.volume;
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / Mathf.Max(0.05f, seconds)));
                yield return null;
            }
            source.volume = target;
        }

        IEnumerator PlayDialogue()
        {
            SetEnvironmentalVolumeScale(dialogueAmbientVolumeScale);
            dialogueSource.clip = awakeningDialogueClip;
            dialogueSource.volume = dialogueVolume;
            dialogueSource.Play();

            float elapsed = 0f;
            bool firstShown = false;
            bool firstHidden = false;
            bool secondShown = false;
            float clipLength = awakeningDialogueClip.length;
            float firstStart = Mathf.Clamp(firstSentenceStart, 0f, clipLength);
            float firstEnd = Mathf.Clamp(firstSentenceEnd, firstStart, clipLength);
            float secondStart = Mathf.Clamp(secondSentenceStart, 0f, clipLength);
            float secondEnd = Mathf.Clamp(secondSentenceEnd, secondStart, clipLength);

            while (elapsed < clipLength)
            {
                elapsed += Time.unscaledDeltaTime;
                if (!firstShown && elapsed >= firstStart && elapsed < firstEnd)
                {
                    GameEvents.Subtitle("Where... where am I?", firstEnd - elapsed);
                    firstShown = true;
                }
                if (firstShown && !firstHidden && elapsed >= firstEnd && elapsed < secondStart)
                {
                    GameEvents.Subtitle(string.Empty, 0f);
                    firstHidden = true;
                }
                if (!secondShown && elapsed >= secondStart && elapsed < secondEnd)
                {
                    GameEvents.Subtitle("What happened to me?", secondEnd - elapsed);
                    secondShown = true;
                }
                yield return null;
            }

            GameEvents.Subtitle(string.Empty, 0f);
            if (dialogueSource.isPlaying) dialogueSource.Stop();
            SetEnvironmentalVolumeScale(1f);
        }

        void SetEnvironmentalVolumeScale(float scale)
        {
            if (environmentalZones == null || environmentalZones.Length == 0)
                environmentalZones = FindObjectsByType<EnvironmentalAudioZone>();
            foreach (EnvironmentalAudioZone zone in environmentalZones)
                if (zone != null) zone.SetExternalVolumeScale(scale, dialogueAmbientFadeDuration);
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
