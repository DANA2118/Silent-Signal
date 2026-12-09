using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>The field crate beside the wreck, prised open by hand (Docs/HandSpecs.md row 1): both hands hook
    /// under the lid's near edge, three tugs with the weight going back, the lid gives on the third, then the right
    /// hand reaches into the gap and draws the papers out to his chest. The lid is cut off the crate model at runtime
    /// and carries the GripL / GripR empties.</summary>
    public class FieldCrate : Pickup
    {
        const float LidFrom = 0.885f;      // share of the model's height where the lid's frame starts
        const float Overhang = 1.06f;      // the lid sits a touch proud of the box: the lip the fingers hook under
        const float GripHalf = 0.19f;      // shoulder width
        const float LidLift = 0.08f;
        const float TugsEnd = 0.42f, ReachEnd = 0.62f, DrawEnd = 0.72f;

        Transform hinge, lid, gripL, gripR, papers, paperGrip;
        Vector3 centre, near;              // lid underside centre; out of the face he is working at
        float half;                        // half the crate's width
        bool built;

        void Awake()
        {
            working = Animate;
            collected = () => { if (papers != null) papers.gameObject.SetActive(false); };
        }

        void Build()
        {
            if (built) return;
            built = true;
            MeshFilter source = null;
            foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>())
                if (f.transform != transform) source = f;
            if (source == null || !source.sharedMesh.isReadable) return;

            var renderer = source.GetComponent<MeshRenderer>();
            Bounds b = renderer.bounds;
            float seam = b.min.y + b.size.y * LidFrom;
            Mesh whole = source.sharedMesh;
            Vector3[] verts = whole.vertices;
            int[] tris = whole.triangles;
            var top = new List<int>();
            var rest = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                bool inLid = true;
                for (int j = 0; j < 3; j++) inLid &= source.transform.TransformPoint(verts[tris[i + j]]).y >= seam - 0.002f;
                List<int> list = inLid ? top : rest;
                list.Add(tris[i]); list.Add(tris[i + 1]); list.Add(tris[i + 2]);
            }
            Mesh body = Instantiate(whole), lidMesh = Instantiate(whole);
            body.triangles = rest.ToArray();
            lidMesh.triangles = top.ToArray();
            source.sharedMesh = body;

            // The box is as wide as its yawed bounds say, taken back through the yaw.
            float yaw = transform.eulerAngles.y * Mathf.Deg2Rad;
            half = b.size.x / (Mathf.Abs(Mathf.Cos(yaw)) + Mathf.Abs(Mathf.Sin(yaw))) * 0.5f;
            centre = new Vector3(b.center.x, seam, b.center.z);

            Transform root = transform.parent;
            hinge = Child("Field crate lid hinge", root, centre, Quaternion.identity);
            lid = Child("Field crate lid", hinge, centre, Quaternion.identity);
            Transform mesh = Child("Lid mesh", lid, source.transform.position, source.transform.rotation);
            mesh.localScale = source.transform.lossyScale;
            mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = lidMesh;
            mesh.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            lid.localScale = new Vector3(Overhang, 1f, Overhang);
            // Grips are not under the scaled lid: a squashed parent would skew them.
            gripL = Grip("GripL", hinge, HandGrip.Pose.Grip);
            gripR = Grip("GripR", hinge, HandGrip.Pose.Grip);

            // What is inside: packing under the lid, and the papers on top of it.
            Block("Crate packing", root, centre + Vector3.down * 0.07f, transform.rotation,
                new Vector3(half * 1.8f, 0.02f, half * 1.8f), new Color(0.16f, 0.12f, 0.08f));
            papers = Child("Crate papers", root, centre, Quaternion.identity);
            Block("Sheets", papers, centre, Quaternion.identity, new Vector3(0.2f, 0.006f, 0.15f), new Color(0.82f, 0.77f, 0.63f));
            paperGrip = Grip("GripR", papers, HandGrip.Pose.Pinch);
        }

        static Transform Child(string name, Transform parent, Vector3 at, Quaternion rotation)
        {
            var t = new GameObject(name).transform;
            t.SetPositionAndRotation(at, rotation);
            t.SetParent(parent, true);
            return t;
        }

        static Transform Grip(string name, Transform parent, HandGrip.Pose pose)
        {
            Transform t = Child(name, parent, parent.position, Quaternion.identity);
            t.gameObject.AddComponent<HandGrip>().pose = pose;
            return t;
        }

        static void Block(string name, Transform parent, Vector3 at, Quaternion rotation, Vector3 size, Color colour)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(at, rotation);
            go.transform.localScale = size;
            go.transform.SetParent(parent, true);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", colour);
            go.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        /// <summary>Work from whichever of the four faces he is standing at: grips on that edge, hinge opposite.</summary>
        void FaceHim()
        {
            Vector3 to = Vector3.ProjectOnPlane(Hands.Root.position - centre, Vector3.up);
            Vector3 best = transform.forward;
            foreach (Vector3 side in new[] { -transform.forward, transform.right, -transform.right })
                if (Vector3.Dot(side, to) > Vector3.Dot(best, to)) best = side;
            if (Vector3.Dot(best, near) > 0.99f) return;
            near = best;

            hinge.rotation = Quaternion.identity;
            hinge.position = centre - near * half;
            lid.position = centre;

            Vector3 right = Vector3.Cross(Vector3.up, -near);
            Vector3 edge = centre + near * (half * Overhang) + Vector3.down * 0.008f;
            // Fingers into the lip, palm up under it, thumb over the front.
            Quaternion pose = Quaternion.LookRotation((-near + Vector3.up * 0.2f).normalized, Vector3.down);
            gripL.SetPositionAndRotation(edge - right * GripHalf, pose);
            gripR.SetPositionAndRotation(edge + right * GripHalf, pose);

            papers.SetPositionAndRotation(PapersRest, Quaternion.LookRotation(-near));
            paperGrip.SetPositionAndRotation(PapersRest + near * 0.07f,
                Quaternion.LookRotation((-near + Vector3.down * 0.3f).normalized, Vector3.up + right * 0.5f));
        }

        Vector3 PapersRest => centre + near * (half - 0.09f) + Vector3.Cross(Vector3.up, -near) * 0.07f + Vector3.up * 0.012f;

        static float Ease(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        /// <summary>0..1 through one of the three tugs, as a pull and let off.</summary>
        static float Tug(float t) => t >= TugsEnd ? 0f : Mathf.Sin(Mathf.PI * Mathf.Repeat(t / (TugsEnd / 3f), 1f));

        /// <summary>The lid and papers as they stand at this much of the work (also run backwards if he lets go).</summary>
        void Animate(float t)
        {
            if (!built || hinge == null) return;
            float third = TugsEnd * 2f / 3f;
            float lift = t < third ? Tug(t) * 0.006f : Ease(third + 0.03f, TugsEnd - 0.02f, t) * LidLift;
            float angle = Mathf.Asin(Mathf.Clamp01(lift / (half * 2f))) * Mathf.Rad2Deg;
            hinge.rotation = Quaternion.AngleAxis(angle, Vector3.Cross(near, Vector3.up));

            if (Hands == null || t <= ReachEnd) { papers.position = PapersRest; return; }
            Vector3 drawn = PapersRest + near * 0.14f + Vector3.up * 0.015f;
            Vector3 chest = Hands.Shoulder(false) - near * 0.3f - Vector3.Cross(Vector3.up, -near) * 0.12f + Vector3.down * 0.14f;
            papers.position = t < DrawEnd
                ? Vector3.Lerp(PapersRest, drawn, Ease(ReachEnd, DrawEnd, t))
                : Vector3.Lerp(drawn, chest, Ease(DrawEnd, 0.96f, t));
            Quaternion flat = Quaternion.LookRotation(-near);
            Quaternion toEyes = Quaternion.AngleAxis(-40f, Vector3.Cross(Vector3.up, -near)) * flat;
            papers.rotation = Quaternion.Slerp(flat, toEyes, Ease(DrawEnd, 0.96f, t));
        }

        protected override void HoldHands()
        {
            Build();
            if (!built || hinge == null) { base.HoldHands(); return; }
            if (Hands == null || Hands.View == null) return;
            float t = Mathf.Max(0f, Progress);
            if (t <= 0.001f) FaceHim();
            Animate(t);

            Hold(true, gripL);
            if (t < TugsEnd) { Hold(false, gripR); Hands.LeanInto(-7f * Tug(t)); return; }
            // Right hand off the lid, round to the front of the gap, and in.
            float k = Ease(TugsEnd, ReachEnd, t);
            if (k >= 1f) { Hold(false, paperGrip); return; }
            Vector3 at = Vector3.Lerp(gripR.position, paperGrip.position, k) + near * (Mathf.Sin(Mathf.PI * k) * 0.07f);
            Hands.Hold(false, at, Vector3.Slerp(gripR.forward, paperGrip.forward, k),
                Vector3.Slerp(-gripR.up, -paperGrip.up, k), k < 0.5f ? HandShape.Open : HandShape.Pinch);
        }

        static void Hold(bool leftHand, Transform grip) =>
            Hands.Hold(leftHand, grip.position, grip.forward, -grip.up, HandShape.Grip);
    }
}
