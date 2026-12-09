using SilentSignal.World;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>The survival side of the expedition: thirst (rain barrels, coconuts) and first-aid tins; the pry bar
    /// needed for the swollen tunnel door; and the storm on the way back, with lightning to dodge and dry kindling
    /// to gather before the beacon will light.</summary>
    public class Expedition : MonoBehaviour
    {
        public static Expedition Active { get; private set; }
        public static bool HasPryBar => Active == null || !Active.built || Active.pryBar;
        public static bool BeaconDry => Active == null || !Active.built || Active.kindling >= Needed;

        const int Needed = 3;
        const float DrainSeconds = 900f;   // full to empty

        public float Water { get; private set; } = 100f;
        Transform content, player;
        bool built, pryBar, warned, storm;
        int kindling;
        float nextThirst, nextStrike = 14f, strikeAt = -1f, flash;
        Vector3 pryAt, strike;
        Light warning, sky;
        ParticleSystem rain;
        GUIStyle style;

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; }

        static int Rank => StationSeven.ObjectiveRank();

        void Update()
        {
            if (!built)
            {
                var post = GameObject.Find("Survey post");
                var wreck = GameObject.Find("Stranded boat");
                var pump = GameObject.Find("Pump log box");
                if (StationSeven.Active == null || StationSeven.Active.HubFrame == null || post == null || wreck == null || pump == null) return;
                Build(wreck.transform.position, post.transform.position, pump.transform.position);
                built = true;
            }
            bool on = StoryKit.Island != null && StoryKit.Island.gameObject.activeInHierarchy;
            if (content.gameObject.activeSelf != on) content.gameObject.SetActive(on);
            if (player == null) player = StoryKit.Player;
            if (player == null) return;
            Thirst();
            Storm(on && !Grotto.InVault);   // no rain or lightning inside the sealed vault
        }

        void Thirst()
        {
            PlayerHealth health = player.GetComponent<PlayerHealth>();
            if (health == null) return;
            if (health.Dead) { Water = 60f; return; }
            if (Rank < (int)ObjectiveId.FindSurveyClues || Rank >= (int)ObjectiveId.MeetRescue || Time.timeScale == 0f) return;
            Water = Mathf.Max(0f, Water - 100f / DrainSeconds * Time.deltaTime);
            if (Water < 30f && !warned) { warned = true; StoryKit.Think("My mouth's dry. I need water: a rain barrel, or a coconut."); }
            if (Water > 45f) warned = false;
            if (Water <= 0f && Time.time > nextThirst)
            {
                nextThirst = Time.time + 4f;
                health.Damage(6f, "Thirst got you");
            }
        }

        public bool TryWaypoint(out Vector3 at, out string label)
        {
            at = pryAt; label = "SALVAGE";
            return built && !pryBar && ObjectiveManager.Current == ObjectiveId.ReachSpillway;
        }

        // ------------------------------------------------------------------ build

        void Build(Vector3 wreck, Vector3 post, Vector3 pump)
        {
            content = new GameObject("Expedition (content)").transform;
            content.SetParent(transform, false);

            Barrel(Near(wreck, -6f, 5f));
            Barrel(Near(post, 4f, -3f));
            Barrel(Near(StationSeven.Active.HubFrame.position, 6f, -4f));
            Barrel(Near(new Vector3(10f, 0f, -14f), 5f, -3f));
            foreach (Vector2 p in new[] { new Vector2(112f, -150f), new Vector2(60f, -78f), new Vector2(40f, -40f),
                                          new Vector2(-8f, 4f), new Vector2(100f, -95f) })
                Coconuts(Near(new Vector3(p.x, 0f, p.y), 2f, 2f));
            FirstAid(Near(pump, -3f, 2f));
            foreach (Vector2 p in new[] { new Vector2(113f, -166f), new Vector2(105f, -166f), new Vector2(124f, -160f) })
                Conch(Near(new Vector3(p.x, 0f, p.y), 0f, 0f));
            FirstAid(Near(new Vector3(30f, 0f, -26f), -3f, -3f));

            // Coconut palms along the shore and the lower path, beside the fallen nuts.
            foreach (Vector2 p in new[] { new Vector2(112f, -150f), new Vector2(100f, -95f), new Vector2(60f, -78f), new Vector2(40f, -40f),
                     new Vector2(128f, -148f), new Vector2(134f, -133f), new Vector2(122f, -120f), new Vector2(96f, -176f),
                     new Vector2(88f, -168f), new Vector2(50f, -138f), new Vector2(34f, -128f), new Vector2(126f, -172f) })
                Palm(p);

            // The pry bar: salvage dumped beside a wrecked work store near the pump path.
            pryAt = Near(pump, 7f, -8f);
            Prop("old_military_crate", pryAt + new Vector3(0.9f, 0f, 0.4f), 60f);
            Prop("Barrel_01", pryAt + new Vector3(-1.1f, 0f, 0.7f), 0f);
            var bar = new GameObject("Pry bar");
            bar.transform.SetParent(content, false);
            bar.transform.position = pryAt + Vector3.up * 0.06f;
            Material iron = StoryKit.Colour(new Color(0.23f, 0.09f, 0.06f), 0.45f, 0.8f);
            if (StoryKit.Model("crowbar", bar.transform, pryAt, 90f, 0.8f, false) == null)
                StoryKit.Shape(PrimitiveType.Cylinder, "Shaft", bar.transform, bar.transform.position, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.035f, 0.36f, 0.035f), iron);
            Take(bar, new Vector3(0.8f, 0.2f, 0.3f), "Take the pry bar", () => !pryBar, () =>
            {
                pryBar = true;
                GameEvents.Toast("Pry bar taken");
                StoryKit.Think("A pry bar. This will shift a swollen door.");
            });

            foreach (Vector2 p in new[] { new Vector2(55f, -62f), new Vector2(96f, -92f), new Vector2(116f, -140f),
                                          new Vector2(10f, -6f) })
                Kindling(Near(new Vector3(p.x, 0f, p.y), 1.5f, 1.5f));

            warning = Lamp("Strike warning", LightType.Point, new Color(0.6f, 0.7f, 1f), 7f);
            sky = Lamp("Lightning", LightType.Directional, new Color(0.8f, 0.85f, 1f), 0f);
            sky.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
            rain = Rain();
        }

        static Vector3 Near(Vector3 around, float x, float z)
        {
            x += around.x; z += around.z;
            return new Vector3(x, StoryKit.Height(x, z, around.y), z);
        }

        GameObject Prop(string id, Vector3 at, float yaw, float size = 0f)
        {
            at.y = StoryKit.Height(at.x, at.z, at.y);
            GameObject go = StoryKit.Spawn(id, content, at, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return null;
            if (size > 0f) StoryKit.FitLargest(go, size);
            StoryKit.SitOn(go, at.y, 0.03f);
            return go;
        }

        void Palm(Vector2 p)
        {
            float x = p.x + 2.4f, z = p.y - 1.8f;
            if (!StoryKit.Ground(x, z, out RaycastHit h) || h.point.y < StoryKit.SeaLevel + 0.5f || h.normal.y < 0.8f) return;
            bool twin = ((int)(p.x + p.y) & 1) == 0;
            float yaw = p.x * 47f % 360f, size = 6f + Mathf.Abs(p.y) % 3f;
            if (StoryKit.Model(twin ? "palm_a" : "palm_c", content, h.point + Vector3.down * 0.1f, yaw, size, true,
                    twin ? new Vector2(-0.248f, -0.006f) : new Vector2(0.034f, -0.031f)) == null) return;
            var trunk = new GameObject("Palm trunk");
            trunk.transform.SetParent(content, false);
            trunk.transform.position = h.point;
            var c = trunk.AddComponent<CapsuleCollider>();
            c.radius = 0.2f; c.height = 3f; c.center = Vector3.up * 1.5f;
        }

        void Take(GameObject go, Vector3 box, string prompt, System.Func<bool> open, System.Action done)
        {
            var use = HandsUse.Add(go, () => open() ? prompt : "", UseMode.Press, box);
            use.onUse = () =>
            {
                if (!open()) return;
                SynthAudio.At(SynthAudio.PlugClick, go.transform.position, 0.5f, 0.7f, 6f);
                done();
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.enabled = false;
                go.GetComponent<Collider>().enabled = false;
            };
        }

        void Barrel(Vector3 at)
        {
            GameObject barrel = Prop("Barrel_01", at, Random.Range(0f, 360f));
            float top = barrel != null && StoryKit.Bounds(barrel, out Bounds b) ? b.max.y : at.y + 0.9f;
            var water = new GameObject("Rain barrel");
            water.transform.SetParent(content, false);
            water.transform.position = new Vector3(at.x, top, at.z);
            StoryKit.Shape(PrimitiveType.Cylinder, "Water", water.transform, water.transform.position + Vector3.up * 0.004f,
                Quaternion.identity, new Vector3(0.42f, 0.004f, 0.42f), StoryKit.Colour(new Color(0.07f, 0.13f, 0.14f), 0.97f, 0.2f));
            var use = HandsUse.Add(water, () => Water < 95f ? "Drink rainwater" : "", UseMode.Hold, new Vector3(0.65f, 0.3f, 0.65f));
            use.shape = HandShape.Cradle;
            use.grip = () => water.transform.position;
            use.seconds = 1.4f;
            use.done = () => { Water = 100f; StoryKit.Think("Cold and clean. That's better."); };
        }

        void Coconuts(Vector3 at)
        {
            Material husk = StoryKit.Colour(new Color(0.27f, 0.17f, 0.07f), 0.15f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = Near(at, Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f)) + Vector3.up * 0.11f;
                var nut = new GameObject("Coconut");
                nut.transform.SetParent(content, false);
                nut.transform.position = p;
                if (StoryKit.Model("coconut", nut.transform, p + Vector3.down * 0.11f, Random.Range(0f, 360f), 0.25f) == null)
                    StoryKit.Shape(PrimitiveType.Sphere, "Husk", nut.transform, p, Random.rotation, new Vector3(0.21f, 0.26f, 0.21f), husk);
                Cut(nut, p);
            }
        }

        /// <summary>Hold E with a knife in the right hand: the left hand steadies the nut while the blade works round it.</summary>
        void Cut(GameObject nut, Vector3 at)
        {
            bool Armed() => Carryable.Held != null && Carryable.Held.gameObject.name == "Knife";
            var use = HandsUse.Add(nut, () => Water < 90f ? (Armed() ? "Cut open the coconut" : "A coconut. Hold a blade to open it") : "",
                UseMode.Hold, Vector3.one * 0.34f);
            use.whileCarrying = true;
            use.walkThrough = true;
            use.leftHand = true;
            use.shape = HandShape.Cradle;
            use.grip = () => nut.transform.position + Vector3.up * 0.02f;
            use.seconds = 2.4f;
            use.progress = k =>
            {
                if (!Armed()) return;
                Vector3 round = nut.transform.position + Vector3.up * 0.16f +
                                new Vector3(Mathf.Cos(k * 14f), 0f, Mathf.Sin(k * 14f)) * 0.04f * (1f - k * 0.3f);
                Carryable.Held.ReachTowards(round, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 3f)));
            };
            int stage = 0;   // 0 whole, 1 cut open, 2 eaten
            GameObject open = null;
            Vector3 home = nut.transform.position;
            Vector3 Mouth() { Transform v = PlayerHands.Active.View; return v.position + v.forward * 0.16f - v.up * 0.1f; }
            use.done = () =>
            {
                if (!Armed()) { StoryKit.Think("I'd need something sharp to get through that husk."); return; }
                if (stage == 0)
                {
                    // Cut: the husk comes away and the open shell sits where the nut was.
                    stage = 1;
                    SynthAudio.At(SynthAudio.PlugClick, home, 0.6f, 0.6f, 6f);
                    foreach (Renderer r in nut.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    open = StoryKit.Model("coconut_open", nut.transform, home + Vector3.down * 0.08f, Random.Range(0f, 360f), 0.2f);
                    use.prompt = () => Water < 99f || stage == 1 ? (Armed() ? "Drink, then scoop the flesh" : "") : "";
                    use.seconds = 2.6f;
                    StoryKit.Think("Open. Careful not to spill it.");
                    return;
                }
                stage = 2;
                Water = Mathf.Min(100f, Water + 35f);
                player.GetComponent<PlayerHealth>()?.Heal(10f);
                StoryKit.Think("Sweet and cold. The flesh helps too.");
                if (open != null) open.SetActive(false);
                nut.GetComponent<Collider>().enabled = false;
                use.prompt = () => "";
            };
            System.Action<float> cut = use.progress;
            use.progress = k =>
            {
                if (stage == 0) { cut(k); return; }
                if (open == null || PlayerHands.Active == null || PlayerHands.Active.View == null) return;
                // Left hand lifts the shell to drink; then the knife scoops the white flesh from it.
                Vector3 lifted = Vector3.Lerp(home, Mouth(), Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 2.2f)));
                open.transform.position += lifted - (StoryKit.Bounds(open, out Bounds ob) ? ob.center : open.transform.position);
                PlayerHands.Active.Hold(true, lifted + Vector3.down * 0.05f, PlayerHands.Active.View.right, Vector3.up, HandShape.Cradle);
                if (Armed() && k > 0.5f)
                    Carryable.Held.ReachTowards(lifted + Vector3.up * 0.04f + PlayerHands.Active.View.right * Mathf.Sin(k * 30f) * 0.03f, 1f);
            };
            use.grip = () => stage == 0 ? home + Vector3.up * 0.02f : (open != null ? open.transform.position : home);
        }

        /// <summary>A live conch at the tide line: with the knife he prises the meat out and eats it.</summary>
        void Conch(Vector3 at)
        {
            var sea = World.IslandAmbience.Active;
            if (sea != null && at.y < sea.SeaLevel + 0.3f) return;   // above the wash, not under it
            var shell = new GameObject("Conch");
            shell.transform.SetParent(content, false);
            shell.transform.position = at;
            if (StoryKit.Model("lambis_shell", shell.transform, at, at.x * 31f % 360f, 0.24f) == null) return;
            bool Armed() => Carryable.Held != null && Carryable.Held.gameObject.name == "Knife";
            var use = HandsUse.Add(shell, () =>
            {
                PlayerHealth h = player != null ? player.GetComponent<PlayerHealth>() : null;
                if (h == null || h.Current >= 95f) return "";
                return Armed() ? "Prise out the conch meat" : "A live conch. A blade would get the meat out";
            }, UseMode.Hold, new Vector3(0.35f, 0.25f, 0.35f));
            use.whileCarrying = true;
            use.walkThrough = true;
            use.leftHand = true;
            use.shape = HandShape.Grip;
            use.grip = () => shell.transform.position + Vector3.up * 0.05f;
            use.seconds = 2.8f;
            use.progress = k =>
            {
                if (Armed()) Carryable.Held.ReachTowards(shell.transform.position + Vector3.up * 0.1f + Vector3.right * Mathf.Sin(k * 22f) * 0.04f, Mathf.Min(1f, k * 3f));
            };
            use.done = () =>
            {
                if (!Armed()) { StoryKit.Think("The meat's deep inside. I'd need a knife."); return; }
                player.GetComponent<PlayerHealth>()?.Heal(30f);
                SynthAudio.At(SynthAudio.PlugClick, shell.transform.position, 0.5f, 0.5f, 6f);
                StoryKit.Think("Chewy, salty... but it's food. I feel stronger.");
                shell.SetActive(false);
            };
        }

        void FirstAid(Vector3 at)
        {
            var tin = new GameObject("First-aid tin");
            tin.transform.SetParent(content, false);
            tin.transform.position = at + Vector3.up * 0.07f;
            if (StoryKit.Model("first_aid", tin.transform, at, 25f, 0.34f) == null)
            {
            StoryKit.Shape(PrimitiveType.Cube, "Tin", tin.transform, tin.transform.position, Quaternion.Euler(0f, 25f, 0f),
                new Vector3(0.3f, 0.12f, 0.2f), StoryKit.Colour(new Color(0.55f, 0.53f, 0.46f), 0.4f, 0.5f));
            Material red = StoryKit.Colour(new Color(0.55f, 0.04f, 0.03f), 0.3f);
            for (int i = 0; i < 2; i++)
                StoryKit.Shape(PrimitiveType.Cube, "Cross", tin.transform, tin.transform.position + Vector3.up * 0.062f,
                    Quaternion.Euler(0f, 25f + i * 90f, 0f), new Vector3(0.1f, 0.004f, 0.032f), red);
            }
            Take(tin, new Vector3(0.4f, 0.25f, 0.35f), "Bandage yourself", () =>
            {
                PlayerHealth h = player != null ? player.GetComponent<PlayerHealth>() : null;
                return h != null && h.Current < 90f;
            }, () => player.GetComponent<PlayerHealth>().Heal(60f));
        }

        void Kindling(Vector3 at)
        {
            var bundle = new GameObject("Dry kindling");
            bundle.transform.SetParent(content, false);
            bundle.transform.position = at;
            GameObject twigs = StoryKit.SpawnVariant("dry_branches_medium_01", 1, bundle.transform, at, Quaternion.Euler(0f, at.x * 37f, 0f));
            if (twigs != null) { StoryKit.FitLargest(twigs, 0.8f); StoryKit.SitOn(twigs, at.y, 0.02f); }
            // Kept dry under a sheet of rusty iron.
            StoryKit.Shape(PrimitiveType.Cube, "Iron sheet", bundle.transform, at + Vector3.up * 0.42f, Quaternion.Euler(14f, at.z * 20f, 5f),
                new Vector3(0.9f, 0.02f, 0.7f), StoryKit.Art.rustedMetal);
            Take(bundle, new Vector3(0.9f, 0.9f, 0.9f), "Gather dry kindling",
                () => kindling < Needed && Rank >= (int)ObjectiveId.ReturnToCove, () =>
                {
                    kindling++;
                    GameEvents.Toast($"Dry kindling {kindling}/{Needed}");
                    if (kindling == Needed) StoryKit.Think("Enough dry wood. Now to the beacon.");
                });
        }

        // ------------------------------------------------------------------ the storm

        Light Lamp(string name, LightType type, Color colour, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(content, false);
            light.type = type; light.color = colour; light.range = range; light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }

        ParticleSystem Rain()
        {
            var go = new GameObject("Storm rain");
            go.transform.SetParent(content, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = 0.8f; main.startSpeed = 0f; main.startSize = 0.012f; main.maxParticles = 3000;
            main.startColor = new Color(0.7f, 0.76f, 0.85f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.rateOverTime = 1800f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(24f, 0.5f, 24f);
            var fall = ps.velocityOverLifetime; fall.enabled = true; fall.space = ParticleSystemSimulationSpace.World;
            fall.x = 1.5f; fall.y = -14f; fall.z = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1f;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            r.sharedMaterial = m;
            return ps;
        }

        void Storm(bool on)
        {
            ObjectiveId now = ObjectiveManager.Current;
            bool want = on && (now == ObjectiveId.ReturnToCove || now == ObjectiveId.LightSignal);
            if (want != storm)
            {
                storm = want;
                if (want) { rain.Play(); StoryKit.Think("A storm's rolling in. Wet wood won't burn: I need dry kindling."); }
                else { rain.Stop(); warning.intensity = 0f; strikeAt = -1f; }
                nextStrike = Time.time + 12f;
            }
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 4f);
            sky.intensity = flash * 2.5f;
            if (!storm) return;
            rain.transform.position = player.position + Vector3.up * 9f;

            if (strikeAt < 0f)
            {
                if (Time.time < nextStrike) return;
                // The air crackles where it is about to come down: just ahead of him.
                Vector3 p = player.position + StoryKit.Flat(player.forward) * Random.Range(1f, 4f) + StoryKit.Flat(Random.insideUnitSphere) * 1.5f;
                strike = new Vector3(p.x, StoryKit.Height(p.x, p.z, player.position.y), p.z);
                strikeAt = Time.time + 1.8f;
                warning.transform.position = strike + Vector3.up * 0.4f;
                SynthAudio.At(SynthAudio.Spark, strike, 0.7f, 1.7f, 20f);
                return;
            }
            warning.intensity = 2f + Mathf.PingPong(Time.time * 30f, 4f);
            if (Time.time < strikeAt) return;
            strikeAt = -1f;
            nextStrike = Time.time + Random.Range(7f, 14f);
            warning.intensity = 0f;
            flash = 1f;
            SynthAudio.At(SynthAudio.BreakerTrip, strike, 1f, 0.35f, 90f);
            if (StoryKit.Flat(player.position - strike).magnitude < 2.6f)
                player.GetComponent<PlayerHealth>()?.Damage(35f, "Lightning struck beside you");
        }

        void OnGUI()
        {
            if (!built || player == null || Rank < (int)ObjectiveId.FindSurveyClues || Rank >= (int)ObjectiveId.MeetRescue || Time.timeScale == 0f) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            float y = Screen.height - 46f;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(24f, y, 164f, 12f), Texture2D.whiteTexture);
            GUI.color = Water < 30f ? new Color(0.9f, 0.4f, 0.2f) : new Color(0.35f, 0.7f, 0.95f);
            GUI.DrawTexture(new Rect(26f, y + 2f, 1.6f * Water, 8f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(24f, y - 22f, 300f, 22f), "WATER", style);
            ObjectiveId now = ObjectiveManager.Current;
            string need = now == ObjectiveId.ReachSpillway && !pryBar ? "The door is swollen shut: find something to force it"
                : (now == ObjectiveId.ReturnToCove || now == ObjectiveId.LightSignal) ? $"Dry kindling for the beacon: {kindling}/{Needed}" : null;
            if (need != null) GUI.Label(new Rect(24f, 62f, 520f, 22f), need, style);
        }
    }
}
