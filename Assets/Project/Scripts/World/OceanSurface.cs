using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.World
{
    /// <summary>The open ocean: a camera-following mesh that reaches the horizon (fine near the player, coarse
    /// far away), shaded by SilentSignal/Island Ocean. HeightAt() gives the same wave height on the CPU, so
    /// floating objects ride the visible swell. The old Sea plane stays in the scene for SeaBoundary.</summary>
    public class OceanSurface : MonoBehaviour
    {
        public static OceanSurface Instance { get; private set; }

        IslandAmbienceSettings s;
        ShoreMap shore;
        Material material;
        Mesh mesh;
        Texture2D normals;
        float seaLevel;
        float waveTime;
        float gridStep;
        Vector3 cameraPos;

        static readonly int[] WaveIds =
        {
            Shader.PropertyToID("_WaveA"), Shader.PropertyToID("_WaveB"),
            Shader.PropertyToID("_WaveC"), Shader.PropertyToID("_WaveD")
        };

        public float WaveTime => waveTime;

        void Start()
        {
            Instance = this;
            IslandAmbience a = IslandAmbience.Active;
            s = a.Settings;
            shore = a.Shore;
            seaLevel = a.SeaLevel;

            Shader shader = s.Find(s.oceanShader, "SilentSignal/Island Ocean");
            if (shader == null) { Debug.LogWarning("[IslandAmbience] Island Ocean shader missing."); enabled = false; return; }

            mesh = BuildMesh(s.oceanResolution, s.oceanRadius, out gridStep);
            normals = BuildDetailNormals(256, 1234);
            material = new Material(shader) { name = "Island Ocean (runtime)", hideFlags = HideFlags.DontSave };
            material.SetTexture("_NormalTex", normals);
            material.SetTexture("_ShoreTex", shore.Texture);
            material.SetVector("_ShoreRect", shore.Rect);

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            transform.position = new Vector3(0f, seaLevel, 0f);
        }

        void LateUpdate()
        {
            waveTime += Time.deltaTime * s.waveSpeed;
            Camera cam = IslandAmbience.ViewCamera();
            if (cam != null)
            {
                cameraPos = cam.transform.position;
                // Snap to the finest grid step so the vertices do not swim across the waves.
                float x = Mathf.Round(cameraPos.x / gridStep) * gridStep;
                float z = Mathf.Round(cameraPos.z / gridStep) * gridStep;
                transform.position = new Vector3(x, seaLevel, z);
            }

            material.SetFloat("_WaveTime", waveTime);
            for (int i = 0; i < WaveIds.Length; i++)
                material.SetVector(WaveIds[i], i < s.waves.Length ? s.waves[i] : new Vector4(1, 0, 0, 10));
            material.SetColor("_ShallowColor", s.shallowColor);
            material.SetColor("_DeepColor", s.deepColor);
            material.SetColor("_ScatterColor", s.scatterColor);
            material.SetFloat("_Clarity", s.clarity);
            material.SetFloat("_DepthFade", s.depthFade);
            material.SetFloat("_ShoreFoamDepth", s.shoreFoamDepth);
            material.SetFloat("_CrestFoam", s.crestFoam);
            material.SetFloat("_WaveFadeDistance", 1800f);
        }

        // ------------------------------------------------------------------ waves on the CPU

        float Attenuation(float x, float z)
        {
            float depth = shore.Depth(x, z);
            float dist = Vector2.Distance(new Vector2(x, z), new Vector2(cameraPos.x, cameraPos.z));
            float a = Mathf.Clamp01(depth / 6f) * 0.85f + 0.15f;
            a *= Mathf.Clamp01(1f - dist / 1800f);
            a *= Mathf.Clamp01(depth * 2f + 0.5f);
            return a;
        }

        Vector3 Offset(float x, float z, float atten)
        {
            Vector3 offset = Vector3.zero;
            for (int i = 0; i < Mathf.Min(4, s.waves.Length); i++)
            {
                Vector4 w = s.waves[i];
                float steep = w.z * atten;
                float k = 2f * Mathf.PI / w.w;
                float c = Mathf.Sqrt(9.8f / k);
                Vector2 d = new Vector2(w.x, w.y).normalized;
                float f = k * (d.x * x + d.y * z - c * waveTime);
                float a = steep / k;
                offset += new Vector3(d.x * a * Mathf.Cos(f), a * Mathf.Sin(f), d.y * a * Mathf.Cos(f));
            }
            return offset;
        }

        /// <summary>World height of the water surface at (x, z).</summary>
        public float HeightAt(float x, float z)
        {
            float atten = Attenuation(x, z);
            // Gerstner moves water sideways too: find the rest point that ends up at (x, z).
            float px = x, pz = z;
            Vector3 o = Vector3.zero;
            for (int i = 0; i < 3; i++)
            {
                o = Offset(px, pz, atten);
                px = x - o.x;
                pz = z - o.z;
            }
            return seaLevel + o.y;
        }

        /// <summary>Approximate surface normal at (x, z).</summary>
        public Vector3 NormalAt(float x, float z)
        {
            const float e = 0.6f;
            float hL = HeightAt(x - e, z), hR = HeightAt(x + e, z);
            float hD = HeightAt(x, z - e), hU = HeightAt(x, z + e);
            return new Vector3(hL - hR, 2f * e, hD - hU).normalized;
        }

        // ------------------------------------------------------------------ mesh and textures

        static Mesh BuildMesh(int res, float radius, out float innerStep)
        {
            // Square grid warped so spacing grows exponentially: ~1 m at the player, ~150 m at the horizon.
            const float k = 5f;
            int n = res + 1;
            var verts = new Vector3[n * n];
            float Warp(float u) => Mathf.Sign(u) * radius * (Mathf.Exp(k * Mathf.Abs(u)) - 1f) / (Mathf.Exp(k) - 1f);
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)res * 2f - 1f, v = z / (float)res * 2f - 1f;
                verts[z * n + x] = new Vector3(Warp(u), 0f, Warp(v));
            }
            var tris = new int[res * res * 6];
            int t = 0;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                int i = z * n + x;
                tris[t++] = i; tris[t++] = i + n; tris[t++] = i + 1;
                tris[t++] = i + 1; tris[t++] = i + n; tris[t++] = i + n + 1;
            }
            var mesh = new Mesh { name = "Island Ocean", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(radius * 2f, 40f, radius * 2f));
            innerStep = Warp(2f / res);
            return mesh;
        }

        /// <summary>Tileable ripple normals from many small sine waves with whole-number frequencies.</summary>
        static Texture2D BuildDetailNormals(int size, int seed)
        {
            var rng = new System.Random(seed);
            const int count = 28;
            var kx = new int[count];
            var kz = new int[count];
            var amp = new float[count];
            var phase = new float[count];
            for (int i = 0; i < count; i++)
            {
                do { kx[i] = rng.Next(-11, 12); kz[i] = rng.Next(-11, 12); } while (kx[i] == 0 && kz[i] == 0);
                float len = Mathf.Sqrt(kx[i] * kx[i] + kz[i] * kz[i]);
                amp[i] = 1f / Mathf.Pow(len, 1.4f);
                phase[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
            }
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float dx = 0, dz = 0;
                for (int i = 0; i < count; i++)
                {
                    float f = 2f * Mathf.PI * (kx[i] * u + kz[i] * v) + phase[i];
                    float c = Mathf.Cos(f) * amp[i];
                    dx += c * kx[i];
                    dz += c * kz[i];
                }
                var nrm = new Vector3(-dx * 0.09f, 1f, -dz * 0.09f).normalized;
                px[y * size + x] = new Color32((byte)((nrm.x * 0.5f + 0.5f) * 255), (byte)((nrm.z * 0.5f + 0.5f) * 255), 255, 255);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Ocean Detail Normals", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear,
                anisoLevel = 8, hideFlags = HideFlags.DontSave
            };
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
            if (normals != null) Destroy(normals);
        }
    }
}
