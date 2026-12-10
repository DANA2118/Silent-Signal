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
