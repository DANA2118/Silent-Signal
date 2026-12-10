using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    public class IslandSurvivalEpisode : MonoBehaviour
    {
        public const string SceneName = "IslandSurvival";
        const string EnvironmentName = "Ch01_Env";
        // Washed up on the sand of the south-east beach, at the edge of the shallows, the boat and the crate beside him.
        // The survey cairn stands at the top of the beach to the north-east; the pump outfall is on the shore to the
        // west, on the way to the bridge.
        static readonly Vector2 WakeSite = new Vector2(115.5f, -172.5f);
        static readonly Vector2 WreckSite = new Vector2(108f, -178.5f);
        static readonly Vector2 CrateSite = new Vector2(119f, -162f);
        static readonly Vector2 PostSite = new Vector2(130f, -125f);
        static readonly Vector2 PumpSite = new Vector2(42f, -122f);
        // Measured on the unlevelled scan: always read through World.IslandLevel.Map (the island is levelled at runtime).
        static readonly Vector3 BridgeDoorOnScan = new Vector3(16.36f, 252.62f, -55.22f);
        static Vector3 BridgeDoor => World.IslandLevel.Map(BridgeDoorOnScan);
        static readonly Color Wood = new Color(0.44f, 0.33f, 0.22f);

        [SerializeField] MonoBehaviour player;
        [SerializeField] GameObject cratePrefab;
        [SerializeField] GameObject wreckPrefab;
        [SerializeField] GameObject tunnelPrefab;

        IChapterPlayer controlledPlayer;
        Pickup survey;
        Pickup damageReport;
        Pickup pumpLog;
        IslandSpillwayEntrance spillway;
        IslandTunnelRoute tunnel;
        IslandLimit islandLimit;
        bool routeVerified;
        IslandSurveyNotebook notebook;
        bool notebookOpen;
        bool readFirstSurvey;
        string routeFeedback;
        string openingError;

        public static IslandSurvivalEpisode Active { get; private set; }
        public static bool IsLoaded => SceneManager.GetSceneByName(SceneName).isLoaded;
        public bool NotebookOpen => notebookOpen;

        void OnEnable()
        {
            Active = this;
            GameEvents.OnItemCollected += OnItemCollected;
        }

        void OnDisable()
        {
            GameEvents.OnItemCollected -= OnItemCollected;
            if (Active == this) Active = null;
            tunnel?.Dispose();
            notebook?.Dispose();
        }

        IEnumerator Start()
        {
            Time.timeScale = 1f;
            GameHUD.Show = false;
            controlledPlayer = ChapterPlayerLookup.From(player);
            if (controlledPlayer == null)
            {
                ReportOpeningError("The player rig could not be loaded.");
                yield break;
            }

            controlledPlayer.SetControlEnabled(false);
            Scene environment = SceneManager.GetSceneByName(EnvironmentName);
            if (!environment.isLoaded)
            {
                yield return SceneManager.LoadSceneAsync(EnvironmentName, LoadSceneMode.Additive);
                environment = SceneManager.GetSceneByName(EnvironmentName);
            }
            if (!environment.isLoaded || !SceneManager.SetActiveScene(environment))
            {
                ReportOpeningError("The island environment could not be loaded.");
                yield break;
            }

            GameObject island = GameObject.Find("Island");
            Physics.SyncTransforms();
            if (island == null ||
                !TryGetGround(island.transform, WakeSite, out Vector3 wakeGround) ||
                !TryGetGround(island.transform, WreckSite, out Vector3 wreckGround) ||
                !TryGetGround(island.transform, CrateSite, out Vector3 crateGround) ||
                !TryGetGround(island.transform, PostSite, out Vector3 postGround) ||
                !TryGetGround(island.transform, PumpSite, out Vector3 pumpGround))
            {
                ReportOpeningError("The survey route could not be placed on the island terrain.");
                yield break;
            }

            islandLimit = FindAnyObjectByType<IslandLimit>();
            BuildOpening(wreckGround, crateGround, postGround, pumpGround);
            MarkRoutes(island.transform);
            tunnel = new IslandTunnelRoute(transform, tunnelPrefab, island, islandLimit, controlledPlayer);
            Vector3 facing = Vector3.ProjectOnPlane(crateGround - wakeGround, Vector3.up);
            controlledPlayer.Teleport(wakeGround + Vector3.up * 0.15f, Quaternion.LookRotation(facing));
            ObjectiveManager.Set(ObjectiveId.FindIslandSurvey);
            GameHUD.Show = true;
            controlledPlayer.SetControlEnabled(true);
            WakeUpIntro intro = FindAnyObjectByType<WakeUpIntro>();
            if (intro != null) intro.PlayForEpisode();
        }

        static bool TryGetGround(Transform island, Vector2 site, out Vector3 point)
        {
            var origin = new Vector3(site.x, 600f, site.y);
            point = default;
            bool found = false;
            foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 600f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(island) || (found && hit.point.y <= point.y)) continue;
                point = hit.point;
                found = true;
            }
            return found;
        }

        void MarkRoutes(Transform island)
        {
            var surveyTrail = new[]
            {
                new Vector2(118, -155), new Vector2(119, -148), new Vector2(121, -141),
                new Vector2(123, -134), new Vector2(126, -129)
            };
            var pumpTrail = new[]
            {
                new Vector2(88, -152), new Vector2(76, -150), new Vector2(64, -144),
                new Vector2(54, -134), new Vector2(48, -127)
            };
            MarkTrail(island, surveyTrail, new Color(0.96f, 0.65f, 0.24f));
            MarkTrail(island, pumpTrail, new Color(0.62f, 0.85f, 0.88f));

            MarkPlank(island, new Vector2(25f, -121f), new Vector2(23f, -113f));
        }

        void MarkPlank(Transform island, Vector2 start, Vector2 end)
        {
            if (!TryGetGround(island, start, out Vector3 from) ||
                !TryGetGround(island, end, out Vector3 to)) return;
            BuildPlank(from, to, 1.5f);
        }

        void BuildPlank(Vector3 from, Vector3 to, float width)
        {
            var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "Service plank over the rock lip";
            plank.transform.SetParent(transform, false);
            Quaternion slope = Quaternion.LookRotation(to - from);
            plank.transform.SetPositionAndRotation((from + to) / 2f - slope * Vector3.up * 0.02f, slope);
            plank.transform.localScale = new Vector3(width, 0.22f, Vector3.Distance(from, to) + 0.55f);
            ColorBlock(plank.GetComponent<Renderer>(), Wood);
        }

        void MarkTrail(Transform island, Vector2[] path, Color paint)
        {
            foreach (Vector2 site in path)
            {
                if (!TryGetGround(island, site, out Vector3 ground)) continue;
                var stake = PlaceProp("Painted trail stake", ground + new Vector3(0, 0, 0.65f),
                    new Vector3(0.14f, 0.80f, 0.14f), 0f, null);
                stake.GetComponent<BoxCollider>().enabled = false;
                var cap = PlaceProp("Trail blaze", stake.transform.position + Vector3.up * 0.3f,
                    new Vector3(0.18f, 0.16f, 0.18f), 0f, null);
                cap.GetComponent<BoxCollider>().enabled = false;
                ColorBlock(cap.GetComponent<Renderer>(), paint);
            }
        }

        void BuildOpening(Vector3 wreckGround, Vector3 crateGround, Vector3 postGround, Vector3 pumpGround)
        {
            var wreck = PlaceProp("Stranded boat", wreckGround, new Vector3(4.4f, 1.2f, 1.9f), 35f, wreckPrefab);
            wreck.transform.rotation *= Quaternion.Euler(0f, 0f, 8f);
            // The hull is set dressing. Use the terrain for movement alongside it.
            wreck.GetComponent<BoxCollider>().enabled = false;

            var crate = PlaceProp("Field crate", crateGround, new Vector3(0.95f, 0.77f, 0.84f), 14f, cratePrefab);
            survey = AddClue<FieldCrate>(crate, ItemId.MapPiece1, "field crate", "Prise open the field crate");
            survey.holdSeconds = 3.2f;
            var post = PlaceProp("Survey post", postGround, new Vector3(0.7f, 1.65f, 0.32f), 0f, null);
            damageReport = AddClue(post, ItemId.MapPiece2, "damage report", "Take damage report", ItemId.MapPiece1);
            damageReport.holdSeconds = 1.1f;
            damageReport.shape = HandShape.Pinch;
            AddSign("SURVEY POST", postGround + new Vector3(0f, 1.47f, 0.19f));

            var pump = PlaceProp("Pump log box", pumpGround, new Vector3(0.85f, 1.05f, 0.68f), 0f, cratePrefab);
            pumpLog = AddClue(pump, ItemId.MapPiece3, "pump log", "Take pump log", ItemId.MapPiece1);
            pumpLog.holdSeconds = 0.9f;
            AddSign("PUMP LOG", pumpGround + new Vector3(0f, 1.18f, 0.37f));

            var entrance = new GameObject("Bridge tunnel entrance");
            entrance.transform.SetParent(transform, false);
            entrance.transform.SetPositionAndRotation(BridgeDoor, Quaternion.LookRotation(IslandTunnelRoute.Inland));
            entrance.AddComponent<BoxCollider>().size = new Vector3(1.65f, 2.45f, 0.12f);
            spillway = entrance.AddComponent<IslandSpillwayEntrance>();
            spillway.Episode = this;

            Vector3 tower = GameObject.Find("Tower")?.transform.position ?? new Vector3(10f, 0f, 52f);
            notebook = new IslandSurveyNotebook(islandLimit, wreckGround, tower, postGround, pumpGround, BridgeDoor);
        }

        static Pickup AddClue(GameObject prop, ItemId item, string label, string prompt, ItemId required = ItemId.None)
            => AddClue<Pickup>(prop, item, label, prompt, required);

        static Pickup AddClue<T>(GameObject prop, ItemId item, string label, string prompt, ItemId required = ItemId.None) where T : Pickup
        {
            var pickup = prop.AddComponent<T>();
            pickup.item = item;
            pickup.displayName = label;
            pickup.interactionPrompt = prompt;
            pickup.requiredItem = required;
            pickup.spin = false;
            pickup.keepProp = true;
            return pickup;
        }

        void AddSign(string label, Vector3 position, float yaw = 180f)
        {
            var sign = new GameObject(label + " sign");
            sign.transform.SetParent(transform, false);
            sign.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            WriteSign(sign, label, 0.03f);
        }

        internal static void WriteSign(GameObject sign, string label, float size)
        {
            var text = sign.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            sign.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            text.text = label;
            text.anchor = TextAnchor.MiddleCenter;
            text.fontSize = 48;
            text.characterSize = size;
            text.color = new Color(1f, 0.93f, 0.73f);
        }

        GameObject PlaceProp(string label, Vector3 ground, Vector3 size, float yaw, GameObject prefab)
        {
            Vector3 center = ground + Vector3.up * (size.y * 0.5f - 0.04f);
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prop.name = label;
            prop.transform.SetParent(transform, false);
            prop.transform.SetPositionAndRotation(center, rotation);
            prop.transform.localScale = size;
            var renderer = prop.GetComponent<Renderer>();
            var material = new MaterialPropertyBlock();
            material.SetColor("_BaseColor", Wood);
            material.SetColor("_Color", Wood);
            renderer.SetPropertyBlock(material);

            if (prefab != null) FitPropVisual(prop, prefab, size);
            return prop;
        }

        internal static void FitPropVisual(GameObject prop, GameObject prefab, Vector3 size)
        {
            // Measure in world axes before orienting the dressed prop.
            Vector3 center = prop.transform.position;
            Quaternion rotation = prop.transform.rotation;
            var visual = Instantiate(prefab, center, Quaternion.identity, prop.transform.parent);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(visual);
                return;
            }

            foreach (var collider in visual.GetComponentsInChildren<Collider>())
                collider.enabled = false;

            Bounds b = VisualBounds(renderers);
            float scale = Mathf.Min(size.x / Mathf.Max(b.size.x, 0.001f),
                size.y / Mathf.Max(b.size.y, 0.001f), size.z / Mathf.Max(b.size.z, 0.001f));
            visual.transform.localScale *= scale;
            visual.transform.position += center - VisualBounds(renderers).center;
            prop.transform.rotation = Quaternion.identity;
            visual.transform.SetParent(prop.transform, true);
            prop.transform.rotation = rotation;
            prop.GetComponent<Renderer>().enabled = false;
        }

        static Bounds VisualBounds(Renderer[] renderers)
        {
            Bounds b = renderers[0].bounds;
            foreach (var renderer in renderers) b.Encapsulate(renderer.bounds);
            return b;
        }

        void OnItemCollected(ItemId item)
        {
            if (item == ItemId.MapPiece1 && ObjectiveManager.Current == ObjectiveId.FindIslandSurvey)
            {
                ObjectiveManager.Advance(ObjectiveId.FindSurveyClues);
                SetNotebookOpen(true);
                return;
            }
            if (ObjectiveManager.Current != ObjectiveId.FindSurveyClues ||
                (item != ItemId.MapPiece2 && item != ItemId.MapPiece3)) return;

            if (HasAllClues) ObjectiveManager.Advance(ObjectiveId.ReviewIslandSurvey);
            notebook.ShowClues();
            SetNotebookOpen(true);
        }

        static bool HasAllClues => Inventory.Has(ItemId.MapPiece1) &&
            Inventory.Has(ItemId.MapPiece2) && Inventory.Has(ItemId.MapPiece3);

        void ChooseEntrance(SurveyEntrance choice)
        {
            if (!HasAllClues || ObjectiveManager.Current != ObjectiveId.ReviewIslandSurvey) return;
            switch (choice)
            {
                case SurveyEntrance.Ridge:
                    routeFeedback = "The damage report rules out the Ridge Door. The trail washed out.";
                    break;
                case SurveyEntrance.Pump:
                    routeFeedback = "The pump log rules out the Pump Door. Its tunnel flooded.";
                    break;
                case SurveyEntrance.Spillway:
                    routeVerified = true;
                    routeFeedback = "Route verified. Find the red doorway at the end of the bridge.";
                    ObjectiveManager.Advance(ObjectiveId.ReachSpillway);
                    break;
            }
        }

        public bool SpillwayReady => routeVerified && tunnel != null && !tunnel.Inside && Story.Expedition.HasPryBar;
        public string SpillwayPrompt => !routeVerified ? "Verify the route in the notebook first"
            : Story.Expedition.HasPryBar ? "Enter the bridge tunnel" : "Swollen shut. You need a pry bar";

        public void ReachSpillway()
        {
            if (!routeVerified || tunnel == null || tunnel.Inside || Story.Grotto.InVault) return;
            if (Story.Grotto.Active != null && Story.Grotto.Active.Intercept(ReachSpillway)) return;
            if (!tunnel.Enter())
            {
                GameEvents.Toast("The tunnel model or its inland landing could not be loaded.");
                return;
            }
            ObjectiveManager.Advance(ObjectiveId.TraverseTunnel);
        }

        static void ColorBlock(Renderer renderer, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        void Update()
        {
            if (tunnel != null && tunnel.Inside && tunnel.CheckExit())
            {
                if (tunnel.ReachedInland) ObjectiveManager.Advance(ObjectiveId.TunnelExitReached);
                else ObjectiveManager.Set(ObjectiveId.ReachSpillway);
            }
            if (notebook != null && Inventory.Has(ItemId.MapPiece1) && Inp.NotebookPressed())
                SetNotebookOpen(!notebookOpen);
        }

        void SetNotebookOpen(bool open)
        {
            notebookOpen = open;
            controlledPlayer.SetControlEnabled(!open);
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
            if (!open && !readFirstSurvey)
            {
                readFirstSurvey = true;
                GameEvents.Subtitle("If I can find the way into that station, I might be able to call for help.", 5f);
            }
        }

        void ReportOpeningError(string message)
        {
            openingError = message;
            Debug.LogError(message);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnGUI()
        {
            if (!string.IsNullOrEmpty(openingError))
            {
                GUILayout.BeginArea(new Rect(24f, 24f, Screen.width - 48f, 140f), GUI.skin.box);
                GUILayout.Label(openingError);
                if (GUILayout.Button("Return to Main Menu")) SceneLoader.LoadChapter(ChapterId.MainMenu);
                GUILayout.EndArea();
                return;
            }

            if (!notebookOpen) return;
            Vector3 mapPosition = tunnel != null && tunnel.Inside ? spillway.transform.position : controlledPlayer.RootTransform.position;
            bool close = notebook.Draw(mapPosition, Inventory.Has(ItemId.MapPiece2),
                Inventory.Has(ItemId.MapPiece3), routeVerified, routeFeedback, out SurveyEntrance choice);
            if (choice != SurveyEntrance.None) ChooseEntrance(choice);
            if (close)
                SetNotebookOpen(false);
        }

        /// <summary>Later story sections (Scripts/Story) supply their own waypoint here.</summary>
        public static System.Func<(Transform target, string title)> ExtraWaypoint;

        public bool TryGetWaypoint(out Transform target, out string title)
        {
            target = null;
            title = "";
            if (ExtraWaypoint != null)
            {
                var extra = ExtraWaypoint();
                if (extra.target != null) { target = extra.target; title = extra.title; return true; }
            }
            switch (ObjectiveManager.Current)
            {
                case ObjectiveId.FindIslandSurvey:
                    target = survey.transform;
                    title = "FIELD CRATE";
                    break;
                case ObjectiveId.FindSurveyClues:
                    bool hasReport = Inventory.Has(ItemId.MapPiece2);
                    target = hasReport ? pumpLog.transform : damageReport.transform;
                    title = hasReport ? "PUMP SERVICE PATH" : "UPLAND SURVEY POST";
                    break;
                case ObjectiveId.ReachSpillway:
                    target = spillway.transform;
                    title = "BRIDGE TUNNEL";
                    break;
            }
            return target != null;
        }
    }
}
