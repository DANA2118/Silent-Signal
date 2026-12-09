using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>Sound effects synthesised at runtime (no recorded files needed): station switches and hum, radio
    /// static and tuning, the beacon fire, the rescue boat's diesel and horn, the tower's creaks and wire whistle,
    /// loose scree, crickets. Every clip is built once and cached. Loops cross-fade their ends so they never click.</summary>
    public static class SynthAudio
    {
        const int Rate = 44100;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() { cache.Clear(); }

        // ---------- public clips

        public static AudioClip LeverClunk => Get("Lever clunk", () => Shot(0.55f, 11, (t, r, s) =>
        {
            float thump = Mathf.Sin(2f * Mathf.PI * (70f + 40f * Mathf.Exp(-t * 30f)) * t) * Mathf.Exp(-t * 14f);
            float ring = (Mathf.Sin(2f * Mathf.PI * 910f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1473f * t) * 0.4f) * Mathf.Exp(-t * 22f);
            float click = Noise(r) * Mathf.Exp(-t * 160f);
            float latch = t > 0.07f ? Noise(r) * Mathf.Exp(-(t - 0.07f) * 220f) * 0.6f : 0f;
            return thump * 0.9f + ring * 0.25f + click * 0.7f + latch;
        }, lowpass: 0.5f));

        public static AudioClip RelayClick => Get("Relay click", () => Shot(0.18f, 12, (t, r, s) =>
            Noise(r) * Mathf.Exp(-t * 300f) * 0.8f + Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-t * 90f) * 0.25f +
            (t > 0.045f ? Noise(r) * Mathf.Exp(-(t - 0.045f) * 400f) * 0.5f : 0f)));

        public static AudioClip PlugClick => Get("Plug click", () => Shot(0.4f, 13, (t, r, s) =>
        {
            float scrape = t < 0.18f ? Noise(r) * 0.18f * Mathf.Sin(t / 0.18f * Mathf.PI) : 0f;
            float snap = t > 0.2f ? (Noise(r) * Mathf.Exp(-(t - 0.2f) * 350f) + Mathf.Sin(2f * Mathf.PI * 3100f * t) * Mathf.Exp(-(t - 0.2f) * 70f) * 0.3f) : 0f;
            return scrape + snap;
        }, lowpass: 0.6f));

        public static AudioClip Spark => Get("Spark", () => Shot(0.9f, 14, (t, r, s) =>
        {
            s[0] = r.NextDouble() < 0.004 * Mathf.Exp(-t * 3f) ? 1f : s[0] * 0.993f;
            float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 100f * t)) * 0.25f * Mathf.Exp(-t * 4f);
            return (Noise(r) * s[0] * 0.9f + buzz * (0.5f + 0.5f * s[0]));
        }));

        public static AudioClip BreakerTrip => Get("Breaker trip", () => Shot(1.4f, 15, (t, r, s) =>
        {
            float buzz = t < 0.9f ? (Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 100f * t)) * 0.3f + Noise(r) * 0.15f) * Mathf.Clamp01(t / 0.05f) : 0f;
            s[0] = r.NextDouble() < 0.003 ? 1f : s[0] * 0.99f;
            float bang = t > 0.9f ? (Noise(r) * Mathf.Exp(-(t - 0.9f) * 60f) + Mathf.Sin(2f * Mathf.PI * 60f * t) * Mathf.Exp(-(t - 0.9f) * 12f)) : 0f;
            return buzz * (0.7f + 0.3f * s[0]) + bang * 0.9f;
        }));

        public static AudioClip Hum => Get("Generator hum", () => Loop(2f, 16, (t, r, s) =>
        {
            float h = Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.35f +
                      Mathf.Sin(2f * Mathf.PI * 150f * t) * 0.18f + Mathf.Sin(2f * Mathf.PI * 300f * t) * 0.05f;
            s[0] += (Noise(r) - s[0]) * 0.02f;
            return h * 0.55f + s[0] * 0.8f;
        }));

        public static AudioClip Static => Get("Radio static", () => Loop(3f, 17, (t, r, s) =>
        {
            s[0] = r.NextDouble() < 0.0008 ? 1f : s[0] * 0.995f;
            float n = Noise(r);
            s[1] += (n - s[1]) * 0.35f;
            float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / 3f * 2f);
            return s[1] * 0.5f * swell + n * s[0] * 0.5f;
        }));

        public static AudioClip TuneSweep => Get("Tuning sweep", () => Shot(0.7f, 18, (t, r, s) =>
        {
            float f = Mathf.Lerp(2600f, 300f, t / 0.7f);
            s[0] += f / Rate;
            float whistle = Mathf.Sin(2f * Mathf.PI * s[0]) * 0.3f;
            return (Noise(r) * 0.4f + whistle) * Mathf.Sin(Mathf.Clamp01(t / 0.7f) * Mathf.PI);
        }, lowpass: 0.55f));

        /// <summary>A weather-fax warble under static: a station sending data, not a voice.</summary>
        public static AudioClip WeatherFax => Get("Weather fax", () => Loop(2f, 19, (t, r, s) =>
        {
            float f = (Mathf.FloorToInt(t * 16f) % 3) switch { 0 => 1500f, 1 => 2300f, _ => 1900f };
            s[0] += f / Rate;
            s[1] += (Noise(r) - s[1]) * 0.3f;
            return Mathf.Sin(2f * Mathf.PI * s[0]) * 0.28f + s[1] * 0.35f;
        }));

        /// <summary>Automatic beacon: slow morse beeps over noise.</summary>
        public static AudioClip StationBeeps => Get("Station beeps", () => Loop(4f, 20, (t, r, s) =>
        {
            float u = t % 4f;
            bool on = (u < 0.15f) || (u > 0.3f && u < 0.75f) || (u > 0.9f && u < 1.05f) || (u > 2f && u < 2.45f);
            s[0] += ((on ? 1f : 0f) - s[0]) * 0.01f;
            s[1] += (Noise(r) - s[1]) * 0.3f;
            return Mathf.Sin(2f * Mathf.PI * 800f * t) * 0.35f * s[0] + s[1] * 0.3f;
        }));

        public static AudioClip DeadCarrier => Get("Dead carrier", () => Loop(2f, 21, (t, r, s) =>
        {
            s[1] += (Noise(r) - s[1]) * 0.15f;
            return Mathf.Sin(2f * Mathf.PI * 400f * t) * 0.12f + s[1] * 0.25f;
        }));

        public static AudioClip FireLoop => Get("Fire", () => Loop(5f, 22, (t, r, s) =>
        {
            // roar: brown-ish noise; crackle: random pops with a resonant snap
            s[0] += (Noise(r) - s[0]) * 0.02f;
            s[1] += (s[0] - s[1]) * 0.1f;
            if (r.NextDouble() < 0.0009) { s[2] = 1f; s[3] = 900f + (float)r.NextDouble() * 2500f; }
            s[2] *= 0.992f;
            s[4] += s[3] / Rate;
            float pop = (Noise(r) * 0.7f + Mathf.Sin(2f * Mathf.PI * s[4]) * 0.3f) * s[2];
            if (r.NextDouble() < 0.006) s[5] = 1f;
            s[5] *= 0.95f;
            return s[1] * 3.2f + pop * 0.8f + Noise(r) * s[5] * 0.25f;
        }));

        public static AudioClip Ignite => Get("Ignite", () => Shot(1.8f, 23, (t, r, s) =>
        {
            float strike = t < 0.25f ? Noise(r) * 0.5f * Mathf.Sin(t / 0.25f * Mathf.PI) : 0f;
            s[0] += (Noise(r) - s[0]) * 0.05f;
            float whoosh = t > 0.2f ? s[0] * 2.5f * Mathf.Sin(Mathf.Clamp01((t - 0.2f) / 1.6f) * Mathf.PI) : 0f;
            return strike + whoosh;
        }));

        public static AudioClip Diesel => Get("Boat diesel", () => Loop(2f, 24, (t, r, s) =>
        {
            float fire = 13f; // firing pulses per second at idle-ish revs
            float phase = t * fire % 1f;
            float pulse = Mathf.Exp(-phase * 7f);
            s[0] += (Noise(r) - s[0]) * 0.08f;
            float body = Mathf.Sin(2f * Mathf.PI * 52f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 104f * t) * 0.25f;
            return (body * 0.6f + s[0] * 1.8f) * (0.35f + 0.65f * pulse);
        }));

        public static AudioClip Horn => Get("Boat horn", () => Shot(2.6f, 25, (t, r, s) =>
        {
            float env = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((2.6f - t) / 0.5f);
            float saw = Saw(148f * t) * 0.5f + Saw(222f * t) * 0.35f + Saw(296f * t) * 0.15f;
            return saw * env * 0.6f;
        }, lowpass: 0.25f));

        public static AudioClip Creak => Get("Metal creak", () => Shot(1.6f, 26, (t, r, s) =>
        {
            // stick-slip: impulses at a wandering rate through a resonance
            float rate = 18f + 30f * Mathf.PerlinNoise(t * 2.5f, 0.3f);
            s[0] += rate / Rate;
            float imp = 0f;
            if (s[0] >= 1f) { s[0] -= 1f; imp = 1f; }
            // two-pole resonator around 520 Hz
            float f = 2f * Mathf.Sin(Mathf.PI * (480f + 120f * Mathf.Sin(t * 3f)) / Rate);
            s[1] += f * s[2]; s[2] += f * (imp - s[1] - 0.04f * s[2]);
            float env = Mathf.Sin(Mathf.Clamp01(t / 1.6f) * Mathf.PI);
            return s[1] * 0.45f * env;
        }));

        public static AudioClip WireWhistle => Get("Guy-wire whistle", () => Loop(6f, 27, (t, r, s) =>
        {
            float n = Noise(r);
            float f = 2f * Mathf.Sin(Mathf.PI * (880f + 90f * Mathf.Sin(2f * Mathf.PI * t / 6f)) / Rate);
            s[0] += f * s[1]; s[1] += f * (n - s[0] - 0.02f * s[1]);
            float gust = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * t / 6f * 2f);
            return s[0] * 0.05f * gust;
        }));

        public static AudioClip Scree => Get("Scree", () => Shot(1.8f, 28, (t, r, s) =>
        {
            float density = 0.012f * Mathf.Exp(-t * 2f);
            if (r.NextDouble() < density) { s[0] = 0.4f + (float)r.NextDouble() * 0.6f; }
            s[0] *= 0.985f;
            return Noise(r) * s[0];
        }, lowpass: 0.35f));

        public static AudioClip Crickets => Get("Crickets", () => Loop(4f, 29, (t, r, s) =>
        {
            float chirp = Mathf.Sin(2f * Mathf.PI * 4300f * t);
            float trill = (t * 30f % 1f) < 0.5f ? 1f : 0f;
            float burst = (t * 1.3f % 1f) < 0.35f ? 1f : 0f;
            float chirp2 = Mathf.Sin(2f * Mathf.PI * 3900f * t) * ((t * 22f % 1f) < 0.4f ? 1f : 0f) * ((t * 0.9f + 0.4f) % 1f < 0.3f ? 1f : 0f);
            return (chirp * trill * burst + chirp2 * 0.6f) * 0.08f;
        }));

        public static AudioClip WaterLap => Get("Hull lap", () => Loop(4f, 30, (t, r, s) =>
        {
            s[0] += (Noise(r) - s[0]) * 0.03f;
            float slap = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * t / 2f)), 8f);
            return s[0] * (0.6f + 1.8f * slap);
        }));

        /// <summary>A bat's squeaks: three or four fast, high, falling chirps.</summary>
        public static AudioClip BatChitter => Get("Bat chitter", () => Shot(0.45f, 31, (t, r, s) =>
        {
            float k = t * 9f % 1f;
            float on = t < 0.4f && k < 0.35f ? Mathf.Sin(Mathf.PI * k / 0.35f) : 0f;
            float f = 6200f - k * 9000f;
            s[0] += 2f * Mathf.PI * f / 44100f;
            return Mathf.Sin(s[0]) * on * 0.25f;
        }));

        /// <summary>Water dripping into a pool in a still cave: sparse plinks with a hollow ring.</summary>
        public static AudioClip CaveDrip => Get("Cave drip", () => Loop(7f, 32, (t, r, s) =>
        {
            float v = 0f;
            foreach (float at in new[] { 0.6f, 2.9f, 3.4f, 5.8f })
            {
                float d = t - at;
                if (d < 0f || d > 0.6f) continue;
                v += Mathf.Sin(2f * Mathf.PI * (1400f + 900f * Mathf.Exp(-d * 30f)) * d) * Mathf.Exp(-d * 9f) * 0.3f;
            }
            return v;
        }));

        // ---------- animals

        /// <summary>A boar's grunts while it roots about: three low, throaty pulses.</summary>
        public static AudioClip BoarGrunt => Get("Boar grunt", () => Shot(1.1f, 40, (t, r, s) =>
        {
            float v = 0f;
            foreach (float at in new[] { 0f, 0.32f, 0.7f })
            {
                float d = t - at;
                if (d < 0f || d > 0.26f) continue;
                float env = Mathf.Sin(Mathf.PI * d / 0.26f);
                s[0] += 2f * Mathf.PI * (95f - d * 80f) / 44100f;
                v += (Saw(s[0] / (2f * Mathf.PI)) * 0.6f + Noise(r) * 0.5f) * env;
            }
            return v;
        }, lowpass: 0.12f));

        /// <summary>The alarm bark: a sharp, explosive huff, then a rattling snort.</summary>
        public static AudioClip BoarBark => Get("Boar bark", () => Shot(0.9f, 41, (t, r, s) =>
        {
            float huff = Noise(r) * Mathf.Exp(-t * 14f) * (t < 0.03f ? t / 0.03f : 1f);
            float tone = Saw((150f - t * 90f) * t) * Mathf.Exp(-t * 9f) * 0.5f;
            float rattle = t > 0.3f ? Noise(r) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 32f * t)) * Mathf.Exp(-(t - 0.3f) * 6f) * 0.6f : 0f;
            return huff + tone + rattle;
        }, lowpass: 0.22f));

        /// <summary>A charging boar's squeal: a harsh, rising scream.</summary>
        public static AudioClip BoarSqueal => Get("Boar squeal", () => Shot(1.3f, 42, (t, r, s) =>
        {
            float env = Mathf.Min(1f, t / 0.06f) * Mathf.Exp(-Mathf.Max(0f, t - 0.8f) * 6f);
            float f = 700f + 500f * Mathf.Sin(Mathf.Min(1f, t / 0.5f) * Mathf.PI * 0.5f) + 60f * Mathf.Sin(2f * Mathf.PI * 9f * t);
            s[0] += 2f * Mathf.PI * f / 44100f;
            s[1] += 2f * Mathf.PI * f * 2.02f / 44100f;
            return (Mathf.Sin(s[0]) * 0.5f + Saw(s[1] / (2f * Mathf.PI)) * 0.35f + Noise(r) * 0.25f) * env;
        }, lowpass: 0.45f));

        /// <summary>Hooves drumming the ground at a gallop (loop).</summary>
        public static AudioClip Hooves => Get("Hooves", () => Loop(1.2f, 43, (t, r, s) =>
        {
            float v = 0f;
            foreach (float at in new[] { 0f, 0.09f, 0.3f, 0.38f, 0.6f, 0.69f, 0.9f, 0.98f })
            {
                float d = t - at;
                if (d < 0f || d > 0.08f) continue;
                v += (Mathf.Sin(2f * Mathf.PI * 70f * d) + Noise(r) * 0.6f) * Mathf.Exp(-d * 60f);
            }
            return v;
        }, lowpass: 0.15f));

        /// <summary>A big snake's warning hiss: a long, breathy, high hiss swelling and fading.</summary>
        public static AudioClip Hiss => Get("Snake hiss", () => Shot(2.2f, 44, (t, r, s) =>
        {
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.1f));
            s[0] = s[0] * 0.3f + Noise(r) * 0.7f;            // a gentle high-pass: noise minus its slow part
            s[1] += (s[0] - s[1]) * 0.08f;
            return (s[0] - s[1]) * env * env;
        }));

        /// <summary>Birdsong: a robin's quick, falling, liquid phrase.</summary>
        public static AudioClip Birdsong => Get("Birdsong", () => Shot(1.6f, 45, (t, r, s) =>
        {
            float v = 0f;
            for (int i = 0; i < 7; i++)
            {
                float at = i * 0.2f + (i % 2) * 0.03f, d = t - at;
                if (d < 0f || d > 0.12f) continue;
                float f = 4200f - i * 220f + 1400f * Mathf.Sin(d / 0.12f * Mathf.PI) * (i % 2 == 0 ? 1f : -0.6f);
                s[0] += 2f * Mathf.PI * f / 44100f;
                v += Mathf.Sin(s[0]) * Mathf.Sin(Mathf.PI * d / 0.12f) * 0.4f;
            }
            return v;
        }));

        /// <summary>Wings clattering up off the ground.</summary>
        public static AudioClip WingFlap => Get("Wing flap", () => Shot(0.6f, 46, (t, r, s) =>
            Noise(r) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 14f * t)), 3f) * Mathf.Exp(-t * 4f), lowpass: 0.4f));

        /// <summary>His own heartbeat, thudding in his ears (loop, 120 bpm).</summary>
        public static AudioClip Heartbeat => Get("Heartbeat", () => Loop(1f, 47, (t, r, s) =>
        {
            float v = 0f;
            foreach ((float at, float g) in new[] { (0f, 1f), (0.22f, 0.7f), (0.5f, 1f), (0.72f, 0.7f) })
            {
                float d = t - at;
                if (d < 0f || d > 0.15f) continue;
                v += Mathf.Sin(2f * Mathf.PI * (55f - d * 120f) * d) * Mathf.Exp(-d * 30f) * g;
            }
            return v;
        }, lowpass: 0.08f));

        // ---------- building blocks

        delegate float Gen(float t, System.Random r, float[] state);

        static AudioClip Get(string name, System.Func<AudioClip> make)
        {
            if (cache.TryGetValue(name, out AudioClip clip) && clip != null) return clip;
            clip = make();
            clip.name = name;
            cache[name] = clip;
            return clip;
        }

        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        static float Saw(float phase) => 2f * (phase - Mathf.Floor(phase + 0.5f));

        static AudioClip Shot(float seconds, int seed, Gen gen, float lowpass = 1f)
        {
            int len = (int)(seconds * Rate);
            var data = new float[len];
            var r = new System.Random(seed);
            var st = new float[8];
            for (int i = 0; i < len; i++) data[i] = gen(i / (float)Rate, r, st);
            if (lowpass < 1f) OnePole(data, lowpass);
            Normalize(data, 0.9f);
            var clip = AudioClip.Create("synth", len, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Renders seconds + a fade tail and folds the tail over the start, so the loop is seamless.</summary>
        static AudioClip Loop(float seconds, int seed, Gen gen, float lowpass = 1f)
        {
            int len = (int)(seconds * Rate);
            int fade = Rate / 4;
            var raw = new float[len + fade];
            var r = new System.Random(seed);
            var st = new float[8];
            for (int i = 0; i < raw.Length; i++) raw[i] = gen(i / (float)Rate, r, st);
            if (lowpass < 1f) OnePole(raw, lowpass);
            var data = new float[len];
            for (int i = 0; i < len; i++) data[i] = raw[i];
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = raw[i] * w + raw[len + i] * (1f - w);
            }
            Normalize(data, 0.8f);
            var clip = AudioClip.Create("synth", len, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void OnePole(float[] d, float a)
        {
            float y = 0f;
            for (int i = 0; i < d.Length; i++) { y += (d[i] - y) * a; d[i] = y; }
        }

        static void Normalize(float[] d, float peak)
        {
            float m = 0f;
            foreach (float v in d) m = Mathf.Max(m, Mathf.Abs(v));
            if (m < 1e-5f) return;
            float g = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
        }

        // ---------- playback helpers

        /// <summary>A 3D source on parent (looping or not), already configured for the island's ranges.</summary>
        public static AudioSource Source(Transform parent, AudioClip clip, float volume, bool loop, float minDistance = 1.5f,
            float maxDistance = 40f, bool play = true)
        {
            var src = parent.gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            if (play && clip != null)
            {
                if (loop) src.time = Random.Range(0f, clip.length * 0.9f);
                src.Play();
            }
            return src;
        }

        /// <summary>Fire-and-forget 3D one-shot at a point.</summary>
        public static void At(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f, float maxDistance = 40f)
        {
            if (clip == null) return;
            var go = new GameObject("One-shot " + clip.name);
            go.transform.position = position;
            var src = Source(go.transform, clip, volume, false, 1.5f, maxDistance, false);
            src.pitch = pitch;
            src.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }
    }
}
