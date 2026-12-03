using UnityEngine;

namespace SilentSignal
{
    /// <summary>One continuous ambient source whose level is driven by one or more regional box volumes.</summary>
    [DisallowMultipleComponent]
    public sealed class EnvironmentalAudioZone : MonoBehaviour
    {
        [Header("Audio")]
        public AudioClip audioClip;
        public AudioSource audioSource;
        public bool loop = true;
        public bool playAtStart;
        [Range(0f, 1f)] public float spatialBlend;
        public bool moveSpatialSourceAlongBoundary;

        [Header("Primary Region")]
        public BoxCollider[] boundaries;
        [Range(0f, 1f)] public float targetVolume = 0.5f;
        [Min(0f)] public float transitionDistance = 30f;
        [Min(0.05f)] public float fadeDuration = 2f;

        [Header("Optional Secondary Region")]
        public BoxCollider[] shelteredBoundaries;
        [Range(0f, 1f)] public float baseVolume;
        [Range(0f, 1f)] public float shelteredVolume;
        [Min(0f)] public float shelteredTransitionDistance = 25f;

        [Header("Playback")]
        [Min(0f)] public float stopAfterSilentSeconds = 8f;
        [Range(0f, 1f)] public float externalVolumeScale = 1f;

        IChapterPlayer player;
        float currentTarget;
        float silentTime;
        float externalFadeDuration;
        Vector3 sourceMoveVelocity;

        void Awake()
        {
            if (audioSource == null) audioSource = GetComponentInChildren<AudioSource>(true);
            if (audioSource == null) return;

            audioSource.playOnAwake = false;
            audioSource.loop = loop;
            audioSource.clip = audioClip;
            audioSource.volume = 0f;
            audioSource.spatialBlend = spatialBlend;
            audioSource.dopplerLevel = 0f;

            if (playAtStart && audioClip != null) audioSource.Play();
        }

        void Update()
        {
            if (audioSource == null || audioClip == null) return;
            if (player == null) player = ChapterPlayerLookup.Find();

            float coastWeight = 0f;
            float shelterWeight = 0f;
            Vector3 nearestBoundaryPoint = transform.position;
            if (player != null)
            {
                coastWeight = RegionWeight(boundaries, player.RootTransform.position,
                    transitionDistance, out nearestBoundaryPoint);
                shelterWeight = RegionWeight(shelteredBoundaries, player.RootTransform.position,
                    shelteredTransitionDistance, out _);
            }

            currentTarget = Mathf.Lerp(baseVolume, targetVolume, coastWeight);
            if (shelteredBoundaries != null && shelteredBoundaries.Length > 0)
                currentTarget = Mathf.Lerp(currentTarget, shelteredVolume, shelterWeight);
            currentTarget *= Mathf.Clamp01(externalVolumeScale);
            currentTarget = Mathf.Clamp01(currentTarget);

            if (moveSpatialSourceAlongBoundary && player != null && nearestBoundaryPoint != transform.position)
            {
                nearestBoundaryPoint.y = player.RootTransform.position.y;
                Transform emitter = audioSource.transform;
                emitter.position = Vector3.SmoothDamp(emitter.position, nearestBoundaryPoint,
                    ref sourceMoveVelocity, 0.8f, Mathf.Infinity, Time.unscaledDeltaTime);
            }

            if (!audioSource.isPlaying && currentTarget > 0.001f)
                audioSource.Play();

            float fadeRate = Mathf.Max(0.25f, Mathf.Max(targetVolume, Mathf.Max(baseVolume, shelteredVolume))) /
                             Mathf.Max(0.05f, externalFadeDuration > 0f ? externalFadeDuration : fadeDuration);
            audioSource.volume = Mathf.MoveTowards(audioSource.volume, currentTarget,
                fadeRate * Time.unscaledDeltaTime);

            if (currentTarget <= 0.001f && audioSource.volume <= 0.001f && audioSource.isPlaying)
            {
                silentTime += Time.unscaledDeltaTime;
                if (silentTime >= stopAfterSilentSeconds)
                {
                    audioSource.Stop();
                    silentTime = 0f;
                }
            }
            else
            {
                silentTime = 0f;
            }
        }

        public void SetExternalVolumeScale(float scale, float fadeSeconds)
        {
            externalVolumeScale = Mathf.Clamp01(scale);
            externalFadeDuration = Mathf.Max(0.05f, fadeSeconds);
        }

        static float RegionWeight(BoxCollider[] boxes, Vector3 position, float fadeDistance,
            out Vector3 nearestBoundaryPoint)
        {
            float bestWeight = 0f;
            float nearestDistance = float.MaxValue;
            nearestBoundaryPoint = Vector3.zero;
            if (boxes == null) return bestWeight;

            foreach (BoxCollider box in boxes)
            {
                if (box == null || !box.enabled || !box.gameObject.activeInHierarchy) continue;
                Bounds bounds = box.bounds;
                bool inside = bounds.Contains(position);
                Vector3 point = box.ClosestPoint(position);
                if (inside)
                {
                    Vector3 local = box.transform.InverseTransformPoint(position);
                    Vector3 half = box.size * 0.5f;
                    float toX = half.x - Mathf.Abs(local.x - box.center.x);
                    float toZ = half.z - Mathf.Abs(local.z - box.center.z);
                    if (toX < toZ)
                        local.x = box.center.x + Mathf.Sign(local.x - box.center.x) * half.x;
                    else
                        local.z = box.center.z + Mathf.Sign(local.z - box.center.z) * half.z;
                    point = box.transform.TransformPoint(local);
                }

                float distance = inside ? 0f : Vector3.Distance(position, point);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestBoundaryPoint = point;
                }

                float weight = inside ? 1f : fadeDistance <= 0f ? 0f : 1f - Mathf.Clamp01(distance / fadeDistance);
                weight = weight * weight * (3f - 2f * weight);
                if (weight > bestWeight) bestWeight = weight;
            }

            return bestWeight;
        }

        void OnDrawGizmos()
        {
            Color primary = Color.cyan;
            if (audioClip != null && audioClip.name.ToLowerInvariant().Contains("forest")) primary = new Color(0.2f, 0.85f, 0.35f);
            else if (audioClip != null && audioClip.name.ToLowerInvariant().Contains("bird")) primary = new Color(1f, 0.8f, 0.25f);
            else if (audioClip != null && audioClip.name.ToLowerInvariant().Contains("wind")) primary = new Color(0.75f, 0.85f, 1f);
            DrawBoundaries(boundaries, primary, transitionDistance);
            DrawBoundaries(shelteredBoundaries, new Color(0.2f, 0.9f, 0.45f), shelteredTransitionDistance);
        }

        static void DrawBoundaries(BoxCollider[] boxes, Color color, float fadeDistance)
        {
            if (boxes == null) return;
            foreach (BoxCollider box in boxes)
            {
                if (box == null) continue;
                Gizmos.matrix = box.transform.localToWorldMatrix;
                Gizmos.color = new Color(color.r, color.g, color.b, 0.9f);
                Gizmos.DrawWireCube(box.center, box.size);
                Gizmos.color = new Color(color.r, color.g, color.b, 0.25f);
                Vector3 fadeSize = box.size + new Vector3(2f * fadeDistance, 0f, 2f * fadeDistance);
                Gizmos.DrawWireCube(box.center, fadeSize);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
