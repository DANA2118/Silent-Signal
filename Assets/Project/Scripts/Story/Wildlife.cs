using System.Collections;
using System.Collections.Generic;
using SilentSignal.World;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>The island's animals and the last act.
    ///
    /// Before the call (Calm): wild boar root about in three territories just off the cable route up to the station.
    /// They see (a forward cone, blocked by rock and buildings) and hear (running is loud, crouch-walking with C is
    /// near silent); their awareness fills an on-screen meter, they stop and stare when suspicious, and once he is
    /// spotted one charges (squeal, a quick look round at it, then it's on him). Climbing above them or getting far
    /// from their ground makes them give up. A big snake lies coiled beside the path: it rears and hisses as a warning
    /// and strikes if he walks right up to it. Deer graze and bolt, robins hop and fly off: not everything here is
    /// out to hurt him.
    ///
    /// After the call (Hunt): leaving the hub with the lantern, a sounder of boar bursts out of the scrub behind him
    /// (a short, forced beat: the view swings to them, he stumbles back, turns, "RUN"). They chase him all the way
    /// down to the cove, in bursts with pauses to catch their breath. Once the beacon is lit (Defend) they won't come
    /// close to the fire but circle it, dashing in when he strays; when the boat arrives its horn and searchlight
    /// scatter them squealing into the dark (Over).</summary>
    public class Wildlife : MonoBehaviour
    {
        public static Wildlife Active { get; private set; }
        public enum Phase { Calm, Hunt, Defend, Over }
        public Phase Now { get; private set; } = Phase.Calm;
        /// <summary>Objective text while the boars are on him (ObjectiveManager shows it instead of the normal line).</summary>
        public static string ObjectiveOverride => Active != null ? Active.objectiveLine : null;

        // player state, refreshed each frame for the animals
        public Transform Player { get; private set; }
        public Vector3 PlayerPos { get; private set; }
        public Vector3 PlayerChest => PlayerPos + Vector3.up * (PlayerSneak.Sneaking ? 0.7f : 1.25f);
        public float PlayerSpeed { get; private set; }
        public bool PlayerRunning { get; private set; }
        public bool Busy => cinematic;

        Transform content;
        bool built, cinematic, taughtSneak, warnedSnake, notedDeer, firstSpotted;
        string objectiveLine;
        float lastSpottedBeat = -99f, lastHitLine = -99f, lastHit = -99f;
        readonly List<Boar> boars = new List<Boar>();
        readonly List<Boar> pack = new List<Boar>();
        readonly List<Vector3> territories = new List<Vector3>();
        AudioSource heartbeat;
        CharacterController cc;
        FirstPersonController fpc;
        PlayerHealth health;
        Vector3 lastPos;
        GUIStyle hudStyle, smallStyle;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; if (health != null) health.Revived -= OnRevived; }

        void Update()
        {
            if (!built)
            {
                if (StationSeven.Active == null || StationSeven.Active.HubFrame == null || IslandAmbience.Active == null ||
                    Time.timeSinceLevelLoad < 3f) return;
                built = true;
                Build();
            }
            if (Player == null)
            {
                Player = StoryKit.Player;
                if (Player == null) return;
                cc = Player.GetComponent<CharacterController>();
                fpc = Player.GetComponent<FirstPersonController>();
                lastPos = Player.position;
            }
            if (health == null && PlayerHealth.Active != null) { health = PlayerHealth.Active; health.Revived += OnRevived; }

            bool islandOn = StoryKit.Island != null && StoryKit.Island.gameObject.activeInHierarchy && !Grotto.InVault;
            if (content.gameObject.activeSelf != islandOn) content.gameObject.SetActive(islandOn);

            PlayerPos = Player.position;
            Vector3 v = (PlayerPos - lastPos) / Mathf.Max(Time.deltaTime, 1e-4f);
            v.y = 0f;
            lastPos = PlayerPos;
            PlayerSpeed = Mathf.Lerp(PlayerSpeed, Mathf.Min(v.magnitude, 12f), Time.deltaTime * 8f);
            PlayerRunning = fpc != null && fpc.IsRunning && PlayerSpeed > 3f;

            if (!islandOn) return;
            Director();
            Teach();
            UpdateHeartbeat();
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            content = new GameObject("Wildlife (content)").transform;
            content.SetParent(transform, false);
            var climb = StationSeven.ClimbRoute;
            var rnd = new System.Random(77);

            // Three boar grounds just off the cable route, on the side away from the scree.
            foreach ((int seg, int count) in new[] { (4, 2), (5, 3), (6, 2) })
            {
                Vector2 a = climb[seg], b = climb[seg + 1];
                Vector2 mid = (a + b) * 0.5f, dir = (b - a).normalized, side = new Vector2(-dir.y, dir.x);
                Vector3 best = default;
                bool found = false;
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector2 c = mid + side * s * 19f;
                    if ((c - new Vector2(36.7f, -19.7f)).magnitude < 14f) continue;   // not on the scree
                    if (Spot(c, 0f, 6f, rnd, out Vector3 p)) { best = p; found = true; break; }
                }
                if (!found) continue;
                territories.Add(best);
                for (int i = 0; i < count; i++)
                    if (Spot(new Vector2(best.x, best.z), 1f, 5f, rnd, out Vector3 p))
                    {
                        Boar boar = Boar.Spawn(this, content, p, (float)rnd.NextDouble() * 360f, best, 9f);
                        if (boar != null) boars.Add(boar);
                    }
            }

            // A big snake coiled in the grass beside the path, low on the climb, and one by the beach path.
            foreach ((Vector2 a, Vector2 b) in new[] { (climb[1], climb[3]), (StationSeven.ReturnRoute[11], StationSeven.ReturnRoute[12]) })
            {
                Vector2 mid = (a + b) * 0.5f, dir = (b - a).normalized, side = new Vector2(-dir.y, dir.x);
                if (Spot(mid + side * 4.2f, 0f, 1.5f, rnd, out Vector3 p) || Spot(mid - side * 4.2f, 0f, 1.5f, rnd, out p))
                    Snake.Spawn(this, content, p, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + 90f);
            }

            // Harmless: deer on the summit meadow and above the fort, robins on the wake beach and by the hub.
            Vector2 hub = StationSite.HubSite;
            for (int i = 0; i < 3; i++)
                if (Spot(hub + new Vector2(24f, 22f), 0f, 14f, rnd, out Vector3 p)) Stag.Spawn(this, content, p, (float)rnd.NextDouble() * 360f);
            for (int i = 0; i < 2; i++)
                if (Spot(new Vector2(84f, -104f), 0f, 12f, rnd, out Vector3 p)) Stag.Spawn(this, content, p, (float)rnd.NextDouble() * 360f);
            for (int i = 0; i < 4; i++)
                if (Spot(new Vector2(121f, -160f), 3f, 14f, rnd, out Vector3 p, 0.4f)) Bird.Spawn(this, content, p);
            for (int i = 0; i < 3; i++)
                if (Spot(hub + new Vector2(-2f, -9f), 2f, 8f, rnd, out Vector3 p)) Bird.Spawn(this, content, p);

            heartbeat = gameObject.AddComponent<AudioSource>();
            heartbeat.clip = SynthAudio.Heartbeat;
            heartbeat.loop = true;
            heartbeat.spatialBlend = 0f;
            heartbeat.volume = 0f;
            heartbeat.ignoreListenerPause = true;
            heartbeat.Play();
        }

        /// <summary>Open, fairly flat island ground near anchor (not on the hub, tower pad, beach water or bare cliff).</summary>
        public static bool Spot(Vector2 anchor, float rMin, float rMax, System.Random rnd, out Vector3 point, float minAboveSea = 1f)
        {
            for (int t = 0; t < 40; t++)
            {
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2f, r = Mathf.Lerp(rMin, rMax, (float)rnd.NextDouble());
                Vector2 q = anchor + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                if ((q - StationSite.HubSite).magnitude < 9f || (q - StationSite.PadCentre).magnitude < 14f) continue;
                if (!StoryKit.Ground(q.x, q.y, out RaycastHit h) || h.normal.y < 0.86f || h.point.y < StoryKit.SeaLevel + minAboveSea) continue;
                point = h.point;
                return true;
            }
            point = default;
            return false;
        }

        // ------------------------------------------------------------------ the last act

        void Director()
        {
            ObjectiveId now = ObjectiveManager.Current;
            RescueEnding rescue = RescueEnding.Active;
            switch (Now)
            {
                case Phase.Calm:
                    objectiveLine = null;
                    if (now == ObjectiveId.ReturnToCove && rescue != null && rescue.LanternTaken && StationSeven.Active != null &&
                        StoryKit.Flat(PlayerPos - StationSeven.Active.HubFrame.position).magnitude > 6.5f && !cinematic && Readable.Open == null)
                        StartCoroutine(Ambush());
                    break;
                case Phase.Hunt:
                    objectiveLine = "Outrun the boars: get down to the cove";
                    if (rescue != null && rescue.FireLit) { Now = Phase.Defend; StartCoroutine(FireBeat()); }
                    break;
                case Phase.Defend:
                    objectiveLine = rescue != null && rescue.Boat != null ? "Hold out by the fire: the boat is coming in"
                        : "Stay by the fire. Keep the boars back until the boat comes";
                    if (rescue != null && rescue.BoatArrived) { Now = Phase.Over; StartCoroutine(BoatBeat()); }
                    break;
                case Phase.Over:
                    objectiveLine = null;
                    break;
            }
        }

        /// <summary>The sounder breaks cover behind him as he leaves the hub with the lantern.</summary>
        IEnumerator Ambush()
        {
            cinematic = true;
            Now = Phase.Hunt;
            // Behind him: back up the hill toward the tower, so they drive him down the return route.
            Vector2 down = (StationSeven.ReturnRoute[3] - StationSeven.ReturnRoute[0]).normalized;
            Vector2 at = new Vector2(PlayerPos.x, PlayerPos.z) - down * 24f;
            var rnd = new System.Random(5);
            Vector3 alphaAt = default;
            for (int i = 0; i < 3; i++)
            {
                Vector2 c = at + new Vector2(-down.y, down.x) * ((i - 1) * 4.5f);
                if (!Spot(c, 0f, 4f, rnd, out Vector3 p) && !Spot(at, 0f, 9f, rnd, out p)) continue;
                Boar b = Boar.Spawn(this, content, p, Mathf.Atan2(down.x, down.y) * Mathf.Rad2Deg, p, 0f, hunter: true);
                if (b == null) continue;
                pack.Add(b);
                if (i == 1 || alphaAt == default) alphaAt = p;
            }
            // Any boar still near its ground joins in too.
            foreach (Boar b in boars) if (b != null && (b.transform.position - PlayerPos).magnitude < 60f) b.JoinHunt();
            if (pack.Count == 0) { cinematic = false; yield break; }

            SynthAudio.At(SynthAudio.BoarSqueal, alphaAt + Vector3.up, 1f, 0.95f, 120f);
            SynthAudio.At(SynthAudio.BoarBark, alphaAt + Vector3.up, 1f, 1.05f, 120f);
            foreach (Boar b in pack) b.Stare(1.6f);
            fpc?.SetControlEnabled(false);
            InjuryFeedback.Active?.Jolt(0.35f, 0.04f);
            yield return LookAt(alphaAt + Vector3.up * 0.5f, 0.55f);
            StoryKit.Think("Boar! A whole pack of them... coming straight for me!", 2f);
            yield return new WaitForSeconds(0.55f);
            // He stumbles back a step, then wheels round toward the path down.
            yield return Shove(-StoryKit.Flat(alphaAt - PlayerPos).normalized, 1.6f, 0.4f);
            InjuryFeedback.Active?.Jolt(0.45f, 0.08f);
            Vector3 away = PlayerPos + new Vector3(down.x, 0f, down.y) * 10f + Vector3.up * 1.4f;
            yield return LookAt(away, 0.45f);
            fpc?.SetControlEnabled(true);
            cinematic = false;
            StoryKit.Think("RUN! Down to the cove... the fire, the boat. Don't stop!", 2f);
            GameEvents.Toast("Run! Hold Shift to sprint");
        }

        IEnumerator FireBeat()
        {
            yield return new WaitForSeconds(1.2f);
            foreach (Boar b in AllBoars()) b.Startle(RescueEnding.Active.Pile.position);
            StoryKit.Think("They hate the fire! Stay close to it. Stay in the light.", 2f);
        }

        IEnumerator BoatBeat()
        {
            RescueEnding rescue = RescueEnding.Active;
            if (rescue == null || rescue.Boat == null)
            {
                // No boat to look at (yet): the engine noise alone sends them off, from the shore side.
                Vector3 from = rescue != null && rescue.Pile != null ? rescue.Pile.position : PlayerPos;
                foreach (Boar b in AllBoars()) b.Flee(from);
                yield break;
            }
            cinematic = true;
            fpc?.SetControlEnabled(false);
            yield return LookAt(rescue.Boat.position + Vector3.up * 2f, 0.7f);
            SynthAudio.At(SynthAudio.Horn, rescue.Boat.position, 1f, 0.95f, 1500f);
            foreach (Boar b in AllBoars()) b.Flee(rescue.Boat.position);
            yield return new WaitForSeconds(0.5f);
            fpc?.SetControlEnabled(true);
            cinematic = false;
            StoryKit.Think("The horn... they're running! Go, go, get to the boat!", 2f);
        }

        IEnumerable<Boar> AllBoars()
        {
            foreach (Boar b in boars) if (b != null && b.Hunting) yield return b;
            foreach (Boar b in pack) if (b != null) yield return b;
        }

        // ------------------------------------------------------------------ what the animals report

        /// <summary>A calm boar has fully spotted him and is charging: a quick, forced glance at it (once in a while).</summary>
        public void Spotted(Boar boar)
        {
            if (Now != Phase.Calm) return;
            if (!firstSpotted)
            {
                firstSpotted = true;
                StoryKit.Think("It's seen me! Get away from it... or get up on something high!", 2f);
            }
            if (Time.time - lastSpottedBeat < 25f || cinematic) return;
            lastSpottedBeat = Time.time;
            StartCoroutine(Glance(boar.transform.position + Vector3.up * 0.6f));
        }

        IEnumerator Glance(Vector3 at)
        {
            cinematic = true;
            fpc?.SetControlEnabled(false);
            InjuryFeedback.Active?.Jolt(0.3f, 0.03f);
            yield return LookAt(at, 0.35f);
            yield return new WaitForSeconds(0.25f);
            fpc?.SetControlEnabled(true);
            cinematic = false;
        }

        /// <summary>A boar's tusks caught him: damage, a hard jolt and a shove along its charge.</summary>
        public void Gored(Boar boar, float damage)
        {
            if (Time.time - lastHit < 0.8f) return;
            lastHit = Time.time;
            if (health == null) health = PlayerHealth.Active;
            health?.Damage(damage, "Gored by a wild boar");
            InjuryFeedback.Active?.Jolt(0.9f, 0.16f, 0.75f, 0.45f);
            SynthAudio.At(SynthAudio.BoarSqueal, boar.transform.position + Vector3.up, 0.8f, 1.15f, 60f);
            Vector3 push = StoryKit.Flat(PlayerPos - boar.transform.position).normalized + boar.transform.forward;
            StartCoroutine(Shove(StoryKit.Flat(push).normalized, 2.2f, 0.28f));
            if (Time.time - lastHitLine > 12f && (health == null || !health.Dead))
            {
                lastHitLine = Time.time;
                string[] lines = { "Argh! My leg...", "It got me! Keep moving!", "Ahh! Don't stop, don't stop!" };
                StoryKit.Think(lines[Random.Range(0, lines.Length)], 1.5f);
            }
        }

        public void SnakeBite(Vector3 from)
        {
            if (health == null) health = PlayerHealth.Active;
            health?.Damage(16f, "Bitten by a snake");
            InjuryFeedback.Active?.Jolt(0.7f, 0.1f, 0.8f, 0.6f);
            StartCoroutine(Shove(StoryKit.Flat(PlayerPos - from).normalized, 1.4f, 0.25f));
            StoryKit.Think("Ahh! It bit me! Get away from it!", 1.5f);
        }

        public void SnakeWarning()
        {
            if (warnedSnake) return;
            warnedSnake = true;
            StoryKit.Think("A snake... a big one. Back away. Slowly. Go round it.", 2f);
        }

        public void DeerSeen()
        {
            if (notedDeer || Now != Phase.Calm) return;
            notedDeer = true;
            StoryKit.Think("Deer. At least not everything on this island wants me dead.", 2f);
        }

        void OnRevived()
        {
            // Back from a checkpoint: whatever had him backs off and the meter clears.
            foreach (Boar b in boars) if (b != null) b.Reset(PlayerPos);
            foreach (Boar b in pack) if (b != null) b.Reset(PlayerPos);
        }

        /// <summary>First time he comes near boar ground: how to get past.</summary>
        void Teach()
        {
            if (taughtSneak || Now != Phase.Calm || cinematic) return;
            foreach (Vector3 t in territories)
            {
                if (StoryKit.Flat(t - PlayerPos).magnitude > 38f) continue;
                taughtSneak = true;
                StoryKit.Think("Wild boar, rooting up ahead. If they spot me... Keep low and keep the rocks between us.", 2f);
                GameEvents.Toast("Hold C to crouch and sneak. Running is loud. Watch the eye meter.");
                return;
            }
        }

        // ------------------------------------------------------------------ helpers the animals use

        /// <summary>Nothing solid between the two points (the player and the animals themselves don't count).</summary>
        public bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, hits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Transform t = hits[i].collider.transform;
                if (Player != null && t.IsChildOf(Player)) continue;
                if (t.GetComponentInParent<AnimalBody>() != null) continue;
                if (hits[i].distance < len - 0.3f) return false;
            }
            return true;
        }

        /// <summary>He is up somewhere a boar can't follow (a rock, the tower ladder, a wall).</summary>
        public bool PlayerOutOfReach(Vector3 animal) => PlayerPos.y - animal.y > 1.7f || FirstPersonBodyFix.Suspended;

        // ------------------------------------------------------------------ cinematic moves

        IEnumerator LookAt(Vector3 target, float seconds)
        {
            if (Player == null || fpc == null) yield break;
            Quaternion yaw0 = Player.rotation;
            Vector3 flat = StoryKit.Flat(target - PlayerPos);
            if (flat.sqrMagnitude < 0.01f) yield break;
            Quaternion yaw1 = Quaternion.LookRotation(flat.normalized);
            float pitch0 = fpc.Pitch;
            Vector3 eye = PlayerPos + Vector3.up * 1.65f;
            float pitch1 = Mathf.Clamp(-Mathf.Atan2(target.y - eye.y, flat.magnitude) * Mathf.Rad2Deg, -30f, 35f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                Player.rotation = Quaternion.Slerp(yaw0, yaw1, e);
                fpc.SetPitch(Mathf.Lerp(pitch0, pitch1, e));
                yield return null;
            }
            Player.rotation = yaw1;
            fpc.SetPitch(pitch1);
        }

        IEnumerator Shove(Vector3 dir, float distance, float seconds)
        {
            if (cc == null) yield break;
            float done = 0f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.Sin(Mathf.Clamp01(t / seconds) * Mathf.PI) * Mathf.PI / 2f;   // integrates to 1 over the push
                float step = distance * k * Time.deltaTime / seconds;
                done += step;
                if (cc.enabled) cc.Move(dir * step + Vector3.down * 0.02f);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ HUD

        public float Danger()
        {
            float d = 0f;
            foreach (Boar b in boars) if (b != null && b.isActiveAndEnabled) d = Mathf.Max(d, b.Awareness);
            foreach (Boar b in pack) if (b != null && b.isActiveAndEnabled) d = Mathf.Max(d, b.Awareness);
            return d;
        }

        bool NearBoars(float range)
        {
            foreach (Boar b in boars) if (b != null && b.isActiveAndEnabled && StoryKit.Flat(b.transform.position - PlayerPos).magnitude < range) return true;
            foreach (Boar b in pack) if (b != null && b.isActiveAndEnabled && StoryKit.Flat(b.transform.position - PlayerPos).magnitude < range) return true;
            return false;
        }

        void UpdateHeartbeat()
        {
            if (heartbeat == null) return;
            float want = Now == Phase.Hunt ? 0.55f : Now == Phase.Defend ? 0.35f : Mathf.InverseLerp(0.3f, 1f, Danger()) * 0.5f;
            if (Now == Phase.Over) want = 0f;
            heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, want, Time.deltaTime * 0.5f);
            heartbeat.pitch = Now == Phase.Hunt ? 1.25f : 1f;
        }

        void OnGUI()
        {
            if (!built || Player == null || Grotto.InVault || Readable.Open != null) return;
            if (IslandSurvivalEpisode.Active != null && IslandSurvivalEpisode.Active.NotebookOpen) return;
            float danger = Danger();
            bool hunted = Now == Phase.Hunt || Now == Phase.Defend;
            bool show = hunted || danger > 0.02f || NearBoars(40f) || PlayerSneak.Sneaking;
            if (!show || Now == Phase.Over) return;
            if (hudStyle == null)
            {
                hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            }
            float s = Screen.height / 1080f;
            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;
            var bar = new Rect(w / 2f - 130f, 158f, 260f, 10f);
            string label;
            Color c;
            if (hunted) { label = Now == Phase.Defend ? "KEEP THEM BACK" : "HUNTED"; c = new Color(0.95f, 0.2f, 0.12f); danger = 1f; }
            else if (danger >= 0.99f) { label = "SPOTTED"; c = new Color(0.95f, 0.2f, 0.12f); }
            else if (danger > 0.35f) { label = "NOTICED"; c = new Color(1f, 0.65f, 0.15f); }
            else { label = "HIDDEN"; c = new Color(0.85f, 0.9f, 0.85f); }
            float pulse = hunted ? 0.75f + 0.25f * Mathf.Sin(Time.time * 7f) : 1f;
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), Texture2D.whiteTexture);
            GUI.color = new Color(c.r, c.g, c.b, 0.9f * pulse);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(danger), bar.height), Texture2D.whiteTexture);
            hudStyle.normal.textColor = new Color(c.r, c.g, c.b, pulse);
            GUI.Label(new Rect(bar.x, bar.y - 30f, bar.width, 28f), label, hudStyle);
            if (PlayerSneak.Sneaking)
            {
                smallStyle.normal.textColor = new Color(1f, 1f, 1f, 0.75f);
                GUI.Label(new Rect(bar.x, bar.y + 12f, bar.width, 22f), "crouched  (quiet)", smallStyle);
            }
            GUI.color = old;
            GUI.matrix = prev;
        }
    }
}
