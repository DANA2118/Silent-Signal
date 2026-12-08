using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>A coastguard rigid-inflatable rescue boat built from code (the project has no suitable vessel):
    /// a lofted deep-V hull, orange buoyancy tubes round the gunwale, a centre console with windscreen, seats and
    /// an aluminium light arch over the stern for the searchlight. About 8.5 m long; +Z is the bow, y = 0 the waterline.</summary>
    public static class RescueBoat
    {
        const float Length = 8.5f, Width = 2.9f;

        public static void Build(Transform root)
        {
            Material hull = StoryKit.Colour(new Color(0.22f, 0.24f, 0.27f), 0.55f, 0.1f);
            Material deck = StoryKit.Colour(new Color(0.32f, 0.33f, 0.33f), 0.15f);
            Material tube = StoryKit.Colour(new Color(0.85f, 0.3f, 0.06f), 0.35f);
            Material alu = StoryKit.Colour(new Color(0.75f, 0.76f, 0.78f), 0.7f, 0.9f);
            Material dark = StoryKit.Colour(new Color(0.05f, 0.05f, 0.055f), 0.3f);

            var go = new GameObject("Hull");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = HullMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = hull;

            // Deck, just above the waterline.
            StoryKit.Slab("Deck", root, root.TransformPoint(new Vector3(0f, 0.32f, -0.6f)), root.rotation, new Vector3(Width * 0.72f, 0.04f, Length * 0.7f), deck, 1f, false);

            // Buoyancy tube: along one side, round the bow, back down the other.
            var pts = new List<Vector3>();
            for (int i = 0; i <= 40; i++)
            {
                float a = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / 40f);
                // stern-port .. bow .. stern-starboard on a stretched ellipse; the bow sweeps up
                float side = Mathf.Sin(a);
                float zz = -Length * 0.5f + 0.1f + (Length - 0.6f) * Mathf.Pow(Mathf.Cos(a * 0.98f), 0.35f);
                float x = side * HalfWidth(zz / Length + 0.5f) * 0.98f;
                float y = 0.55f + Mathf.Pow(Mathf.Max(0f, zz / (Length * 0.5f)), 3f) * 0.35f;
                pts.Add(root.TransformPoint(new Vector3(x, y, zz)));
            }
            StoryProps.Tube("Buoyancy tube", root, pts, 0.24f, tube);
            // End cones at the stern.
            foreach (int s in new[] { -1, 1 })
                StoryKit.Shape(PrimitiveType.Sphere, "Tube cone", root, root.TransformPoint(new Vector3(s * HalfWidth(0f) * 0.98f, 0.55f, -Length * 0.5f + 0.05f)),
                    root.rotation, new Vector3(0.46f, 0.46f, 0.6f), tube);

            // Console with a dark windscreen and the helm seat behind it.
            StoryKit.Slab("Console", root, root.TransformPoint(new Vector3(0f, 0.85f, 0.4f)), root.rotation, new Vector3(1.05f, 1.05f, 0.85f), deck, 1f, false);
            StoryKit.Slab("Windscreen", root, root.TransformPoint(new Vector3(0f, 1.6f, 0.75f)), root.rotation * Quaternion.Euler(-28f, 0f, 0f),
                new Vector3(1.0f, 0.55f, 0.03f), StoryKit.Glass(new Color(0.1f, 0.13f, 0.15f, 0.65f)), 1f, false);
            StoryKit.Slab("Helm seat", root, root.TransformPoint(new Vector3(0f, 0.75f, -0.75f)), root.rotation, new Vector3(0.95f, 0.5f, 0.6f), dark, 1f, false);
            StoryKit.Slab("Seat back", root, root.TransformPoint(new Vector3(0f, 1.2f, -1.02f)), root.rotation, new Vector3(0.95f, 0.5f, 0.1f), dark, 1f, false);

            // Light arch over the stern: two legs and a cross bar.
            foreach (int s in new[] { -1, 1 })
                StoryKit.Shape(PrimitiveType.Cylinder, "Arch leg", root, root.TransformPoint(new Vector3(s * 0.95f, 1.75f, -1.6f)),
                    root.rotation * Quaternion.Euler(0f, 0f, s * 8f), new Vector3(0.07f, 1.25f, 0.07f), alu);
            StoryKit.Shape(PrimitiveType.Cylinder, "Arch bar", root, root.TransformPoint(new Vector3(0f, 2.95f, -1.6f)),
                root.rotation * Quaternion.Euler(0f, 0f, 90f), new Vector3(0.08f, 0.82f, 0.08f), alu);
            StoryKit.Shape(PrimitiveType.Cylinder, "Radar dome", root, root.TransformPoint(new Vector3(0.55f, 3.08f, -1.6f)),
                root.rotation, new Vector3(0.45f, 0.08f, 0.45f), StoryKit.Colour(new Color(0.9f, 0.9f, 0.88f), 0.5f));
            StoryKit.Shape(PrimitiveType.Cylinder, "Whip antenna", root, root.TransformPoint(new Vector3(-0.7f, 3.9f, -1.6f)),
                root.rotation, new Vector3(0.02f, 0.95f, 0.02f), dark);

            // Twin outboards on the transom.
            foreach (int s in new[] { -1, 1 })
            {
                StoryKit.Slab("Outboard", root, root.TransformPoint(new Vector3(s * 0.5f, 0.6f, -Length * 0.5f - 0.3f)), root.rotation,
                    new Vector3(0.42f, 0.75f, 0.55f), StoryKit.Colour(new Color(0.08f, 0.08f, 0.09f), 0.55f), 1f, false);
                StoryKit.Slab("Leg", root, root.TransformPoint(new Vector3(s * 0.5f, -0.2f, -Length * 0.5f - 0.3f)), root.rotation,
                    new Vector3(0.12f, 0.9f, 0.2f), dark, 1f, false);
            }
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>Half beam along the boat (t = 0 stern, 1 bow): full aft, narrowing to a point at the bow.</summary>
        static float HalfWidth(float t)
        {
            t = Mathf.Clamp01(t);
            float bow = t < 0.55f ? 1f : Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((t - 0.55f) / 0.45f, 2f)));
            return Width * 0.5f * Mathf.Max(bow, 0.04f);
        }

        /// <summary>Lofted deep-V hull, open at the top (the deck and tubes close it).</summary>
        static Mesh HullMesh()
        {
            const int stations = 24;
            // cross-section, starboard half, from keel up to the gunwale (x, y), y relative to waterline
            Vector2[] section = { new Vector2(0f, -0.55f), new Vector2(0.45f, -0.35f), new Vector2(0.9f, -0.12f), new Vector2(1.02f, 0.05f), new Vector2(1f, 0.45f) };
            var v = new List<Vector3>();
            var tris = new List<int>();
            int ring = section.Length * 2 - 1;
            for (int i = 0; i <= stations; i++)
            {
                float t = i / (float)stations;
                float z = -Length * 0.5f + t * Length;
                float w = HalfWidth(t) / (Width * 0.5f);
                float rise = Mathf.Pow(Mathf.Max(0f, (t - 0.6f) / 0.4f), 2f) * 0.5f; // keel sweeps up at the bow
                for (int k = section.Length - 1; k >= 1; k--) v.Add(new Vector3(-section[k].x * w * Width * 0.5f, Mathf.Max(section[k].y + rise * (1f - section[k].y), section[k].y), z));
                for (int k = 0; k < section.Length; k++) v.Add(new Vector3(section[k].x * w * Width * 0.5f, Mathf.Max(section[k].y + rise * (1f - section[k].y), section[k].y), z));
                if (i == 0) continue;
                int a = (i - 1) * ring, b = i * ring;
                for (int k = 0; k < ring - 1; k++)
                {
                    tris.Add(a + k); tris.Add(b + k); tris.Add(a + k + 1);
                    tris.Add(a + k + 1); tris.Add(b + k); tris.Add(b + k + 1);
                }
            }
            // transom
            int c = v.Count;
            v.Add(new Vector3(0f, 0.45f, -Length * 0.5f));
            for (int k = 0; k < ring - 1; k++) { tris.Add(c); tris.Add(k + 1); tris.Add(k); }
            var m = new Mesh { name = "RIB hull" };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A faint additive cone along the spot light's forward axis, so the beam reads in the dusk air.</summary>
        public static GameObject Beam(Transform light)
        {
            const int sides = 16;
            const float len = 90f, r0 = 0.15f, r1 = 7f;
            var v = new List<Vector3>(); var col = new List<Color>(); var tris = new List<int>();
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v.Add(d * r0); col.Add(new Color(1f, 0.96f, 0.86f, 0.22f));
                v.Add(d * r1 + Vector3.forward * len); col.Add(new Color(1f, 0.96f, 0.86f, 0f));
            }
            for (int s = 0; s < sides; s++)
            {
                int i = s * 2;
                tris.AddRange(new[] { i, i + 1, i + 2, i + 2, i + 1, i + 3 });
                tris.AddRange(new[] { i, i + 2, i + 1, i + 2, i + 3, i + 1 }); // both faces
            }
            var m = new Mesh { name = "Searchlight beam" };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(tris, 0); m.RecalculateBounds();
            var go = new GameObject("Beam");
            go.transform.SetParent(light, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Beam" };
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.renderQueue = 3100;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
