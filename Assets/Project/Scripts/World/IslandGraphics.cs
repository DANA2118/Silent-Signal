using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SilentSignal.World
{
    /// <summary>Camera and post-processing for the island: post-processing on, far clip out to the horizon,
    /// SMAA, and a dawn grade (ACES, bloom, white balance, cool shadows / warm highlights, vignette, grain).
    /// Uses a runtime volume layered over the scene's PostFX_Dawn, so no asset is changed.</summary>
    public class IslandGraphics : MonoBehaviour
    {
        IslandAmbienceSettings s;
        VolumeProfile profile;
        Camera configured;
        ColorAdjustments color;
        Bloom bloom;
        WhiteBalance white;
        Vignette vignette;
        FilmGrain grain;

        void Start()
        {
            s = IslandAmbience.Active.Settings;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Island Grade (runtime)";
            profile.hideFlags = HideFlags.DontSave;

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.84f));

            color = profile.Add<ColorAdjustments>(true);
            white = profile.Add<WhiteBalance>(true);

            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.93f, 0.98f, 1.08f, 0f));
            smh.highlights.Override(new Vector4(1.06f, 1.0f, 0.93f, 0f));

            vignette = profile.Add<Vignette>(true);
            vignette.smoothness.Override(0.45f);

            grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        void LateUpdate()
        {
            color.postExposure.Override(s.postExposure);
            color.contrast.Override(s.contrast);
            color.saturation.Override(s.saturation);
            white.temperature.Override(s.whiteBalanceTemperature);
            bloom.intensity.Override(s.bloomIntensity);
            vignette.intensity.Override(s.vignette);
            grain.intensity.Override(s.filmGrain);

            Camera cam = IslandAmbience.ViewCamera();
            if (cam == null || cam == configured) return;
            configured = cam;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, s.cameraFarClip);
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null)
            {
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.requiresDepthTexture = true;
                data.requiresColorTexture = true;
            }
        }

        void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }
    }
}
