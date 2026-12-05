using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    public class IslandSurvivalEpisode : MonoBehaviour
    {
        public const string SceneName = "IslandSurvival";
        const string EnvironmentName = "Ch01_Env";
        static readonly Vector2 WakeSite = new Vector2(-110f, 171f);
        static readonly Vector2 WreckSite = new Vector2(-112.8f, 166.6f);
        static readonly Vector2 CrateSite = new Vector2(-109.5f, 165f);
        static readonly Vector2 PostSite = new Vector2(-140f, 146f);
        static readonly Vector2 PumpSite = new Vector2(-96f, 138f);
        static readonly Vector2 SpillwaySite = new Vector2(-74f, 134f);
        static readonly Vector2 CoveSite = new Vector2(-114f, 170f);
        static readonly Color Wood = new Color(0.44f, 0.33f, 0.22f);

        [SerializeField] MonoBehaviour player;
        [SerializeField] GameObject cratePrefab;
        [SerializeField] GameObject wreckPrefab;
        [SerializeField] GameObject radioPrefab;

        IChapterPlayer controlledPlayer;
        Pickup survey;
        Pickup damageReport;
        Pickup pumpLog;
        IslandSpillwayEntrance spillway;
        IslandRelayLab lab;
        IslandLimit islandLimit;
        Vector3 exitPosition;
        Quaternion exitFacing;
        Transform signalLamp, landing;
        GameObject coveWalkway;
        Light answeringLight;
        bool insideLab;
        bool routeVerified;
        bool stationEntered;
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
                !TryGetGround(island.transform, PumpSite, out Vector3 pumpGround) ||
                !TryGetGround(island.transform, SpillwaySite, out Vector3 spillwayGround) ||
                !TryGetGround(island.transform, CoveSite, out Vector3 coveGround))
            {
                ReportOpeningError("The survey route could not be placed on the island terrain.");
                yield break;
            }

            islandLimit = FindAnyObjectByType<IslandLimit>();
            BuildOpening(wreckGround, crateGround, postGround, pumpGround, spillwayGround);
            MarkRoutes(island.transform);
            BuildRescueCove(coveGround, wakeGround);
            lab = new IslandRelayLab(transform, this, radioPrefab);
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
                new Vector2(-115, 162), new Vector2(-122, 162), new Vector2(-128, 156),
                new Vector2(-134, 158), new Vector2(-140, 152)
            };
            var pumpTrail = new[]
            {
                new Vector2(-134, 146), new Vector2(-126, 144), new Vector2(-118, 144),
                new Vector2(-112, 140), new Vector2(-104, 140)
            };
            var spillwayTrail = new[]
            {
                new Vector2(-92, 138), new Vector2(-86, 138), new Vector2(-80, 138), new Vector2(-76, 134)
            };
            MarkTrail(island, surveyTrail, new Color(0.96f, 0.65f, 0.24f));
            MarkTrail(island, pumpTrail, new Color(0.62f, 0.85f, 0.88f));
            MarkTrail(island, spillwayTrail, new Color(0.76f, 0.83f, 0.41f));

            MarkPlank(island, new Vector2(-94f, 138f), new Vector2(-90f, 138f));
            MarkPlank(island, new Vector2(-114f, 140f), new Vector2(-118f, 144f));
            BuildCoveWalkway(island);
        }

        void BuildCoveWalkway(Transform island)
        {
            // The old service walkway links the pump trail directly back to the cove.
            var sites = new[] { new Vector2(-100, 144), new Vector2(-102, 146), new Vector2(-104, 150),
                new Vector2(-108, 154), new Vector2(-108, 158), new Vector2(-110, 162), new Vector2(-112, 166) };
            var deck = new Vector3[sites.Length];
            for (int i = 0; i < sites.Length; i++)
                if (!TryGetGround(island, sites[i], out deck[i])) return;

            for (int i = 0; i < sites.Length - 1; i++)
            {
                float high = Mathf.Max(deck[i].y, deck[i + 1].y);
                Vector2 delta = sites[i + 1] - sites[i];
                Vector2 across = new Vector2(-delta.y, delta.x).normalized * 0.65f;
                for (int step = 0; step <= 8; step++)
                {
                    Vector2 site = Vector2.Lerp(sites[i], sites[i + 1], step / 8f);
                    for (int side = -1; side <= 1; side++)
                        if (TryGetGround(island, site + across * side, out Vector3 hit))
                            high = Mathf.Max(high, hit.y);
                }
                deck[i].y = Mathf.Max(deck[i].y, high + 0.08f);
                deck[i + 1].y = Mathf.Max(deck[i + 1].y, high + 0.08f);
            }

            for (int i = 1; i < deck.Length; i++)
                deck[i].y = Mathf.Max(deck[i].y, deck[i - 1].y - Vector2.Distance(sites[i], sites[i - 1]) * 0.29f);
            for (int i = deck.Length - 2; i >= 0; i--)
                deck[i].y = Mathf.Max(deck[i].y, deck[i + 1].y - Vector2.Distance(sites[i], sites[i + 1]) * 0.29f);
            coveWalkway = new GameObject("Retractable cove service walk");
            coveWalkway.transform.SetParent(transform, false);
            for (int i = 0; i < deck.Length - 1; i++)
                BuildPlank(deck[i], deck[i + 1], 1.85f).transform.SetParent(coveWalkway.transform, true);

            if (TryGetGround(island, new Vector2(-98f, 142f), out Vector3 pumpRamp))
                BuildPlank(pumpRamp, deck[0], 1.85f).transform.SetParent(coveWalkway.transform, true);
            if (TryGetGround(island, new Vector2(-113f, 168f), out Vector3 coastRamp))
                BuildPlank(deck[deck.Length - 1], coastRamp, 1.85f).transform.SetParent(coveWalkway.transform, true);
            AddSign("COVE  /  SERVICE WALK", deck[0] + new Vector3(0f, 1.1f, 0f), 140f);
            coveWalkway.SetActive(false);
        }

        void MarkPlank(Transform island, Vector2 start, Vector2 end)
        {
            if (!TryGetGround(island, start, out Vector3 from) ||
                !TryGetGround(island, end, out Vector3 to)) return;
            BuildPlank(from, to, 1.5f);
        }

        GameObject BuildPlank(Vector3 from, Vector3 to, float width)
        {
            var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "Service plank over the rock lip";
            plank.transform.SetParent(transform, false);
            Quaternion slope = Quaternion.LookRotation(to - from);
            plank.transform.SetPositionAndRotation((from + to) / 2f - slope * Vector3.up * 0.02f, slope);
            plank.transform.localScale = new Vector3(width, 0.22f, Vector3.Distance(from, to) + 0.55f);
            IslandRelayLab.ColorBlock(plank.GetComponent<Renderer>(), Wood);
            return plank;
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
                IslandRelayLab.ColorBlock(cap.GetComponent<Renderer>(), paint);
            }
        }

        void BuildOpening(Vector3 wreckGround, Vector3 crateGround, Vector3 postGround, Vector3 pumpGround, Vector3 spillwayGround)
        {
            var wreck = PlaceProp("Stranded boat", wreckGround, new Vector3(4.4f, 1.2f, 1.9f), 35f, wreckPrefab);
            wreck.transform.rotation *= Quaternion.Euler(0f, 0f, 8f);
            // The hull is set dressing. Use the terrain for movement alongside it.
            wreck.GetComponent<BoxCollider>().enabled = false;

            var crate = PlaceProp("Field crate", crateGround, new Vector3(0.95f, 0.77f, 0.84f), 14f, cratePrefab);
            survey = AddClue(crate, ItemId.MapPiece1, "field crate", "Search field crate");
            var post = PlaceProp("Survey post", postGround, new Vector3(0.7f, 1.65f, 0.32f), 0f, null);
            damageReport = AddClue(post, ItemId.MapPiece2, "damage report", "Take damage report", ItemId.MapPiece1);
            AddSign("SURVEY POST", postGround + new Vector3(0f, 1.47f, 0.19f));

            var pump = PlaceProp("Pump log box", pumpGround, new Vector3(0.85f, 1.05f, 0.68f), 0f, cratePrefab);
            pumpLog = AddClue(pump, ItemId.MapPiece3, "pump log", "Take pump log", ItemId.MapPiece1);
            AddSign("PUMP LOG", pumpGround + new Vector3(0f, 1.18f, 0.37f));

            var steel = new Color(0.25f, 0.37f, 0.39f);
            var entrance = PlaceProp("Spillway Door", spillwayGround, new Vector3(1.65f, 2.35f, 0.32f), 90f, null);
            IslandRelayLab.ColorBlock(entrance.GetComponent<Renderer>(), steel);
            spillway = entrance.AddComponent<IslandSpillwayEntrance>();
            spillway.Episode = this;
            var concrete = new Color(0.51f, 0.51f, 0.45f);
            foreach (float edge in new[] { -1.05f, 1.05f })
            {
                var postFrame = PlaceProp("Sluice wall", spillwayGround + new Vector3(0.48f, 0f, edge),
                    new Vector3(1.25f, 2.54f, 0.35f), 0f, null);
                IslandRelayLab.ColorBlock(postFrame.GetComponent<Renderer>(), concrete);
            }
            var lintel = PlaceProp("Sluice lintel", spillwayGround + new Vector3(0.48f, 2.26f, 0f),
                new Vector3(1.25f, 0.38f, 2.45f), 0f, null);
            IslandRelayLab.ColorBlock(lintel.GetComponent<Renderer>(), concrete);
            AddSign("STATION SEVEN  /  SPILLWAY", spillwayGround + new Vector3(-0.17f, 2.44f, 0f), 90f);

            Vector3 tower = GameObject.Find("Tower")?.transform.position ?? new Vector3(10f, 0f, 52f);
            notebook = new IslandSurveyNotebook(islandLimit, wreckGround, tower, postGround, pumpGround, spillwayGround);
        }

        void BuildRescueCove(Vector3 ground, Vector3 wakeGround)
        {
            var lamp = PlaceProp("Cove signal lamp", ground, new Vector3(0.42f, 1.1f, 0.42f), 0f, null);
            signalLamp = lamp.transform;
            IslandRelayLab.ColorBlock(lamp.GetComponent<Renderer>(), new Color(0.55f, 0.38f, 0.21f));
            AddSign("SIGNAL LAMP", ground + new Vector3(0f, 1.24f, 0.25f));
            IslandRelayLab.Bind(lamp, () => ObjectiveManager.Current == ObjectiveId.ReturnToRescueCove && !insideLab
                ? "Light the signal lamp" : "", LightSignal);

            var point = PlaceProp("Rescue landing", wakeGround + new Vector3(0f, -0.05f, 0f),
                new Vector3(0.4f, 0.85f, 0.4f), 0f, null);
            landing = point.transform;
            answeringLight = point.AddComponent<Light>();
            answeringLight.color = new Color(1f, 0.76f, 0.35f);
            answeringLight.range = 6f;
            answeringLight.intensity = 0f;
            point.SetActive(false);
            IslandRelayLab.Bind(point, () => ObjectiveManager.Current == ObjectiveId.BoardRescueBoat ? "Meet the rescue crew" : "", FinishRescue);
        }

        static Pickup AddClue(GameObject prop, ItemId item, string label, string prompt, ItemId required = ItemId.None)
        {
            var pickup = prop.AddComponent<Pickup>();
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
                ObjectiveManager.Set(ObjectiveId.FindSurveyClues);
                SetNotebookOpen(true);
                return;
            }
            if (ObjectiveManager.Current != ObjectiveId.FindSurveyClues ||
                (item != ItemId.MapPiece2 && item != ItemId.MapPiece3)) return;

            if (HasAllClues) ObjectiveManager.Set(ObjectiveId.ReviewIslandSurvey);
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
                    routeFeedback = "Route verified. The Spillway Door is your way in.";
                    ObjectiveManager.Set(ObjectiveId.ReachSpillway);
                    break;
            }
        }

        public string SpillwayPrompt
        {
            get
            {
                return routeVerified ? "Open the Spillway Door and enter" : "Verify the route in the notebook first";
            }
        }

        public void ReachSpillway()
        {
            if (!routeVerified || insideLab) return;
            exitPosition = controlledPlayer.RootTransform.position;
            exitFacing = Quaternion.Euler(0f, controlledPlayer.RootTransform.eulerAngles.y + 180f, 0f);
            insideLab = true;
            lab.SetVisible(true);
            if (islandLimit != null) islandLimit.enabled = false;
            controlledPlayer.Teleport(lab.EntryPoint, Quaternion.identity);
            if (stationEntered) return;
            stationEntered = true;
            ObjectiveManager.Set(ObjectiveId.RestoreStationRelay);
            GameEvents.Toast("Station Seven service tunnel");
        }

        public void ExitLab()
        {
            if (!insideLab) return;
            controlledPlayer.Teleport(exitPosition, exitFacing);
            if (islandLimit != null) islandLimit.enabled = true;
            lab.SetVisible(false);
            insideLab = false;
        }

        public void DistressAcknowledged()
        {
            if (coveWalkway != null) coveWalkway.SetActive(true);
            ObjectiveManager.Set(ObjectiveId.ReturnToRescueCove);
            GameEvents.Subtitle("RESCUE WATCH: We hear you, Station Seven. Take the service walk back to the wreck cove and light the signal lamp.", 8f);
        }

        void LightSignal()
        {
            ObjectiveManager.Set(ObjectiveId.BoardRescueBoat);
            IslandRelayLab.ColorBlock(signalLamp.GetComponent<Renderer>(), new Color(1f, 0.76f, 0.33f));
            landing.gameObject.SetActive(true);
            answeringLight.intensity = 3f;
            GameEvents.Toast("An answering light appears by the landing.");
        }

        void FinishRescue()
        {
            ObjectiveManager.Set(ObjectiveId.ContactEstablished);
            GameEvents.ContactEstablished();
            controlledPlayer.SetControlEnabled(false);
            StartCoroutine(ReturnToMenuAfterRescue());
        }

        IEnumerator ReturnToMenuAfterRescue()
        {
            yield return new WaitForSeconds(5f);
            GameServices.ResetRun();
            SceneLoader.LoadChapter(ChapterId.MainMenu);
        }

        void Update()
        {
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
            if (openingError != null)
            {
                GUILayout.BeginArea(new Rect(24f, 24f, Screen.width - 48f, 140f), GUI.skin.box);
                GUILayout.Label(openingError);
                if (GUILayout.Button("Return to Main Menu")) SceneLoader.LoadChapter(ChapterId.MainMenu);
                GUILayout.EndArea();
                return;
            }

            if (!notebookOpen) return;
            Vector3 mapPosition = insideLab ? spillway.transform.position : controlledPlayer.RootTransform.position;
            bool close = notebook.Draw(mapPosition, Inventory.Has(ItemId.MapPiece2),
                Inventory.Has(ItemId.MapPiece3), routeVerified, routeFeedback, out SurveyEntrance choice);
            if (choice != SurveyEntrance.None) ChooseEntrance(choice);
            if (close)
                SetNotebookOpen(false);
        }

        public bool TryGetWaypoint(out Transform target, out string title)
        {
            target = null;
            title = "";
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
                    title = "SPILLWAY DOOR";
                    break;
                case ObjectiveId.RestoreStationRelay:
                case ObjectiveId.TuneStationRadio:
                    if (!insideLab)
                    {
                        target = spillway.transform;
                        title = "SPILLWAY DOOR";
                    }
                    break;
                case ObjectiveId.ReturnToRescueCove:
                    target = insideLab ? lab.Exit : signalLamp;
                    title = insideLab ? "EXIT TO COAST" : "COVE SIGNAL LAMP";
                    break;
                case ObjectiveId.BoardRescueBoat:
                    target = landing;
                    title = "RESCUE LANDING";
                    break;
            }
            return target != null;
        }
    }
}
