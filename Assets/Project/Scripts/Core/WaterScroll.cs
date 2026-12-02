using UnityEngine;

namespace SilentSignal
{
    /// <summary>Slowly scrolls the sea's ripple texture so the water looks alive. Put on the Sea plane.</summary>
    public class WaterScroll : MonoBehaviour
    {
        public Vector2 speed = new Vector2(0.006f, 0.0035f);

        Material mat;
        Vector2 offset;

        void Start()
        {
            Renderer r = GetComponent<Renderer>();
            if (r != null) mat = r.material; // instance: does not dirty the asset
        }

        void Update()
        {
            if (mat == null) return;
            offset += speed * Time.deltaTime;
            offset.x %= 1f;
            offset.y %= 1f;
            mat.SetTextureOffset("_BaseMap", offset);
            mat.SetTextureOffset("_BumpMap", offset);
        }
    }
}
