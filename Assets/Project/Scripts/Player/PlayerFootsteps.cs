using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>The survivor's body sounds: footsteps, running, jumping, landing, wading and hard breathing.
    ///  - Each step sounds when the animated foot actually plants (followed on the skeleton), so steps match
    ///    the legs; if the feet can't be followed, the stride distance decides.
    ///  - The footstep recordings are long takes of many steps; they are cut into single steps at runtime and
    ///    keep their natural loudness differences (every step is a different real step, none boosted to max).
    ///  - Surface under the feet: sand on the beach, grass on green flats, rock elsewhere.
    ///  - Water: a swish and bubbles that grow deeper and longer the deeper he wades, and a churning loop while
    ///    he pushes through it. These are synthesised (the sea recording is streamed and can't be cut).
    /// Installs itself on the FirstPersonController at scene load. Settings: Resources/PlayerAudioSettings.</summary>
    public class PlayerFootsteps : MonoBehaviour
    {
        public enum Surface { Rock, Sand, Grass, Water }

        /// <summary>What is under his feet right now (for other body sounds, e.g. falls).</summary>
        public Surface SurfaceUnder => Under(out _);

        /// <summary>A generated splash; deep = a bigger body of water moved.</summary>
        public static AudioClip Splash(bool deep)
        {
            AudioClip[] set = deep ? deepSplashes : shallowSplashes;
            return set != null && set.Length > 0 ? set[Random.Range(0, set.Length)] : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += (scene, mode) => Install(); }

        static void Install()
        {
            if (PlayerAudioSettings.Load() == null) return;
            foreach (FirstPersonController c in Object.FindObjectsByType<FirstPersonController>())
                if (c.GetComponent<PlayerFootsteps>() == null) c.gameObject.AddComponent<PlayerFootsteps>();
        }

        // Cut and generated sounds are shared by every player instance and scene.
        static readonly Dictionary<AudioClip, AudioClip[]> Cuts = new Dictionary<AudioClip, AudioClip[]>();
        static AudioClip[] shallowSplashes, deepSplashes;
        static AudioClip wadeLoop;

        class Foot
        {
            public Transform bone;
            public float min = float.MaxValue, max = float.MinValue;
            public bool armed;
        }

        PlayerAudioSettings s;
        CharacterController body;
        AudioSource feet, voice, breath, wade;
        AudioLowPassFilter feetFilter;
        AudioClip[] sand, rock, grass;
        readonly Foot[] footBones = { new Foot(), new Foot() };
        float distance, airTime, minVelocityY, runTime, lastStep;
        bool wasGrounded = true, leftNext;
        int lastIndex = -1;
        readonly Dictionary<Texture2D, bool> readable = new Dictionary<Texture2D, bool>();

        void Start()
        {
            s = PlayerAudioSettings.Load();
            body = GetComponent<CharacterController>();
            if (s == null || body == null) { enabled = false; return; }
            sand = Cut(s.sandSteps);
            rock = Cut(s.rockSteps);
            grass = Cut(s.grassSteps);
            if (shallowSplashes == null)
            {
                shallowSplashes = MakeSplashes(8, 0f, 101);
                deepSplashes = MakeSplashes(8, 1f, 202);
                wadeLoop = MakeWadeLoop();
            }

            feet = MakeSource("Footsteps");
            feetFilter = feet.gameObject.AddComponent<AudioLowPassFilter>();
            feetFilter.cutoffFrequency = 7000f;
            voice = MakeSource("Body");
            breath = MakeSource("Breath");
            breath.clip = s.breathing;
            breath.loop = true;
            breath.volume = 0f;
            wade = MakeSource("Wading");
            wade.clip = wadeLoop;
            wade.loop = true;
            wade.volume = 0f;

            Animator anim = GetComponent<FirstPersonController>()?.CharacterAnimator;
            if (anim != null && anim.isHuman)
            {
                footBones[0].bone = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                footBones[1].bone = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            }
        }

        AudioSource MakeSource(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.dopplerLevel = 0f;
            a.priority = 40;
            return a;
        }

        void Update()
        {
            Vector3 v = body.velocity;
            float speed = new Vector3(v.x, 0f, v.z).magnitude;
            bool grounded = body.enabled && (body.isGrounded || Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, 0.3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            float run = Mathf.InverseLerp(2.5f, 5.5f, speed);

            if (!grounded)
            {
                if (wasGrounded && v.y > 1f) Jump();
                airTime += Time.deltaTime;
                minVelocityY = Mathf.Min(minVelocityY, v.y);
            }
            else
            {
                if (!wasGrounded && airTime > 0.25f) Land(-minVelocityY);
                airTime = 0f;
                minVelocityY = 0f;
                if (speed > 0.4f) Walk(speed, run);
                else distance = Mathf.Min(distance, 0.45f);
            }
            wasGrounded = grounded;

            // Pushing through water: a churning loop that follows speed and depth.
            float depth = WaterDepth();
            float wadeWanted = depth > 0.02f && grounded ? s.wadeVolume * Mathf.Clamp01(speed / 3f) * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(depth / 0.6f)) : 0f;
            wade.volume = Mathf.MoveTowards(wade.volume, wadeWanted, Time.deltaTime * 1.2f);
            wade.pitch = Mathf.Lerp(0.9f, 1.15f, run);
            if (wade.volume > 0.001f && !wade.isPlaying && wade.clip != null) { wade.time = Random.Range(0f, wade.clip.length * 0.9f); wade.Play(); }
            else if (wade.volume <= 0.001f && wade.isPlaying) wade.Stop();

            // Hard breathing after running for a while; it settles slowly once he stops.
            bool running = grounded && speed > 4f;
            runTime = running ? runTime + Time.deltaTime : Mathf.Max(0f, runTime - Time.deltaTime * 0.6f);
            float wanted = runTime > s.breathAfter ? s.breathVolume * Mathf.Clamp01((runTime - s.breathAfter) / 3f + 0.4f) : 0f;
            if (breath.clip != null)
            {
                breath.volume = Mathf.MoveTowards(breath.volume, wanted, Time.deltaTime * (wanted > breath.volume ? 0.25f : 0.08f));
                if (breath.volume > 0.001f && !breath.isPlaying) { breath.time = Random.Range(0f, breath.clip.length * 0.5f); breath.Play(); }
                else if (breath.volume <= 0.001f && breath.isPlaying) breath.Stop();
            }
        }

        /// <summary>Steps follow the animated feet: a foot that comes down to its lowest point after swinging.
        /// Falls back to stride distance when the feet barely move (sliding, odd animation).</summary>
        void Walk(float speed, float run)
        {
            float stepVolume = Mathf.Lerp(s.stepVolume, s.runStepVolume, run);
            bool followed = false;
            for (int i = 0; i < footBones.Length; i++)
            {
                Foot f = footBones[i];
                if (f.bone == null) continue;
                float h = transform.InverseTransformPoint(f.bone.position).y;
                // Track the foot's lowest and highest points, slowly forgetting old extremes.
                f.min = Mathf.Min(f.min + Time.deltaTime * 0.05f, h);
                f.max = Mathf.Max(f.max - Time.deltaTime * 0.05f, h);
                float range = f.max - f.min;
                if (range < 0.05f) continue;
                followed = true;
                if (h > f.min + range * 0.55f) f.armed = true;
                else if (f.armed && h < f.min + range * 0.2f)
                {
                    f.armed = false;
                    Step(stepVolume, run, i == 0);
                }
            }
            if (followed) return;
            distance += speed * Time.deltaTime;
            if (distance >= Mathf.Lerp(s.stride.x, s.stride.y, run))
            {
                distance = 0f;
                leftNext = !leftNext;
                Step(stepVolume, run, leftNext);
            }
        }

        void Step(float volume, float run, bool leftFoot)
        {
            if (Time.time - lastStep < 0.2f) return;
            lastStep = Time.time;
            Surface surface = Under(out bool wetSand);
            feet.panStereo = leftFoot ? -0.07f : 0.07f;
            float depth = WaterDepth();
            if (surface == Surface.Water)
            {
                AudioClip[] set = depth > 0.3f ? deepSplashes : shallowSplashes;
                feetFilter.cutoffFrequency = Mathf.Lerp(9000f, 4500f, Mathf.Clamp01(depth / 0.6f));
                feet.pitch = Random.Range(0.9f, 1.1f);
                feet.PlayOneShot(set[Random.Range(0, set.Length)], s.wadeVolume * Mathf.Lerp(0.75f, 1f, run) * Random.Range(0.85f, 1f));
                return;
            }
            AudioClip[] steps = surface switch { Surface.Sand => sand, Surface.Grass => grass, _ => rock };
            if (steps == null || steps.Length == 0) steps = rock;
            if (steps == null || steps.Length == 0) return;
            int i = Random.Range(0, steps.Length);
            if (i == lastIndex && steps.Length > 1) i = (i + 1) % steps.Length;
            lastIndex = i;
            // Walking is soft and a little muffled; running strikes harder and brighter.
            feetFilter.cutoffFrequency = Mathf.Lerp(5200f, 11000f, run);
            feet.pitch = Random.Range(0.94f, 1.06f) * Mathf.Lerp(0.97f, 1.03f, run);
            feet.PlayOneShot(steps[i], volume * Random.Range(0.78f, 1f));
            // Wet sand at the waterline: a soft slap of water under the step.
            if (wetSand) feet.PlayOneShot(shallowSplashes[Random.Range(0, shallowSplashes.Length)], s.wadeVolume * 0.35f);
        }

        void Jump()
        {
            if (s.jump != null) { voice.pitch = Random.Range(0.95f, 1.05f); voice.PlayOneShot(s.jump, s.jumpVolume); }
        }

        void Land(float fallSpeed)
        {
            float k = Mathf.InverseLerp(2f, 9f, fallSpeed);
            // A fall that hurts has its own voice (FallAudio): no ordinary landing grunt on top of it.
            bool hurtFall = FallDamage.Active != null && FallDamage.Active.CurrentDrop >= PlayerSurvivalSettings.Instance.hurtHeight - 0.6f;
            if (s.land != null && k > 0.15f && !hurtFall) { voice.pitch = Random.Range(0.95f, 1.05f); voice.PlayOneShot(s.land, s.landVolume * Mathf.Lerp(0.4f, 1f, k)); }
            lastStep = 0f;
            Step(Mathf.Lerp(s.stepVolume, 1f, k), 1f, true);
            lastStep = 0f;
            leftNext = false;
        }

        // ---------- for scripted moves (climbing)

        /// <summary>A hand slapping onto rock or a ledge.</summary>
        public void PlayHand(float volume)
        {
            if (rock == null || rock.Length == 0) return;
            feetFilter.cutoffFrequency = 6000f;
            feet.pitch = Random.Range(1.15f, 1.3f);
            feet.PlayOneShot(rock[Random.Range(0, rock.Length)], volume);
        }

        /// <summary>A foot scuffing or planting.</summary>
        public void PlayScuff(float volume) { lastStep = 0f; Step(volume, 0.5f, Random.value < 0.5f); }

        /// <summary>The effort of pulling himself up.</summary>
        public void PlayEffort(float volume)
        {
            if (s.jump != null) { voice.pitch = Random.Range(0.88f, 0.96f); voice.PlayOneShot(s.jump, volume); }
        }

        // ---------- what is under the feet

        float WaterDepth()
        {
            float sea = SeaLevel();
            if (float.IsNaN(sea)) return 0f;
            float depth = sea - transform.position.y;
            if (depth <= 0f) return 0f;
            // Only the sea, not a dip in the ground inland below sea level (the shore map knows).
            var a = World.IslandAmbience.Active;
            if (a != null && a.Shore != null && a.Shore.Depth(transform.position.x, transform.position.z) < 0f) return 0f;
            return depth;
        }

        Surface Under(out bool wet)
        {
            wet = false;
            Vector3 p = transform.position;
            float sea = SeaLevel();
            if (WaterDepth() > 0.04f) return Surface.Water;
            if (!float.IsNaN(sea)) wet = p.y < sea + 0.12f;
            if (!Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return Surface.Rock;

            float height = float.IsNaN(sea) ? 99f : hit.point.y - sea;
            if (hit.collider.name == "Shoreline")
                return hit.normal.y > 0.86f && height < 4f ? Surface.Sand : Surface.Rock;

            if (TryGroundColour(hit, out Color c))
            {
                if (c.g > c.r * 1.08f && c.g > c.b * 1.15f) return Surface.Grass;
                if (c.r > c.b * 1.25f && c.grayscale > 0.42f && height < 6f) return Surface.Sand;
                return Surface.Rock;
            }
            if (height < 3f && hit.normal.y > 0.9f) return Surface.Sand;
            if (height > 10f && hit.normal.y > 0.92f) return Surface.Grass;
            return Surface.Rock;
        }

        static float SeaLevel()
        {
            if (World.IslandAmbience.Active != null) return World.IslandAmbience.Active.SeaLevel;
            SeaBoundary b = FindAnyObjectByType<SeaBoundary>();
            return b != null ? b.transform.position.y : float.NaN;
        }

        /// <summary>The colour of the ground texture at the hit point, when the texture can be read.</summary>
        bool TryGroundColour(RaycastHit hit, out Color colour)
        {
            colour = default;
            if (!(hit.collider is MeshCollider) || !hit.collider.TryGetComponent(out Renderer r) || r.sharedMaterial == null)
                return false;
            var tex = r.sharedMaterial.mainTexture as Texture2D;
            if (tex == null) return false;
            if (!readable.TryGetValue(tex, out bool ok)) { ok = tex.isReadable; readable[tex] = ok; }
            if (!ok) return false;
            Vector2 uv = hit.textureCoord;
            colour = tex.GetPixelBilinear(uv.x, uv.y);
            return true;
        }

        // ---------- cutting the recordings into single steps

        static AudioClip[] Cut(AudioClip clip)
        {
            if (clip == null) return null;
            if (Cuts.TryGetValue(clip, out AudioClip[] done)) return done;
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad) { Cuts[clip] = null; return null; }
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int ch = clip.channels, rate = clip.frequency, frames = clip.samples;
            var data = new float[frames * ch];
            if (!clip.GetData(data, 0)) { Cuts[clip] = null; return null; }
            var mono = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                float sum = 0f;
                for (int c = 0; c < ch; c++) sum += data[i * ch + c];
                mono[i] = sum / ch;
            }

            // Envelope in 10 ms windows; a step is where it jumps well above its recent level.
            int win = Mathf.Max(64, rate / 100);
            int n = frames / win;
            var env = new float[n];
            float mean = 0f, peak = 0f;
            for (int w = 0; w < n; w++)
            {
                float e = 0f;
                for (int i = w * win; i < (w + 1) * win; i++) e = Mathf.Max(e, Mathf.Abs(mono[i]));
                env[w] = e;
                mean += e;
                peak = Mathf.Max(peak, e);
            }
            mean /= Mathf.Max(1, n);
            float threshold = Mathf.Max(mean * 2.2f, peak * 0.22f);
            int minGap = Mathf.CeilToInt(0.25f * rate / win);
            int last = -minGap;
            var onsets = new List<int>();
            for (int w = 3; w < n; w++)
            {
                float before = Mathf.Max(env[w - 1], Mathf.Max(env[w - 2], env[w - 3]));
                if (env[w] > threshold && env[w] > before * 1.8f && w - last >= minGap) { onsets.Add(w); last = w; }
            }

            // Cut, then level the set by its median step so the natural differences stay.
            var parts = new List<(float[] samples, float peak)>();
            for (int k = 0; k < onsets.Count && parts.Count < 24; k++)
            {
                int start = Mathf.Max(0, onsets[k] * win - rate / 120);
                int end = k + 1 < onsets.Count ? onsets[k + 1] * win - rate / 40 : frames;
                int len = Mathf.Clamp(end - start, rate / 7, (int)(rate * 0.34f));
                if (start + len > frames) break;
                var part = new float[len];
                float pk = 0f;
                for (int i = 0; i < len; i++) { part[i] = mono[start + i]; pk = Mathf.Max(pk, Mathf.Abs(part[i])); }
                int fadeIn = Mathf.Min(len / 4, rate / 300);
                int fadeOut = Mathf.Min(len / 2, (int)(rate * 0.09f));
                for (int i = 0; i < len; i++)
                {
                    float g = 1f;
                    if (i < fadeIn) g *= i / (float)fadeIn;
                    if (i > len - fadeOut) g *= Mathf.Pow((len - i) / (float)fadeOut, 1.5f);
                    part[i] *= g;
                }
                parts.Add((part, pk));
            }
            if (parts.Count == 0) { Cuts[clip] = null; return null; }
            var peaks = new List<float>();
            foreach (var p in parts) peaks.Add(p.peak);
            peaks.Sort();
            float median = Mathf.Max(0.0001f, peaks[peaks.Count / 2]);
            float gain = 0.7f / median;
            var result = new List<AudioClip>();
            foreach (var p in parts)
            {
                if (p.peak < median * 0.4f) continue; // too faint to read as a step
                float g = Mathf.Min(gain, 0.97f / p.peak);
                for (int i = 0; i < p.samples.Length; i++) p.samples[i] *= g;
                var c = AudioClip.Create(clip.name + " step " + result.Count, p.samples.Length, 1, rate, false);
                c.SetData(p.samples, 0);
                result.Add(c);
            }
            AudioClip[] cuts = result.ToArray();
            Cuts[clip] = cuts;
            return cuts;
        }

        // ---------- water, synthesised

        /// <summary>A resonant band-pass (state variable filter), enough to shape noise into water.</summary>
        struct BandPass
        {
            float low, band;
            public float Run(float input, float freq, float q, float rate)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(freq, rate * 0.2f) / rate);
                low += f * band;
                float high = input - low - q * band;
                band += f * high;
                return band;
            }
        }

        /// <summary>A foot going into water: a short bright slap, a swish that falls in pitch as the water closes
        /// over, and a few bubbles rising in pitch. Deeper = lower, longer, heavier.</summary>
        static AudioClip[] MakeSplashes(int count, float deep, int seed)
        {
            const int rate = 44100;
            var rng = new System.Random(seed);
            var result = new AudioClip[count];
            for (int k = 0; k < count; k++)
            {
                float lenS = Mathf.Lerp(0.32f, 0.6f, deep) + (float)rng.NextDouble() * 0.12f;
                int len = (int)(rate * lenS);
                var data = new float[len];
                var swish = new BandPass();
                var slap = new BandPass();
                float startF = Mathf.Lerp(2600f, 1500f, deep) * (0.85f + (float)rng.NextDouble() * 0.3f);
                float endF = Mathf.Lerp(900f, 420f, deep);
                float decay = Mathf.Lerp(9f, 5f, deep);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)rate;
                    float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float u = t / lenS;
                    float f = Mathf.Lerp(startF, endF, Mathf.Sqrt(u));
                    float env = Mathf.Clamp01(t / 0.018f) * Mathf.Exp(-t * decay) * (0.8f + 0.2f * Mathf.Sin(t * 37f));
                    float body = swish.Run(n, f, 0.55f, rate) * env;
                    float bright = slap.Run(n, 5200f, 0.9f, rate) * Mathf.Exp(-t * 45f) * 0.6f;
                    data[i] = body + bright;
                }
                // Bubbles: short sine chirps that rise in pitch (a bubble's ring as it forms).
                int bubbles = 3 + rng.Next(Mathf.RoundToInt(Mathf.Lerp(4f, 8f, deep)));
                for (int b = 0; b < bubbles; b++)
                {
                    float t0 = 0.03f + (float)rng.NextDouble() * lenS * 0.6f;
                    float f0 = Mathf.Lerp(700f, 350f, deep) * (0.7f + (float)rng.NextDouble() * 0.9f);
                    float dur = 0.02f + (float)rng.NextDouble() * 0.045f;
                    float amp = 0.12f + (float)rng.NextDouble() * 0.22f;
                    int s0 = (int)(t0 * rate), sn = (int)(dur * 3f * rate);
                    float phase = 0f;
                    for (int i = 0; i < sn && s0 + i < len; i++)
                    {
                        float tt = i / (float)rate;
                        float freq = f0 * (1f + 1.6f * tt / dur);
                        phase += 2f * Mathf.PI * freq / rate;
                        data[s0 + i] += Mathf.Sin(phase) * amp * Mathf.Exp(-tt / (dur * 0.6f)) * Mathf.Clamp01(tt / 0.002f);
                    }
                }
                Normalize(data, 0.8f);
                result[k] = AudioClip.Create((deep > 0.5f ? "Deep" : "Shallow") + " splash " + k, len, 1, rate, false);
                result[k].SetData(data, 0);
            }
            return result;
        }

        /// <summary>Water churning around the legs while wading: a seamless 4 s loop.</summary>
        static AudioClip MakeWadeLoop()
        {
            const int rate = 44100;
            const float seconds = 4f;
            int len = (int)(rate * seconds), fade = rate / 3;
            var rng = new System.Random(77);
            var data = new float[len + fade];
            var bp = new BandPass();
            var bp2 = new BandPass();
            float slow = 0f, slowTarget = 0.6f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                if (i % 2000 == 0) slowTarget = 0.4f + (float)rng.NextDouble() * 0.6f;
                slow += (slowTarget - slow) * 0.0004f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float f = 650f + 260f * Mathf.Sin(t * 2.3f) + 140f * Mathf.Sin(t * 5.1f + 1f);
                data[i] = (bp.Run(n, f, 0.6f, rate) * 0.9f + bp2.Run(n, 2400f, 1.2f, rate) * 0.18f) * slow;
                if (rng.NextDouble() < 0.0006)
                {
                    float f0 = 380f + (float)rng.NextDouble() * 500f, dur = 0.03f;
                    float phase = 0f;
                    for (int j = 0; j < (int)(dur * 3 * rate) && i + j < data.Length; j++)
                    {
                        float tt = j / (float)rate;
                        phase += 2f * Mathf.PI * f0 * (1f + tt / dur) / rate;
                        data[i + j] += Mathf.Sin(phase) * 0.12f * Mathf.Exp(-tt / (dur * 0.6f));
                    }
                }
            }
            // Crossfade the tail into the head so the loop has no seam.
            var loop = new float[len];
            for (int i = 0; i < len; i++) loop[i] = data[i];
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                loop[i] = data[i] * k + data[len + i] * (1f - k);
            }
            Normalize(loop, 0.6f);
            var clip = AudioClip.Create("Wading", len, 1, rate, false);
            clip.SetData(loop, 0);
            return clip;
        }

        static void Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (float v in data) max = Mathf.Max(max, Mathf.Abs(v));
            float g = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= g;
        }
    }
}
