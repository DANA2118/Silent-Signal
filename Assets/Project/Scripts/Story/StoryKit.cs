using System.Collections.Generic;
using SilentSignal.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.Story
{
    /// <summary>Shared helpers for the runtime-built story sections and island dressing: ground sampling on the
    /// island scan, spawning kit models, simple materials and thoughts.</summary>
    public static class StoryKit
    {
        static readonly Dictionary<string, Material> colourMats = new Dictionary<string, Material>();
        static readonly RaycastHit[] hits = new RaycastHit[32];
        static Transform island;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { colourMats.Clear(); island = null; }

        public static StoryArt Art => StoryArt.Load();

        public static Transform Island
        {
            get
            {
                if (island == null) island = GameObject.Find("Island")?.transform;
                return island;
            }
        }

        public static float SeaLevel => IslandAmbience.Active != null ? IslandAmbience.Active.SeaLevel : 227.4f;

        /// <summary>Highest island (or shoreline skirt) surface under x,z. Ignores triggers, players and props.</summary>
        public static bool Ground(float x, float z, out RaycastHit best, float top = 600f)
        {
            best = default;
            bool found = false;
            int n = Physics.RaycastNonAlloc(new Vector3(x, top, z), Vector3.down, hits, top + 50f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hits[i];
                if (!IsTerrain(h.collider)) continue;
                if (found && h.point.y <= best.point.y) continue;
                best = h;
                found = true;
            }
            return found;
        }

        public static bool Ground(Vector3 p, out RaycastHit hit) => Ground(p.x, p.z, out hit);

        public static float Height(float x, float z, float fallback = 0f) => Ground(x, z, out RaycastHit h) ? h.point.y : fallback;

        public static bool IsTerrain(Collider c)
        {
            if (c == null || c.attachedRigidbody != null || c is CharacterController) return false;
            Transform t = c.transform;
            if (Island != null && t.IsChildOf(Island)) return true;
            return t.name == "Shoreline" || (t.parent != null && t.parent.name == "Shoreline");
        }

        /// <summary>Instantiates a kit model (by id) with its own colliders removed unless keepColliders.</summary>
        public static GameObject Spawn(string id, Transform parent, Vector3 position, Quaternion rotation, float scale = 1f,
            bool keepColliders = false)
        {
            GameObject prefab = Art.Get(id);
            if (prefab == null) return null;
            GameObject go = Object.Instantiate(prefab, position, rotation, parent);
            go.name = id;
            go.transform.localScale = prefab.transform.localScale * scale;
            if (!keepColliders)
                foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            return go;
        }

        /// <summary>Like Spawn, but keeps only one of a pack's variants (rock sets, plant packs: one per root child).</summary>
        public static GameObject SpawnVariant(string id, int variant, Transform parent, Vector3 position, Quaternion rotation,
            float scale = 1f)
        {
            GameObject go = Spawn(id, parent, position, rotation, scale);
            if (go == null) return null;
            int n = go.transform.childCount;
            if (n > 1)
            {
                int keep = ((variant % n) + n) % n;
                for (int i = n - 1; i >= 0; i--)
                {
                    if (i == keep) continue;
                    GameObject child = go.transform.GetChild(i).gameObject;
                    child.SetActive(false);
                    Object.Destroy(child);
                }
            }
            return go;
        }

        public static int VariantCount(string id)
        {
            GameObject prefab = Art.Get(id);
            return prefab != null ? Mathf.Max(1, prefab.transform.childCount) : 0;
        }

        /// <summary>A downloaded prop standing on a ground point: kept in its own import rotation (or flat), turned by
        /// yaw, sized by its largest side and centred on the point. foot: where it touches the ground, from the centre of
        /// its bounds, in heights (a leaning palm's trunk is off-centre). Null if the model isn't linked.</summary>
        public static GameObject Model(string id, Transform parent, Vector3 ground, float yaw, float size,
            bool upright = true, Vector2 foot = default)
        {
            GameObject prefab = Art.Get(id);
            if (prefab == null) return null;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            GameObject go = Spawn(id, parent, ground, upright ? turn * prefab.transform.rotation : turn);
            FitLargest(go, size);
            if (Bounds(go, out UnityEngine.Bounds b))
            {
                Vector3 off = turn * new Vector3(foot.x, 0f, foot.y) * b.size.y;
                go.transform.position += Flat(ground - off - b.center);
                SitOn(go, ground.y, 0.02f);
            }
            return go;
        }

        /// <summary>Scales go uniformly so its largest dimension is size metres.</summary>
        public static void FitLargest(GameObject go, float size)
        {
            if (!Bounds(go, out Bounds b)) return;
            float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (largest > 1e-4f) go.transform.localScale *= size / largest;
        }

        /// <summary>Moves go so the bottom of its bounds sits at y (minus sink).</summary>
        public static void SitOn(GameObject go, float y, float sink = 0f)
        {
            if (!Bounds(go, out Bounds b)) return;
            go.transform.position += Vector3.up * (y - sink - b.min.y);
        }

        public static bool Bounds(GameObject go, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any;
        }

        /// <summary>A plain URP Lit material, shared per colour.</summary>
        public static Material Colour(Color c, float smoothness = 0.2f, float metallic = 0f)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + smoothness.ToString("0.00") + metallic.ToString("0.00");
            if (colourMats.TryGetValue(key, out Material m) && m != null) return m;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(lit) { name = "Story " + key, enableInstancing = true };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            colourMats[key] = m;
            return m;
        }

        /// <summary>Transparent, glossy URP Lit (plastic sleeves, glass).</summary>
        public static Material Glass(Color c)
        {
            string key = "glass" + ColorUtility.ToHtmlStringRGBA(c);
            if (colourMats.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Story glass" };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0.92f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", c);
            colourMats[key] = m;
            return m;
        }

        public static Material Emissive(Color baseColour, Color emission)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Story lamp" };
            m.SetColor("_BaseColor", baseColour);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        /// <summary>A primitive shape with a material; collider kept only when solid.</summary>
        public static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Quaternion rotation,
            Vector3 size, Material material, bool solid = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!solid) Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Box with world-scaled UVs so tiled textures (concrete, iron) keep a real-world size.</summary>
        public static GameObject Slab(string name, Transform parent, Vector3 centre, Quaternion rotation, Vector3 size,
            Material material, float tile = 2f, bool solid = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, tile);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (solid) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        static Mesh BoxMesh(Vector3 s, float tile)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            Vector3 h = s * 0.5f;
            void Face(Vector3 normal, Vector3 u, Vector3 w, float du, float dw)
            {
                int i = v.Count;
                Vector3 c = Vector3.Scale(normal, h);
                Vector3 hu = u * (Mathf.Abs(Vector3.Dot(u, h))), hw = w * (Mathf.Abs(Vector3.Dot(w, h)));
                v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(du / tile, 0)); uv.Add(new Vector2(du / tile, dw / tile)); uv.Add(new Vector2(0, dw / tile));
                tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
            Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
            Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);
            Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
            Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
            var mesh = new Mesh { name = "Slab" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void Think(string text, float minSeconds = 3f)
        {
            GameEvents.Subtitle(text, Mathf.Clamp(text.Length * 0.065f, minSeconds, 7f));
        }

        public static Transform Player => ChapterPlayerLookup.Find()?.RootTransform;

        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }

    /// <summary>A generic E-interaction: prompt and action supplied by the story script that built the prop.</summary>
    public class StoryInteract : MonoBehaviour, IInteractable
    {
        public System.Func<string> prompt;
        public System.Action action;

        public string Prompt => prompt != null ? prompt() : "";

        public void Interact()
        {
            if (string.IsNullOrEmpty(Prompt)) return;
            action?.Invoke();
        }

        public static StoryInteract Add(GameObject go, System.Func<string> prompt, System.Action action, Vector3? boxSize = null)
        {
            if (boxSize.HasValue)
            {
                var box = go.AddComponent<BoxCollider>();
                box.size = boxSize.Value;
            }
            var si = go.AddComponent<StoryInteract>();
            si.prompt = prompt;
            si.action = action;
            return si;
        }
    }
}
