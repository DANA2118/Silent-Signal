#if SILENT_SIGNAL_LEGACY_TOOLS
// Legacy one-time tool. Switched off because IslandSurvivalEpisode relies on fixed island positions.
// To use it again, add SILENT_SIGNAL_LEGACY_TOOLS to Player Settings > Scripting Define Symbols.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.EditorTools
{
    /// <summary>Island polish tools:
    /// 7 = HDRI sky (sun matched to the sky), far clip fix.   8 = procedural water ripples on the Sea.
    /// 9 = plant the radio tower (hide the scanned ground slab, bury the legs).</summary>
    public static class SilentSignalWorldPolish
    {
        const string Root = "Assets/Project";

        // ------------------------------------------------------------ helpers
        static void Dialog(string msg) { EditorUtility.DisplayDialog("Silent Signal", msg, "OK"); }

        static GameObject FindInScenes(string name)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                foreach (GameObject root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name == name) return t.gameObject;
            return null;
        }

        static void MarkAllDirty()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) EditorSceneManager.MarkSceneDirty(SceneManager.GetSceneAt(i));
        }

        // ------------------------------------------------------------ 7: HDRI sky
        [MenuItem("Silent Signal/Island/7 - Apply HDRI Sky", false, 107)]
        static void ApplySky()
        {
            ChapterAtmosphere atm = Object.FindAnyObjectByType<ChapterAtmosphere>();
            if (atm == null) { Dialog("Open Chapter 1 (all layers) first."); return; }

            Texture2D hdr = null;
            string fallback = null;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture", new[] { Root + "/Art/Textures" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext != ".hdr" && ext != ".exr") continue;
                if (fallback == null) fallback = p;
                if (Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains("dawn")) { fallback = p; break; }
            }
            if (fallback != null) hdr = AssetDatabase.LoadAssetAtPath<Texture2D>(fallback);
            if (hdr == null) { Dialog("No .hdr file found in Assets/Project/Art/Textures."); return; }

            // --- analyse the HDRI: sun direction + horizon colour
            const int W = 512, H = 256;
            RenderTexture rt = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            Graphics.Blit(hdr, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(W, H, TextureFormat.RGBAHalf, false, true);
            read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            read.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color[] px = read.GetPixels();
            Object.DestroyImmediate(read);

            // brightest spot in the upper half = sun
            float bestL = -1f; int bx = W / 2, by = H * 3 / 4; Color sunPx = Color.white;
            for (int y = H / 2; y < H - 2; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    float l = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            Color c = px[(y + dy) * W + (x + dx)];
                            l += c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                        }
                    if (l > bestL) { bestL = l; bx = x; by = y; sunPx = px[y * W + x]; }
                }
            float u = (bx + 0.5f) / W, v = (by + 0.5f) / H;
            float lon = (0.5f - u) * 2f * Mathf.PI;
            float lat = (1f - v) * Mathf.PI;          // acos(y)
            float sy = Mathf.Cos(lat), sr = Mathf.Sin(lat);
            float sx = sr * Mathf.Cos(lon), sz = sr * Mathf.Sin(lon);
            float elevation = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(sy, -1f, 1f)) * Mathf.Rad2Deg, 3f, 80f);

            // horizon colour (rows around the middle), with bright values clamped so the sun does not wash it out
            Color sum = Color.black; int cnt = 0;
            for (int y = H / 2 - 12; y < H / 2 + 6; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c = px[y * W + x];
                    sum += new Color(Mathf.Min(c.r, 1.2f), Mathf.Min(c.g, 1.2f), Mathf.Min(c.b, 1.2f), 1f);
                    cnt++;
                }
            Color horizon = (sum / cnt) * 0.9f;
            horizon.a = 1f;
            Color fog = horizon.gamma;
            fog.a = 1f;

            // sun colour: keep the hue, normalise the brightness
            float mx = Mathf.Max(sunPx.r, Mathf.Max(sunPx.g, sunPx.b));
            Color sunCol = mx > 0.001f ? new Color(sunPx.r / mx, sunPx.g / mx, sunPx.b / mx, 1f) : new Color(1f, 0.8f, 0.6f);
            sunCol = Color.Lerp(sunCol, new Color(1f, 0.78f, 0.55f), 0.35f);

            // rotate the sky so the sun in the picture sits where our Sun light comes from
            float lightYaw = atm.sunEuler.y * Mathf.Deg2Rad;
            float tx = -Mathf.Sin(lightYaw), tz = -Mathf.Cos(lightYaw);     // direction towards the sun
            float rot = (Mathf.Atan2(sz, sx) - Mathf.Atan2(tz, tx)) * Mathf.Rad2Deg;
            rot = Mathf.Repeat(rot, 360f);

            // --- skybox material
            string mp = Root + "/Art/Materials/Sky_HDRI.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null)
            {
                m = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(m, mp);
            }
            m.SetTexture("_MainTex", hdr);
            m.SetFloat("_Mapping", 1f);
            m.SetFloat("_ImageType", 0f);
            m.SetFloat("_MirrorOnBack", 0f);
            m.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            m.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            m.SetFloat("_Exposure", 1f);
            m.SetFloat("_Rotation", rot);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            RenderSettings.skybox = m;
            atm.sunEuler = new Vector3(elevation, atm.sunEuler.y, 0f);
            atm.sunColor = sunCol;
            atm.fogColor = fog;
            atm.fogDensity = 0.0035f;
            atm.solidSky = false;
            atm.skyAmbient = true;
            atm.skyAmbientIntensity = 1f;
            atm.Apply();
            DynamicGI.UpdateEnvironment();
            EditorUtility.SetDirty(atm);

            // --- far clip: the old 800 m cut the sea off before the horizon (the dark band)
            string pp = Root + "/Prefabs/Shared/Player.prefab";
            if (File.Exists(pp))
            {
                GameObject c = PrefabUtility.LoadPrefabContents(pp);
                try
                {
                    Camera cam = c.GetComponentInChildren<Camera>();
                    if (cam != null) { cam.farClipPlane = 3500f; PrefabUtility.SaveAsPrefabAsset(c, pp); }
                }
                finally { PrefabUtility.UnloadPrefabContents(c); }
            }

            MarkAllDirty();
            Debug.Log("[SilentSignal] HDRI sky applied (" + Path.GetFileName(fallback) + "). Sun in picture: elevation " + elevation.ToString("0.0") +
                " deg. Sky rotation " + rot.ToString("0") + ". Fog colour taken from the horizon. Far clip 3500. " +
                "If the sun disc and the shadows disagree, change Rotation on Assets/Project/Art/Materials/Sky_HDRI.");
        }

        // ------------------------------------------------------------ 8: water
        static Texture2D MakeWaterNormal(string path, int n)
        {
            var rng = new System.Random(7);
            const int waves = 18;
            int[] kx = new int[waves], ky = new int[waves];
            float[] amp = new float[waves], ph = new float[waves];
            for (int i = 0; i < waves; i++)
            {
                kx[i] = rng.Next(-14, 15);
                ky[i] = rng.Next(-14, 15);
                if (kx[i] == 0 && ky[i] == 0) kx[i] = 3;
                float len = Mathf.Sqrt(kx[i] * kx[i] + ky[i] * ky[i]);
                amp[i] = 1f / Mathf.Pow(len, 1.1f);
                ph[i] = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            }

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            var cols = new Color32[n * n];
            const float strength = 0.035f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float dx = 0f, dy = 0f;
                    for (int i = 0; i < waves; i++)
                    {
                        float c = Mathf.Cos(2f * Mathf.PI * (kx[i] * u + ky[i] * v) + ph[i]);
                        dx += amp[i] * 2f * Mathf.PI * kx[i] * c;
                        dy += amp[i] * 2f * Mathf.PI * ky[i] * c;
                    }
                    Vector3 nrm = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    cols[y * n + x] = new Color32((byte)((nrm.x * 0.5f + 0.5f) * 255f), (byte)((nrm.y * 0.5f + 0.5f) * 255f),
                        (byte)((nrm.z * 0.5f + 0.5f) * 255f), 255);
                }
            tex.SetPixels32(cols);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.NormalMap;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 8;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        [MenuItem("Silent Signal/Island/8 - Generate Water Ripples And Apply To Sea", false, 108)]
        public static void ApplyWater()
        {
            GameObject sea = FindInScenes("Sea");
            if (sea == null) { Dialog("No 'Sea' object found. Open Chapter 1 (all layers) first."); return; }
            Renderer r = sea.GetComponent<Renderer>();
            if (r == null) { Dialog("'Sea' has no Renderer."); return; }

            string path = Root + "/Art/Textures/T_WaterNormal.png";
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (normal == null) normal = MakeWaterNormal(path, 512);

            Material m = r.sharedMaterial;
            m.SetColor("_BaseColor", new Color(0.03f, 0.12f, 0.16f));
            m.SetFloat("_Smoothness", 0.9f);
            m.SetFloat("_Metallic", 0f);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1.3f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTextureScale("_BaseMap", new Vector2(220f, 220f));
            m.SetTextureScale("_BumpMap", new Vector2(220f, 220f));
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            if (sea.GetComponent<WaterScroll>() == null) sea.AddComponent<WaterScroll>();
            MarkAllDirty();
            Debug.Log("[SilentSignal] Water ripples applied to Sea (texture generated at " + path + "). Press Play to see the motion.");
        }

        // ------------------------------------------------------------ 9: plant the tower
        static bool MeasureEnabled(GameObject go, out Bounds b)
        {
            b = new Bounds();
            bool first = true;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return !first;
        }

        [MenuItem("Silent Signal/Island/9 - Plant Tower (hide slab, bury legs)", false, 109)]
        static void PlantTower()
        {
            GameObject tower = FindInScenes("Tower");
            GameObject island = FindInScenes("Island");
            if (tower == null || island == null) { Dialog("Need 'Tower' and 'Island' in the open scenes (Chapter 1, all layers)."); return; }

            Undo.RegisterFullObjectHierarchyUndo(tower, "Plant tower");

            // 1) hide the flat scanned ground slab, if it is a separate mesh
            Bounds all;
            MeasureEnabled(tower, out all);
            float footprint = Mathf.Max(all.size.x, all.size.z);
            int hidden = 0;
            foreach (Renderer r in tower.GetComponentsInChildren<Renderer>())
            {
                Vector3 s = r.bounds.size;
                float wide = Mathf.Max(s.x, s.z);
                if (s.y < 0.15f * wide && wide > 0.5f * footprint)
                {
                    r.enabled = false;
                    Collider col = r.GetComponent<Collider>();
                    if (col != null) col.enabled = false;
                    hidden++;
                    Debug.Log("[SilentSignal] Hid slab mesh: " + r.name);
                }
            }

            // 2) bury the legs: lowest ground under the footprint
            Bounds tb;
            if (!MeasureEnabled(tower, out tb)) { Dialog("Nothing left to show on the tower."); return; }
            Physics.SyncTransforms();
            float top = all.max.y + 400f;
            float minGround = float.PositiveInfinity;
            const int n = 6;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float x = Mathf.Lerp(tb.min.x, tb.max.x, i / (n - 1f));
                    float z = Mathf.Lerp(tb.min.z, tb.max.z, j / (n - 1f));
                    foreach (RaycastHit h in Physics.RaycastAll(new Vector3(x, top, z), Vector3.down, 2000f))
                        if (h.collider.transform.IsChildOf(island.transform) && h.point.y < top)
                        {
                            // topmost island surface at this spot
                            float best = float.NegativeInfinity;
                            foreach (RaycastHit h2 in Physics.RaycastAll(new Vector3(x, top, z), Vector3.down, 2000f))
                                if (h2.collider.transform.IsChildOf(island.transform) && h2.point.y > best) best = h2.point.y;
                            minGround = Mathf.Min(minGround, best);
                            break;
                        }
                }
            if (float.IsPositiveInfinity(minGround)) { Dialog("No island ground found under the tower. Is the tower over the island?"); return; }

            float bury = hidden > 0 ? 0.25f : 1.2f;
            tower.transform.position += Vector3.up * ((minGround - bury) - tb.min.y);
            Physics.SyncTransforms();
            MarkAllDirty();
            Debug.Log("[SilentSignal] Tower planted. Slab meshes hidden: " + hidden + ". Ground (lowest under legs): " + minGround.ToString("0.0") +
                (hidden == 0 ? ". No separate slab mesh found: tower sunk 1.2 m instead. If the slab still shows, lower Tower Position Y by hand." : "."));
        }
    }
}

#endif
