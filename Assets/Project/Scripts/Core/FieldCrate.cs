using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>The field crate beside the wreck, opened by hand (Docs/HandSpecs.md row 1): both hands hook under the
    /// lid's near edge, three tugs, the lid comes free, they lift it off to the left and let it drop against the side.
    /// He looks in, takes the note, reads it, and keeps it. The lid is cut off the crate model at runtime.</summary>
    public class FieldCrate : Pickup
    {
        const float LidFrom = 0.885f;      // share of the model's height where the lid's frame starts
        const float Overhang = 1.06f;      // the lid sits a touch proud of the box: the lip the fingers hook under
        static float GripHalf => HandTuning.Get.crateGripHalfWidth;
        const float LidLift = 0.08f;
        const float TugsEnd = 0.45f, CarryEnd = 0.68f, DropEnd = 0.86f;

        Transform lid, gripL, gripR, papers, sheet;
        Vector3 centre, near;              // lid underside centre; out of the face he is working at
        float half;                        // half the crate's width
        float floor;                       // ground under the crate
        bool built, opened, noteRead;

        void Awake()
        {
            working = Animate;
        }

        public override string Prompt => opened ? "" : base.Prompt;
        // Wait for the hands only to take hold: later they let go of the lid and the work carries on.
        public override bool Engaged => Progress > 0.05f || BothReached;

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

            floor = b.min.y;
            Transform root = transform.parent;
            lid = Child("Field crate lid", root, centre, Quaternion.identity);
            Transform mesh = Child("Lid mesh", lid, source.transform.position, source.transform.rotation);
            mesh.localScale = source.transform.lossyScale;
            mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = lidMesh;
            mesh.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            lid.localScale = new Vector3(Overhang, 1f, Overhang);
            // Grips are not under the scaled lid: a squashed parent would skew them.
            gripL = Grip("GripL", root, HandGrip.Pose.Grip);
            gripR = Grip("GripR", root, HandGrip.Pose.Grip);

            // What is inside: packing, a liner (the model has no inner faces), and the note on top.
            var dark = new Color(0.16f, 0.12f, 0.08f);
            Block("Crate packing", root, centre + Vector3.down * 0.09f, transform.rotation,
                new Vector3(half * 1.86f, 0.02f, half * 1.86f), dark);
            foreach (Vector3 side in new[] { transform.forward, -transform.forward, transform.right, -transform.right })
                Block("Crate liner", root, centre + side * (half * 0.93f) + Vector3.down * 0.048f, Quaternion.LookRotation(side),
                    new Vector3(half * 1.86f, 0.09f, 0.01f), dark);
            papers = Child("Crate papers", root, centre, Quaternion.identity);
            sheet = Block("Sheets", papers, centre, Quaternion.identity, new Vector3(0.21f, 0.006f, 0.29f), new Color(0.82f, 0.77f, 0.63f));
            papers.gameObject.SetActive(false);   // hidden until the lid is off: the ink would show through it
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

        static Transform Block(string name, Transform parent, Vector3 at, Quaternion rotation, Vector3 size, Color colour)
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
            return go.transform;
        }

        /// <summary>Work from whichever of the four faces he is standing at.</summary>
        void FaceHim()
        {
            Vector3 to = Vector3.ProjectOnPlane(Hands.Root.position - centre, Vector3.up);
            Vector3 best = transform.forward;
            foreach (Vector3 side in new[] { -transform.forward, transform.right, -transform.right })
                if (Vector3.Dot(side, to) > Vector3.Dot(best, to)) best = side;
            near = best;
            // The note's bottom edge is toward him.
            papers.SetPositionAndRotation(centre + near * (half - 0.22f) + Vector3.down * 0.074f, Quaternion.LookRotation(near));
        }

        Vector3 Right => Vector3.Cross(Vector3.up, -near);

        static float Ease(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        /// <summary>0..1 through one of the three tugs, as a pull and let off.</summary>
        static float Tug(float t) => t >= TugsEnd ? 0f : Mathf.Sin(Mathf.PI * Mathf.Repeat(t / (TugsEnd / 3f), 1f));

        /// <summary>The lid at this much of the work (also run backwards if he lets go).</summary>
        void Animate(float t)
        {
            if (!built || near == Vector3.zero) return;
            float third = TugsEnd * 2f / 3f;
            float lift = t < third ? Tug(t) * 0.006f : Ease(third + 0.03f, TugsEnd - 0.02f, t) * LidLift;
            float angle = Mathf.Asin(Mathf.Clamp01(lift / (half * 2f))) * Mathf.Rad2Deg;
            Vector3 hingeAt = centre - near * half;
            Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.Cross(near, Vector3.up));
            Vector3 position = hingeAt + rotation * (centre - hingeAt);

            // Both hands lift it clear and swing it to the left.
            float c = Ease(TugsEnd, CarryEnd, t);
            position += -Right * (HandTuning.Get.crateSwingLeft * c) + Vector3.up * (HandTuning.Get.crateLiftUp * c);
            rotation = Quaternion.AngleAxis(18f * c, -near) * rotation;

            // Let go: it ends up standing on the ground, leaning against the left side.
            float d = Ease(CarryEnd, DropEnd, t);
            Vector3 lean = -Right * Mathf.Cos(15f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(15f * Mathf.Deg2Rad);
            Vector3 rest = new Vector3(centre.x, floor + half * 0.97f, centre.z) - Right * (half * 1.27f + 0.04f);
            position = Vector3.Lerp(position, rest, d) - Right * (Mathf.Sin(Mathf.PI * d) * 0.12f);
            rotation = Quaternion.Slerp(rotation, Quaternion.FromToRotation(Vector3.up, lean), d);
            lid.SetPositionAndRotation(position, rotation);

            // Grips ride on the lid's near edge: fingers into the lip, palm up under it.
            Vector3 edge = near * (half * Overhang) + Vector3.down * 0.008f;
            Quaternion pose = Quaternion.LookRotation((-near + Vector3.up * 0.2f).normalized, Vector3.down);
            gripL.SetPositionAndRotation(position + rotation * (edge - Right * GripHalf), rotation * pose);
            gripR.SetPositionAndRotation(position + rotation * (edge + Right * GripHalf), rotation * pose);

            papers.gameObject.SetActive(!noteRead && t > TugsEnd - 0.05f);
        }

        protected override void HoldHands()
        {
            Build();
            if (!built) { base.HoldHands(); return; }
            if (Hands == null || Hands.View == null) return;
            float t = Mathf.Max(0f, Progress);
            if (t <= 0.001f) FaceHim();
            Animate(t);

            if (t < CarryEnd)
            {
                Hold(true, gripL);
                Hold(false, gripR);
                if (t < TugsEnd) Hands.LeanInto(-7f * Tug(t));
                return;
            }
            // Lid let go: his eyes go down to the note in the crate.
            if (ChapterPlayerLookup.Find() is FirstPersonController look && Hands.View != null)
            {
                Vector3 to = sheet.position - Hands.View.position;
                float down = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                look.SetPitch(Mathf.MoveTowards(look.Pitch, down, 60f * Time.deltaTime));
            }
        }

        /// <summary>The lid is off: he takes the note and reads it. Putting it away is what collects it.</summary>
        protected override void Collect()
        {
            if (!built || noteRead) { base.Collect(); return; }
            opened = true;
            Animate(1f);
            Readable note = sheet.GetComponent<Readable>();
            if (note == null) note = sheet.gameObject.AddComponent<Readable>();
            note.title = "STATION SEVEN";
            note.body = "Station Seven was our only link to the mainland. The radio and antenna are at the top of the island. " +
                "I marked three ways in. Check the other survey records before you choose a door.\n" +
                "Ridge Door / Pump Door / Spillway (bridge, red frame).\n- M. Hale";
            note.closeVerb = "Keep it";
            note.keep = true;
            note.onClosed = () => { noteRead = true; base.Collect(); };
            note.Begin();
        }

        static void Hold(bool leftHand, Transform grip) =>
            Hands.Hold(leftHand, grip.position, grip.forward, -grip.up, HandShape.Grip);
    }
}
