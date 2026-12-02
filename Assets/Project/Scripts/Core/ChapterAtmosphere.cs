using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal
{
    /// <summary>Time-of-day look of a chapter (sun, fog, ambient). Lives in the ChNN_Env scene (Member B tunes the values).
    /// Right-click the component header and choose "Apply Now" to preview in the editor.</summary>
    public class ChapterAtmosphere : MonoBehaviour
    {
        public Light sun;
        public Color sunColor = Color.white;
        public float sunIntensity = 1f;
        public Vector3 sunEuler = new Vector3(50f, -30f, 0f);
        public Color fogColor = new Color(0.6f, 0.65f, 0.7f);
        public float fogDensity = 0.01f;
        public Color ambient = new Color(0.4f, 0.4f, 0.45f);
        [Tooltip("Placeholder sky: fills the sky with the fog colour. Turn off once a real skybox is set.")]
        public bool solidSky = true;
        [Tooltip("Light the world from the skybox (HDRI) instead of the flat ambient colour.")]
        public bool skyAmbient = false;
        public float skyAmbientIntensity = 1f;

        void Start() { Apply(); }

        [ContextMenu("Apply Now")]
        public void Apply()
        {
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(sunEuler);
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                RenderSettings.sun = sun;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            if (skyAmbient)
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = skyAmbientIntensity;
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = ambient;
            }

            if (solidSky && Application.isPlaying)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = fogColor;
                }
            }
        }
    }
}
