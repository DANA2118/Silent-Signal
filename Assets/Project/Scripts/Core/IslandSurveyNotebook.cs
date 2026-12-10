using UnityEngine;

namespace SilentSignal
{
    enum SurveyEntrance { None, Ridge, Pump, Spillway }

    /// <summary>Combines the field survey with the clues collected along the route.</summary>
    sealed class IslandSurveyNotebook
    {
        const string Note =
            "We built Station Seven to study the island’s soil and plants in isolation. " +
            "The ridge antenna sent our findings to the mainland.\n\n" +
            "The station radio was our only link to the outside world. " +
            "If you can restore power to the relay, you may still be able to call the mainland.\n\n" +
            "I marked three entrances. Take this survey to the survey cairn. " +
            "Find the damage report and pump log to work out which door is safe.";

        static readonly Color Ink = new Color(0.17f, 0.21f, 0.17f);
        static readonly Color Paper = new Color(0.91f, 0.88f, 0.77f);
        static readonly Color Water = new Color(0.70f, 0.77f, 0.75f);
        readonly Texture2D outline;
        readonly Texture2D notePaper;
        readonly Vector2 corner;
        readonly float span;
        readonly Vector3 wreck, tower, post, pump, spillway;
        bool showClues;
        bool showStation;
        int notePage;       // page within the scientist's note (it no longer fits on one page at a readable size)
        int stationChunk;   // page within the flattened Station Seven pages

        static Font handFont;

        /// <summary>The notebook handwriting font (Handlee-Regular in Resources), shared by every note surface
        /// (this notebook, the held-page reader and the ink on loose sheets). Falls back to the legacy font.</summary>
        public static Font HandFont => handFont ??= Resources.Load<Font>("Handlee-Regular")
            ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>Pages found at Station Seven (maintenance card, power diagram, channel log). Scripts/Story adds them.</summary>
        public static readonly System.Collections.Generic.List<(string title, string body)> StationPages =
            new System.Collections.Generic.List<(string title, string body)>();
        /// <summary>Survey grid: columns A-H west to east, rows 1-8 north to south.</summary>
        public const int GridCells = 8;
        public static Vector2 GridCorner = new Vector2(-268.44f, -268.44f);
        public static float GridSpan = 537f;

        public static string GridReference(Vector3 world)
        {
            int col = Mathf.Clamp(Mathf.FloorToInt((world.x - GridCorner.x) / GridSpan * GridCells), 0, GridCells - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt((GridCorner.y + GridSpan - world.z) / GridSpan * GridCells), 0, GridCells - 1);
            return (char)('A' + col) + (row + 1).ToString();
        }

        public void ShowStation() { showStation = true; showClues = false; }

        public IslandSurveyNotebook(IslandLimit coast, Vector3 wreck, Vector3 tower, Vector3 post, Vector3 pump, Vector3 spillway)
        {
            notePaper = Resources.Load<Texture2D>("NotebookPaper");
            this.wreck = wreck;
            this.tower = tower;
            this.post = post;
            this.pump = pump;
            this.spillway = spillway;
            corner = coast != null ? new Vector2(coast.minX, coast.minZ) : new Vector2(-270f, -270f);
            span = coast != null && coast.n > 0 && coast.cell > 0 ? coast.n * coast.cell : 540f;
            GridCorner = corner;
            GridSpan = span;
            if (coast == null || coast.allowed == null || coast.n < 1 || coast.allowed.Length != coast.n * coast.n)
                return;

            var pixels = new Color[coast.allowed.Length];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = coast.allowed[i] ? new Color(0.52f, 0.60f, 0.44f) : Water;
            outline = new Texture2D(coast.n, coast.n, TextureFormat.RGBA32, false);
            outline.name = "Island survey outline";
            outline.wrapMode = TextureWrapMode.Clamp;
            outline.SetPixels(pixels);
            outline.Apply(false, true);
        }

        public void ShowClues()
        {
            showClues = true;
        }

        public bool Draw(Vector3 player, bool hasReport, bool hasLog, bool verified, string feedback, out SurveyEntrance choice)
        {
            choice = SurveyEntrance.None;
            int found = 1 + (hasReport ? 1 : 0) + (hasLog ? 1 : 0);
            Matrix4x4 previous = GUI.matrix;
            int previousDepth = GUI.depth;
            GUI.depth = -10;
            GUI.matrix = Matrix4x4.identity;
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.78f));
            float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 690f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 940f * scale) / 2f,
                (Screen.height - 620f * scale) / 2f), Quaternion.identity, Vector3.one * scale);
            Paint(new Rect(0, 0, 940, 620), Paper);
            if (notePaper != null)
                GUI.DrawTexture(new Rect(476, 8, 454, 604), notePaper);

            // Every word on the sheet is in the same handwriting (Style stamps HandFont on heading, body, caption,
            // map labels and markers; the buttons get it below) - nothing falls back to the default font.
            var heading = Style(32, FontStyle.Bold);
            var body = Style(18, FontStyle.Normal);
            var noteBody = new GUIStyle(body);
            var caption = Style(17, FontStyle.Bold);
            var buttonStyle = new GUIStyle(GUI.skin.button) { font = HandFont, fontSize = 16, fontStyle = FontStyle.Normal };
            GUI.Label(new Rect(30, 20, 740, 45), "Station Seven · Island Survey", heading);
            GUI.Label(new Rect(30, 67, 650, 30),
                $"{found}/3 clues collected · {(verified ? "Spillway verified" : "Route unverified")}", caption);
            bool station = StationPages.Count > 0;
            float tab = station ? 133f : 180f;
            if (GUI.Button(new Rect(500, 111, tab - 6, 32), "Scientist’s note", buttonStyle)) { showClues = false; showStation = false; notePage = 0; }
            if (GUI.Button(new Rect(500 + tab, 111, tab - 6, 32), "Survey clues", buttonStyle)) { showClues = true; showStation = false; }
            if (station && GUI.Button(new Rect(500 + tab * 2, 111, tab - 6, 32), "Station Seven", buttonStyle)) { showStation = true; stationChunk = 0; }
            if (station && showStation)
            {
                // One collected page (chunk) at a time, paged through with Prev/Next: stacking every page's full
                // text ran off the bottom of the sheet once more than the first three pages were collected.
                var chunks = new System.Collections.Generic.List<(string title, string text, int ofPage, int pages)>();
                foreach (var page in StationPages)
                {
                    var pp = Paginate(page.body, noteBody, 410f, 167f);
                    for (int i = 0; i < pp.Count; i++) chunks.Add((page.title, pp[i], i + 1, pp.Count));
                }
                stationChunk = Mathf.Clamp(stationChunk, 0, chunks.Count - 1);
                var chunk = chunks[stationChunk];
                GUI.Label(new Rect(500, 157, 410, 26),
                    chunk.title.ToUpperInvariant() + (chunk.pages > 1 ? "  ·  " + chunk.ofPage + "/" + chunk.pages : ""), caption);
                float hgt = noteBody.CalcHeight(new GUIContent(chunk.text), 410f);
                GUI.Label(new Rect(500, 185, 410, hgt), chunk.text, noteBody);
                NavButtons(chunks.Count, ref stationChunk,
                    (stationChunk + 1) + " / " + chunks.Count, buttonStyle, caption);
            }
            else if (showClues)
            {
                float y = 157f;
                GUI.Label(new Rect(500, y, 410, 26), "DAMAGE REPORT", caption); y += 28f;
                string reportText = hasReport
                    ? "Landslide took out the ridge trail. The Ridge Door is cut off."
                    : "Follow the stone cairns north-east up the beach to the survey cairn.";
                float rh = noteBody.CalcHeight(new GUIContent(reportText), 410f);
                GUI.Label(new Rect(500, y, 410, rh), reportText, noteBody); y += rh + 14f;
                GUI.Label(new Rect(500, y, 410, 26), "PUMP LOG", caption); y += 28f;
                string logText = hasLog
                    ? "Water flooded the service tunnel behind the Pump Door. It’s impassable."
                    : "An old iron pipe runs west along the shore to the pump outfall.";
                float lh = noteBody.CalcHeight(new GUIContent(logText), 410f);
                GUI.Label(new Rect(500, y, 410, lh), logText, noteBody);
            }
            else
            {
                // The scientist's note is 264px tall in the handwriting at 410 wide - more than the 234px it was
                // given, so its last paragraph was clipped and printed over the legend. It now runs over two
                // pages (paragraphs are never split unless one alone fills a page).
                var pages = Paginate(Note, noteBody, 410f, 201f);
                notePage = Mathf.Clamp(notePage, 0, pages.Count - 1);
                float hgt = noteBody.CalcHeight(new GUIContent(pages[notePage]), 410f);
                GUI.Label(new Rect(500, 157, 410, hgt), pages[notePage], noteBody);
                NavButtons(pages.Count, ref notePage, "Page " + (notePage + 1) + " / " + pages.Count, buttonStyle, caption);
            }

            float legendY = 398f;
            if (!(station && showStation))
            {
                const string legend = "1 Ridge Door   2 Pump Door   3 Spillway Door\nW Wreck   S Survey cairn   P Pump outfall   • You";
                float legendH = body.CalcHeight(new GUIContent(legend), 412f);
                GUI.Label(new Rect(500, legendY, 412, legendH), legend, body);
                legendY += legendH + 8f;
            }
            if (station && showStation) { }
            else if (found == 3 && !verified)
            {
                GUI.Label(new Rect(500, legendY, 410, 28), "Which entrance is still usable?", caption);
                float by = legendY + 32f;
                if (GUI.Button(new Rect(500, by, 125, 36), "Ridge Door", buttonStyle)) choice = SurveyEntrance.Ridge;
                if (GUI.Button(new Rect(635, by, 125, 36), "Pump Door", buttonStyle)) choice = SurveyEntrance.Pump;
                if (GUI.Button(new Rect(770, by, 140, 36), "Spillway Door", buttonStyle)) choice = SurveyEntrance.Spillway;
            }
            else if (found < 3)
            {
                GUI.Label(new Rect(500, legendY + 6f, 410, 30), "Find all three clues before choosing a door.", caption);
            }
            GUI.Label(new Rect(500, 552, 410, 56), feedback ?? "", caption);

            var map = new Rect(30, 111, 440, 440);
            if (outline != null) GUI.DrawTexture(map, outline);
            else Paint(map, Water);
            DrawGrid(map);
            Marker(map, tower, Vector2.zero, "1");
            Marker(map, pump, new Vector2(-26f, 27f), "2");
            Marker(map, spillway, new Vector2(27f, 23f), "3", verified);
            Marker(map, wreck, new Vector2(-22f, -13f), "W");
            Marker(map, post, new Vector2(16f, -15f), "S");
            Marker(map, pump, new Vector2(-36f, 4f), "P");
            Vector2 playerPoint = MapPoint(map, player);
            Paint(new Rect(playerPoint.x - 3, playerPoint.y - 3, 6, 6), new Color(0.85f, 0.29f, 0.12f));
            GUI.Label(new Rect(425, 120, 32, 30), "N ↑", caption);
            GUI.Label(new Rect(30, 567, 440, 30),
                verified ? "Spillway verified · find the red doorway by the bridge" : "Survey outline · no verified route", caption);
            bool close = GUI.Button(new Rect(745, 23, 165, 38), "Close  [M]", buttonStyle);
            GUI.matrix = previous;
            GUI.depth = previousDepth;
            return close;
        }

        static void DrawGrid(Rect map)
        {
            Color line = new Color(Ink.r, Ink.g, Ink.b, 0.22f);
            var label = Style(12, FontStyle.Bold);
            label.alignment = TextAnchor.MiddleCenter;
            float cell = map.width / GridCells;
            for (int i = 0; i <= GridCells; i++)
            {
                Paint(new Rect(map.x + i * cell - 0.5f, map.y, 1f, map.height), line);
                Paint(new Rect(map.x, map.y + i * cell - 0.5f, map.width, 1f), line);
                if (i == GridCells) continue;
                GUI.Label(new Rect(map.x + i * cell, map.y + 1, cell, 14), ((char)('A' + i)).ToString(), label);
                GUI.Label(new Rect(map.x + 1, map.y + i * cell + cell * 0.5f - 7, 14, 14), (i + 1).ToString(), label);
            }
        }

        /// <summary>Splits text into pages that fit <paramref name="budget"/> px of height at <paramref name="width"/>.
        /// Whole paragraphs (blocks between newlines) are kept together when they fit a page on their own; a block
        /// longer than a page is split across pages, filling the current one first.</summary>
        static System.Collections.Generic.List<string> Paginate(string text, GUIStyle style, float width, float budget)
        {
            var pages = new System.Collections.Generic.List<string>();
            var cur = new System.Collections.Generic.List<string>();
            float lineH = Mathf.Max(1f, style.lineHeight), curH = 0f;
            void Flush()
            {
                if (cur.Count == 0) return;
                pages.Add(string.Join("\n", cur));
                cur.Clear(); curH = 0f;
            }
            foreach (string segment in text.Split('\n'))
            {
                if (string.IsNullOrEmpty(segment)) continue; // the blank line between blocks is the gap added below
                var lines = WrapSegment(segment, style, width);
                float blockH = lines.Count * lineH;
                float sep = cur.Count > 0 ? lineH : 0f;
                if (curH + sep + blockH <= budget)
                {
                    if (sep > 0f) cur.Add("");
                    cur.AddRange(lines); curH += sep + blockH;
                }
                else if (blockH <= budget) { Flush(); cur.AddRange(lines); curH = blockH; }
                else
                {
                    int room = Mathf.FloorToInt((budget - curH - sep) / lineH);
                    int i = 0;
                    if (room > 0)
                    {
                        int take = Mathf.Min(room, lines.Count);
                        if (sep > 0f) cur.Add("");
                        for (; i < take; i++) cur.Add(lines[i]);
                    }
                    Flush();
                    int perPage = Mathf.Max(1, Mathf.FloorToInt(budget / lineH));
                    for (; i < lines.Count; i += perPage)
                        pages.Add(string.Join("\n", lines.GetRange(i, Mathf.Min(perPage, lines.Count - i))));
                }
            }
            Flush();
            if (pages.Count == 0) pages.Add("");
            return pages;
        }

        static System.Collections.Generic.List<string> WrapSegment(string segment, GUIStyle style, float width)
        {
            var lines = new System.Collections.Generic.List<string>();
            var line = new System.Text.StringBuilder();
            float lineW = 0f, spaceW = style.CalcSize(new GUIContent(" ")).x;
            foreach (string word in segment.Split(' '))
            {
                if (word.Length == 0) continue;
                float ww = style.CalcSize(new GUIContent(word)).x;
                if (line.Length > 0 && lineW + spaceW + ww > width) { lines.Add(line.ToString()); line.Clear(); lineW = 0f; }
                if (line.Length > 0) { line.Append(' '); lineW += spaceW; }
                line.Append(word); lineW += ww;
            }
            if (line.Length > 0) lines.Add(line.ToString());
            if (lines.Count == 0) lines.Add("");
            return lines;
        }

        /// <summary>Prev / Next paging row under the right-hand column (drawn only when there is more than one page).</summary>
        static void NavButtons(int count, ref int page, string label, GUIStyle button, GUIStyle caption)
        {
            if (count <= 1) return;
            GUI.enabled = page > 0;
            if (GUI.Button(new Rect(500, 362, 90, 30), "< Prev", button)) page--;
            GUI.enabled = page < count - 1;
            if (GUI.Button(new Rect(820, 362, 90, 30), "Next >", button)) page++;
            GUI.enabled = true;
            var ind = new GUIStyle(caption) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(600, 367, 210, 24), label, ind);
        }

        static GUIStyle Style(int size, FontStyle weight)
        {
            var style = new GUIStyle(GUI.skin.label) { font = HandFont, fontSize = size, fontStyle = weight, wordWrap = true };
            style.normal.textColor = Ink;
            style.hover.textColor = Ink;
            style.active.textColor = Ink;
            style.focused.textColor = Ink;
            return style;
        }

        Vector2 MapPoint(Rect map, Vector3 world)
        {
            return new Vector2(Mathf.Lerp(map.xMin, map.xMax, (world.x - corner.x) / span),
                Mathf.Lerp(map.yMax, map.yMin, (world.z - corner.y) / span));
        }

        void Marker(Rect map, Vector3 world, Vector2 labelOffset, string label, bool verified = false)
        {
            Vector2 point = MapPoint(map, world);
            Paint(new Rect(point.x - 2, point.y - 2, 4, 4), Ink);
            Vector2 labelPoint = point + labelOffset;
            var rect = new Rect(labelPoint.x - 9, labelPoint.y - 9, 18, 18);
            Paint(rect, verified ? new Color(0.70f, 0.88f, 0.61f) : Paper);
            var style = Style(13, FontStyle.Bold);
            style.alignment = TextAnchor.MiddleCenter;
            GUI.Label(rect, label, style);
        }

        static void Paint(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public void Dispose()
        {
            if (outline != null) Object.Destroy(outline);
        }
    }
}
