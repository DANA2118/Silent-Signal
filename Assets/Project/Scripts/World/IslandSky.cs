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

        IslandAmbienceSettings s;
        Material skyMaterial;
        Light sun;
        float baseAzimuth;
        float lightingRefresh;

        void Start()
        {
            s = IslandAmbience.Active.Settings;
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
            if (lightingRefresh > 20f) RefreshLighting();
        }

        void RefreshLighting()
        {
            lightingRefresh = 0f;
            DynamicGI.UpdateEnvironment();
        }

        void Apply()
        {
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
        }
    }
}
