using SilentSignal.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal
{
    /// <summary>Displays the textured paper model and its ink at a readable size in front of the camera.</summary>
    internal sealed class ReadingPaper : MonoBehaviour
    {
        Camera view;
        Font font;
        Material paperMaterial, inkMaterial;
        Vector2 paperSize;

        internal static ReadingPaper Create(Camera camera, string title, string body)
        {
            GameObject prefab = StoryKit.Art.readingPaper;
            Shader shader = Resources.Load<Shader>("ReadingPaper");
            if (camera == null || prefab == null || shader == null) return null;

            var root = new GameObject("Reading paper");
            var reader = root.AddComponent<ReadingPaper>();
            reader.view = camera;
            reader.font = IslandSurveyNotebook.HandFont;
            reader.paperMaterial = new Material(shader) { name = "Reading paper surface" };
            reader.inkMaterial = new Material(shader) { name = "Reading paper ink", renderQueue = 4001 };
            reader.inkMaterial.SetFloat("_Ink", 1f);

            GameObject sheet = Instantiate(prefab, root.transform, false);
            // The imported sheet lies flat. Tip its front toward the player.
            sheet.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f) * prefab.transform.localRotation;
            var surface = sheet.GetComponentInChildren<MeshRenderer>();
            if (surface == null || surface.sharedMaterial == null || surface.sharedMaterial.mainTexture == null)
            {
                Destroy(root);
                return null;
            }
            Material source = surface.sharedMaterial;
            reader.paperMaterial.mainTexture = source.mainTexture;
            reader.paperMaterial.mainTextureScale = source.mainTextureScale;
            reader.paperMaterial.mainTextureOffset = source.mainTextureOffset;
            surface.sharedMaterial = reader.paperMaterial;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;

            Bounds bounds = surface.bounds;
            sheet.transform.localPosition -= bounds.center;
            reader.paperSize = new Vector2(bounds.size.x, bounds.size.y);
            var ink = new GameObject("Handwritten ink").transform;
            ink.SetParent(root.transform, false);
            ink.localPosition = Vector3.back * (bounds.extents.z + 0.001f);
            PaperInk.WriteReadingPage(ink, bounds.size.x, bounds.size.y, title, body, reader.inkMaterial);
            reader.UpdateGlyphAtlas(reader.font);
            Font.textureRebuilt += reader.UpdateGlyphAtlas;

            root.transform.SetParent(camera.transform, false);
            reader.LateUpdate();
            return reader;
        }

        /// <summary>Gives a flat box sheet in the world the same textured paper model as the reading view, so what he
        /// holds and what he reads are one object. The box keeps its mesh (for sizing and ink) but is no longer drawn.</summary>
        internal static void Dress(GameObject page)
        {
            GameObject prefab = StoryKit.Art.readingPaper;
            var box = page.GetComponent<MeshRenderer>();
            var mesh = page.GetComponent<MeshFilter>();
            if (prefab == null || box == null || mesh == null || page.transform.Find("Paper model") != null) return;

            var wrap = new GameObject("Paper").transform;
            GameObject sheet = Instantiate(prefab, wrap, false);
            sheet.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f) * prefab.transform.localRotation;
            var surface = sheet.GetComponentInChildren<MeshRenderer>();
            if (surface == null) { Destroy(wrap.gameObject); return; }
            foreach (Collider c in sheet.GetComponentsInChildren<Collider>()) Destroy(c);
            Bounds b = surface.bounds;
            sheet.transform.position -= b.center;
            if (surface.sharedMaterial != null && surface.sharedMaterial.renderQueue >= 2500)
                surface.material.renderQueue = 2450;   // the ink is drawn after this

            // A page is a thin box: its front is +Z (upright sheet) or +Y (lying sheet).
            Vector3 size = Vector3.Scale(mesh.sharedMesh.bounds.size, page.transform.lossyScale);
            bool lying = size.y < size.z;
            Vector3 front = lying ? Vector3.up : Vector3.forward, top = lying ? Vector3.back : Vector3.up;

            var holder = new GameObject("Paper model").transform;
            holder.SetParent(page.transform, false);
            Vector3 s = page.transform.lossyScale;
            holder.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);   // undo the box's squashed scale
            wrap.SetParent(holder, false);
            wrap.localRotation = Quaternion.LookRotation(-front, top);
            wrap.localScale = new Vector3(size.x / b.size.x, (lying ? size.z : size.y) / b.size.y,
                Mathf.Min(1f, 0.004f / Mathf.Max(b.size.z, 0.0001f)));
            Destroy(box);
        }

        void LateUpdate()
        {
            if (view == null) return;
            float depth = view.nearClipPlane + 0.32f;
            float height = 2f * depth * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float scale = Mathf.Min(height * 0.76f / paperSize.y, height * view.aspect * 0.84f / paperSize.x);
            transform.localPosition = new Vector3(0f, height * 0.03f, depth);
            transform.localScale = Vector3.one * scale;
        }

        void UpdateGlyphAtlas(Font updated)
        {
            if (updated == font) inkMaterial.mainTexture = font.material.mainTexture;
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= UpdateGlyphAtlas;
            if (paperMaterial != null) Destroy(paperMaterial);
            if (inkMaterial != null) Destroy(inkMaterial);
        }
    }
}
