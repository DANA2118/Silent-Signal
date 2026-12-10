using System.Collections;
using System.Collections.Generic;
using SilentSignal.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.Story
{
    /// <summary>Agent.md sections 4-6, built at runtime when the IslandSurvival scene loads (no scene edits):
    ///  4. the climb from the tunnel landing to the summit, following an old half-buried power cable (with loose scree
    ///     off to the side that sends him sliding back),
    ///  5. Station Seven's hub beside the antenna: maintenance card, power diagram and a three-lever panel on a
    ///     backup supply that carries two circuits (work lights must go off for the hub and antenna),
    ///  6. the antenna link: a loose coax lead to plug into the triangle socket, then tuning to Rescue Watch.
    /// The distress call, grid reference, return and rescue live in RescueEnding.</summary>
    public class StationSeven : MonoBehaviour
    {
        public static StationSeven Active { get; private set; }

        // Walkable route from the tunnel landing to the hub (StoryRoute A* over the scan, baked).
        public static readonly Vector2[] ClimbRoute =
        {
            new Vector2(52f, -77.8f), new Vector2(60f, -71.8f), new Vector2(60f, -67.8f), new Vector2(52f, -59.8f),
            new Vector2(52f, -49.8f), new Vector2(30f, -25.8f), new Vector2(8f, -1.8f), new Vector2(-22f, 16.2f),
            new Vector2(-20f, 18.2f), new Vector2(-22f, 20.2f), new Vector2(-20f, 28.2f), new Vector2(-24f, 30.2f),
        };
        // Walkable route from the hub back down to the wreck cove on the south-east beach (baked the same way, with
        // the hops down the rocks east of the fort allowed).
        public static readonly Vector2[] ReturnRoute =
        {
            new Vector2(-24f, 30f), new Vector2(-30f, 22f), new Vector2(-18f, 12f), new Vector2(-6f, 8f), new Vector2(8f, -4f),
            new Vector2(10f, -4f), new Vector2(52f, -50f), new Vector2(52f, -54f), new Vector2(60f, -68f), new Vector2(62f, -84f),
            new Vector2(68f, -92f), new Vector2(98f, -92f), new Vector2(108f, -100f), new Vector2(108f, -104f), new Vector2(114f, -108f),
            new Vector2(104f, -112f), new Vector2(108f, -118f), new Vector2(108f, -124f), new Vector2(114f, -130f), new Vector2(114f, -136f),
            new Vector2(118f, -140f), new Vector2(116f, -152f),
        };
        static Vector2 HubSite => StationSite.HubSite;
        static Vector2 TowerFoot => StationSite.TowerFoot;
        static Vector3 MastTop => StationSite.MastTop;
        // Loose scree on the steep shoulder beside the cable route, below the summit meadow.
        static readonly Vector2 ScreeCentre = new Vector2(36.7f, -19.7f);
        // Where the tunnel comes up: a cellar door in the stone house's east wall (the scan's wall, facing the yard).
        // Measured on the unlevelled scan, so read through IslandLevel.Map like the tunnel's own constants.
        static readonly Vector3 CellarDoorOnScan = new Vector3(50.27f, 262.7f, -76f);
        public static Vector3 CellarDoor => IslandLevel.Map(CellarDoorOnScan);
        public static Vector3 CellarFacing => StoryKit.Flat(IslandLevel.Rotation * new Vector3(0.92f, 0f, -0.38f)).normalized;
        const float ScreeRadius = 7f;

        const float LeverOn = 50f, LeverOff = 130f; // handle swung up-and-out / down-and-out from the panel
        public const float HubW = 6f, HubD = 4.4f, HubH = 2.6f, Wall = 0.22f;

        public static readonly string[] Channels = { "06", "09", "12", "16", "22" };
        public const int RescueChannel = 3;

        Transform content;
        Transform hubFrame;
        float floorY;
        bool built;
        Transform player;

        // state
        public bool WorkLights { get; private set; } = true;
        public bool HubPower { get; private set; }
        public bool AntennaPower { get; private set; }
        public bool Powered => HubPower && AntennaPower;
        public bool CablePlugged { get; private set; }
        public int Channel { get; private set; }
        public bool OnRescueWatch => Powered && CablePlugged && TowerClimb.FeedClosed && Channel == RescueChannel;
        public bool LinkUp => Powered && CablePlugged && TowerClimb.FeedClosed;
        public Transform HubDoor { get; private set; }
        public Transform RadioPoint { get; private set; }
        public Transform LanternPoint { get; private set; }
        public Transform HubFrame => hubFrame;

        // pieces
        readonly Transform[] leverHandles = new Transform[3];
        readonly bool[] leverBusy = new bool[3];
        readonly float[] leverPos = { 1f, 0f, 0f };   // 0 down (off) .. 1 up (on), as the hand holds it
        float dialPos;                                // 0..1 across the channel detents
        Transform dialKnob;
        Renderer hubLamp, antennaLamp, overloadLamp;
        Material lampOff, lampGreen, lampAmber;
        Light workLight;
        Renderer workBulb;
        Light mastLight;
        Renderer mastBulb;
        TextMesh display;
        AudioSource hum, radioAudio, panelAudio;
        GameObject leadOnTable, leadPlugged;
        Transform landing;
        readonly List<(Vector3 at, float radius, ObjectiveId[] when, string text, bool done)> thoughts =
            new List<(Vector3, float, ObjectiveId[], string, bool)>();
        float lastThought = -99f, landingSince = -1f, screeCooldown;
        bool cardRead, diagramRead, logRead;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name != IslandSurvivalEpisode.SceneName) return;
                var go = new GameObject("Station Seven (runtime)");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<StationSeven>();
                go.AddComponent<RescueEnding>();
                go.AddComponent<MissingTeam>();
                go.AddComponent<Expedition>();
                go.AddComponent<Grotto>();
                go.AddComponent<TowerClimb>();
                go.AddComponent<Wildlife>();
            };
        }

        void OnEnable()
        {
            Active = this;
            IslandSurveyNotebook.StationPages.Clear();
            IslandSurvivalEpisode.ExtraWaypoint = Waypoint;
            GameEvents.OnObjectiveChanged += OnObjective;
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            IslandSurvivalEpisode.ExtraWaypoint = null;
            GameEvents.OnObjectiveChanged -= OnObjective;
        }

        public static bool Stage(ObjectiveId id) => ObjectiveManager.Current == id;

        void Update()
        {
            if (!built)
            {
                if (Time.frameCount % 15 != 0 || StoryKit.Island == null || IslandAmbience.Active == null ||
                    GameObject.Find("Survey post") == null) return;
                built = true;
                Build();
            }

            bool islandOn = StoryKit.Island != null && StoryKit.Island.gameObject.activeInHierarchy;
            if (content.gameObject.activeSelf != islandOn) content.gameObject.SetActive(islandOn);

            if (player == null) player = StoryKit.Player;
            if (player == null) return;

            if (ObjectiveManager.Current == ObjectiveId.TunnelExitReached && islandOn)
            {
                if (landingSince < 0f) landingSince = Time.time;
                if (Time.time - landingSince > 3f)
                {
                    ObjectiveManager.Set(ObjectiveId.ClimbToStation);
                    StoryKit.Think("I'm through. There's the antenna, up on the hill. That's where the radio will be.");
                    lastThought = Time.time;
                }
            }

            Thoughts();
            Scree();
            if (Stage(ObjectiveId.ClimbToStation) && hubFrame != null &&
                (StoryKit.Flat(player.position - hubFrame.position)).magnitude < 7f)
            {
                ObjectiveManager.Set(ObjectiveId.RestoreHubPower);
                StoryKit.Think("The antenna's still here. Let's see if it has power.");
                lastThought = Time.time;
            }
            Blink();
        }

        void OnObjective(ObjectiveId id) { }

        Transform sidePoint;

        (Transform, string) Waypoint()
        {
            Vector3 at = default;
            string label = null;
            if ((MissingTeam.Active != null && MissingTeam.Active.TryWaypoint(out at, out label)) ||
                (Grotto.Active != null && Grotto.Active.TryWaypoint(out at, out label)) ||
                (TowerClimb.Active != null && TowerClimb.Active.TryWaypoint(out at, out label)) ||
                (Expedition.Active != null && Expedition.Active.TryWaypoint(out at, out label)))
            {
                if (sidePoint == null) sidePoint = new GameObject("Side waypoint").transform;
                sidePoint.position = at;
                return (sidePoint, label);
            }
            switch (ObjectiveManager.Current)
            {
                case ObjectiveId.ClimbToStation: return (HubDoor, "RIDGE ANTENNA");
                case ObjectiveId.RestoreHubPower:
                    return MissingTeam.HoldingFuse ? (FuseMount, "MAIN FUSE HOLDER") : (panelPoint, "POWER PANEL");
                case ObjectiveId.RepairAntennaLink:
                case ObjectiveId.TuneRescueWatch:
                case ObjectiveId.CallRescue:
                case ObjectiveId.SendLandingPoint: return (RadioPoint, "STATION RADIO");
            }
            return RescueEnding.Active != null ? RescueEnding.Active.Waypoint() : (null, "");
        }

        Transform panelPoint;
        public Transform PanelPoint => panelPoint;
        public Transform FuseMount { get; private set; }

        // ------------------------------------------------------------------ build

        void Build()
        {
            content = new GameObject("Island content").transform;
            content.SetParent(transform, false);
            BuildClimb();
            BuildHub();
            BuildMast();
        }

        void BuildClimb()
        {
            // The armoured cable that fed the station from the old spillway works, exposed where rain washed the soil.
            var route = new List<Vector2>(ClimbRoute);
            route.Add(HubSite + new Vector2(3.4f, -1.2f)); // beside the hut's east wall
            List<Vector3> cable = StoryProps.Drape(route, 0.8f, 0.012f);
            Material rubber = StoryKit.Colour(new Color(0.07f, 0.07f, 0.065f), 0.35f, 0.1f);
            StoryProps.Tube("Old power cable", content, cable, 0.03f, rubber, 31, 0.012f);

            // Concrete cable markers every ~25 m, tilted and sunk with age, and the odd cairn at a turn.
            Material concrete = StoryKit.Art.concreteFloor != null ? StoryKit.Art.concreteFloor : StoryKit.Colour(Color.gray);
            float run = 0f;
            var rng = new System.Random(3);
            for (int i = 1; i < cable.Count; i++)
            {
                run += Vector3.Distance(cable[i], cable[i - 1]);
                if (run < 24f) continue;
                run = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, (cable[i] - cable[i - 1]).normalized) * 0.45f;
                Vector3 p = cable[i] + side;
                if (!StoryKit.Ground(p.x, p.z, out RaycastHit h)) continue;
                StoryKit.Slab("Cable marker", content, h.point + Vector3.up * 0.08f,
                    Quaternion.Euler((float)rng.NextDouble() * 10f - 5f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 12f - 6f),
                    new Vector3(0.28f, 0.42f, 0.28f), concrete, 0.6f, false);
            }
            int[] cairnAt = { 3, 6, 8 };
            foreach (int k in cairnAt)
            {
                Vector2 c = ClimbRoute[k] + new Vector2(1.6f, 1.2f);
                if (StoryKit.Ground(c.x, c.y, out RaycastHit h)) StoryProps.Cairn(content, h.point, 40 + k, 0.65f);
            }

            // Scree: loose stones strewn over the steep shoulder.
            for (int i = 0; i < 70; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)rng.NextDouble()) * ScreeRadius;
                Vector2 q = ScreeCentre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!StoryKit.Ground(q.x, q.y, out RaycastHit h)) continue;
                string id = i % 3 == 0 ? "rock_07" : i % 3 == 1 ? "rock_09" : "stone_01";
                GameObject s = StoryKit.Spawn(id, content, h.point, Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, 0f));
                if (s == null) continue;
                StoryKit.FitLargest(s, 0.12f + (float)rng.NextDouble() * 0.35f);
                StoryKit.SitOn(s, h.point.y, 0.03f);
            }

            // The way back down to the cove: cairns at roughly every 26 m and at the sharp turns.
            float since = 99f;
            for (int i = 1; i < ReturnRoute.Length - 1; i++)
            {
                Vector2 a = ReturnRoute[i - 1], b = ReturnRoute[i], c = ReturnRoute[i + 1];
                since += Vector2.Distance(a, b);
                bool turn = Vector2.Angle(b - a, c - b) > 50f;
                if (since < 26f && !(turn && since > 9f)) continue;
                since = 0f;
                Vector2 off = Vector2.Perpendicular((c - a).normalized) * 1.4f;
                if (StoryKit.Ground(b.x + off.x, b.y + off.y, out RaycastHit h) && !StoryRoute.Overhang(h.point.x, h.point.z, h.point.y))
                    StoryProps.Cairn(content, h.point, 70 + i, 0.75f);
            }

            landing = new GameObject("Tunnel landing").transform;
            landing.SetParent(content, false);
            if (StoryKit.Ground(ClimbRoute[0].x, ClimbRoute[0].y, out RaycastHit lh)) landing.position = lh.point;
            BuildCellarDoor();

            AddThought(ClimbRoute[2], 6f, "An old power cable, half buried. It runs uphill... toward the mast.", ObjectiveId.ClimbToStation);
            AddThought(ClimbRoute[7], 6f, "The cable's still heading for the antenna. Not far now.", ObjectiveId.ClimbToStation);
        }

        /// <summary>The tunnel climbs under the hill into the stone house's cellar; he comes out through an old plank
        /// door at the foot of its east wall, onto the yard. The door stands ajar, dark inside, a worn step in front.</summary>
        void BuildCellarDoor()
        {
            Vector3 door = CellarDoor, facing = CellarFacing;
            if (!StoryKit.Ground(door.x + facing.x * 0.6f, door.z + facing.z * 0.6f, out RaycastHit g)) return;
            StoryArt art = StoryKit.Art;
            Material wood = art.oldPlanks != null ? art.oldPlanks : StoryKit.Colour(new Color(0.36f, 0.29f, 0.22f));
            Material stone = art.concreteWall != null ? art.concreteWall : StoryKit.Colour(new Color(0.55f, 0.54f, 0.5f));
            Material rust = art.rustedMetal != null ? art.rustedMetal : StoryKit.Colour(new Color(0.35f, 0.2f, 0.12f), 0.25f, 0.4f);
            Material dark = StoryKit.Colour(new Color(0.015f, 0.014f, 0.012f), 0f);
            Quaternion face = Quaternion.LookRotation(facing);
            Vector3 sill = new Vector3(door.x, g.point.y, door.z) + facing * 0.12f;
            var root = new GameObject("Cellar door").transform;
            root.SetParent(content, false);
            root.SetPositionAndRotation(sill, face);
            Vector3 W(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));
            const float w = 1.0f, h = 1.95f;
            // Dark doorway (the cellar beyond), a stone surround and lintel, a worn step.
            StoryKit.Slab("Doorway", root, W(0f, h / 2f, -0.05f), face, new Vector3(w, h, 0.06f), dark, 1f, false);
            StoryKit.Slab("Jamb", root, W(-w / 2f - 0.11f, h / 2f + 0.05f, 0f), face, new Vector3(0.22f, h + 0.1f, 0.2f), stone, 1f, false);
            StoryKit.Slab("Jamb", root, W(w / 2f + 0.11f, h / 2f + 0.05f, 0f), face, new Vector3(0.22f, h + 0.1f, 0.2f), stone, 1f, false);
            StoryKit.Slab("Lintel", root, W(0f, h + 0.16f, 0f), face, new Vector3(w + 0.6f, 0.22f, 0.24f), stone, 1f, false);
            StoryKit.Slab("Step", root, W(0f, -0.06f, 0.32f), face, new Vector3(w + 0.4f, 0.2f, 0.5f), stone, 1f, false);
            // The plank door, swung open outward on its left hinge.
            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(-w / 2f, 0f, 0.04f);
            hinge.localRotation = Quaternion.Euler(0f, -62f, 0f);
            GameObject leaf = StoryKit.Slab("Door leaf", hinge, Vector3.zero, Quaternion.identity, new Vector3(w - 0.04f, h - 0.04f, 0.05f), wood, 1f, true);
            leaf.transform.localPosition = new Vector3((w - 0.04f) / 2f, h / 2f, 0f);
            leaf.transform.localRotation = Quaternion.identity;
            foreach (float y in new[] { 0.35f, h - 0.35f })
                StoryKit.Shape(PrimitiveType.Cube, "Strap hinge", hinge, hinge.TransformPoint(new Vector3(0.3f, y, 0.03f)), hinge.rotation,
                    new Vector3(0.6f, 0.05f, 0.012f), rust);
        }

        void AddThought(Vector2 at, float radius, string text, params ObjectiveId[] when)
        {
            float y = StoryKit.Height(at.x, at.y);
            thoughts.Add((new Vector3(at.x, y, at.y), radius, when, text, false));
        }

        void Thoughts()
        {
            if (Time.time - lastThought < 6f) return;
            Vector3 p = player.position;
            for (int i = 0; i < thoughts.Count; i++)
            {
                var t = thoughts[i];
                if (t.done) continue;
                if (t.when.Length > 0 && System.Array.IndexOf(t.when, ObjectiveManager.Current) < 0) continue;
                if ((StoryKit.Flat(t.at - p)).magnitude > t.radius) continue;
                t.done = true;
                thoughts[i] = t;
                lastThought = Time.time;
                StoryKit.Think(t.text);
                return;
            }
        }

        void Scree()
        {
            if (player == null) return;
            screeCooldown -= Time.deltaTime;
            Vector2 p = new Vector2(player.position.x, player.position.z);
            float d = Vector2.Distance(p, ScreeCentre);
            if (d > ScreeRadius * 0.8f || screeCooldown > 0f) return;
            screeCooldown = 4f;
            SynthAudio.At(SynthAudio.Scree, player.position + Vector3.down * 0.5f, 1f, Random.Range(0.85f, 1.1f), 30f);
            StartCoroutine(Slide());
            if (Time.time - lastThought > 6f)
            {
                lastThought = Time.time;
                StoryKit.Think("Loose stones. One slip here and I'm back at the bottom. Stay on the firm ground by the cable.");
            }
        }

        IEnumerator Slide()
        {
            if (!player.TryGetComponent(out CharacterController cc)) yield break;
            Vector2 away = (new Vector2(player.position.x, player.position.z) - ScreeCentre).normalized;
            Vector3 push = new Vector3(away.x, 0f, away.y);
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                if (cc.enabled) cc.Move((push * 3.2f * (1f - t / 0.7f) + Vector3.down * 2f) * Time.deltaTime);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ hub

        Vector3 HubWorld(Vector3 local) => hubFrame != null ? hubFrame.TransformPoint(local) : Vector3.zero;

        void BuildHub()
        {
            // Footprint ground: lowest and highest points under the hut.
            Vector2 toPath = (ClimbRoute[ClimbRoute.Length - 1] - HubSite).normalized;
            Quaternion yaw = Quaternion.LookRotation(new Vector3(toPath.x, 0f, toPath.y));
            float lo = float.MaxValue, hi = float.MinValue;
            for (float u = -HubW / 2f; u <= HubW / 2f + 0.01f; u += 0.75f)
                for (float v = -HubD / 2f; v <= HubD / 2f + 0.01f; v += 0.75f)
                {
                    Vector3 q = new Vector3(HubSite.x, 0f, HubSite.y) + yaw * new Vector3(u, 0f, v);
                    if (!StoryKit.Ground(q.x, q.z, out RaycastHit h)) continue;
                    lo = Mathf.Min(lo, h.point.y);
                    hi = Mathf.Max(hi, h.point.y);
                }
            if (lo == float.MaxValue) { lo = hi = 275f; }
            floorY = hi + 0.12f;
            hubFrame = new GameObject("Station Seven hub").transform;
            hubFrame.SetParent(content, false);
            hubFrame.SetPositionAndRotation(new Vector3(HubSite.x, floorY, HubSite.y), yaw);

            StoryArt art = StoryKit.Art;
            Material wallMat = art.concreteWall != null ? art.concreteWall : StoryKit.Colour(new Color(0.6f, 0.6f, 0.58f));
            Material floorMat = art.concreteFloor != null ? art.concreteFloor : StoryKit.Colour(new Color(0.5f, 0.5f, 0.48f));
            Material roofMat = art.corrugatedRoof != null ? art.corrugatedRoof : StoryKit.Colour(new Color(0.4f, 0.3f, 0.25f), 0.3f, 0.5f);
            Material wood = art.oldPlanks != null ? art.oldPlanks : StoryKit.Colour(new Color(0.4f, 0.32f, 0.24f));
            Material steel = art.metalPlate != null ? art.metalPlate : StoryKit.Colour(new Color(0.45f, 0.46f, 0.47f), 0.4f, 0.8f);
            Material rust = art.rustedMetal != null ? art.rustedMetal : StoryKit.Colour(new Color(0.35f, 0.2f, 0.12f), 0.25f, 0.4f);

            // Foundation down to the lowest ground, floor slab on top.
            float depth = floorY - lo + 0.35f;
            Slab("Foundation", new Vector3(0f, -depth * 0.5f - 0.02f, 0f), new Vector3(HubW + 0.3f, depth, HubD + 0.3f), wallMat, 1.6f);
            Slab("Floor", new Vector3(0f, -0.03f, 0f), new Vector3(HubW - Wall, 0.06f, HubD - Wall), floorMat, 2f);

            float h2 = HubH * 0.5f;
            // Back wall (local -Z) and the left wall (-X): solid.
            Slab("Back wall", new Vector3(0f, h2, -HubD / 2f + Wall / 2f), new Vector3(HubW, HubH, Wall), wallMat, 2f);
            Slab("Left wall", new Vector3(-HubW / 2f + Wall / 2f, h2, 0f), new Vector3(Wall, HubH, HubD - Wall * 2f), wallMat, 2f);
            // Right wall (+X) with a window opening.
            float winW = 1.1f, sill = 1.0f, head = 1.85f, sideLen = (HubD - Wall * 2f - winW) / 2f;
            float rx = HubW / 2f - Wall / 2f;
            Slab("Right wall low", new Vector3(rx, sill / 2f, 0f), new Vector3(Wall, sill, HubD - Wall * 2f), wallMat, 2f);
            Slab("Right wall high", new Vector3(rx, head + (HubH - head) / 2f, 0f), new Vector3(Wall, HubH - head, HubD - Wall * 2f), wallMat, 2f);
            Slab("Right wall a", new Vector3(rx, (sill + head) / 2f, -(winW + sideLen) / 2f), new Vector3(Wall, head - sill, sideLen), wallMat, 2f);
            Slab("Right wall b", new Vector3(rx, (sill + head) / 2f, (winW + sideLen) / 2f), new Vector3(Wall, head - sill, sideLen), wallMat, 2f);
            // Front wall (+Z) with the doorway, offset towards +X.
            float doorX = 1.3f, doorW = 1.05f, doorH = 2.1f, fz = HubD / 2f - Wall / 2f;
            float leftLen = HubW / 2f + doorX - doorW / 2f, rightLen = HubW / 2f - doorX - doorW / 2f;
            Slab("Front wall left", new Vector3(-HubW / 2f + leftLen / 2f, h2, fz), new Vector3(leftLen, HubH, Wall), wallMat, 2f);
            Slab("Front wall right", new Vector3(HubW / 2f - rightLen / 2f, h2, fz), new Vector3(rightLen, HubH, Wall), wallMat, 2f);
            Slab("Lintel", new Vector3(doorX, doorH + (HubH - doorH) / 2f, fz), new Vector3(doorW, HubH - doorH, Wall), wallMat, 2f);

            // The plank door, hanging open off its top hinge.
            Transform hinge = new GameObject("Door hinge").transform;
            hinge.SetParent(hubFrame, false);
            hinge.localPosition = new Vector3(doorX + doorW / 2f, 0f, HubD / 2f + 0.02f);
            hinge.localRotation = Quaternion.Euler(0f, 105f, 2.5f);
            var door = StoryKit.Slab("Door", hinge, Vector3.zero, Quaternion.identity, new Vector3(doorW - 0.06f, doorH - 0.08f, 0.05f), wood, 1.2f);
            door.transform.localPosition = new Vector3(-(doorW - 0.06f) / 2f, (doorH - 0.08f) / 2f + 0.03f, 0f);
            door.transform.localRotation = Quaternion.identity;

            // Steps up to the threshold where the ground falls away.
            Vector3 stepOut = HubWorld(new Vector3(doorX, 0f, HubD / 2f + 0.5f));
            float outside = StoryKit.Height(stepOut.x, stepOut.z, floorY - 0.2f);
            int steps = Mathf.Clamp(Mathf.CeilToInt((floorY - outside) / 0.2f), 0, 6);
            for (int i = 0; i < steps; i++)
            {
                float top = floorY - (i + 1) * (floorY - outside) / (steps + 0.5f);
                float hgt = top - outside + 0.3f;
                Slab("Step", new Vector3(doorX, top - floorY - hgt / 2f, HubD / 2f + 0.18f + i * 0.32f), new Vector3(1.3f, hgt, 0.34f), wallMat, 1.6f);
            }

            // Corrugated roof: mono-pitch timber purlins and three sheets, one ripped up by the storm.
            float roofFront = HubH + 0.32f, roofBack = HubH + 0.08f;
            float pitch = Mathf.Atan2(roofFront - roofBack, HubD) * Mathf.Rad2Deg;
            for (int i = 0; i < 3; i++)
            {
                float z = -HubD / 2f + 0.3f + i * (HubD - 0.6f) / 2f;
                float y = Mathf.Lerp(roofBack, roofFront, (z + HubD / 2f) / HubD) - 0.08f;
                Slab("Purlin", new Vector3(0f, y, z), new Vector3(HubW + 0.2f, 0.1f, 0.12f), wood, 1.2f, false);
            }
            float sheetW = (HubW + 0.5f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                float x = -(HubW + 0.5f) / 2f + sheetW * (i + 0.5f);
                Vector3 c = new Vector3(x, (roofFront + roofBack) / 2f, 0f);
                Quaternion r = Quaternion.Euler(-pitch, 0f, 0f);
                Vector3 size = new Vector3(sheetW + 0.04f, 0.03f, HubD + 0.6f);
                if (i == 2)
                {
                    // Torn loose: peeled back over the ridge, leaving a gap of sky over the corner.
                    c = new Vector3(x + 0.15f, roofFront + 0.22f, -0.9f);
                    r = Quaternion.Euler(-pitch - 24f, 4f, -7f);
                    size.z = HubD - 1.4f;
                }
                Slab("Roof sheet", c, r, size, roofMat, 1.4f);
            }

            BuildInterior(wood, steel, rust);

            HubDoor = new GameObject("Hub door").transform;
            HubDoor.SetParent(hubFrame, false);
            HubDoor.localPosition = new Vector3(doorX, 1f, HubD / 2f + 0.4f);
        }

        GameObject Slab(string name, Vector3 local, Vector3 size, Material m, float tile, bool solid = true) =>
            Slab(name, local, Quaternion.identity, size, m, tile, solid);

        GameObject Slab(string name, Vector3 local, Quaternion localRot, Vector3 size, Material m, float tile, bool solid = true)
        {
            GameObject go = StoryKit.Slab(name, hubFrame, Vector3.zero, Quaternion.identity, size, m, tile, solid);
            go.transform.localPosition = local;
            go.transform.localRotation = localRot;
            return go;
        }

        GameObject Prop(string id, Vector3 local, Vector3 euler, float fit = 0f, Transform parent = null)
        {
            GameObject go = StoryKit.Spawn(id, parent != null ? parent : hubFrame, HubWorld(local), hubFrame.rotation * Quaternion.Euler(euler));
            if (go == null) return null;
            if (fit > 0f) StoryKit.FitLargest(go, fit);
            return go;
        }

        void SitOnFloor(GameObject go, float localY = 0f)
        {
            if (go != null) StoryKit.SitOn(go, floorY + localY);
        }

        void BuildInterior(Material wood, Material steel, Material rust)
        {
            Material paper = StoryKit.Colour(new Color(0.66f, 0.63f, 0.55f), 0.05f);
            float lx = -HubW / 2f + Wall;          // inside face of the left wall
            float bz = -HubD / 2f + Wall;          // inside face of the back wall

            // Workbench along the left wall: plank top on timber legs.
            float tableY = 0.86f, tableX = lx + 0.42f;
            Slab("Bench top", new Vector3(tableX, tableY, -0.1f), new Vector3(0.78f, 0.05f, 2.5f), wood, 1f);
            foreach (var leg in new[] { new Vector2(-0.3f, -1.25f), new Vector2(0.3f, -1.25f), new Vector2(-0.3f, 1.05f), new Vector2(0.3f, 1.05f) })
                Slab("Bench leg", new Vector3(tableX + leg.x, tableY / 2f, -0.1f + leg.y), new Vector3(0.07f, tableY, 0.07f), wood, 1f, false);
            Slab("Bench shelf", new Vector3(tableX, 0.25f, -0.1f), new Vector3(0.7f, 0.03f, 2.3f), wood, 1f, false);

            // The radio set on the bench, facing into the room.
            GameObject radio = Prop("station_radio", new Vector3(tableX - 0.05f, tableY + 0.03f, 0.35f), new Vector3(0f, 90f, 0f), 0.62f);
            if (radio == null) radio = Prop("vintage_radio_transceiver", new Vector3(tableX - 0.02f, tableY + 0.03f, 0.35f), new Vector3(0f, 90f, 0f));
            if (radio != null) StoryKit.SitOn(radio, floorY + tableY + 0.025f);
            RadioPoint = new GameObject("Radio").transform;
            RadioPoint.SetParent(hubFrame, false);
            RadioPoint.localPosition = new Vector3(tableX + 0.1f, tableY + 0.25f, 0.35f);
            RadioPoint.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // LCD on the radio face.
            var lcd = new GameObject("Radio display");
            lcd.transform.SetParent(RadioPoint, false);
            lcd.transform.localPosition = new Vector3(0f, 0.05f, 0.24f);
            lcd.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            display = lcd.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            display.font = font;
            lcd.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            display.fontSize = 64;
            display.characterSize = 0.0045f;
            display.anchor = TextAnchor.MiddleCenter;
            display.color = new Color(0.55f, 1f, 0.6f);
            display.text = "";
            radioAudio = SynthAudio.Source(RadioPoint, null, 0.55f, true, 0.8f, 14f, false);
            var tune = new GameObject("Tuning dial");
            tune.transform.SetParent(RadioPoint, false);
            tune.transform.localPosition = new Vector3(0.12f, -0.08f, 0.15f);
            // A ribbed black knob on the face: hold E and drag sideways to turn it through the channel detents.
            dialKnob = StoryKit.Shape(PrimitiveType.Cylinder, "Dial knob", tune.transform, tune.transform.position,
                tune.transform.rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.055f, 0.012f, 0.055f),
                StoryKit.Colour(new Color(0.05f, 0.05f, 0.05f), 0.35f)).transform;
            var dial = HandsUse.Add(tune, TunePrompt, UseMode.Drag, new Vector3(0.3f, 0.22f, 0.12f));
            dial.shape = HandShape.Pinch;
            dial.grip = () => dialKnob.position;
            dial.axis = new Vector2(1f, 0f);
            dial.gain = 0.0016f;
            dial.value = () => dialPos;
            dial.setValue = TurnDial;
            dial.released = v => TurnDial(Mathf.Round(v * (Channels.Length - 1)) / (Channels.Length - 1));
            dialPos = Channel / (float)(Channels.Length - 1);
            dialKnob.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, -135f + dialPos * 270f, 0f);
            // The handset hangs on a hook beside the set.
            GameObject handset = StoryKit.Shape(PrimitiveType.Capsule, "Handset", hubFrame, HubWorld(new Vector3(tableX - 0.1f, tableY + 0.12f, 0.95f)),
                hubFrame.rotation * Quaternion.Euler(0f, 0f, 75f), new Vector3(0.06f, 0.11f, 0.06f), StoryKit.Colour(new Color(0.06f, 0.06f, 0.06f), 0.4f));
            var lift = HandsUse.Add(handset, () => RescueEnding.Active != null ? RescueEnding.Active.HandsetPrompt() : "",
                UseMode.Press, new Vector3(2.2f, 2.2f, 2.2f));
            lift.leftHand = true;
            lift.grip = () => handset.transform.position;
            lift.onUse = () => RescueEnding.Active?.Transmit();

            // Patch plate on the wall above the bench: three sockets stamped with symbols.
            Vector3 plate = new Vector3(lx + 0.01f, tableY + 0.42f, -0.75f);
            Slab("Patch plate", plate, new Vector3(0.02f, 0.2f, 0.46f), steel, 0.5f, false);
            string[] symbols = { "triangle", "ground", "wave" };
            for (int i = 0; i < 3; i++)
            {
                Vector3 socket = plate + new Vector3(0.03f, -0.02f, -0.15f + i * 0.15f);
                var s = StoryKit.Shape(PrimitiveType.Cylinder, "Socket " + symbols[i], hubFrame, HubWorld(socket),
                    hubFrame.rotation * Quaternion.Euler(0f, 0f, 90f), new Vector3(0.035f, 0.02f, 0.035f), StoryKit.Colour(new Color(0.75f, 0.68f, 0.45f), 0.6f, 1f));
                Symbol(symbols[i], plate + new Vector3(0.012f, 0.06f, -0.15f + i * 0.15f));
                int index = i;
                s.AddComponent<BoxCollider>().size = new Vector3(3f, 3f, 3f);
                var socketGo = s;
                var jack = s.AddComponent<CarrySocket>();
                jack.prompt = item => item != null && item.gameObject == leadOnTable ? SocketPrompt(index) : "";
                jack.slot = () => socketGo.transform.position + hubFrame.right * 0.05f;
                jack.insertSeconds = 0.3f;
                jack.onInsert = item => Plug(index, item);
            }

            // The loose coax lead coiled on the bench.
            leadOnTable = new GameObject("Coax lead");
            leadOnTable.transform.SetParent(hubFrame, false);
            var coil = new List<Vector3>();
            Vector3 cc = new Vector3(tableX + 0.2f, tableY + 0.04f, -0.75f); // near the bench's front edge: in arm's reach
            for (int i = 0; i <= 60; i++)
            {
                float a = i / 60f * Mathf.PI * 2f * 2.6f, r = 0.1f + i * 0.0006f;
                coil.Add(HubWorld(cc + new Vector3(Mathf.Cos(a) * r, 0.012f + i * 0.0004f, Mathf.Sin(a) * r)));
            }
            Material coaxMat = StoryKit.Colour(new Color(0.05f, 0.05f, 0.05f), 0.18f);
            StoryProps.Tube("Coax coil", leadOnTable.transform, coil, 0.008f, coaxMat);
            var leadBox = leadOnTable.AddComponent<BoxCollider>();
            leadBox.center = leadOnTable.transform.InverseTransformPoint(HubWorld(cc));
            leadBox.size = new Vector3(0.35f, 0.12f, 0.35f);
            // Picked up as a coil in the hand, carried to the patch plate and pushed into a socket.
            var lead = leadOnTable.AddComponent<Carryable>();
            lead.displayName = "the coax lead";
            lead.canTake = () => ObjectiveRank() >= (int)ObjectiveId.RepairAntennaLink && !CablePlugged;
            lead.gripLocal = leadOnTable.transform.InverseTransformPoint(HubWorld(cc + new Vector3(0.1f, 0.02f, 0f)));
            lead.carryOffset = new Vector3(0.2f, -0.3f, 0.42f);
            lead.shape = HandShape.Cradle;
            lead.onTaken = () =>
            {
                Inventory.Add(ItemId.CableLead);
                SynthAudio.At(SynthAudio.PlugClick, leadOnTable.transform.TransformPoint(lead.gripLocal), 0.3f, 0.8f);
            };
            lead.onDropped = () => Inventory.Remove(ItemId.CableLead);
            // Plugged lead (shown once connected): from the triangle socket down to the radio.
            leadPlugged = new GameObject("Coax lead (plugged)");
            leadPlugged.transform.SetParent(hubFrame, false);
            var run = new List<Vector3>
            {
                HubWorld(plate + new Vector3(0.05f, -0.02f, -0.15f)), HubWorld(plate + new Vector3(0.12f, -0.2f, -0.05f)),
                HubWorld(new Vector3(tableX - 0.1f, tableY + 0.06f, 0.0f)), HubWorld(new Vector3(tableX - 0.05f, tableY + 0.12f, 0.2f)),
            };
            StoryProps.Tube("Coax run", leadPlugged.transform, run, 0.008f, coaxMat);
            leadPlugged.SetActive(false);

            // Channel log card propped against the radio.
            GameObject log = StoryKit.Shape(PrimitiveType.Cube, "Channel log", hubFrame, HubWorld(new Vector3(tableX + 0.18f, tableY + 0.03f, 0.92f)),
                hubFrame.rotation * Quaternion.Euler(0f, 8f, 0f), new Vector3(0.2f, 0.006f, 0.28f), paper);
            log.AddComponent<BoxCollider>().size = new Vector3(1.8f, 6f, 1.6f);
            var logPage = log.AddComponent<Readable>();
            logPage.title = "Channel log";
            logPage.body = LogText;
            logPage.onClosed = () => { if (!logRead) ReadLog(); };

            // Power panel on the back wall, power diagram pinned beside it.
            Vector3 panel = new Vector3(0.6f, 1.35f, bz + 0.01f);
            Slab("Panel board", panel, new Vector3(1.25f, 0.85f, 0.03f), steel, 0.6f, false);
            panelPoint = new GameObject("Power panel").transform;
            panelPoint.SetParent(hubFrame, false);
            panelPoint.localPosition = panel + Vector3.forward * 0.2f;
            string[] names = { "WORK LIGHTS", "COMMS HUB", "ANTENNA" };
            lampOff = StoryKit.Colour(new Color(0.15f, 0.16f, 0.15f), 0.7f);
            lampGreen = StoryKit.Emissive(new Color(0.2f, 0.5f, 0.2f), new Color(0.3f, 2.4f, 0.5f));
            lampAmber = StoryKit.Emissive(new Color(0.6f, 0.4f, 0.1f), new Color(3.2f, 1.6f, 0.1f));
            Material handleMat = StoryKit.Colour(new Color(0.55f, 0.08f, 0.06f), 0.45f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 c = panel + new Vector3(-0.4f + i * 0.4f, -0.05f, 0.04f);
                Slab("Switch body", c, new Vector3(0.14f, 0.24f, 0.07f), steel, 0.3f, false);
                var pivot = new GameObject("Lever " + names[i]).transform;
                pivot.SetParent(hubFrame, false);
                pivot.localPosition = c + new Vector3(0f, 0f, 0.05f);
                pivot.localRotation = Quaternion.Euler(i == 0 ? LeverOn : LeverOff, 0f, 0f); // up = on (work lights start on)
                var handle = StoryKit.Shape(PrimitiveType.Cylinder, "Handle", pivot, pivot.position, pivot.rotation, Vector3.one, handleMat);
                handle.transform.localPosition = new Vector3(0f, 0.09f, 0f);
                handle.transform.localScale = new Vector3(0.03f, 0.09f, 0.03f);
                var knob = StoryKit.Shape(PrimitiveType.Sphere, "Knob", pivot, pivot.position, pivot.rotation, Vector3.one, handleMat);
                knob.transform.localPosition = new Vector3(0f, 0.19f, 0f);
                knob.transform.localScale = Vector3.one * 0.05f;
                leverHandles[i] = pivot;
                int index = i;
                // Hold E on the knob and pull the lever through its travel with the mouse (up = on).
                var lever = HandsUse.Add(pivot.gameObject, () => LeverPrompt(index), UseMode.Drag, new Vector3(0.22f, 0.45f, 0.22f));
                lever.grip = () => leverHandles[index].TransformPoint(new Vector3(0f, 0.19f, 0f));
                lever.axis = new Vector2(0f, 1f);
                lever.gain = 0.0045f;
                // Body leans into the throw as measured from a captured lever pull: weight back, drive through, settle.
                lever.lean = () => CapturedMotion.LeverLean(leverPos[index]);
                lever.value = () => leverPos[index];
                lever.setValue = v => { leverPos[index] = v; leverHandles[index].localRotation = Quaternion.Euler(Mathf.Lerp(LeverOff, LeverOn, v), 0f, 0f); };
                lever.released = v => { if (!leverBusy[index]) StartCoroutine(Throw(index, v > 0.5f)); };
                Label(names[i], panel + new Vector3(-0.4f + i * 0.4f, -0.27f, 0.02f), 0.0026f);
            }
            hubLamp = Lamp(panel + new Vector3(0f, 0.25f, 0.03f));
            antennaLamp = Lamp(panel + new Vector3(0.4f, 0.25f, 0.03f));
            overloadLamp = Lamp(panel + new Vector3(0.52f, 0.33f, 0.03f));
            Label("OVERLOAD", panel + new Vector3(0.42f, 0.36f, 0.02f), 0.0018f);
            Label("BACKUP SUPPLY  -  MAX 2 CIRCUITS", panel + new Vector3(-0.1f, 0.36f, 0.02f), 0.0018f);
            panelAudio = SynthAudio.Source(panelPoint, null, 0.9f, false, 1f, 15f, false);
            BuildFuseBoard(bz, steel);

            GameObject diagram = StoryKit.Shape(PrimitiveType.Cube, "Power diagram", hubFrame, HubWorld(new Vector3(-0.55f, 1.4f, bz + 0.012f)),
                hubFrame.rotation * Quaternion.Euler(0f, 0f, 2f), new Vector3(0.42f, 0.3f, 0.004f), paper);
            diagram.AddComponent<BoxCollider>().size = new Vector3(1.4f, 1.6f, 40f);
            var diagramPage = diagram.AddComponent<Readable>();
            diagramPage.title = "Power diagram";
            diagramPage.body = DiagramText;
            diagramPage.verb = "Unpin and read";
            diagramPage.closeVerb = "Pin it back";
            diagramPage.available = () => ObjectiveRank() >= (int)ObjectiveId.ClimbToStation;
            diagramPage.onClosed = () => { if (!diagramRead) ReadDiagram(); };
            // Maintenance card on a nail by the door.
            GameObject card = StoryKit.Shape(PrimitiveType.Cube, "Maintenance card", hubFrame, HubWorld(new Vector3(-0.2f, 1.45f, HubD / 2f - Wall - 0.012f)),
                hubFrame.rotation * Quaternion.Euler(0f, 0f, -3f), new Vector3(0.22f, 0.3f, 0.004f), paper);
            card.AddComponent<BoxCollider>().size = new Vector3(1.6f, 1.6f, 40f);
            var cardPage = card.AddComponent<Readable>();
            cardPage.title = "Maintenance card";
            cardPage.body = CardText;
            cardPage.verb = "Take down and read";
            cardPage.closeVerb = "Hang it back on the nail";
            cardPage.available = () => ObjectiveRank() >= (int)ObjectiveId.ClimbToStation;
            cardPage.onClosed = () => { if (!cardRead) ReadCard(); };

            // Backup supply: generator and battery cabinet in the back-right corner, fuel beside them.
            GameObject gen = Prop("portable_generator", new Vector3(HubW / 2f - Wall - 0.55f, 0.3f, bz + 0.5f), new Vector3(0f, -90f, 0f));
            SitOnFloor(gen);
            GameObject cab = Prop("utility_box_02", new Vector3(HubW / 2f - Wall - 0.25f, 0.6f, 1.3f), new Vector3(0f, -90f, 0f));
            SitOnFloor(cab);
            SitOnFloor(Prop("metal_jerrycan", new Vector3(HubW / 2f - Wall - 1.2f, 0.25f, bz + 0.3f), new Vector3(0f, 20f, 0f)));
            SitOnFloor(Prop("propane_tank", new Vector3(-0.9f, 0.3f, bz + 0.35f), new Vector3(0f, 0f, 0f)));
            hum = SynthAudio.Source(gen != null ? gen.transform : hubFrame, SynthAudio.Hum, 0.22f, true, 1f, 18f);

            // Shelf by the door with the storm lantern and a toolbox.
            float sx = HubW / 2f - Wall - 0.2f;
            Slab("Shelf", new Vector3(sx, 1.15f, -0.9f), new Vector3(0.36f, 0.04f, 1.2f), wood, 1f, false);
            GameObject lantern = Prop("Lantern_01", new Vector3(sx, 1.2f, -0.6f), new Vector3(0f, 30f, 0f));
            if (lantern != null) StoryKit.SitOn(lantern, floorY + 1.17f);
            LanternPoint = lantern != null ? lantern.transform : panelPoint;
            GameObject box = Prop("metal_toolbox", new Vector3(sx, 1.2f, -1.2f), new Vector3(0f, -80f, 0f));
            if (box != null) StoryKit.SitOn(box, floorY + 1.17f);
            SitOnFloor(Prop("old_military_crate", new Vector3(0.2f, 0.2f, 1.35f), new Vector3(0f, 8f, 0f)));
            GameObject spade = Prop("rusted_spade_01", new Vector3(-0.6f, 0.55f, HubD / 2f - Wall - 0.12f), new Vector3(-14f, 0f, 0f));
            SitOnFloor(spade);

            // Work light (caged lamp under the purlin) on the work-lights circuit; red emergency markers on their own cells.
            GameObject cage = Prop("caged_hanging_light", new Vector3(0f, HubH - 0.15f, 0f), new Vector3(0f, 0f, 0f), 0.45f);
            var wl = new GameObject("Work light");
            wl.transform.SetParent(hubFrame, false);
            wl.transform.localPosition = new Vector3(0f, HubH - 0.42f, 0f);
            workLight = wl.AddComponent<Light>();
            workLight.type = LightType.Point;
            workLight.color = new Color(1f, 0.8f, 0.58f);
            workLight.range = 7.5f;
            workLight.intensity = 3.2f;
            workLight.shadows = LightShadows.Soft;
            workBulb = StoryKit.Shape(PrimitiveType.Sphere, "Bulb", hubFrame, HubWorld(new Vector3(0f, HubH - 0.38f, 0f)), Quaternion.identity,
                Vector3.one * 0.07f, StoryKit.Emissive(new Color(1f, 0.9f, 0.7f), new Color(6f, 4.6f, 2.8f))).GetComponent<Renderer>();
            foreach (Vector3 m in new[] { new Vector3(-HubW / 2f + Wall + 0.02f, 0.35f, 1.4f), new Vector3(HubW / 2f - Wall - 0.02f, 0.35f, -1.4f) })
            {
                StoryKit.Shape(PrimitiveType.Cube, "Emergency marker", hubFrame, HubWorld(m), hubFrame.rotation, new Vector3(0.05f, 0.05f, 0.12f),
                    StoryKit.Emissive(new Color(0.5f, 0.05f, 0.05f), new Color(3.5f, 0.2f, 0.15f)));
                var el = new GameObject("Emergency light").AddComponent<Light>();
                el.transform.SetParent(hubFrame, false);
                el.transform.localPosition = m + Vector3.up * 0.1f;
                el.type = LightType.Point;
                el.color = new Color(1f, 0.18f, 0.12f);
                el.range = 4.5f;
                el.intensity = 0.9f;
            }

            // Inside, the sea is muffled and every sound rings off the concrete.
            var reverb = hubFrame.gameObject.AddComponent<AudioReverbZone>();
            reverb.reverbPreset = AudioReverbPreset.Room;
            reverb.minDistance = 2.5f;
            reverb.maxDistance = 4.5f;

            // Feed cable from the hut's back wall to the mast.
            var feed = new List<Vector2>();
            Vector3 back = HubWorld(new Vector3(-1.5f, 0f, -HubD / 2f - 0.2f));
            feed.Add(new Vector2(back.x, back.z));
            feed.Add(new Vector2((back.x + TowerFoot.x) / 2f, (back.z + TowerFoot.y) / 2f));
            feed.Add(TowerFoot + new Vector2(-1.5f, -1.5f));
            StoryProps.Tube("Antenna feed", content, StoryProps.Drape(feed, 0.8f, 0.03f), 0.022f,
                StoryKit.Colour(new Color(0.06f, 0.06f, 0.06f), 0.4f));
            SetDisplay();
            ApplyLights();
        }

        void Symbol(string kind, Vector3 local)
        {
            Material ink = StoryKit.Colour(new Color(0.08f, 0.08f, 0.08f), 0.2f);
            Quaternion r = hubFrame.rotation;
            switch (kind)
            {
                case "triangle":
                    var t = new GameObject("Symbol triangle");
                    t.transform.SetParent(hubFrame, false);
                    t.transform.localPosition = local;
                    t.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    var mesh = new Mesh();
                    mesh.vertices = new[] { new Vector3(-0.025f, -0.02f, 0f), new Vector3(0f, 0.025f, 0f), new Vector3(0.025f, -0.02f, 0f) };
                    mesh.triangles = new[] { 0, 1, 2, 0, 2, 1 };
                    mesh.RecalculateNormals();
                    t.AddComponent<MeshFilter>().sharedMesh = mesh;
                    t.AddComponent<MeshRenderer>().sharedMaterial = ink;
                    break;
                case "ground":
                    for (int i = 0; i < 3; i++)
                        StoryKit.Shape(PrimitiveType.Cube, "Symbol ground", hubFrame, HubWorld(local + new Vector3(0f, 0.015f - i * 0.014f, 0f)), r,
                            new Vector3(0.003f, 0.006f, 0.05f - i * 0.015f), ink);
                    StoryKit.Shape(PrimitiveType.Cube, "Symbol ground", hubFrame, HubWorld(local + new Vector3(0f, 0.03f, 0f)), r,
                        new Vector3(0.003f, 0.025f, 0.006f), ink);
                    break;
                default:
                    for (int i = 0; i < 4; i++)
                        StoryKit.Shape(PrimitiveType.Cube, "Symbol wave", hubFrame, HubWorld(local + new Vector3(0f, (i % 2 == 0 ? 0.006f : -0.006f), -0.018f + i * 0.012f)),
                            r * Quaternion.Euler(i % 2 == 0 ? 40f : -40f, 0f, 0f), new Vector3(0.003f, 0.006f, 0.017f), ink);
                    break;
            }
        }

        void BuildFuseBoard(float backWall, Material steel)
        {
            var board = new Vector3(1.62f, 1.02f, backWall + 0.05f);
            GameObject model = StoryKit.Spawn("station_fuse_board", hubFrame, HubWorld(board),
                hubFrame.rotation * Quaternion.Euler(270f, 0f, 0f), 1.65f);
            if (model == null)
                Slab("Fuse board", board + new Vector3(0f, 0.34f, 0f), new Vector3(0.71f, 0.73f, 0.04f), steel, 0.6f, false);

            var basePoint = board + new Vector3(-0.10f, 0.17f, 0.13f);
            Material bakelite = StoryKit.Colour(new Color(0.09f, 0.08f, 0.065f), 0.2f);
            Material brass = StoryKit.Colour(new Color(0.66f, 0.48f, 0.22f), 0.75f, 0.6f);
            Slab("Fuse holder base", basePoint, new Vector3(0.25f, 0.12f, 0.06f), bakelite, 0.4f, false);
            for (int side = -1; side <= 1; side += 2)
                Slab("Fuse contact", basePoint + new Vector3(side * 0.06f, 0f, 0.04f),
                    new Vector3(0.032f, 0.055f, 0.025f), brass, 0.2f, false);

            FuseMount = new GameObject("Main fuse holder").transform;
            FuseMount.SetParent(hubFrame, false);
            FuseMount.localPosition = basePoint + new Vector3(0f, 0f, 0.055f);
            FuseMount.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.24f, 0.17f, 0.13f);
            Label("MAIN FUSE", basePoint + new Vector3(0f, -0.045f, 0.031f), 0.0018f);
        }

        void Label(string text, Vector3 local, float size)
        {
            var go = new GameObject("Stamped label " + text);
            go.transform.SetParent(hubFrame, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = go.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.text = text;
            tm.fontSize = 48;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.82f, 0.82f, 0.78f);
        }

        Renderer Lamp(Vector3 local)
        {
            var go = StoryKit.Shape(PrimitiveType.Sphere, "Indicator", hubFrame, HubWorld(local), hubFrame.rotation, Vector3.one * 0.045f, lampOff);
            return go.GetComponent<Renderer>();
        }

        void BuildMast()
        {
            // Aviation warning light at the top of the mast: dark until the antenna circuit is live.
            var go = new GameObject("Mast beacon");
            go.transform.SetParent(content, false);
            go.transform.position = MastTop;
            mastLight = go.AddComponent<Light>();
            mastLight.type = LightType.Point;
            mastLight.color = new Color(1f, 0.12f, 0.08f);
            mastLight.range = 30f;
            mastLight.intensity = 0f;
            mastBulb = StoryKit.Shape(PrimitiveType.Sphere, "Mast bulb", go.transform, MastTop, Quaternion.identity, Vector3.one * 0.35f, lampOff)
                .GetComponent<Renderer>();
            // The mast talks in the wind: creaks and a guy-wire whistle.
            var mast = new GameObject("Mast sounds").transform;
            mast.SetParent(content, false);
            mast.position = new Vector3(TowerFoot.x, MastTop.y - 18f, TowerFoot.y);
            SynthAudio.Source(mast, SynthAudio.WireWhistle, 0.5f, true, 6f, 90f);
            StartCoroutine(Creaks(mast));
        }

        IEnumerator Creaks(Transform mast)
        {
            var src = SynthAudio.Source(mast, SynthAudio.Creak, 0.5f, false, 6f, 80f, false);
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(7f, 16f));
                src.pitch = Random.Range(0.75f, 1.15f);
                src.Play();
            }
        }

        void Blink()
        {
            if (mastLight == null) return;
            bool on = AntennaPower && (Time.time % 1.6f) < 0.5f;
            mastLight.intensity = on ? 6f : 0f;
            mastBulb.sharedMaterial = on ? mastOn : lampOff;
            if (overloadFlash > 0f)
            {
                overloadFlash -= Time.deltaTime;
                overloadLamp.sharedMaterial = (overloadFlash % 0.3f) < 0.15f ? lampAmber : lampOff;
                if (overloadFlash <= 0f) overloadLamp.sharedMaterial = lampOff;
            }
        }

        Material mastOnMat;
        Material mastOn => mastOnMat != null ? mastOnMat : (mastOnMat = StoryKit.Emissive(new Color(0.6f, 0.05f, 0.05f), new Color(12f, 0.6f, 0.4f)));
        float overloadFlash;

        // ------------------------------------------------------------------ pages

        public static int ObjectiveRank()
        {
            ObjectiveId c = ObjectiveManager.Current;
            return c == ObjectiveId.ContactEstablished ? 100 : (int)c;
        }

        const string CardText =
            "Main supply FAILED in the October storm. Backup fuse is in the desk drawer. Fit it to the fuse board. " +
            "Backup supply carries TWO circuits at a time. " +
            "Switch off non-essential load (work lights) before running the hub and antenna. Emergency markers have their own cells.";
        const string DiagramText =
            "Backup bus to: 1 Work lights, 2 Communications hub, 3 Antenna mast.\n" +
            "Antenna feed: plug the coax into the TRIANGLE socket. (Ground lug and aux socket are not the feed.)\n" +
            "Mast feed isolator: box on the FIRST PLATFORM of the mast (ladder inside the tower). Isolated before storms.";
        const string LogText =
            "CH 06 met office data.  CH 09 station telemetry beacon.  CH 12 unused.\n" +
            "CH 16 RESCUE WATCH (coastguard, listening 24 h).  CH 22 mainland relay, dead since the storm.";

        void ReadCard()
        {
            cardRead = true;
            Inventory.Add(ItemId.MaintenanceCard);
            IslandSurveyNotebook.StationPages.Add(("Maintenance card", CardText));
            GameEvents.Toast("Maintenance card added to your notebook [M]");
            StoryKit.Think("Main supply's dead. The backup can only carry two circuits... the lights will have to go.");
        }

        void ReadDiagram()
        {
            diagramRead = true;
            IslandSurveyNotebook.StationPages.Add(("Power diagram", DiagramText));
            GameEvents.Toast("Power diagram added to your notebook [M]");
        }

        void ReadLog()
        {
            logRead = true;
            IslandSurveyNotebook.StationPages.Add(("Channel log", LogText));
            GameEvents.Toast("Channel log added to your notebook [M]");
        }

        void Paper()
        {
            if (player != null) SynthAudio.At(StoryMoments.Rustle, player.position + Vector3.up * 1.2f, 0.6f, Random.Range(0.9f, 1.1f), 6f);
        }

        // ------------------------------------------------------------------ power panel

        string LeverPrompt(int i)
        {
            if (ObjectiveRank() < (int)ObjectiveId.ClimbToStation || leverBusy[i]) return "";
            string[] n = { "work lights", "communications hub", "antenna" };
            bool on = i == 0 ? WorkLights : i == 1 ? HubPower : AntennaPower;
            return (on ? "Pull down the " : "Push up the ") + n[i] + " lever";
        }

        /// <summary>The hand let go of lever i: past half-way it snaps over and the circuit changes; short of that it
        /// falls back where it was.</summary>
        IEnumerator Throw(int i, bool want)
        {
            leverBusy[i] = true;
            bool on = i == 0 ? WorkLights : i == 1 ? HubPower : AntennaPower;
            yield return Swing(i, want);
            if (want == on) { Play(SynthAudio.RelayClick, 0.35f); leverBusy[i] = false; yield break; }
            Play(SynthAudio.LeverClunk, 1f);
            if (want && !MissingTeam.FuseFitted)
            {
                yield return new WaitForSeconds(0.5f);
                yield return Swing(i, false);
                StoryKit.Think("The main fuse holder is empty. Check the desk drawer.");
                leverBusy[i] = false;
                yield break;
            }
            int count = (WorkLights ? 1 : 0) + (HubPower ? 1 : 0) + (AntennaPower ? 1 : 0);
            if (want && count >= 2)
            {
                // Too much load: the breaker buzzes, trips the new circuit and the lever drops back.
                Play(SynthAudio.BreakerTrip, 1f);
                SynthAudio.At(SynthAudio.Spark, leverHandles[i].position, 0.8f);
                overloadFlash = 2.4f;
                yield return new WaitForSeconds(0.9f);
                yield return Swing(i, false);
                Play(SynthAudio.LeverClunk, 0.7f);
                StoryKit.Think("The breaker tripped. Too much load. Something has to go off first.");
                leverBusy[i] = false;
                yield break;
            }
            if (i == 0) WorkLights = want;
            else if (i == 1) HubPower = want;
            else AntennaPower = want;
            ApplyLights();
            leverBusy[i] = false;

            if (Powered && Stage(ObjectiveId.RestoreHubPower))
            {
                GameEvents.PuzzleSolved("hub_power");
                ObjectiveManager.Set(LinkUp ? ObjectiveId.TuneRescueWatch : ObjectiveId.RepairAntennaLink);
                yield return new WaitForSeconds(1.2f);
                StoryKit.Think(LinkUp ? "Power... and the link's up." : !TowerClimb.FeedClosed
                    ? "There. The radio's warming up... 'No antenna link.' The diagram said the feed is isolated up the mast."
                    : "There. The radio's warming up... 'No antenna link.'");
            }
        }

        IEnumerator Swing(int i, bool up)
        {
            Transform t = leverHandles[i];
            Quaternion from = t.localRotation, to = Quaternion.Euler(up ? LeverOn : LeverOff, 0f, 0f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.22f)
            {
                t.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }
            t.localRotation = to;
            leverPos[i] = up ? 1f : 0f;
        }

        void Play(AudioClip clip, float volume)
        {
            if (panelAudio != null && clip != null) panelAudio.PlayOneShot(clip, volume);
        }

        void ApplyLights()
        {
            if (workLight != null) workLight.enabled = WorkLights;
            if (workBulb != null) workBulb.enabled = WorkLights;
            if (hubLamp != null) hubLamp.sharedMaterial = HubPower ? lampGreen : lampOff;
            if (antennaLamp != null) antennaLamp.sharedMaterial = AntennaPower ? lampGreen : lampOff;
            int load = (WorkLights ? 1 : 0) + (HubPower ? 1 : 0) + (AntennaPower ? 1 : 0);
            if (hum != null) { hum.volume = 0.12f + load * 0.1f; hum.pitch = 1f - load * 0.025f; }
            SetDisplay();
        }

        // ------------------------------------------------------------------ antenna link and tuning

        string SocketPrompt(int i)
        {
            if (CablePlugged || !Inventory.Has(ItemId.CableLead)) return "";
            string[] n = { "the triangle socket", "the ground lug", "the wave socket" };
            return "Plug the lead into " + n[i];
        }

        void Plug(int i, Carryable lead)
        {
            if (!Inventory.Has(ItemId.CableLead) || CablePlugged) return;
            Vector3 at = leverHandles[0] != null ? RadioPoint.position : transform.position;
            if (i != 0)
            {
                SynthAudio.At(i == 1 ? SynthAudio.Spark : SynthAudio.RelayClick, at, 0.6f);
                if (radioAudio != null && Powered) radioAudio.PlayOneShot(SynthAudio.Hum, 0.3f);
                StoryKit.Think(i == 1
                    ? "That's the ground lug. The diagram shows the antenna feed on the triangle."
                    : "Nothing. That's not the antenna feed. The diagram marks it with a triangle.");
                return;
            }
            // Wrong socket: he pulls it back out (the lead returns to his hand). Right one: it seats and stays.
            CablePlugged = true;
            lead.Let();
            leadOnTable.SetActive(false);
            Inventory.Remove(ItemId.CableLead);
            leadPlugged.SetActive(true);
            SynthAudio.At(SynthAudio.PlugClick, at, 0.9f);
            SetDisplay();
            if (Powered)
            {
                radioAudio.PlayOneShot(SynthAudio.TuneSweep, 0.6f);
                if (!TowerClimb.FeedClosed)
                {
                    StoryKit.Think("Plugged in... still no link. The feed's cut off up the mast. I'll have to climb it.");
                    return;
                }
                if (Stage(ObjectiveId.RepairAntennaLink)) ObjectiveManager.Set(ObjectiveId.TuneRescueWatch);
                StoryKit.Think(MissingTeam.ValveFitted ? "Ready. Now which channel would anyone be listening on?"
                    : "Linked... but the tubes stay dark. A valve is missing from the set.");
            }
            else StoryKit.Think("Connected. Now it needs power.");
        }

        string TunePrompt()
        {
            if (!LinkUp || !MissingTeam.ValveFitted || ObjectiveRank() < (int)ObjectiveId.TuneRescueWatch) return "";
            return $"Turn the tuning dial  (CH {Channels[Channel]})";
        }

        /// <summary>The dial turned to v (0..1): a click and a sweep each time it crosses into the next channel.</summary>
        void TurnDial(float v)
        {
            dialPos = Mathf.Clamp01(v);
            if (dialKnob != null) dialKnob.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, -135f + dialPos * 270f, 0f);
            int ch = Mathf.RoundToInt(dialPos * (Channels.Length - 1));
            if (ch != Channel) Tune(ch);
        }

        void Tune(int ch)
        {
            Channel = ch;
            SynthAudio.At(SynthAudio.RelayClick, RadioPoint.position, 0.25f, 1.8f, 5f);
            radioAudio.Stop();
            radioAudio.PlayOneShot(SynthAudio.TuneSweep, 0.7f);
            StartCoroutine(SettleChannel());
            SetDisplay();
            if (OnRescueWatch && Stage(ObjectiveId.TuneRescueWatch))
            {
                ObjectiveManager.Set(ObjectiveId.CallRescue);
                StoryKit.Think("Rescue Watch, channel sixteen. Somebody might be listening.");
            }
        }

        IEnumerator SettleChannel()
        {
            int ch = Channel;
            yield return new WaitForSeconds(0.6f);
            if (ch != Channel) yield break;
            radioAudio.clip = ch switch
            {
                0 => SynthAudio.WeatherFax,
                1 => SynthAudio.StationBeeps,
                2 => SynthAudio.Static,
                3 => SynthAudio.Static,
                _ => SynthAudio.DeadCarrier,
            };
            radioAudio.volume = ch == RescueChannel ? 0.18f : 0.4f;
            radioAudio.Play();
        }

        /// <summary>The mast feed isolator was thrown (TowerClimb): if everything else is in, the link comes up.</summary>
        public void FeedChanged()
        {
            SetDisplay();
            if (LinkUp && radioAudio != null) radioAudio.PlayOneShot(SynthAudio.TuneSweep, 0.6f);
            if (LinkUp && Stage(ObjectiveId.RepairAntennaLink)) ObjectiveManager.Set(ObjectiveId.TuneRescueWatch);
        }

        public void SetDisplay(string overrideText = null)
        {
            if (display == null) return;
            if (overrideText != null) { display.text = overrideText; return; }
            if (!HubPower) { display.text = ""; return; }
            if (!AntennaPower || !CablePlugged) { display.text = "NO ANTENNA LINK"; return; }
            if (!TowerClimb.FeedClosed) { display.text = "NO LINK - FEED ISOLATED"; return; }
            if (!MissingTeam.ValveFitted) { display.text = "NO VALVE"; return; }
            display.text = Channel == RescueChannel ? "CH16  RESCUE WATCH" : $"READY   CH {Channels[Channel]}";
        }

        public void RadioOneShot(AudioClip clip, float volume)
        {
            if (radioAudio != null && clip != null) radioAudio.PlayOneShot(clip, volume);
        }

        public void RadioLoop(AudioClip clip, float volume)
        {
            if (radioAudio == null) return;
            radioAudio.clip = clip;
            radioAudio.volume = volume;
            if (clip != null) radioAudio.Play(); else radioAudio.Stop();
        }
    }
}
