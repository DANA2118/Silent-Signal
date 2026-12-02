using System.Collections;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>The "waking up" opening: black screen, two slow blinks, and the view rises from the ground.
    /// Plays once per run, in the chapter that contains this component. Put it in Ch01_Env.</summary>
    public class WakeUpIntro : MonoBehaviour
    {
        public float duration = 6.5f;
        public float startHeight = 0.3f;   // camera height at the start (lying down)

        static bool played;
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

        IEnumerator Start()
        {
            if (played) yield break;
            played = true;
            active = true;
            alpha = 1f;

            PlayerController p = null;
            float wait = 0f;
            while (wait < 3f && (p = FindAnyObjectByType<PlayerController>()) == null) { wait += Time.deltaTime; yield return null; }
            if (p == null || p.cameraRig == null) { active = false; yield break; }

            yield return new WaitForSeconds(0.6f);          // let the chapter loader place the player
            Transform rig = p.cameraRig;
            Vector3 full = rig.localPosition;
            p.enabled = false;

            float t = 0f;
            while (t < duration && rig != null)
            {
                t += Time.deltaTime;
                alpha = Blink(t);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, duration, t));
                rig.localPosition = new Vector3(full.x, Mathf.Lerp(startHeight, full.y, k), full.z);
                yield return null;
            }

            if (rig != null) rig.localPosition = full;
            if (p != null) p.enabled = true;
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
