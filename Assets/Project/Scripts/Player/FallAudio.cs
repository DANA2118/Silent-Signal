using System;
using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>What a fall sounds like, from the inside, scaled by how far he fell.
    ///
    ///  - Impact: the body hitting the ground (lower and heavier the higher the fall), his feet and hands on the real
    ///    surface recordings (sand, rock, grass via PlayerFootsteps), sand spray / scree / rustle, and from a severe
    ///    height a bone crack under it.
    ///  - Voice: a short "ugh" to a strained "agh" on a hurt landing, then a sharp breath through the teeth. A severe
    ///    fall knocks the wind out of him: the breath is forced out, a second of nothing, a desperate gasp, a groan.
    ///    A fatal fall cuts the breath off.
    ///  - After: laboured breathing, ringing ears, the world going dull (listener volume ducked; his own body sounds
    ///    stay), a heartbeat; small pained breaths and a dragged foot while limping. Death: everything fades, the
    ///    heartbeat slows and stops.
    ///  - Water: a plunge and bubbles, bigger the higher the drop. Safe landings are left to PlayerFootsteps.
    ///
    /// Any clip set in PlayerSurvivalSettings replaces the generated one.</summary>
    [DefaultExecutionOrder(1210)]
    public class FallAudio : MonoBehaviour
    {
        PlayerSurvivalSettings S => PlayerSurvivalSettings.Instance;

        FallDamage fall;
        PlayerHealth health;
        PlayerFootsteps steps;

        AudioSource impact, voice, breath, ring, heart;
        readonly AudioSource[] layers = new AudioSource[5]; // impact layers each keep their own pitch
        int nextLayer;
        readonly List<(float at, Action play)> pending = new List<(float, Action)>();

        float breathLevel, breathHold, breathPitch = 1f;
        float ringLevel, ringHold;
        float heartLevel, heartHold;
        float duck = 1f, duckTarget = 1f, duckHold, duckRecover = 0.2f;
        bool ducking;
        float dyingT = -1f;
        float limpPhase, lastLimpVoice;
        Vector3 lastPos;
        bool limpPlanted;

        void OnEnable()
        {
            if (fall == null) fall = GetComponent<FallDamage>();
            if (health == null) health = GetComponent<PlayerHealth>();
            if (fall != null) { fall.Landed -= OnLanded; fall.Landed += OnLanded; }
            if (health != null)
            {
                health.Died -= OnDied; health.Died += OnDied;
                health.Revived -= Clear; health.Revived += Clear;
            }
        }

        void OnDisable()
        {
            if (fall != null) fall.Landed -= OnLanded;
            if (health != null) { health.Died -= OnDied; health.Revived -= Clear; }
            RestoreHearing();
        }

        void Start()
        {
            steps = GetComponent<PlayerFootsteps>();
            Camera c = GetComponentInChildren<Camera>();
            GameObject host = c != null ? c.gameObject : gameObject;
            for (int i = 0; i < layers.Length; i++) layers[i] = Source(host, false);
            impact = layers[0];
            voice = Source(host, false);
            breath = Source(host, true);
            ring = Source(host, true);
            heart = Source(host, true);
            breath.clip = Pick(S.heavyBreathing, Synth.PainBreathing);
            ring.clip = Pick(S.earRinging, Synth.Ringing);
            heart.clip = Pick(S.heartbeat, Synth.Heartbeat);
        }

        static AudioSource Source(GameObject host, bool loop)
        {
            var a = host.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            a.volume = loop ? 0f : 1f;
            a.ignoreListenerVolume = true; // his own body: heard even while the world goes dull
            return a;
        }

        static AudioClip Pick(AudioClip recorded, AudioClip generated) => recorded != null ? recorded : generated;

        // ---------------------------------------------------------------- moments

        void OnLanded(float h, FallBand band)
        {
            if (impact == null) return;
            PlayerSurvivalSettings s = S;
            // 0 at the hurt threshold .. 1 at a fatal height: how hard everything is.
            float sev = Mathf.InverseLerp(s.hurtHeight, s.deathHeight + 2f, h);
            bool dead = health != null && health.Dead;
            switch (band)
            {
                case FallBand.Water: Water(h); return;
                case FallBand.Safe: return; // PlayerFootsteps: the landing grunt and the step
                case FallBand.Hurt:
                {
                    float t = Mathf.InverseLerp(s.hurtHeight, s.severeHeight, h);
                    Impact(sev, false);
                    if (dead) { Later(0.04f, () => Say(Pick(s.windKnockedOut, Synth.BreathCut), 0.9f)); Dying(); break; }
                    int level = t < 0.34f ? 0 : t < 0.67f ? 1 : 2;
                    Later(Mathf.Lerp(0.06f, 0.1f, t), () => Say(Pick(s.hurtVoice, Synth.HurtVoice(level)), Mathf.Lerp(0.6f, 0.9f, t), UnityEngine.Random.Range(0.96f, 1.04f)));
                    if (t > 0.3f) Later(Mathf.Lerp(0.85f, 1.1f, t), () => Say(Pick(s.painHiss, Synth.PainHiss), Mathf.Lerp(0.35f, 0.6f, t)));
                    Breathe(Mathf.Lerp(0.35f, 0.55f, t), Mathf.Lerp(6f, 12f, t), Mathf.Lerp(1.02f, 1.1f, t), 1.3f);
                    if (t > 0.5f) Ring(Mathf.Lerp(0.04f, 0.09f, t), 1.5f);
                    Duck(Mathf.Lerp(0.85f, 0.7f, t), 0.6f, 0.5f);
                    break;
                }
                case FallBand.Severe:
                {
                    float t = Mathf.InverseLerp(s.severeHeight, s.deathHeight, h);
                    Impact(sev, true);
                    if (dead) { Later(0.04f, () => Say(Pick(s.windKnockedOut, Synth.BreathCut), 1f)); Dying(); break; }
                    // Wind knocked out: breath forced out, a moment of nothing, a gasp (or two), a groan.
                    Later(0.05f, () => Say(Pick(s.windKnockedOut, Synth.KnockedOut), Mathf.Lerp(0.8f, 1f, t)));
                    float gaspAt = Mathf.Lerp(1.0f, 1.6f, t);
                    Later(gaspAt, () => Say(Pick(s.gasp, Synth.Gasp(0)), Mathf.Lerp(0.75f, 0.95f, t)));
                    Later(gaspAt + 0.75f, () => Say(Pick(s.gasp, Synth.Gasp(1)), Mathf.Lerp(0.45f, 0.6f, t), 1.05f));
                    Later(gaspAt + 1.6f, () => Say(Pick(s.groan, Synth.Groan), Mathf.Lerp(0.55f, 0.85f, t), UnityEngine.Random.Range(0.95f, 1.02f)));
                    // Breathing comes in once he has his breath back.
                    Later(gaspAt + 1.2f, () => Breathe(Mathf.Lerp(0.55f, 0.75f, t), Mathf.Lerp(22f, 32f, t), Mathf.Lerp(1.12f, 1.2f, t), 0.8f));
                    Ring(Mathf.Lerp(0.12f, 0.22f, t), Mathf.Lerp(4f, 8f, t));
                    Heart(Mathf.Lerp(0.45f, 0.65f, t), Mathf.Lerp(6f, 10f, t));
                    Duck(Mathf.Lerp(0.5f, 0.3f, t), Mathf.Lerp(1.2f, 2f, t), Mathf.Lerp(0.15f, 0.1f, t));
                    break;
                }
                case FallBand.Fatal:
                    Impact(1f, true);
                    Later(0.03f, () => Say(Pick(s.windKnockedOut, Synth.BreathCut), 1f));
                    Dying();
                    break;
            }
        }

        /// <summary>The ground: body, feet, hands, the surface giving way, and from a severe height a bone.</summary>
        void Impact(float sev, bool severe)
        {
            PlayerSurvivalSettings s = S;
            if (steps == null) steps = GetComponent<PlayerFootsteps>();
            float rand = UnityEngine.Random.Range(0.97f, 1.03f);
            PlayOn(impact, Pick(s.bodyImpact, Synth.Thump(UnityEngine.Random.Range(0, 2))), Mathf.Lerp(0.55f, 1f, sev), Mathf.Lerp(1.08f, 0.8f, sev) * rand);
            // Feet: both strike almost together; harder the higher.
            if (steps != null)
            {
                steps.PlayScuff(Mathf.Lerp(0.7f, 1f, sev));
                Later(0.06f, () => steps.PlayScuff(Mathf.Lerp(0.5f, 0.9f, sev)));
            }
            PlayerFootsteps.Surface surface = steps != null ? steps.SurfaceUnder : PlayerFootsteps.Surface.Rock;
            AudioClip debris = surface switch
            {
                PlayerFootsteps.Surface.Sand => Synth.SandSpray,
                PlayerFootsteps.Surface.Grass => Synth.Rustle,
                _ => SynthAudio.Scree,
            };
            float debrisVol = Mathf.Lerp(0.2f, 0.65f, sev) * (surface == PlayerFootsteps.Surface.Rock ? 0.6f : 1f);
            Later(0.02f, () => PlayOn(impact, debris, debrisVol, Mathf.Lerp(1.1f, 0.9f, sev)));
            if (!severe) return;
            // Thrown down: hands slap the ground, the body rolls over it.
            if (steps != null)
            {
                Later(0.13f, () => steps.PlayHand(Mathf.Lerp(0.6f, 0.9f, sev)));
                Later(0.2f, () => steps.PlayHand(Mathf.Lerp(0.4f, 0.7f, sev)));
                Later(0.38f, () => steps.PlayScuff(Mathf.Lerp(0.4f, 0.7f, sev)));
            }
            Later(0.01f, () => PlayOn(impact, Pick(s.boneCrack, Synth.Crack(UnityEngine.Random.Range(0, 2))), Mathf.Lerp(0.3f, 0.85f, sev), UnityEngine.Random.Range(0.92f, 1.08f)));
        }

        void Water(float h)
        {
            if (h < 1f) return; // wading in, a hop: the footsteps' splashes cover it
            float k = Mathf.InverseLerp(1f, 10f, h);
            PlayOn(impact, Pick(S.waterPlunge, Synth.Plunge), Mathf.Lerp(0.35f, 1f, k), Mathf.Lerp(1.15f, 0.85f, k));
            AudioClip splash = PlayerFootsteps.Splash(true);
            if (splash != null) PlayOn(impact, splash, Mathf.Lerp(0.4f, 0.9f, k), Mathf.Lerp(1.05f, 0.85f, k));
            if (h > 2.5f) Later(0.25f, () => Say(Synth.BreathCatch, Mathf.Lerp(0.3f, 0.6f, k)));
        }

        void OnDied(string cause)
        {
            // A fall plays its own impact (OnLanded follows); any other death still fades out the same way.
            Dying();
        }

        void Dying()
        {
            if (dyingT >= 0f) return;
            dyingT = 0f;
            breathLevel = 0f; breathHold = 0f;
            Ring(0.25f, 3.5f);
            heartLevel = 0.7f; heartHold = 99f;
            pending.RemoveAll(p => p.at > Time.time + 0.1f); // no gasp, no groan
            Duck(0f, 0.15f, 0.35f, true);
        }

        /// <summary>Back to normal: silence the body, the world comes back (restart from a checkpoint).</summary>
        public void Clear()
        {
            pending.Clear();
            breathLevel = breathHold = ringLevel = ringHold = heartLevel = heartHold = 0f;
            breathPitch = 1f;
            dyingT = -1f;
            if (voice != null) voice.Stop();
            foreach (AudioSource a in layers) if (a != null) a.Stop();
            foreach (AudioSource a in new[] { breath, ring, heart }) if (a != null) { a.volume = 0f; a.Stop(); }
            RestoreHearing();
        }

        // ---------------------------------------------------------------- helpers

        void Later(float seconds, Action play) => pending.Add((Time.time + seconds, play));

        /// <summary>An impact layer on the next free source (a source's pitch applies to everything it is playing).</summary>
        void PlayOn(AudioSource unused, AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null || layers[0] == null) return;
            AudioSource a = layers[nextLayer];
            nextLayer = (nextLayer + 1) % layers.Length;
            a.Stop();
            a.clip = clip;
            a.pitch = pitch;
            a.volume = Mathf.Clamp01(volume) * S.volume;
            a.Play();
        }

        void Say(AudioClip clip, float volume, float pitch = 1f)
        {
            if (voice == null || clip == null) return;
            if (dyingT >= 0f && clip != Synth.BreathCut && clip != S.windKnockedOut) return;
            voice.Stop(); // one mouth: a new sound replaces the last
            voice.pitch = pitch;
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume) * S.volume;
            voice.Play();
        }

        void Breathe(float level, float seconds, float pitch, float fadeIn)
        {
            if (dyingT >= 0f) return;
            breathLevel = Mathf.Max(breathLevel, level);
            breathHold = Mathf.Max(breathHold, seconds);
            breathPitch = Mathf.Max(breathPitch, pitch);
            breathFadeIn = fadeIn;
        }
        float breathFadeIn = 1f;

        void Ring(float level, float seconds) { ringLevel = Mathf.Max(ringLevel, level); ringHold = Mathf.Max(ringHold, seconds); }
        void Heart(float level, float seconds) { heartLevel = Mathf.Max(heartLevel, level); heartHold = Mathf.Max(heartHold, seconds); }

        /// <summary>The world goes dull: listener volume down to <paramref name="to"/>, held, then back.</summary>
        void Duck(float to, float hold, float recoverPerSecond, bool force = false)
        {
            if (!force && dyingT >= 0f) return;
            duckTarget = Mathf.Min(force ? to : duckTarget, to);
            duckHold = Mathf.Max(duckHold, hold);
            duckRecover = recoverPerSecond;
            ducking = true;
        }

        void RestoreHearing()
        {
            if (ducking || duck < 1f) AudioListener.volume = 1f;
            duck = duckTarget = 1f;
            duckHold = 0f;
            ducking = false;
        }

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            float dt = Time.deltaTime;
            float now = Time.time;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i].at > now) continue;
                Action a = pending[i].play;
                pending.RemoveAt(i--);
                a();
            }
            if (breath == null) return;

            bool dying = dyingT >= 0f;
            if (dying) dyingT += dt;
            float hp = health != null ? health.Fraction : 1f;

            // Breathing: holds, then settles (slower and quieter) as he recovers.
            breathHold = Mathf.Max(0f, breathHold - dt);
            if (breathHold <= 0f) breathLevel = Mathf.MoveTowards(breathLevel, 0f, dt * 0.12f);
            breathPitch = Mathf.MoveTowards(breathPitch, 1f, dt * 0.006f);
            float lowHpBreath = !dying && hp < 0.35f ? Mathf.InverseLerp(0.35f, 0.1f, hp) * 0.3f : 0f;
            Fade(breath, Mathf.Max(breathLevel, lowHpBreath), dt, breathLevel > breath.volume ? 1f / Mathf.Max(0.1f, breathFadeIn) : 0.5f);
            breath.pitch = breathPitch;

            ringHold = Mathf.Max(0f, ringHold - dt);
            if (ringHold <= 0f) ringLevel = Mathf.MoveTowards(ringLevel, 0f, dt * 0.05f);
            Fade(ring, ringLevel, dt, 2f);

            // Heartbeat: after a severe fall, and while health is low. Dying: it slows, softens and stops.
            heartHold = Mathf.Max(0f, heartHold - dt);
            if (heartHold <= 0f) heartLevel = Mathf.MoveTowards(heartLevel, 0f, dt * 0.08f);
            float lowHpHeart = !dying ? Mathf.Clamp01((0.4f - hp) / 0.4f) * 0.45f : 0f;
            float beat = Mathf.Max(heartLevel, lowHpHeart);
            float pitch = Mathf.Lerp(1f, 1.3f, Mathf.Clamp01(Mathf.Max(heartLevel, (0.5f - hp) * 2f)));
            if (dying)
            {
                beat = heartLevel * Mathf.Clamp01(1f - (dyingT - 1.5f) / 2.5f);
                pitch = Mathf.Lerp(1.3f, 0.62f, Mathf.Clamp01(dyingT / 4f));
            }
            Fade(heart, beat, dt, 1.2f);
            heart.pitch = pitch;

            // Hearing.
            if (ducking)
            {
                duckHold = Mathf.Max(0f, duckHold - dt);
                if (dying) duck = Mathf.MoveTowards(duck, 0f, dt * duckRecover);
                else if (duckHold > 0f) duck = Mathf.MoveTowards(duck, duckTarget, dt * 6f);
                else
                {
                    duck = Mathf.MoveTowards(duck, 1f, dt * duckRecover);
                    duckTarget = duck;
                    if (duck >= 1f) ducking = false;
                }
                AudioListener.volume = duck;
            }

            Limp(dt);
        }

        /// <summary>While limping: the bad foot drags, and now and then it hurts to put weight on it.</summary>
        void Limp(float dt)
        {
            Vector3 moved = transform.position - lastPos; moved.y = 0f;
            lastPos = transform.position;
            if (fall == null || !fall.Limping || dyingT >= 0f || dt <= 0f) { limpPlanted = false; return; }
            float speed = moved.magnitude / dt;   // how far he really went (any mover), not one Move call's velocity
            if (speed > 8f) return;               // a teleport
            if (speed < 0.3f) return;
            limpPhase += speed / 0.72f * Mathf.PI * dt; // one cycle per two steps (0.72 m stride, as the head bob)
            bool planted = Mathf.Sin(limpPhase) > 0.7f;
            if (planted && !limpPlanted)
            {
                float k = fall.LimpAmount;
                if (steps != null) steps.PlayScuff(0.22f * k);
                if (Time.time - lastLimpVoice > 1.6f && UnityEngine.Random.value < 0.4f * k)
                {
                    lastLimpVoice = Time.time;
                    Say(Pick(S.limpPain, Synth.LimpPain), 0.35f * k, UnityEngine.Random.Range(0.95f, 1.06f));
                }
            }
            limpPlanted = planted;
        }

        void Fade(AudioSource a, float target, float dt, float rate)
        {
            target = Mathf.Clamp01(target) * S.volume;
            a.volume = Mathf.MoveTowards(a.volume, target, dt * rate);
            if (a.volume > 0.001f && !a.isPlaying) a.Play();
            else if (a.volume <= 0.001f && a.isPlaying) a.Stop();
        }

        // ================================================================ generated sounds

        /// <summary>Generated stand-ins, built once on first use: a small formant voice (glottal pulses through vocal
        /// tract resonances, with jitter and breath), and filtered-noise bodies, ground and water.</summary>
        static class Synth
        {
            const int Rate = 44100;
            static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

            // ---------- impacts

            public static AudioClip Thump(int v) => Get("Body impact " + v, 0.7f, 30 + v, d =>
            {
                var r = Rng(30 + v);
                var lp = Biquad.LowPass(380f + v * 60f, 0.8f);
                var slapBp = Biquad.BandPass(1100f + v * 250f, 1.4f);
                float ph = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    float f = 42f + 70f * Mathf.Exp(-t * 22f);           // chest and ground: a falling low thud
                    ph += f / Rate;
                    float low = Mathf.Sin(2f * Mathf.PI * ph) * Mathf.Exp(-t * 9f);
                    float n = Noise(r);
                    float body = lp.Run(n) * Mathf.Exp(-t * 18f) * 3f;   // weight
                    float slap = slapBp.Run(n) * Mathf.Exp(-t * 70f) * 1.2f; // clothes and skin on the surface
                    d[i] = SoftClip(low * 1.3f + body + slap);
                }
            });

            public static AudioClip Crack(int v) => Get("Bone crack " + v, 0.18f, 40 + v, d =>
            {
                var r = Rng(40 + v);
                var hp = Biquad.HighPass(1800f, 0.7f);
                var res1 = Biquad.BandPass(2500f + 400f * v, 12f);
                var res2 = Biquad.BandPass(3900f - 300f * v, 14f);
                float[] clicks = v == 0 ? new[] { 0f, 0.011f, 0.024f } : new[] { 0f, 0.016f };
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    float x = 0f;
                    foreach (float c in clicks) { float u = t - c; if (u >= 0f && u < 0.004f) x += Noise(r) * Mathf.Exp(-u * 1500f) * (c == 0f ? 1f : 0.6f); }
                    float snap = hp.Run(x);
                    d[i] = snap * 0.8f + res1.Run(x) * 4f + res2.Run(x) * 3f;
                }
            });

            public static AudioClip SandSpray => Get("Sand spray", 0.6f, 50, d =>
            {
                var r = Rng(50);
                var bp = Biquad.BandPass(5200f, 0.8f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    float grain = r.NextDouble() < 0.06 * Math.Exp(-t * 6) ? Noise(r) * 3f : Noise(r) * 0.15f; // grains
                    d[i] = bp.Run(grain) * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t / 0.01f);
                }
            });

            public static AudioClip Rustle => Get("Grass rustle", 0.5f, 51, d =>
            {
                var r = Rng(51);
                var bp = Biquad.BandPass(3500f, 0.9f);
                float am = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    am += ((float)r.NextDouble() - am) * 0.002f; // uneven crackle of blades
                    d[i] = bp.Run(Noise(r)) * (0.4f + am * 1.4f) * Mathf.Exp(-t * 7f) * Mathf.Clamp01(t / 0.008f);
                }
            });

            public static AudioClip Plunge => Get("Water plunge", 1.6f, 60, d =>
            {
                var r = Rng(60);
                var lp = Biquad.LowPass(2200f, 0.7f);
                var lp2 = Biquad.LowPass(500f, 0.7f);
                float ph = 0f;
                var bubbles = new List<(float at, float f, float dur)>();
                for (int b = 0; b < 26; b++) bubbles.Add((0.12f + (float)r.NextDouble() * 1.1f, 350f + (float)r.NextDouble() * 900f, 0.02f + (float)r.NextDouble() * 0.05f));
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    ph += (60f + 60f * Mathf.Exp(-t * 15f)) / Rate;
                    float whump = Mathf.Sin(2f * Mathf.PI * ph) * Mathf.Exp(-t * 8f);
                    float n = Noise(r);
                    float crash = lp.Run(n) * Mathf.Exp(-t * 4.5f) * Mathf.Clamp01(t / 0.006f) * 1.4f;
                    float under = lp2.Run(n) * Mathf.Exp(-t * 2.5f) * 1.5f;       // muffled churn as he goes under
                    float bub = 0f;
                    foreach (var b in bubbles)
                    {
                        float u = t - b.at;
                        if (u < 0f || u > b.dur) continue;
                        float f = b.f * (1f + u / b.dur * 0.6f);                   // bubbles rise in pitch as they form
                        bub += Mathf.Sin(2f * Mathf.PI * f * u) * Mathf.Sin(Mathf.PI * u / b.dur) * 0.35f;
                    }
                    d[i] = SoftClip(whump + crash + under + bub * Mathf.Exp(-t * 1.2f));
                }
            });

            // ---------- voice

            static readonly Vector3 Uh = new Vector3(600f, 1100f, 2450f);
            static readonly Vector3 Ah = new Vector3(760f, 1220f, 2550f);
            static readonly Vector3 Oh = new Vector3(460f, 830f, 2500f);
            static readonly Vector3 Mm = new Vector3(280f, 1300f, 2300f);
            static readonly Vector3 Nn = new Vector3(300f, 1600f, 2600f);

            /// <summary>0: a short "ugh", 1: "uhh!", 2: a strained "agh".</summary>
            public static AudioClip HurtVoice(int level) => Get("Hurt voice " + level, new[] { 0.32f, 0.45f, 0.62f }[level], 70 + level, d =>
            {
                float dur = d.Length / (float)Rate;
                float f0a = new[] { 128f, 150f, 178f }[level], f0b = new[] { 98f, 104f, 112f }[level];
                Vector3 vowel = level == 0 ? Uh : Vector3.Lerp(Uh, Ah, level / 2f);
                Voice(d, 70 + level,
                    t => Mathf.Lerp(f0a, f0b, Mathf.Pow(t / dur, 0.7f)) + (level == 2 && t > dur * 0.65f ? -14f : 0f), // the voice breaks at the end
                    t => Mathf.Clamp01(t / 0.018f) * Mathf.Exp(-Mathf.Max(0f, t - dur * 0.35f) * (4.5f - level)),
                    t => Mathf.Lerp(0.55f, 0.3f, Mathf.Clamp01(t / 0.05f)) + level * 0.05f,
                    t => vowel,
                    2600f + level * 1000f);
            });

            public static AudioClip PainHiss => Get("Pain hiss", 0.6f, 80, d =>
            {
                var r = Rng(80);
                var s1 = Biquad.BandPass(6300f, 2.2f);
                var s2 = Biquad.BandPass(3300f, 3f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.SmoothStep(0f, 1f, t / 0.42f) * (t > 0.48f ? Mathf.Exp(-(t - 0.48f) * 60f) : 1f); // drawn in, then caught
                    float n = Noise(r);
                    d[i] = (s1.Run(n) + s2.Run(n) * 0.35f) * env;
                }
            });

            public static AudioClip KnockedOut => Get("Wind knocked out", 0.42f, 90, d =>
            {
                float dur = d.Length / (float)Rate;
                Voice(d, 90, t => Mathf.Lerp(118f, 86f, t / dur),
                    t => Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t * 7f),
                    t => 0.85f,
                    t => Vector3.Lerp(Uh, Oh, t / dur), 3200f);
            });

            /// <summary>The breath cut off: an impact that ends him.</summary>
            public static AudioClip BreathCut => Get("Breath cut", 0.12f, 91, d =>
            {
                float dur = d.Length / (float)Rate;
                Voice(d, 91, t => 112f, t => Mathf.Clamp01(t / 0.005f) * (t > dur - 0.012f ? 0f : 1f), t => 0.8f, t => Uh, 3200f);
            });

            public static AudioClip BreathCatch => Get("Breath catch", 0.35f, 92, d =>
            {
                float dur = d.Length / (float)Rate;
                Voice(d, 92, t => 200f, t => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / dur)) * (t > dur * 0.8f ? 0.3f : 1f), t => 0.92f, t => Ah, 4500f);
            });

            /// <summary>0: the first desperate gasp, 1: a shorter one after it.</summary>
            public static AudioClip Gasp(int v) => Get("Gasp " + v, v == 0 ? 0.62f : 0.42f, 100 + v, d =>
            {
                float dur = d.Length / (float)Rate;
                Voice(d, 100 + v,
                    t => 260f + 40f * t,                                                 // a thin wheeze in the throat
                    t => Mathf.SmoothStep(0f, 1f, t / (dur * 0.35f)) * (t > dur * 0.82f ? Mathf.Exp(-(t - dur * 0.82f) * 90f) : 1f), // caught at the end
                    t => 0.9f,
                    t => Vector3.Lerp(Uh, Ah, t / dur) * 1.08f,
                    5200f);
            });

            public static AudioClip Groan => Get("Groan", 1.5f, 110, d =>
            {
                float dur = d.Length / (float)Rate;
                Voice(d, 110,
                    t => Mathf.Lerp(108f, 84f, t / dur) + Mathf.Sin(t * 2f * Mathf.PI * 4.6f) * 2.5f,
                    t => Mathf.SmoothStep(0f, 1f, t / 0.25f) * Mathf.SmoothStep(0f, 1f, (dur - t) / 0.45f),
                    t => 0.35f,
                    t =>
                    {
                        float u = t / dur;   // "mm" opening to "oh", closing to "mm"
                        return u < 0.35f ? Vector3.Lerp(Mm, Oh, u / 0.35f) : u < 0.7f ? Oh : Vector3.Lerp(Oh, Mm, (u - 0.7f) / 0.3f);
                    },
                    1900f);
            });

            public static AudioClip LimpPain => Get("Limp pain", 0.2f, 120, d =>
            {
                float dur = d.Length / (float)Rate;
                Voice(d, 120, t => Mathf.Lerp(150f, 122f, t / dur), t => Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 14f), t => 0.5f, t => Nn, 2200f);
            });

            // ---------- loops

            public static AudioClip PainBreathing => Get("Pained breathing", 9f, 130, d =>
            {
                // Irregular cycles: a quick, shaky inhale, a longer shuddering exhale, sometimes a voiced edge.
                var r = Rng(130);
                var inF = new FormantSet(); var exF = new FormantSet();
                var hp = Biquad.HighPass(250f, 0.7f);
                float t0 = 0.05f, dur = d.Length / (float)Rate;
                var cycles = new List<(float s, float inD, float gap, float exD, float voiced)>();
                while (t0 < dur - 1.6f)
                {
                    float inD = 0.45f + (float)r.NextDouble() * 0.3f, gap = 0.05f + (float)r.NextDouble() * 0.1f, exD = 0.6f + (float)r.NextDouble() * 0.45f;
                    cycles.Add((t0, inD, gap, exD, r.NextDouble() < 0.35 ? 0.18f : 0f));
                    t0 += inD + gap + exD + 0.12f + (float)r.NextDouble() * 0.25f;
                }
                int c = 0;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    while (c < cycles.Count - 1 && t > cycles[c].s + cycles[c].inD + cycles[c].gap + cycles[c].exD + 0.05f) c++;
                    var cy = cycles[c];
                    float u = t - cy.s;
                    float n = Noise(r);
                    float x = 0f;
                    if (u >= 0f && u < cy.inD)
                    {
                        float e = Mathf.Sin(Mathf.PI * u / cy.inD) * (1f + 0.25f * Mathf.Sin(u * 2f * Mathf.PI * 7f)); // shaky
                        x = hp.Run(inF.Run(n, Ah * 1.1f, 0.9f)) * e * 0.8f;
                    }
                    else if (u >= cy.inD + cy.gap && u < cy.inD + cy.gap + cy.exD)
                    {
                        float w = (u - cy.inD - cy.gap) / cy.exD;
                        float shudder = 1f - 0.45f * Mathf.Max(0f, Mathf.Sin(w * 2f * Mathf.PI * 9f));   // exhale shudders
                        float e = Mathf.Sin(Mathf.PI * Mathf.Pow(w, 0.6f)) * shudder;
                        float tone = cy.voiced > 0f ? Mathf.Sin(2f * Mathf.PI * 115f * t) * cy.voiced : 0f;
                        x = exF.Run(n * 1.3f + tone, Uh, 1f) * e;
                    }
                    else hp.Run(0f);
                    d[i] = x;
                }
            }, true);

            public static AudioClip Ringing => Get("Ear ringing", 3f, 140, d =>
            {
                // Whole cycles in the loop so it never clicks: 4400 Hz and a slightly detuned partner that beats.
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    d[i] = Mathf.Sin(2f * Mathf.PI * 4400f * t) * 0.8f + Mathf.Sin(2f * Mathf.PI * 4402f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 6600f * t) * 0.06f;
                }
            }, true, false);

            public static AudioClip Heartbeat => Get("Heartbeat", 0.85f, 150, d =>
            {
                var r = Rng(150);
                var lp = Biquad.LowPass(160f, 0.8f);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    float x = 0f;
                    if (t < 0.12f) x += Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Sin(Mathf.PI * t / 0.12f);
                    float u = t - 0.27f;
                    if (u > 0f && u < 0.1f) x += Mathf.Sin(2f * Mathf.PI * 66f * u) * Mathf.Sin(Mathf.PI * u / 0.1f) * 0.75f;
                    x += lp.Run(Noise(r)) * 2.2f * (t < 0.12f || (u > 0f && u < 0.1f) ? 1f : 0f);
                    d[i] = SoftClip(x * 1.6f); // a little saturation so small speakers still hear it
                }
            }, true);

            // ---------- the voice model

            /// <summary>Glottal pulses (with jitter and shimmer) plus breath noise through three formant resonators.</summary>
            static void Voice(float[] d, int seed, Func<float, float> f0, Func<float, float> amp, Func<float, float> breathiness, Func<float, Vector3> formants, float brightness)
            {
                var r = Rng(seed);
                var tract = new FormantSet();
                var tilt = Biquad.LowPass(brightness, 0.7f);
                var hp = Biquad.HighPass(70f, 0.7f);
                float phase = 0f, jitter = 0f, shimmer = 1f, prev = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    jitter += (Noise(r) * 0.03f - jitter) * 0.002f;
                    float f = Mathf.Max(40f, f0(t) * (1f + jitter));
                    phase += f / Rate;
                    if (phase >= 1f) { phase -= 1f; shimmer = 1f + Noise(r) * 0.1f; }
                    // Rosenberg-like pulse, differentiated: the buzz of the vocal folds with a natural spectral slope.
                    float g = phase < 0.6f ? 0.5f * (1f - Mathf.Cos(Mathf.PI * phase / 0.6f)) : Mathf.Cos(Mathf.PI * (phase - 0.6f) / 0.8f);
                    if (g < 0f) g = 0f;
                    float pulse = (g - prev) * 40f * shimmer;
                    prev = g;
                    float b = Mathf.Clamp01(breathiness(t));
                    float src = tilt.Run(pulse) * (1f - b) + Noise(r) * b * 0.9f;
                    d[i] = hp.Run(tract.Run(src, formants(t), 1f)) * amp(t);
                }
            }

            sealed class FormantSet
            {
                readonly Biquad f1 = new Biquad(), f2 = new Biquad(), f3 = new Biquad();
                Vector3 set = new Vector3(-1f, 0f, 0f);
                int count;
                public float Run(float x, Vector3 f, float gain)
                {
                    if (count-- <= 0 || (f - set).sqrMagnitude > 400f)
                    {
                        count = 64;
                        set = f;
                        f1.SetBandPass(f.x, f.x / 90f);
                        f2.SetBandPass(f.y, f.y / 110f);
                        f3.SetBandPass(f.z, f.z / 140f);
                    }
                    return (f1.Run(x) + f2.Run(x) * 0.55f + f3.Run(x) * 0.28f) * gain;
                }
            }

            // ---------- plumbing

            sealed class Biquad
            {
                float b0, b1, b2, a1, a2, x1, x2, y1, y2;

                public static Biquad LowPass(float f, float q) { var b = new Biquad(); b.Set(f, q, 0); return b; }
                public static Biquad HighPass(float f, float q) { var b = new Biquad(); b.Set(f, q, 1); return b; }
                public static Biquad BandPass(float f, float q) { var b = new Biquad(); b.Set(f, q, 2); return b; }
                public void SetBandPass(float f, float q) => Set(f, q, 2);

                void Set(float f, float q, int type)
                {
                    float w = 2f * Mathf.PI * Mathf.Clamp(f, 10f, Rate * 0.45f) / Rate, cs = Mathf.Cos(w), al = Mathf.Sin(w) / (2f * Mathf.Max(0.1f, q));
                    float a0 = 1f + al;
                    switch (type)
                    {
                        case 0: b0 = (1f - cs) / 2f; b1 = 1f - cs; b2 = b0; break;
                        case 1: b0 = (1f + cs) / 2f; b1 = -(1f + cs); b2 = b0; break;
                        default: b0 = al; b1 = 0f; b2 = -al; break;
                    }
                    b0 /= a0; b1 /= a0; b2 /= a0; a1 = -2f * cs / a0; a2 = (1f - al) / a0;
                }

                public float Run(float x)
                {
                    float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                    x2 = x1; x1 = x; y2 = y1; y1 = y;
                    return y;
                }
            }

            static System.Random Rng(int seed) => new System.Random(seed * 7919 + 17);
            static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
            static float SoftClip(float x) => x / (1f + Mathf.Abs(x));

            static AudioClip Get(string name, float seconds, int seed, Action<float[]> fill, bool loop = false, bool fadeEnds = true)
            {
                if (Cache.TryGetValue(name, out AudioClip cached) && cached != null) return cached;
                int n = Mathf.CeilToInt(seconds * Rate);
                var data = new float[n];
                fill(data);
                float peak = 1e-5f;
                for (int i = 0; i < n; i++) { if (float.IsNaN(data[i])) data[i] = 0f; peak = Mathf.Max(peak, Mathf.Abs(data[i])); }
                float norm = 0.9f / peak;
                int edge = fadeEnds ? Mathf.Min(n / 8, loop ? 2205 : 132) : 0;
                for (int i = 0; i < n; i++)
                {
                    float f = 1f;
                    if (edge > 0 && i < edge) f = i / (float)edge;
                    if (edge > 0 && i > n - edge) f = Mathf.Min(f, (n - i) / (float)edge);
                    data[i] *= norm * f;
                }
                AudioClip clip = AudioClip.Create(name + " (generated)", n, 1, Rate, false);
                clip.SetData(data, 0);
                Cache[name] = clip;
                return clip;
            }

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            static void ResetStatics() { Cache.Clear(); }
        }
    }
}
