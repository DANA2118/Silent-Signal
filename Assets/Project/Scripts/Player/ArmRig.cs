using UnityEngine;

namespace SilentSignal
{
    /// <summary>Procedural arm and hand posing on top of the Animator, used by the wake-up (looking at the hands)
    /// and by climbing (hands gripping a ledge). Two-bone IK for the arm, a hand orientation from "fingers point
    /// here, palm faces there", and finger curl. The palm direction comes from the skeleton's bind pose (Mixamo
    /// rigs are bound in a T-pose with the palms facing down), so it is right for both hands.
    /// Call Capture() after the Animator has run, the Pose/Curl methods, then Blend(weight).</summary>
    public class ArmRig
    {
        public readonly bool left;
        public readonly Transform upper, lower, hand;
        readonly Transform[][] fingers; // index, middle, ring, little: proximal, intermediate, distal
        readonly Transform[] thumb;
        readonly Vector3 palmLocal;     // palm normal in the hand bone's local space
        Quaternion[] saved;
        Transform[] all;

        public bool Valid => upper != null && lower != null && hand != null;
        /// <summary>Shoulder to wrist with the arm straight.</summary>
        public float Length => Valid ? Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position) : 0f;

        public ArmRig(Animator a, bool left)
        {
            this.left = left;
            HumanBodyBones B(HumanBodyBones l, HumanBodyBones r) => left ? l : r;
            upper = a.GetBoneTransform(B(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm));
            lower = a.GetBoneTransform(B(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm));
            hand = a.GetBoneTransform(B(HumanBodyBones.LeftHand, HumanBodyBones.RightHand));
            fingers = new[]
            {
                Chain(a, left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal),
                Chain(a, left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal),
                Chain(a, left ? HumanBodyBones.LeftRingProximal : HumanBodyBones.RightRingProximal),
                Chain(a, left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal),
            };
            thumb = Chain(a, left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            palmLocal = FindPalm(a);
            fingerRest = new Quaternion?[fingers.Length][];
            for (int f = 0; f < fingers.Length; f++) fingerRest[f] = RestPose(a, fingers[f]);
            thumbRest = RestPose(a, thumb);

            var list = new System.Collections.Generic.List<Transform> { upper, lower, hand };
            foreach (Transform[] f in fingers) list.AddRange(f);
            list.AddRange(thumb);
            all = list.FindAll(t => t != null).ToArray();
            saved = new Quaternion[all.Length];
        }

        // Proximal, intermediate, distal are consecutive in HumanBodyBones.
        static Transform[] Chain(Animator a, HumanBodyBones proximal) => new[]
        {
            a.GetBoneTransform(proximal), a.GetBoneTransform(proximal + 1), a.GetBoneTransform(proximal + 2)
        };

        readonly Quaternion?[][] fingerRest;
        readonly Quaternion?[] thumbRest;

        /// <summary>Local rotations of a finger's joints in the model's bind pose (straight, evenly spaced fingers),
        /// read from the skin's bind poses. Null where a joint or its parent isn't skinned.</summary>
        static Quaternion?[] RestPose(Animator a, Transform[] chain)
        {
            var rest = new Quaternion?[chain.Length];
            foreach (SkinnedMeshRenderer smr in a.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Transform[] bones = smr.bones;
                Matrix4x4[] binds = smr.sharedMesh != null ? smr.sharedMesh.bindposes : null;
                if (binds == null) continue;
                bool any = false;
                for (int j = 0; j < chain.Length; j++)
                {
                    if (chain[j] == null || chain[j].parent == null) continue;
                    int bi = System.Array.IndexOf(bones, chain[j]), pi = System.Array.IndexOf(bones, chain[j].parent);
                    if (bi < 0 || pi < 0 || bi >= binds.Length || pi >= binds.Length) continue;
                    // Bone-to-parent in the bind pose: parent bind * inverse(own bind).
                    Matrix4x4 local = binds[pi] * binds[bi].inverse;
                    Vector3 fwd = local.GetColumn(2), up = local.GetColumn(1);
                    if (fwd.sqrMagnitude < 1e-10f || up.sqrMagnitude < 1e-10f) continue;
                    rest[j] = Quaternion.LookRotation(fwd, up);
                    any = true;
                }
                if (any) return rest;
            }
            return rest;
        }

        Vector3 FindPalm(Animator a)
        {
            if (hand == null) return Vector3.down;
            foreach (SkinnedMeshRenderer smr in a.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Transform[] bones = smr.bones;
                Matrix4x4[] binds = smr.sharedMesh != null ? smr.sharedMesh.bindposes : null;
                if (binds == null) continue;
                int handIndex = System.Array.IndexOf(bones, hand);
                int headIndex = System.Array.IndexOf(bones, a.GetBoneTransform(HumanBodyBones.Head));
                int hipsIndex = System.Array.IndexOf(bones, a.GetBoneTransform(HumanBodyBones.Hips));
                if (handIndex < 0 || headIndex < 0 || hipsIndex < 0 || handIndex >= binds.Length ||
                    headIndex >= binds.Length || hipsIndex >= binds.Length) continue;
                // The character's "up" in the mesh's own space (meshes are not always Y-up): hips to head.
                Vector3 headPos = binds[headIndex].inverse.GetColumn(3);
                Vector3 hipsPos = binds[hipsIndex].inverse.GetColumn(3);
                Vector3 meshUp = (headPos - hipsPos).normalized;
                // Bound in a T-pose with the palms facing the floor.
                return binds[handIndex].MultiplyVector(-meshUp).normalized;
            }
            // Fallback: the side the relaxed fingers curl towards.
            Transform p = fingers[1][0], m = fingers[1][1], d = fingers[1][2];
            if (p != null && m != null && d != null)
            {
                Vector3 axis = (m.position - p.position).normalized;
                Vector3 tip = d.position - m.position;
                Vector3 curl = tip - axis * Vector3.Dot(tip, axis);
                if (curl.sqrMagnitude > 1e-8f) return hand.InverseTransformDirection(curl.normalized);
            }
            return Vector3.down;
        }

        public Vector3 Palm => hand.TransformDirection(palmLocal);
        public Vector3 FingerDirection => fingers[1][0] != null ? (fingers[1][0].position - hand.position).normalized : (hand.position - lower.position).normalized;

        /// <summary>Remember the animated pose (call once per frame before posing).</summary>
        public void Capture()
        {
            for (int i = 0; i < all.Length; i++) saved[i] = all[i].localRotation;
        }

        /// <summary>Blend from the animated pose (0) to what was posed since Capture (1).</summary>
        public void Blend(float weight)
        {
            // Fingers settle well before the arm arrives: the animation's own finger pose is splayed and would
            // show, half-blended, while the hands come up into view.
            Blend(weight, Mathf.Clamp01(weight * 3f));
        }

        public void Blend(float armWeight, float fingerWeight)
        {
            if (armWeight >= 0.999f && fingerWeight >= 0.999f) return;
            for (int i = 0; i < all.Length; i++) // all = upper, lower, hand, then fingers
                all[i].localRotation = Quaternion.Slerp(saved[i], all[i].localRotation, i < 3 ? armWeight : fingerWeight);
        }

        /// <summary>Let the shoulder itself come forward towards a target at the end of the arm's reach (the collar
        /// bone swings a little). The Animator rewrites it every frame.</summary>
        public void Protract(Vector3 target, float maxDegrees)
        {
            Transform collar = upper.parent;
            if (collar == null || maxDegrees <= 0f) return;
            Vector3 from = upper.position - collar.position, to = target - collar.position;
            collar.rotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(from, to), maxDegrees) * collar.rotation;
        }

        /// <summary>Two-bone IK: put the wrist at target, the elbow bending towards pole. maxStretch is the share of
        /// the straight arm it may use.</summary>
        public void Reach(Vector3 target, Vector3 pole, float maxStretch = 1f) => TwoBone(upper, lower, hand, target, pole, maxStretch);

        /// <summary>The same solver for any limb (the legs use it too).</summary>
        public static void TwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole, float maxStretch = 1f)
        {
            Vector3 a0 = upper.position;
            float la = Vector3.Distance(a0, lower.position);
            float lb = Vector3.Distance(lower.position, end.position);
            Vector3 toTarget = target - a0;
            float c = Mathf.Clamp(toTarget.magnitude, 0.05f, Mathf.Min((la + lb) * maxStretch, la + lb - 0.002f));
            Vector3 dir = toTarget.normalized;
            float cosA = Mathf.Clamp((la * la + c * c - lb * lb) / (2f * la * c), -1f, 1f);
            float angA = Mathf.Acos(cosA);
            Vector3 toPole = pole - a0;
            Vector3 perp = toPole - dir * Vector3.Dot(toPole, dir);
            if (perp.sqrMagnitude < 1e-6f) perp = Vector3.Cross(dir, Vector3.right);
            perp.Normalize();
            Vector3 elbow = a0 + dir * (Mathf.Cos(angA) * la) + perp * (Mathf.Sin(angA) * la);
            upper.rotation = Quaternion.FromToRotation(lower.position - a0, elbow - a0) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, (a0 + dir * c) - lower.position) * lower.rotation;
        }

        /// <summary>Turn the hand so the fingers point along fingersTo and the palm faces palmTo.</summary>
        public void Orient(Vector3 fingersTo, Vector3 palmTo)
        {
            Vector3 f = FingerDirection, p = Palm;
            if (f.sqrMagnitude < 1e-6f) return;
            palmTo = Vector3.ProjectOnPlane(palmTo, fingersTo);
            p = Vector3.ProjectOnPlane(p, f);
            if (palmTo.sqrMagnitude < 1e-6f || p.sqrMagnitude < 1e-6f) return;
            Quaternion have = Quaternion.LookRotation(f, p);
            Quaternion want = Quaternion.LookRotation(fingersTo, palmTo);
            hand.rotation = want * Quaternion.Inverse(have) * hand.rotation;
        }

        /// <summary>Call right after Orient: carry part of a turn of the hand about the forearm in the arm itself instead
        /// of all of it in the wrist. degrees is the roll Orient just made (+ = the way it turned the palm about the
        /// fingers). The upper arm rolls in the shoulder and the forearm bone rolls about its own axis, while the
        /// elbow, the wrist and the hand keep exactly their world pose, so the hand looks the same but its wrist is no
        /// longer twisted through half a turn (a real wrist turns far less than that; the forearm does the rest).</summary>
        public void ShareRoll(float degrees, float forearmShare = 0.45f, float upperShare = 0.25f)
        {
            if (!Valid || Mathf.Abs(degrees) < 0.01f) return;
            Quaternion lowerRot = lower.rotation, handRot = hand.rotation;
            Vector3 upperAxis = (lower.position - upper.position).normalized;
            upper.rotation = Quaternion.AngleAxis(degrees * upperShare, upperAxis) * upper.rotation;
            lower.rotation = lowerRot;      // the elbow and forearm keep their pose; only the upper arm turned
            hand.rotation = handRot;
            Vector3 forearmAxis = (hand.position - lower.position).normalized;
            lower.rotation = Quaternion.AngleAxis(degrees * forearmShare, forearmAxis) * lower.rotation;
            hand.rotation = handRot;        // the wrist is on the axis, so the hand stays where it was
        }

        /// <summary>Curl the four fingers towards the palm (degrees per joint; spread opens them sideways)
        /// and the thumb a little.</summary>
        public void Curl(float proximal, float middle, float distal, float spread = 0f, float thumbCurl = 15f,
            float[] amount = null, float oppose = 0f)
        {
            // Start from the model's own straight, evenly spaced fingers rather than the animation's (which splays
            // some fingers far apart and, with more curl and spread on top, tears the skin between them).
            for (int f = 0; f < fingers.Length; f++)
                for (int j = 0; j < 3; j++)
                    if (fingers[f][j] != null && fingerRest[f][j].HasValue) fingers[f][j].localRotation = fingerRest[f][j].Value;
            // The thumb too, from its root: the animation twists the right thumb's base and stretches the web.
            for (int j = 0; j < thumb.Length; j++)
                if (thumb[j] != null && thumbRest[j].HasValue) thumb[j].localRotation = thumbRest[j].Value;
            Vector3 palm = Palm;
            float[] perJoint = { proximal, middle, distal };
            for (int f = 0; f < fingers.Length; f++)
            {
                Transform[] chain = fingers[f];
                if (chain[0] == null) continue;
                // Little finger curls more, index less (captured lever grip: middle joints 40/49/55/56 index..little).
                float k = 0.8f + f * 0.11f;
                if (spread != 0f)
                {
                    // Positive spread fans the fingers apart (measured: the opposite sign crossed them over each other).
                    float side = -(f - 1.5f) * spread * (left ? -1f : 1f);
                    chain[0].rotation = Quaternion.AngleAxis(side, palm) * chain[0].rotation;
                }
                for (int j = 0; j < 3; j++)
                {
                    if (chain[j] == null || (j < 2 && chain[j + 1] == null)) continue;
                    Vector3 dir = j < 2 ? (chain[j + 1].position - chain[j].position).normalized : chain[j].position - chain[j - 1].position;
                    Vector3 axis = Vector3.Cross(dir.normalized, palm);
                    if (axis.sqrMagnitude < 1e-6f) continue;
                    // Knuckles bend evenly (uneven knuckles shear the skin between neighbours); the outer joints vary.
                    chain[j].rotation = Quaternion.AngleAxis(perJoint[j] * (j == 0 ? 1f : k) * (amount != null ? amount[f] : 1f), axis.normalized) * chain[j].rotation;
                }
            }
            float t = amount != null ? amount[4] : 1f;
            if (oppose > 0f && thumb[0] != null && thumb[1] != null && fingers[1][1] != null)
            {
                // The thumb comes round to face the middle finger instead of lying alongside the index.
                Vector3 from = thumb[1].position - thumb[0].position, to = fingers[1][1].position - thumb[0].position;
                Vector3 round = Vector3.Cross(from, to);
                if (round.sqrMagnitude > 1e-9f)
                    thumb[0].rotation = Quaternion.AngleAxis(Mathf.Min(Vector3.Angle(from, to), oppose * t), round.normalized) * thumb[0].rotation;
            }
            if (thumb[0] != null && thumb[1] != null)
            {
                Vector3 dir = (thumb[1].position - thumb[0].position).normalized;
                Vector3 axis = Vector3.Cross(dir, palm);
                if (axis.sqrMagnitude > 1e-6f)
                {
                    thumb[1].rotation = Quaternion.AngleAxis(thumbCurl * t, axis.normalized) * thumb[1].rotation;
                    if (thumb[2] != null) thumb[2].rotation = Quaternion.AngleAxis(thumbCurl * 0.8f * t, axis.normalized) * thumb[2].rotation;
                }
            }
        }

        // ---------------------------------------------------------------- shapes with finger contact

        const float TipRadius = 0.007f;
        const float PalmDepth = 0.025f;  // palm skin off the line of the bones (measured on this hand)
        readonly float[] curled = new float[5];   // 0..1 per finger and thumb, smoothed
        readonly float[] goal = new float[5], trial = new float[5];
        readonly bool[] touched = new bool[5];
        readonly System.Collections.Generic.List<Collider>[] wrapping = new System.Collections.Generic.List<Collider>[5];
        static readonly Collider[] tipHits = new Collider[12];

        /// <summary>An invisible box that only exists so the crosshair finds the thing: not a surface to touch.</summary>
        public static bool IsGrabBox(Collider c) =>
            c is BoxCollider && c.GetComponentInParent<IInteractable>() != null && c.GetComponentInChildren<Renderer>() == null;

        /// <summary>Share of the full pose each finger ended at (index, middle, ring, little, thumb).</summary>
        public float Curled(int finger) => curled[finger];

        /// <summary>Centre of the palm, on the skin.</summary>
        public Vector3 PalmPoint => fingers[1][0] != null ? Vector3.Lerp(hand.position, fingers[1][0].position, 0.65f) + Palm * PalmDepth : hand.position;
        /// <summary>The heel of the hand, on the skin.</summary>
        public Vector3 HeelPoint => hand.position + Palm * PalmDepth;
        /// <summary>Between the thumb tip and the index tip, as currently posed.</summary>
        public Vector3 PinchPoint => (Tip(4) + Tip(0)) * 0.5f;

        public Vector3 Tip(int finger)
        {
            Transform[] c = finger < 4 ? fingers[finger] : thumb;
            if (c[2] == null || c[1] == null) return hand.position;
            return c[2].position + (c[2].position - c[1].position) * 0.8f;
        }

        public void ResetCurl() { for (int i = 0; i < 5; i++) curled[i] = 0f; }

        /// <summary>Pose the fingers for a shape. With contact, each finger closes only until its tip touches something
        /// (never past the shape's angles). open relaxes them straight. step is how far they may move this frame.</summary>
        public void Shape(HandShape shape, bool contact, bool open, Transform self, float step)
        {
            float p, m, d, spread, th, oppose;
            switch (shape)
            {
                case HandShape.Flat: p = 2f; m = 3f; d = 2f; spread = 1f; th = 5f; oppose = 0f; contact = false; break;
                // Angles measured from captured hands: a full fist (hands_animation.glb) is about 90/104/99 deg; a power
                // grip on a lever handle ("Pulling lever up to down.fbx") about 37/50/37, thumb 17/25; taking a small
                // item ("Taking Item.fbx") 39-63/47-51 with the fingertips left straight. The relaxed hand 12/13/5.
                case HandShape.Grip: p = 44f; m = 54f; d = 40f; spread = 1f; th = 36f; oppose = 25f; break;
                case HandShape.Pinch: p = 40f; m = 46f; d = 10f; spread = 2f; th = 30f; oppose = 35f; break;
                // A sheet of paper: fingers nearly straight behind it, thumb brought round onto the front.
                case HandShape.Paper: p = HandTuning.Get.paperFingerCurl; m = p + 1f; d = p; spread = 0f; th = 10f; oppose = HandTuning.Get.paperThumbAcross; contact = false; break;
                case HandShape.Cradle: p = 34f; m = 40f; d = 38f; spread = 3f; th = 22f; oppose = 10f; break;
                default: p = 12f; m = 13f; d = 5f; spread = 3f; th = 15f; oppose = 0f; contact = false; break;
            }
            // With nothing to stop them the fingers keep the old relaxed curl; contact allows a deeper wrap.
            float free = shape == HandShape.Grip ? 0.77f : shape == HandShape.Pinch ? 0.66f : 1f;
            for (int i = 0; i < 5; i++) goal[i] = open ? 0f : free;
            if (contact && !open) Contact(p, m, d, spread, th, oppose, self);
            for (int i = 0; i < 5; i++) curled[i] = Mathf.MoveTowards(curled[i], goal[i], step);
            Curl(p, m, d, spread, th, curled, oppose);
            if (shape == HandShape.Flat) FlattenThumb();
        }

        /// <summary>Holding a sheet: swing back any of the four fingers that would come through it. front is the
        /// sheet's written side; each fingertip ends at least 'behind' metres on the other side of point.</summary>
        public void TuckBehind(Vector3 point, Vector3 front, float behind)
        {
            for (int f = 0; f < 4; f++)
            {
                Transform root = fingers[f][0];
                if (root == null) continue;
                for (int pass = 0; pass < 3; pass++)
                {
                    Vector3 tip = Tip(f);
                    float over = Vector3.Dot(tip - point, front) + behind;
                    if (over <= 0f) break;
                    root.rotation = Quaternion.FromToRotation(tip - root.position, tip - front * over - root.position) * root.rotation;
                }
            }
        }

        /// <summary>A palm pressed to something: the thumb lies beside it, not poking through.</summary>
        void FlattenThumb()
        {
            if (thumb[0] == null) return;
            Vector3 palm = Palm, tip = Tip(4);
            float below = Vector3.Dot(tip - PalmPoint, palm) + 0.012f;
            if (below <= 0f) return;
            Vector3 along = tip - thumb[0].position;
            thumb[0].rotation = Quaternion.FromToRotation(along, along - palm * below) * thumb[0].rotation;
        }

        void Contact(float p, float m, float d, float spread, float th, float oppose, Transform self)
        {
            for (int i = 0; i < 5; i++) { trial[i] = 0f; touched[i] = false; }
            Curl(p, m, d, spread, th, trial, oppose);
            // Colliders already round a fingertip with the hand open are grab boxes, not surfaces.
            for (int i = 0; i < 5; i++)
            {
                if (wrapping[i] == null) wrapping[i] = new System.Collections.Generic.List<Collider>(4);
                wrapping[i].Clear();
                int n = Physics.OverlapSphereNonAlloc(Tip(i), TipRadius, tipHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++) wrapping[i].Add(tipHits[k]);
            }
            const int Steps = 6;
            for (int s = 1; s <= Steps; s++)
            {
                for (int i = 0; i < 5; i++) if (!touched[i]) trial[i] = s / (float)Steps;
                Curl(p, m, d, spread, th, trial, oppose);
                for (int i = 0; i < 5; i++)
                {
                    if (touched[i]) continue;
                    int n = Physics.OverlapSphereNonAlloc(Tip(i), TipRadius, tipHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++)
                    {
                        Collider c = tipHits[k];
                        if (c.transform.IsChildOf(self) || wrapping[i].Contains(c) || IsGrabBox(c)) continue;
                        touched[i] = true;
                        goal[i] = trial[i];
                        break;
                    }
                }
            }
        }
    }
}