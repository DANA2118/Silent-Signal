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
            "I marked three entrances. Take this survey to the post. " +
            "Find the damage report and pump log to work out which door is safe.";

        static readonly Color Ink = new Color(0.17f, 0.21f, 0.17f);
        static readonly Color Paper = new Color(0.91f, 0.88f, 0.77f);
        static readonly Color Water = new Color(0.70f, 0.77f, 0.75f);
        readonly Texture2D outline;
        readonly Vector2 corner;
        readonly float span;
        readonly Vector3 wreck, tower, post, pump, spillway;
        bool showClues;

        public IslandSurveyNotebook(IslandLimit coast, Vector3 wreck, Vector3 tower, Vector3 post, Vector3 pump, Vector3 spillway)
        {
            this.wreck = wreck;
            this.tower = tower;
            this.post = post;
            this.pump = pump;
            this.spillway = spillway;
            corner = coast != null ? new Vector2(coast.minX, coast.minZ) : new Vector2(-270f, -270f);
            span = coast != null && coast.n > 0 && coast.cell > 0 ? coast.n * coast.cell : 540f;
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

            var heading = Style(32, FontStyle.Bold);
            var body = Style(18, FontStyle.Normal);
            var caption = Style(17, FontStyle.Bold);
            GUI.Label(new Rect(30, 20, 740, 45), "Station Seven · Island Survey", heading);
            GUI.Label(new Rect(30, 67, 650, 30),
                $"{found}/3 clues collected · {(verified ? "Spillway verified" : "Route unverified")}", caption);
            if (GUI.Button(new Rect(500, 111, 180, 32), "Scientist’s note")) showClues = false;
            if (GUI.Button(new Rect(690, 111, 180, 32), "Survey clues")) showClues = true;
            if (showClues)
            {
                GUI.Label(new Rect(500, 157, 410, 34), "DAMAGE REPORT", caption);
                GUI.Label(new Rect(500, 185, 410, 68), hasReport
                    ? "Landslide took out the ridge trail. The Ridge Door is cut off."
                    : "Look for the survey post along the amber stakes west of the wreck.", body);
                GUI.Label(new Rect(500, 255, 410, 34), "PUMP LOG", caption);
                GUI.Label(new Rect(500, 283, 410, 85), hasLog
                    ? "Water flooded the service tunnel behind the Pump Door. It’s impassable."
                    : "The pale blue stakes lead inland from the post to the pump service path.", body);
            }
            else
            {
                GUI.Label(new Rect(500, 157, 410, 234), Note, body);
            }

            GUI.Label(new Rect(500, 398, 412, 55),
                "1 Ridge Door   2 Pump Door   3 Spillway Door\nW Wreck   S Survey post   P Pump log   • You", body);
            if (found == 3 && !verified)
            {
                GUI.Label(new Rect(500, 460, 410, 32), "Which entrance is still usable?", caption);
                if (GUI.Button(new Rect(500, 495, 125, 38), "Ridge Door")) choice = SurveyEntrance.Ridge;
                if (GUI.Button(new Rect(635, 495, 125, 38), "Pump Door")) choice = SurveyEntrance.Pump;
                if (GUI.Button(new Rect(770, 495, 140, 38), "Spillway Door")) choice = SurveyEntrance.Spillway;
            }
            else if (found < 3)
            {
                GUI.Label(new Rect(500, 467, 410, 55), "Find all three clues before choosing a door.", caption);
            }
            GUI.Label(new Rect(500, 546, 410, 62), feedback ?? "", caption);

            var map = new Rect(30, 111, 440, 440);
            if (outline != null) GUI.DrawTexture(map, outline);
            else Paint(map, Water);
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
            bool close = GUI.Button(new Rect(745, 23, 165, 38), "Close  [M]");
            GUI.matrix = previous;
            GUI.depth = previousDepth;
            return close;
        }

        static GUIStyle Style(int size, FontStyle weight)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight, wordWrap = true };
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
