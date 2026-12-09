using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SilentSignal
{
    /// <summary>What a fall and the body's state look like, without any health bar (the sounds are FallAudio): the camera dips, shakes, hits the
    /// ground; the screen edges redden, blur, dim; low health drains the colour
    /// and darkens the edges until it regenerates. Death: the view drops and rolls, fades to black, then Restart (last
    /// checkpoint) or Main Menu.
    ///
    /// Camera moves go through FirstPersonBodyFix.CameraOffset (as a delta, like PlayerHands) and the controller's look
    /// offset (FirstPersonController.SetLookOffset), which never changes where he is looking. Screen effects are a runtime post-processing
    /// volume over the island's own grading.</summary>
    [DefaultExecutionOrder(1200)]
    public class InjuryFeedback : MonoBehaviour
    {
        public static InjuryFeedback Active { get; private set; }

        PlayerSurvivalSettings S => PlayerSurvivalSettings.Instance;

        FirstPersonController controller;
        PlayerHealth health;
        FallDamage fall;
        Transform cam;

        // Camera state
        float dip, dipVel;               // landing dip (metres down), a damped spring
        float downHold, down;            // severe fall: low for a while
        float shake;                     // 0..1, decays
        float limpPhase;
        Vector3 offsetApplied;
        Vector3 lookApplied;             // pitch/yaw/roll handed to the controller's look offset
        float deathT = -1f;
        float deathDrop;                 // eye height above the ground, measured at death

        // Screen state (0..1, decaying)
        float red, blur, dim;

        // Post-processing
        Volume volume;
        Vignette vignette;
        ColorAdjustments color;
        DepthOfField dof;
        float baseVignette = 0.2f, baseSmooth = 0.4f, baseExposure, baseSaturation;
        Color baseVignetteColor = Color.black;
        bool baseRead;

        // Death screen
        static Texture2D black;
        GUIStyle titleStyle, buttonStyle;

        // Subscriptions live in OnEnable/OnDisable (not Start) so they come back after an editor script reload in play.
        void OnEnable()
        {
            Active = this;
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (health == null) health = GetComponent<PlayerHealth>();
            if (fall == null) fall = GetComponent<FallDamage>();
            if (fall != null) { fall.Landed -= OnLanded; fall.Landed += OnLanded; }
            if (health != null)
            {
                health.Died -= OnDied; health.Died += OnDied;
                health.Damaged -= OnDamaged; health.Damaged += OnDamaged;
            }
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            if (fall != null) fall.Landed -= OnLanded;
            if (health != null) { health.Died -= OnDied; health.Damaged -= OnDamaged; }
            RemoveCameraEffects();
            if (volume != null) Destroy(volume.gameObject);
            volume = null;
        }

        void OnDamaged(float amount, float after) { red = Mathf.Max(red, Mathf.Clamp01(amount / 40f)); }

        void Start()
        {
            Camera c = GetComponentInChildren<Camera>();
            cam = c != null ? c.transform : null;

            BuildVolume();
        }

        // ---------------------------------------------------------------- events

        void OnLanded(float height, FallBand band)
        {
            float k = S.effectStrength;
            switch (band)
            {
                case FallBand.Water:
                    break;
                case FallBand.Safe:
                    if (height < 0.5f) break; // steps, a jump: the footsteps already cover it
                    dipVel -= Mathf.Lerp(0.8f, 2.2f, Mathf.InverseLerp(0.5f, S.hurtHeight, height)) * k;
                    break;
                case FallBand.Hurt:
                {
                    float t = Mathf.InverseLerp(S.hurtHeight, S.severeHeight, height);
                    dipVel -= Mathf.Lerp(7.5f, 10f, t) * k;
                    shake = Mathf.Max(shake, Mathf.Lerp(0.5f, 0.8f, t) * k);
                    red = Mathf.Max(red, Mathf.Lerp(0.6f, 0.9f, t));
                    blur = Mathf.Max(blur, Mathf.Lerp(0.5f, 0.8f, t));
                    break;
                }
                case FallBand.Severe:
                    downHold = S.severeDownSeconds;
                    shake = Mathf.Max(shake, 1f * k);
                    red = 1f;
                    blur = 1f;
                    dim = 1f;
                    break;
                case FallBand.Fatal:
                    break; // OnDied handles it
            }
        }

        void OnDied(string cause)
        {
            deathT = 0f;
            controller?.SetControlEnabled(false);
            // How far the eyes are above the ground: the view goes all the way down.
            deathDrop = cam != null ? Mathf.Max(0.3f, cam.position.y - transform.position.y - 0.25f) : 1.4f;
            shake = 1f;
            red = 1f;
        }

        /// <summary>A jolt from outside a fall (an animal's hit, a scare): camera shake 0..1, a dip of the view
        /// (metres, pushes the eyes down then springs back) and a red flash 0..1.</summary>
        public void Jolt(float shakeAmount, float dipAmount = 0f, float redAmount = 0f, float blurAmount = 0f)
        {
            shake = Mathf.Max(shake, shakeAmount * S.effectStrength);
            dipVel -= dipAmount * 9f;
            red = Mathf.Max(red, redAmount);
            blur = Mathf.Max(blur, blurAmount);
        }

        /// <summary>Everything back to normal (restart from a checkpoint).</summary>
        public void Clear()
        {
            dip = dipVel = downHold = down = shake = red = blur = dim = 0f;
            deathT = -1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // ---------------------------------------------------------------- per frame

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool dead = deathT >= 0f;
            if (dead) deathT += dt;

            // Landing dip: a stiff, well damped spring back to 0.
            dipVel += (-dip * 90f - dipVel * 14f) * dt;
            dip += dipVel * dt;
            dip = Mathf.Clamp(dip, -0.7f, 0.1f);

            // Severe: thrown down low, stays there, then gets up slowly.
            if (downHold > 0f) { downHold -= dt; down = Mathf.MoveTowards(down, 0.95f, dt * 6f); }
            else down = Mathf.MoveTowards(down, 0f, dt * 0.7f);

            shake = Mathf.MoveTowards(shake, 0f, dt * (dead ? 0.6f : 1.6f));
            red = Mathf.MoveTowards(red, 0f, dt / 1.6f);
            blur = Mathf.MoveTowards(blur, 0f, dt / 1.2f);
            dim = Mathf.MoveTowards(dim, 0f, dt / 6f);

            // Limp: a dip onto the bad leg every other step, and a little roll.
            float limp = fall != null ? fall.LimpAmount : 0f;
            float speed = 0f;
            if (controller != null)
            {
                var cc = controller.GetComponent<CharacterController>();
                if (cc != null) { Vector3 v = cc.velocity; v.y = 0f; speed = v.magnitude; }
            }
            limpPhase += speed / 0.72f * Mathf.PI * dt; // one dip per two steps: on the bad leg
            float limpDip = limp * Mathf.Clamp01(speed / 1.2f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(limpPhase)), 2f) * 0.05f;

            // Death: the view drops to the ground and rolls onto its side.
            float deathK = dead ? Mathf.SmoothStep(0f, 1f, deathT / 0.45f) : 0f;
            float deathRoll = dead ? Mathf.SmoothStep(0f, 1f, (deathT - 0.15f) / 0.7f) : 0f;

            ApplyCamera(-dip + down * 0.95f + limpDip + deathK * deathDrop, limp, deathRoll);
            ApplyScreen(dead);
        }

        void ApplyCamera(float lower, float limp, float deathRoll)
        {
            if (cam == null) return;
            // Climbing owns the camera offset outright: stay out of its way.
            if (FirstPersonBodyFix.Suspended)
            {
                offsetApplied = Vector3.zero;
                if (lookApplied != Vector3.zero && controller != null) controller.SetLookOffset(Vector3.zero);
                lookApplied = Vector3.zero;
                return;
            }
            Vector3 offset = Vector3.down * lower;
            FirstPersonBodyFix.CameraOffset += offset - offsetApplied;
            offsetApplied = offset;

            float t = Time.time;
            float s = shake * shake;
            Vector3 euler = new Vector3(
                (Mathf.PerlinNoise(t * 22f, 0.3f) - 0.5f) * 7f * s + down * 18f - dip * 45f + deathRoll * 25f,
                (Mathf.PerlinNoise(0.7f, t * 22f) - 0.5f) * 5f * s,
                (Mathf.PerlinNoise(t * 18f, 5.1f) - 0.5f) * 6f * s + Mathf.Sin(limpPhase) * 1.6f * limp + deathRoll * 78f);
            if (controller != null && (euler != lookApplied)) controller.SetLookOffset(euler);
            lookApplied = euler;
        }

        void RemoveCameraEffects()
        {
            FirstPersonBodyFix.CameraOffset -= offsetApplied;
            offsetApplied = Vector3.zero;
            if (controller != null && lookApplied != Vector3.zero) controller.SetLookOffset(Vector3.zero);
            lookApplied = Vector3.zero;
        }

        // ---------------------------------------------------------------- post-processing

        void BuildVolume()
        {
            var go = new GameObject("Injury Volume");
            go.hideFlags = HideFlags.DontSave;
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.weight = 1f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            vignette = profile.Add<Vignette>(false);
            color = profile.Add<ColorAdjustments>(false);
            dof = profile.Add<DepthOfField>(false);
            dof.mode.value = DepthOfFieldMode.Gaussian;
            dof.highQualitySampling.value = true;
            volume.sharedProfile = profile;
        }

        /// <summary>The island's own grading (the strongest other global volume): effects build on top of it.</summary>
        void ReadBase()
        {
            baseRead = true;
            float vigPrio = float.MinValue, colPrio = float.MinValue;
            foreach (Volume v in FindObjectsByType<Volume>())
            {
                if (v == volume || !v.isGlobal || v.sharedProfile == null) continue;
                if (v.priority > vigPrio && v.sharedProfile.TryGet(out Vignette vg))
                {
                    vigPrio = v.priority;
                    baseVignette = vg.intensity.overrideState ? vg.intensity.value : 0f;
                    baseSmooth = vg.smoothness.overrideState ? vg.smoothness.value : 0.4f;
                    baseVignetteColor = vg.color.overrideState ? vg.color.value : Color.black;
                }
                if (v.priority > colPrio && v.sharedProfile.TryGet(out ColorAdjustments ca))
                {
                    colPrio = v.priority;
                    baseExposure = ca.postExposure.overrideState ? ca.postExposure.value : 0f;
                    baseSaturation = ca.saturation.overrideState ? ca.saturation.value : 0f;
                }
            }
        }

        void ApplyScreen(bool dead)
        {
            if (volume == null) { BuildVolume(); baseRead = false; }
            if (!baseRead) ReadBase();
            float k = S.effectStrength;
            float hp = health != null ? health.Fraction : 1f;
            float low = S.lowHealthStart > 0f ? Mathf.Clamp01((S.lowHealthStart - hp) / S.lowHealthStart) : 0f;
            if (dead) low = 1f;

            // Edges: red after a hit, a dark red rim while hurt.
            float edge = Mathf.Max(red * 0.9f, low * 0.55f) * k;
            vignette.intensity.overrideState = vignette.color.overrideState = vignette.smoothness.overrideState = edge > 0.005f;
            vignette.intensity.value = Mathf.Lerp(baseVignette, Mathf.Max(baseVignette, 0.52f), edge);
            vignette.smoothness.value = Mathf.Lerp(baseSmooth, 0.75f, edge);
            vignette.color.value = Color.Lerp(baseVignetteColor, new Color(0.42f, 0.02f, 0.02f), Mathf.Clamp01(Mathf.Max(red, low * 0.6f)));

            // Dim and drain colour: severe falls and low health.
            float darken = Mathf.Max(dim, low * 0.35f) * k;
            float drain = Mathf.Max(dim * 0.6f, low) * k;
            color.postExposure.overrideState = darken > 0.005f;
            color.postExposure.value = baseExposure - 1.6f * darken;
            color.saturation.overrideState = drain > 0.005f;
            color.saturation.value = Mathf.Max(-100f, baseSaturation - 45f * drain);

            // Blur: the world swims for a moment after a hard landing.
            float b = (dead ? Mathf.Clamp01(deathT) : blur) * k;
            dof.active = b > 0.01f;
            dof.gaussianStart.overrideState = dof.gaussianEnd.overrideState = dof.gaussianMaxRadius.overrideState = dof.mode.overrideState = dof.active;
            dof.gaussianStart.value = Mathf.Lerp(12f, 0.2f, b);
            dof.gaussianEnd.value = Mathf.Lerp(40f, 2.5f, b);
            dof.gaussianMaxRadius.value = Mathf.Lerp(0.5f, 1.5f, b);
        }

        // ---------------------------------------------------------------- death screen

        void OnGUI()
        {
            if (deathT < 0f) return;
            GUI.depth = -2000; // above the HUD and the wake-up intro
            if (black == null)
            {
                black = new Texture2D(1, 1);
                black.SetPixel(0, 0, Color.black);
                black.Apply();
            }
            float fade = Mathf.Clamp01((deathT - 0.8f) / 1.5f);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), black);
            GUI.color = old;
            if (deathT < 2.6f) return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(22, Screen.height / 22), alignment = TextAnchor.MiddleCenter };
                titleStyle.normal.textColor = new Color(0.85f, 0.82f, 0.78f);
                buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.Max(14, Screen.height / 48) };
            }
            float a = Mathf.Clamp01((deathT - 2.6f) / 0.8f);
            GUI.color = new Color(1f, 1f, 1f, a);
            string cause = health != null && !string.IsNullOrEmpty(health.DeathCause) ? health.DeathCause : "You didn't survive";
            GUI.Label(new Rect(0f, Screen.height * 0.36f, Screen.width, Screen.height * 0.1f), cause, titleStyle);
            float w = Mathf.Min(300f, Screen.width * 0.3f), h = Mathf.Max(38f, Screen.height / 20f);
            float x = (Screen.width - w) / 2f, y = Screen.height * 0.52f;
            if (a > 0.5f)
            {
                if (GUI.Button(new Rect(x, y, w, h), "Restart from last checkpoint", buttonStyle))
                {
                    var cp = GetComponent<PlayerCheckpoints>();
                    if (cp != null) cp.Restart(); else { Clear(); health?.Revive(); controller?.SetControlEnabled(true); }
                }
                if (GUI.Button(new Rect(x, y + h + 12f, w, h), "Main Menu", buttonStyle))
                {
                    Clear();
                    SceneLoader.LoadChapter(ChapterId.MainMenu);
                }
            }
            GUI.color = old;
        }

    }
}
