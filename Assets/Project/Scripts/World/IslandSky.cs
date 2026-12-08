using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.World
{
    /// <summary>Dawn sky with drifting clouds and an open-sea horizon. Places the sun, matches fog to the
    /// horizon haze and lights the island from the sky. Values come from IslandAmbienceSettings.</summary>
    public class IslandSky : MonoBehaviour
    {
        static readonly int SunDir = Shader.PropertyToID("_SS_SunDir");
        static readonly int SunColor = Shader.PropertyToID("_SS_SunColor");
        static readonly int Zenith = Shader.PropertyToID("_SS_SkyZenith");
        static readonly int Horizon = Shader.PropertyToID("_SS_SkyHorizon");
        static readonly int HorizonSun = Shader.PropertyToID("_SS_SkyHorizonSun");
        static readonly int Haze = Shader.PropertyToID("_SS_HazeColor");
        static readonly int SkyParams = Shader.PropertyToID("_SS_SkyParams");
        static readonly int CloudParams = Shader.PropertyToID("_SS_CloudParams");
        static readonly int CloudWind = Shader.PropertyToID("_SS_CloudWind");
        static readonly int CloudLight = Shader.PropertyToID("_SS_CloudLight");
        static readonly int CloudShadow = Shader.PropertyToID("_SS_CloudShadow");

        IslandAmbienceSettings s, baseSettings;

        public static IslandSky Instance { get; private set; }
        /// <summary>0 = the settings' dawn, 1 = late dusk. The story darkens the sky for the ending.</summary>
        public static float Dusk;
        Material skyMaterial;
        Light sun;
        float baseAzimuth;
        float lightingRefresh;

        void Start()
        {
            Instance = this;
            Dusk = 0f;
            baseSettings = IslandAmbience.Active.Settings;
            s = Instantiate(baseSettings); // a private copy, so dusk never edits the asset
            s.hideFlags = HideFlags.DontSave;
            Shader shader = s.Find(s.skyShader, "SilentSignal/Island Sky");
            if (shader == null) { Debug.LogWarning("[IslandAmbience] Island Sky shader missing."); enabled = false; return; }
            skyMaterial = new Material(shader) { name = "Island Sky (runtime)", hideFlags = HideFlags.DontSave };

            sun = RenderSettings.sun;
            if (sun == null)
                foreach (Light l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (sun != null) baseAzimuth = sun.transform.eulerAngles.y;

            Apply();
            RenderSettings.skybox = skyMaterial;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RefreshLighting();
        }

        void LateUpdate()
        {
            Apply();
            // Clouds drift, so let the ambient light follow now and then.
            lightingRefresh += Time.deltaTime;
            if (lightingRefresh > (Dusk > 0.001f ? 3f : 20f)) RefreshLighting();
        }

        void RefreshLighting()
        {
            lightingRefresh = 0f;
            DynamicGI.UpdateEnvironment();
        }

        void ApplyDusk()
        {
            float t = Mathf.Clamp01(Dusk);
            var b = baseSettings;
            s.sunElevation = Mathf.Lerp(b.sunElevation, -1.5f, t);
            s.sunLightIntensity = Mathf.Lerp(b.sunLightIntensity, 0.25f, Mathf.SmoothStep(0f, 1f, t));
            s.sunColor = Color.Lerp(b.sunColor, new Color(1.6f, 0.55f, 0.3f), t);
            s.skyZenith = Color.Lerp(b.skyZenith, new Color(0.05f, 0.07f, 0.16f), t);
            s.skyHorizon = Color.Lerp(b.skyHorizon, new Color(0.42f, 0.3f, 0.32f), t);
            s.skyHorizonSun = Color.Lerp(b.skyHorizonSun, new Color(1.2f, 0.45f, 0.22f), t);
            s.fogColor = Color.Lerp(b.fogColor, new Color(0.2f, 0.19f, 0.24f), t);
            s.ambientIntensity = Mathf.Lerp(b.ambientIntensity, 0.35f, t);
            s.cloudLight = Color.Lerp(b.cloudLight, new Color(0.9f, 0.5f, 0.4f), t);
            s.cloudShadow = Color.Lerp(b.cloudShadow, new Color(0.12f, 0.12f, 0.18f), t);
        }

        void Apply()
        {
            if (baseSettings != null) ApplyDusk();
            if (sun != null)
            {
                float azimuth = s.sunAzimuth >= 0f ? s.sunAzimuth : baseAzimuth;
                sun.transform.rotation = Quaternion.Euler(s.sunElevation, azimuth, 0f);
                Color hue = s.sunColor / Mathf.Max(s.sunColor.maxColorComponent, 0.001f);
                hue.a = 1f;
                sun.color = hue; // brightness comes from sunLightIntensity
                sun.intensity = s.sunLightIntensity;
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
            }
            Vector3 toSun = sun != null ? -sun.transform.forward : new Vector3(0.3f, 0.15f, 0.9f).normalized;

            Shader.SetGlobalVector(SunDir, toSun);
            Shader.SetGlobalColor(SunColor, s.sunColor.linear);
            Shader.SetGlobalColor(Zenith, s.skyZenith.linear);
            Shader.SetGlobalColor(Horizon, s.skyHorizon.linear);
            Shader.SetGlobalColor(HorizonSun, s.skyHorizonSun.linear);
            Shader.SetGlobalColor(Haze, s.fogColor.linear);
            Shader.SetGlobalVector(SkyParams, new Vector4(s.hazeAmount, s.hazeFalloff, s.sunDisk, s.sunGlow));
            Shader.SetGlobalVector(CloudParams, new Vector4(s.cloudCover, s.cloudSoftness, s.cloudScale, s.cloudOpacity));
            Shader.SetGlobalVector(CloudWind, new Vector4(s.cloudWind.x, s.cloudWind.y, Time.time, 0f));
            Shader.SetGlobalColor(CloudLight, s.cloudLight.linear);
            Shader.SetGlobalColor(CloudShadow, s.cloudShadow.linear);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = s.fogColor;
            RenderSettings.fogDensity = s.fogDensity;
            RenderSettings.ambientIntensity = s.ambientIntensity;
            RenderSettings.reflectionIntensity = 1f;
        }

        void OnDestroy()
        {
            if (skyMaterial != null) Destroy(skyMaterial);
            if (s != null && s != baseSettings) Destroy(s);
            if (Instance == this) Instance = null;
        }
    }
}
