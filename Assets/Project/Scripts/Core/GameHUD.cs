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
        GUIStyle label, centerStyle, big, tiny;

        void OnEnable()
        {
            GameEvents.OnToast += HandleToast;
            GameEvents.OnSubtitle += HandleSubtitle;
            GameEvents.OnContactEstablished += HandleContact;
        }

        void OnDisable()
        {
            GameEvents.OnToast -= HandleToast;
            GameEvents.OnSubtitle -= HandleSubtitle;
            GameEvents.OnContactEstablished -= HandleContact;
        }

        void HandleToast(string t) { toast = t; toastUntil = Time.unscaledTime + 3f; }
        void HandleSubtitle(string t, float s) { subtitle = t; subtitleUntil = Time.unscaledTime + s; }
        void HandleContact() { finished = true; }

        void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 26, wordWrap = true };
            label.normal.textColor = Color.white;
            centerStyle = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            big = new GUIStyle(centerStyle) { fontSize = 64, fontStyle = FontStyle.Bold };
            tiny = new GUIStyle(label) { fontSize = 18 };
            tiny.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
        }

        void Draw(Rect r, string t, GUIStyle st)
        {
            Color c = st.normal.textColor;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), t, st);
            st.normal.textColor = c;
            GUI.Label(r, t, st);
        }

        void OnGUI()
        {
            if (!Show) return;
            EnsureStyles();
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = 1080f;

            if (finished)
            {
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.blackTexture);
                Draw(new Rect(0, h / 2 - 160, w, 90), "SIGNAL ESTABLISHED", big);
                Draw(new Rect(0, h / 2 - 70, w, 90), "LOCATION CONFIRMED", big);
                Draw(new Rect(0, h / 2 + 20, w, 90), "RESCUE DISPATCHED", big);
                return;
            }

            Draw(new Rect(w / 2 - 10, h / 2 - 14, 20, 28), ".", centerStyle);

            string obj = ObjectiveManager.CurrentText;
            if (obj != "") Draw(new Rect(30, 24, 1100, 40), "OBJECTIVE:  " + obj, label);

            if (!string.IsNullOrEmpty(Interactor.CurrentPrompt))
                Draw(new Rect(w / 2 - 450, h / 2 + 60, 900, 40), "[E]  " + Interactor.CurrentPrompt, centerStyle);

            if (Time.unscaledTime < toastUntil)
                Draw(new Rect(w / 2 - 450, 120, 900, 40), toast, centerStyle);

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
