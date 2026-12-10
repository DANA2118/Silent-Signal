using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.Story
{
    /// <summary>Real writing on the island's papers. Every sheet in the story is a thin box; this lays wrapped lines of
    /// ink on its outward face (the face away from the wall, table or rock it lies on), so a page reads as a page from
    /// a step away and not as a blank card. Readables use their own title and body; loose sheets that can't be picked
    /// up get their text by name. Runs over the scene a few times while the story builds its props, and once a page
    /// has ink it is left alone (the ink is a child, so it moves with the page when it is lifted to read).</summary>
    public class PaperInk : MonoBehaviour
    {
        /// <summary>Loose sheets (no Readable) by object name: the text written on them.</summary>
        static readonly Dictionary<string, (string title, string body)> Loose = new Dictionary<string, (string, string)>
        {
            { "Sheets", ("STATION SEVEN", "Station Seven was our only link to the mainland. The radio and antenna are at the top " +
                "of the island. I marked three ways in. Check the other survey records before you choose a door.\n" +
                "Ridge Door / Pump Door / Spillway (bridge, red frame).\n- M. Hale") },
            { "Report pages", ("DAMAGE REPORT  14 OCT", "Ridge trail: LANDSLIDE across the upper switchbacks after the storm. " +
                "Trail to the Ridge Door gone, slope unstable, do not attempt. Markers 4-7 buried. Recommend spillway " +
                "route until survey team can cut a new path.  T. Weber") },
            { "Pump log pages", ("PUMP LOG  No.3", "02:10 pump 2 tripped. 02:40 water rising in service tunnel. 03:15 tunnel " +
                "behind PUMP DOOR flooded to the roof, impassable. Pumps abandoned. Use the spillway.") },
        };

        static Font font;
        static Material inkMat, inkMatLate;
        static readonly HashSet<GameObject> done = new HashSet<GameObject>();
        static readonly RaycastHit[] hits = new RaycastHit[8];
        float next;
        int passes;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { done.Clear(); inkMat = null; inkMatLate = null; font = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name != IslandSurvivalEpisode.SceneName) return;
                var go = new GameObject("Paper ink (runtime)");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<PaperInk>();
            };
        }

        void Update()
        {
            // The story builds its props over the first seconds, some later (the vault, the camp): look every few seconds.
            if (Time.time < next) return;
            next = Time.time + (passes++ < 20 ? 1.5f : 6f);
            foreach (Readable r in FindObjectsByType<Readable>(FindObjectsInactive.Include))
                if (r != null) Ink(r.gameObject, r.title, r.body);
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t != null && Loose.TryGetValue(t.name, out var text) && t.GetComponent<MeshFilter>() != null)
                    Ink(t.gameObject, text.title, text.body);
        }

        /// <summary>Writes title and body on the page's outward face (both faces if nothing is behind it).</summary>
        public static void Ink(GameObject page, string title, string body)
        {
            if (page == null || !done.Add(page)) return;
            if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(body)) return;
            var mf = page.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            // The thin axis of the box is the page normal; the other two are its width and height.
            Vector3 s = Vector3.Scale(mf.sharedMesh.bounds.size, page.transform.lossyScale);
            int thin = s.x <= s.y && s.x <= s.z ? 0 : s.y <= s.z ? 1 : 2;
            Vector3 n = thin == 0 ? page.transform.right : thin == 1 ? page.transform.up : page.transform.forward;
            float depth = s[thin];
            // Width/height axes as the reader sees them: "up" on the page is the axis closest to world up (wall sheet),
            // or, for one lying flat, the one pointing away from where you'd stand (its longer side).
            int a = (thin + 1) % 3, b = (thin + 2) % 3;
            Vector3 axisA = Axis(page.transform, a), axisB = Axis(page.transform, b);
            bool flat = Mathf.Abs(n.y) > 0.7f;
            int upAxis = flat ? (s[a] >= s[b] ? a : b) : (Mathf.Abs(axisA.y) >= Mathf.Abs(axisB.y) ? a : b);
            int acrossAxis = upAxis == a ? b : a;
            float w = s[acrossAxis], h = s[upAxis];
            if (w < 0.03f || h < 0.03f) return;

            // Which face is out: the one with nothing (wall, table, rock) right against it.
            Vector3 c = page.transform.TransformPoint(mf.sharedMesh.bounds.center);
            bool frontBlocked = Blocked(c, n, depth, page.transform), backBlocked = Blocked(c, -n, depth, page.transform);
            if (flat && !frontBlocked && !backBlocked) { if (n.y < 0f) frontBlocked = true; else backBlocked = true; } // lying: ink on top
            // One written face only (ink on both shows through as mirror writing): free-standing, it's the side
            // that faces the open ground rather than the post, tree or rock it hangs from.
            if (!frontBlocked && !backBlocked)
            {
                if (Clearance(c, n, page.transform) >= Clearance(c, -n, page.transform)) backBlocked = true; else frontBlocked = true;
            }
            Renderer pr = page.GetComponent<Renderer>();
            pageQueue = pr != null && pr.sharedMaterial != null ? pr.sharedMaterial.renderQueue : 2000;
            var holder = new GameObject("Ink").transform;
            holder.SetParent(page.transform, false);
            // Undo the page's own (non-uniform) scale so the text keeps its shape.
            Vector3 ls = page.transform.lossyScale;
            holder.localScale = new Vector3(1f / Mathf.Max(ls.x, 1e-5f), 1f / Mathf.Max(ls.y, 1e-5f), 1f / Mathf.Max(ls.z, 1e-5f));
            holder.localPosition = mf.sharedMesh.bounds.center;
            Vector3 up = Axis(page.transform, upAxis);
            if (flat && StoryKit.Player != null && Vector3.Dot(up, StoryKit.Flat(c - StoryKit.Player.position)) < 0f) up = -up;
            if (!frontBlocked) Face(holder, c, n, up, depth, w, h, title, body);
            if (!backBlocked) Face(holder, c, -n, up, depth, w, h, title, body);
        }

        static int pageQueue;

        static float Clearance(Vector3 c, Vector3 dir, Transform self)
        {
            int count = Physics.RaycastNonAlloc(c, dir, hits, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = 3f;
            for (int i = 0; i < count; i++)
                if (!hits[i].collider.transform.IsChildOf(self) && !(hits[i].collider is CharacterController)) best = Mathf.Min(best, hits[i].distance);
            return best;
        }

        static Vector3 Axis(Transform t, int i) => i == 0 ? t.right : i == 1 ? t.up : t.forward;

        static bool Blocked(Vector3 c, Vector3 dir, float depth, Transform self)
        {
            int count = Physics.RaycastNonAlloc(c, dir, hits, depth * 0.5f + 0.03f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!hits[i].collider.transform.IsChildOf(self) && !(hits[i].collider is CharacterController)) return true;
            return false;
        }

        static void Face(Transform holder, Vector3 centre, Vector3 normal, Vector3 up, float depth, float w, float h, string title, string body)
        {
            if (font == null) font = IslandSurveyNotebook.HandFont;
            if (inkMat == null)
            {
                // The font's own material draws on top of everything; a copy that tests depth sits on the paper like ink.
                inkMat = new Material(font.material) { name = "Paper ink" };
                inkMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
                inkMat.renderQueue = 2460;
            }
            var face = new GameObject("Ink face").transform;
            face.SetParent(holder, false);
            // TextMesh reads toward -Z: the text's back faces into the page.
            face.SetPositionAndRotation(centre + normal * (depth * 0.5f + 0.0012f), Quaternion.LookRotation(-normal, up));

            float margin = Mathf.Min(w, h) * 0.09f;
            float usableW = w - margin * 2f, usableH = h - margin * 2f;
            // The largest writing that still fits the whole text on the page (a short tag gets big letters, a long
            // log fills its sheet in a smaller hand), within what a pen would write.
            const int FontSize = 64;
            float lineH = Mathf.Clamp(usableW / 24f, 0.004f, 0.02f), charSize = 0f;
            for (float size = Mathf.Min(0.016f, usableW / 10f); size >= usableW / 30f; size *= 0.92f)
            {
                float cs = size / (FontSize * 0.1f) * 0.86f;
                float need = 0f;
                if (!string.IsNullOrEmpty(title)) need += Wrap(title.ToUpperInvariant(), usableW, cs * 1.35f, FontSize, FontStyle.Bold).Count * size * 1.35f + size * 0.4f;
                if (!string.IsNullOrEmpty(body))
                    foreach (string para in body.Split('\n')) need += Wrap(para, usableW, cs, FontSize, FontStyle.Normal).Count * size + size * 0.3f;
                lineH = size;
                if (need <= usableH) break;
            }
            lineH = Mathf.Max(lineH, 0.004f);
            charSize = lineH / (FontSize * 0.1f) * 0.86f;
            float y = h * 0.5f - margin;
            if (!string.IsNullOrEmpty(title))
            {
                float th = lineH * 1.35f;
                foreach (string line in Wrap(title.ToUpperInvariant(), usableW, charSize * 1.35f, FontSize, FontStyle.Bold))
                {
                    if (y - th < -h * 0.5f + margin) break;
                    Line(face, line, new Vector3(-usableW * 0.5f, y, 0f), charSize * 1.35f, FontSize, FontStyle.Bold, new Color(0.08f, 0.07f, 0.09f));
                    y -= th;
                }
                y -= lineH * 0.4f;
            }
            if (string.IsNullOrEmpty(body)) return;
            foreach (string para in body.Split('\n'))
            {
                foreach (string line in Wrap(para, usableW, charSize, FontSize, FontStyle.Normal))
                {
                    if (y - lineH < -h * 0.5f + margin) return;
                    Line(face, line, new Vector3(-usableW * 0.5f, y, 0f), charSize, FontSize, FontStyle.Normal, new Color(0.06f, 0.07f, 0.2f));
                    y -= lineH;
                }
                y -= lineH * 0.3f;
            }
        }

        internal static void WriteReadingPage(Transform face, float width, float height, string title, string body, Material material)
        {
            font = IslandSurveyNotebook.HandFont;
            const int fontSize = 96;
            const float headingScale = 1.4f;
            float marginX = width * 0.12f;
            float marginY = height * 0.11f;
            float usableWidth = width - 2f * marginX;
            float usableHeight = height - 2f * marginY;
            float lineHeight = height * 0.058f;
            List<string> heading, lines;
            float charSize;
            // Fit both blocks as a unit so a long note stays on the sheet.
            while (true)
            {
                charSize = lineHeight / (fontSize * 0.1f) * 0.82f;
                heading = Wrap(title ?? "", usableWidth, charSize * headingScale, fontSize, FontStyle.Bold);
                lines = new List<string>();
                foreach (string paragraph in (body ?? "").Replace("\r", "").Split('\n'))
                {
                    if (string.IsNullOrWhiteSpace(paragraph)) lines.Add("");
                    else lines.AddRange(Wrap(paragraph, usableWidth, charSize, fontSize, FontStyle.Normal));
                }
                float needed = (heading.Count * headingScale + lines.Count + 0.65f) * lineHeight;
                if (needed <= usableHeight) break;
                lineHeight *= 0.9f;
            }

            float x = -width * 0.5f + marginX;
            float y = height * 0.5f - marginY;
            Color ink = new Color(0.13f, 0.083f, 0.055f, 0.91f);
            foreach (string line in heading)
            {
                Line(face, line, new Vector3(x, y), charSize * headingScale, fontSize, FontStyle.Bold, ink, material);
                y -= lineHeight * headingScale;
            }
            if (heading.Count != 0) y -= lineHeight * 0.65f;
            foreach (string line in lines)
            {
                if (line.Length != 0)
                    Line(face, line, new Vector3(x, y), charSize, fontSize, FontStyle.Normal, ink, material);
                y -= lineHeight;
            }
        }

        static void Line(Transform face, string text, Vector3 local, float charSize, int fontSize, FontStyle style, Color colour,
            Material readingMaterial = null)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(face, false);
            go.transform.localPosition = local;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = fontSize;
            tm.fontStyle = style;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.UpperLeft;
            tm.alignment = TextAlignment.Left;
            tm.color = colour;
            tm.text = text;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = readingMaterial ?? inkMat;
            // A see-through page (wet, in a sleeve) draws after the opaque pass: the ink must come after it.
            if (readingMaterial == null && pageQueue >= 2500)
            {
                if (inkMatLate == null) { inkMatLate = new Material(inkMat) { name = "Paper ink (late)" }; inkMatLate.renderQueue = 3050; }
                r.sharedMaterial = inkMatLate;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Word wrap by the font's real glyph advances.</summary>
        static List<string> Wrap(string text, float width, float charSize, int fontSize, FontStyle style)
        {
            var lines = new List<string>();
            font.RequestCharactersInTexture(text, fontSize, style);
            float scale = charSize * 0.1f;   // TextMesh: world units per font pixel = characterSize / 10
            var line = new StringBuilder();
            float lineW = 0f;
            foreach (string word in text.Split(' '))
            {
                float ww = Measure(word, fontSize, style) * scale, space = Measure(" ", fontSize, style) * scale;
                if (line.Length > 0 && lineW + space + ww > width)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                    lineW = 0f;
                }
                if (line.Length > 0) { line.Append(' '); lineW += space; }
                line.Append(word);
                lineW += ww;
            }
            if (line.Length > 0) lines.Add(line.ToString());
            return lines;
        }

        static float Measure(string s, int fontSize, FontStyle style)
        {
            float w = 0f;
            foreach (char ch in s)
                if (font.GetCharacterInfo(ch, out CharacterInfo info, fontSize, style)) w += info.advance;
            return w;
        }
    }
}
