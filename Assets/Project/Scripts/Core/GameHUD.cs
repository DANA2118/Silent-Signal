using UnityEngine;

namespace SilentSignal
{
    /// <summary>Temporary HUD drawn with OnGUI so the basement needs no Canvas setup.
    /// Member C replaces this with the real UI later; the data it shows stays the same.</summary>
    public class GameHUD : MonoBehaviour
    {
        public static bool Show;
        static bool finished;
        public static void ClearFinished() { finished = false; }

        string toast = ""; float toastUntil;
        string subtitle = ""; float subtitleUntil;
        string completedObjective;
        float completionTime;
        GUIStyle label, centerStyle, big, tiny;
        GUIStyle completionHeading, completionText;
        Transform mapMarker, exitMarker;
        Transform playerMarker;

        void OnEnable()
        {
            GameEvents.OnToast += HandleToast;
            GameEvents.OnSubtitle += HandleSubtitle;
            GameEvents.OnContactEstablished += HandleContact;
            GameEvents.OnChapterStarted += SetChapterMarkers;
            GameEvents.OnObjectiveChanged += HandleObjectiveChanged;
            GameEvents.OnObjectiveCompleted += HandleObjectiveCompleted;
        }

        void OnDisable()
        {
            GameEvents.OnToast -= HandleToast;
            GameEvents.OnSubtitle -= HandleSubtitle;
            GameEvents.OnContactEstablished -= HandleContact;
            GameEvents.OnChapterStarted -= SetChapterMarkers;
            GameEvents.OnObjectiveChanged -= HandleObjectiveChanged;
            GameEvents.OnObjectiveCompleted -= HandleObjectiveCompleted;
        }

        void HandleToast(string t) { toast = t; toastUntil = Time.unscaledTime + 3f; }
        void HandleSubtitle(string t, float s) { subtitle = t; subtitleUntil = Time.unscaledTime + s; }
        void HandleContact() { finished = true; }

        void HandleObjectiveChanged(ObjectiveId id)
        {
            if (id == ObjectiveId.None) completionTime = 0f;
        }

        void HandleObjectiveCompleted(string text)
        {
            completedObjective = text;
            completionTime = 4.5f;
        }

        static bool HudVisible => Show && (IslandSurvivalEpisode.Active == null || !IslandSurvivalEpisode.Active.NotebookOpen);

        void Update()
        {
            if (HudVisible && completionTime > 0f)
                completionTime -= Time.unscaledDeltaTime;
        }

        void SetChapterMarkers(ChapterId chapter)
        {
            mapMarker = null;
            exitMarker = null;
            playerMarker = ChapterPlayerLookup.Find()?.RootTransform;
            if (chapter != ChapterId.Beach && chapter != ChapterId.Camp) return;

            foreach (var exit in FindObjectsByType<ChapterExitTrigger>())
            {
                if (exit.current != chapter) continue;
                exitMarker = exit.transform;
                break;
            }

            if (chapter == ChapterId.Camp)
            {
                foreach (var terminal in FindObjectsByType<PuzzleTerminal>())
                    if (terminal.rewardItem == ItemId.MapPiece1) mapMarker = terminal.transform;
            }
        }

        void DrawWaypoint(float width)
        {
            var episode = IslandSurvivalEpisode.Active;
            if (episode != null)
            {
                if (episode.TryGetWaypoint(out Transform episodeTarget, out string episodeTitle))
                    DrawBearing(width, episodeTarget, episodeTitle, ChapterPlayerLookup.Find()?.RootTransform);
                return;
            }

            Transform target;
            string title;
            switch (ObjectiveManager.Current)
            {
                case ObjectiveId.FindRouteInland:
                    target = exitMarker;
                    title = "FIELD CAMP EXIT";
                    break;
                case ObjectiveId.FindMapPiece:
                    target = Inventory.Has(ItemId.MapPiece1) ? exitMarker : mapMarker;
                    title = target == exitMarker ? "CAMP EXIT" : "FIELD STORAGE BOX";
                    break;
                default:
                    return;
            }
            DrawBearing(width, target, title, playerMarker);
        }

        void DrawBearing(float width, Transform target, string title, Transform player)
        {
            Camera camera = Camera.main;
            if (target == null || player == null || camera == null) return;
            Vector3 direction = Vector3.ProjectOnPlane(target.position - player.position, Vector3.up);
            Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            float angle = Vector3.SignedAngle(forward, direction, Vector3.up);
            string bearing = Mathf.Abs(angle) < 25f ? "ahead" : Mathf.Abs(angle) > 150f ? "behind" : angle < 0f ? "left" : "right";
            Draw(new Rect(width * 0.5f - 260f, 70f, 520f, 42f),
                $"{title}  ·  {Mathf.RoundToInt(direction.magnitude)} m  ·  {bearing}", centerStyle);
        }

        void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 26, wordWrap = true };
            label.normal.textColor = Color.white;
            centerStyle = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            big = new GUIStyle(centerStyle) { fontSize = 64, fontStyle = FontStyle.Bold };
            tiny = new GUIStyle(label) { fontSize = 18 };
            tiny.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
            completionHeading = new GUIStyle(centerStyle) { fontSize = 25, fontStyle = FontStyle.Bold };
            completionHeading.normal.textColor = new Color(0.86f, 0.95f, 0.71f);
            completionText = new GUIStyle(centerStyle) { fontSize = 22 };
        }

        void Draw(Rect r, string t, GUIStyle st)
        {
            Color c = st.normal.textColor;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), t, st);
            st.normal.textColor = c;
            GUI.Label(r, t, st);
        }

        void DrawObjectiveCompletion(float width)
        {
            if (completionTime <= 0f) return;
            float panelWidth = Mathf.Min(width - 32f, 660f);
            var rect = new Rect((width - panelWidth) * 0.5f, 172f, panelWidth, 82f);
            Color previous = GUI.color;
            GUI.color = new Color(0.055f, 0.075f, 0.06f, 0.9f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
            Draw(new Rect(rect.x, rect.y + 5f, rect.width, 30f), "OBJECTIVE COMPLETE", completionHeading);
            Draw(new Rect(rect.x + 12f, rect.y + 34f, rect.width - 24f, 42f), completedObjective, completionText);
        }

        void OnGUI()
        {
            if (!HudVisible) return;
            EnsureStyles();
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = 1080f;

            if (finished)
            {
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.blackTexture);
                if (IslandSurvivalEpisode.IsLoaded)
                {
                    Draw(new Rect(0, h / 2 - 95, w, 90), "RESCUE CREW ARRIVED", big);
                    Draw(new Rect(0, h / 2 - 5, w, 90), "YOU MADE IT OFF THE ISLAND", centerStyle);
                }
                else
                {
                    Draw(new Rect(0, h / 2 - 160, w, 90), "SIGNAL ESTABLISHED", big);
                    Draw(new Rect(0, h / 2 - 70, w, 90), "LOCATION CONFIRMED", big);
                    Draw(new Rect(0, h / 2 + 20, w, 90), "RESCUE DISPATCHED", big);
                }
                DrawObjectiveCompletion(w);
                return;
            }

            Draw(new Rect(w / 2 - 10, h / 2 - 14, 20, 28), ".", centerStyle);

            string obj = ObjectiveManager.CurrentText;
            if (obj != "") Draw(new Rect(30, 24, 1100, 40), "OBJECTIVE:  " + obj, label);
            DrawWaypoint(w);

            if (!string.IsNullOrEmpty(Interactor.CurrentPrompt))
            {
                Draw(new Rect(w / 2 - 450, h / 2 + 60, 900, 40), "[" + Interactor.CurrentKey + "]  " + Interactor.CurrentPrompt, centerStyle);
                if (Interactor.CurrentProgress >= 0f)
                {
                    // Thin bar under the prompt while the hands work.
                    var bar = new Rect(w / 2 - 90, h / 2 + 104, 180, 4);
                    GUI.color = new Color(0f, 0f, 0f, 0.45f);
                    GUI.DrawTexture(bar, Texture2D.whiteTexture);
                    GUI.color = new Color(1f, 1f, 1f, 0.85f);
                    GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(Interactor.CurrentProgress), bar.height), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
            }
            if (!string.IsNullOrEmpty(Interactor.CarryHint))
                Draw(new Rect(w - 520, h - 90, 490, 30), Interactor.CarryHint, tiny);

            if (Time.unscaledTime < toastUntil)
                Draw(new Rect(w / 2 - 450, 120, 900, 40), toast, centerStyle);
            DrawObjectiveCompletion(w);

            if (Time.unscaledTime < subtitleUntil)
                Draw(new Rect(w / 2 - 600, h - 170, 1200, 100), subtitle, centerStyle);

            string inv = Inventory.ListText();
            if (inv != "") Draw(new Rect(30, h - 90, 1300, 30), "ITEMS: " + inv, tiny);

            if (!IslandSurvivalEpisode.IsLoaded && (Application.isEditor || Debug.isDebugBuild))
                Draw(new Rect(30, h - 50, 1500, 30),
                    "DEBUG  F1-F7 jump to chapter | F8 all items | F9 restore power | Esc free mouse | F flashlight | E interact", tiny);
        }
    }
}
