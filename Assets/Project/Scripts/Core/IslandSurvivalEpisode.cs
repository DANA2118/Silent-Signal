using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    public class IslandSurvivalEpisode : MonoBehaviour
    {
        public const string SceneName = "IslandSurvival";
        const string EnvironmentName = "Ch01_Env";
        const float RouteZ = 165f;
        const float StartX = -134f;
        const float SegmentLength = 2f;
        const float MaxRise = 0.55f;
        const int SampleCount = 32;
        const int CrossingStart = 14;
        const int CrossingEnd = 23;
        const int RelayStart = 26;
        static readonly Color DeckColor = new Color(0.44f, 0.39f, 0.32f);
        static readonly Color DryColor = new Color(0.83f, 0.68f, 0.34f);
        static readonly Color CrossingColor = new Color(0.21f, 0.44f, 0.53f);
        static readonly Color ConcreteColor = new Color(0.54f, 0.57f, 0.57f);

        [SerializeField] MonoBehaviour player;
        Font signFont;
        public static bool IsLoaded => SceneManager.GetSceneByName(SceneName).isLoaded;

        IEnumerator Start()
        {
            Time.timeScale = 1f;
            IChapterPlayer controlledPlayer = ChapterPlayerLookup.From(player);
            if (controlledPlayer == null)
            {
                Debug.LogError("Island Survival needs a chapter player.");
                SceneLoader.LoadChapter(ChapterId.MainMenu);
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
                Debug.LogError("Island Survival could not activate the island environment.");
                SceneLoader.LoadChapter(ChapterId.MainMenu);
                yield break;
            }

            GameObject island = GameObject.Find("Island");
            if (island == null || !TryMeasureRoute(island.transform, out float[] deckHeights))
            {
                Debug.LogError("Island Survival could not find ground under the survey route.");
                SceneLoader.LoadChapter(ChapterId.MainMenu);
                yield break;
            }

            BuildRoute(deckHeights);
            controlledPlayer.Teleport(RoutePoint(0, deckHeights) + Vector3.up * 0.1f, Quaternion.Euler(0, 90, 0));
            ObjectiveManager.Set(ObjectiveId.SurveyIslandRoute);
            GameHUD.Show = true;
            controlledPlayer.SetControlEnabled(true);
            WakeUpIntro intro = FindAnyObjectByType<WakeUpIntro>();
            if (intro != null) intro.PlayForEpisode();
        }

        static bool TryMeasureRoute(Transform island, out float[] heights)
        {
            // Sample the scan before adding any episode colliders.
            Physics.SyncTransforms();
            heights = new float[SampleCount];
            for (int i = 0; i < heights.Length; i++)
            {
                float clearance = float.NegativeInfinity;
                for (int xStep = -1; xStep <= 1; xStep++)
                {
                    for (int zStep = -2; zStep <= 2; zStep++)
                    {
                        var origin = new Vector3(StartX + i * SegmentLength + xStep * 0.75f, 600f, RouteZ + zStep);
                        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 600f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        foreach (RaycastHit hit in hits)
                        {
                            if (hit.collider.transform.IsChildOf(island))
                                clearance = Mathf.Max(clearance, hit.point.y + 0.28f);
                        }
                    }
                }
                if (float.IsNegativeInfinity(clearance)) return false;
                heights[i] = clearance;
            }

            // Raise each side toward the adjacent high points so the deck stays walkable.
            for (int i = 1; i < heights.Length; i++)
                heights[i] = Mathf.Max(heights[i], heights[i - 1] - MaxRise);
            for (int i = heights.Length - 2; i >= 0; i--)
                heights[i] = Mathf.Max(heights[i], heights[i + 1] - MaxRise);
            float roomHeight = heights[RelayStart];
            for (int i = RelayStart + 1; i < heights.Length; i++)
                roomHeight = Mathf.Max(roomHeight, heights[i]);
            for (int i = RelayStart; i < heights.Length; i++)
                heights[i] = roomHeight;
            for (int i = RelayStart - 1; i >= 0; i--)
                heights[i] = Mathf.Max(heights[i], heights[i + 1] - MaxRise);
            return true;
        }

        static Vector3 RoutePoint(int index, float[] heights)
        {
            return new Vector3(StartX + index * SegmentLength, heights[index], RouteZ);
        }

        void BuildRoute(float[] heights)
        {
            signFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < heights.Length - 1; i++)
            {
                Vector3 start = RoutePoint(i, heights);
                Vector3 end = RoutePoint(i + 1, heights);
                bool crossing = i >= CrossingStart && i < CrossingEnd;
                bool landing = i == CrossingStart + 4;
                float width = i >= RelayStart ? 4.2f : landing ? 3.6f : crossing ? 1.6f : 2.8f;
                Color color = i >= RelayStart ? ConcreteColor : landing ? DryColor : crossing ? CrossingColor : DeckColor;
                Quaternion rotation = Quaternion.LookRotation(end - start, Vector3.up);
                Block(crossing && !landing ? "Crossing deck" : "Walkway",
                    (start + end) / 2f - rotation * Vector3.up * 0.18f,
                    new Vector3(width, 0.36f, Vector3.Distance(start, end) + 0.12f), color, rotation);
            }

            Sign(0, heights, "WRECK", "ISLAND SURVEY");
            Sign(4, heights, "RESCUE COVE");
            Sign(7, heights, "SURVEY POST", "DAMAGE REPORT");
            Sign(11, heights, "PUMP PATH", "PUMP LOG");
            Sign(CrossingStart - 1, heights, "SPILLWAY", "FIRST DRY LEDGE");
            Sign(CrossingStart + 4, heights, "LADDER LANDING");
            Sign(CrossingEnd + 1, heights, "FAR DRY LEDGE");
            Sign(RelayStart - 1, heights, "RELAY ROOM");

            Vector3 roomCenter = (RoutePoint(RelayStart, heights) + RoutePoint(SampleCount - 1, heights)) / 2f;
            Block("Relay north wall", roomCenter + new Vector3(0, 1.4f, 2), new Vector3(10, 2.8f, 0.2f), ConcreteColor);
            Block("Relay south wall", roomCenter + new Vector3(0, 1.4f, -2), new Vector3(10, 2.8f, 0.2f), ConcreteColor);
            Block("Relay back wall", roomCenter + new Vector3(4.9f, 1.4f, 0), new Vector3(0.2f, 2.8f, 4), ConcreteColor);
            Block("Relay doorway lintel", roomCenter + new Vector3(-4.9f, 2.6f, 0), new Vector3(0.25f, 0.4f, 4), ConcreteColor);
            Block("Radio bench", roomCenter + new Vector3(3.5f, 0.5f, 0), new Vector3(0.8f, 1, 2.2f), DeckColor);
        }

        void Sign(int index, float[] heights, string title, string detail = "")
        {
            var position = RoutePoint(index, heights) + new Vector3(0, 1.35f, 0.95f);
            var sign = new GameObject(title);
            sign.transform.SetParent(transform, false);
            sign.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 90, 0));
            var text = sign.AddComponent<TextMesh>();
            if (signFont != null)
            {
                text.font = signFont;
                sign.GetComponent<MeshRenderer>().sharedMaterial = signFont.material;
            }
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.095f;
            text.fontSize = 68;
            text.color = Color.white;
            text.text = detail.Length == 0 ? title : title + "\n" + detail;
        }

        void Block(string label, Vector3 position, Vector3 size, Color color, Quaternion rotation = default)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = label;
            block.transform.SetParent(transform, false);
            block.transform.SetPositionAndRotation(position, rotation == default ? Quaternion.identity : rotation);
            block.transform.localScale = size;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_Color", color);
            block.GetComponent<Renderer>().SetPropertyBlock(properties);
        }
    }
}
