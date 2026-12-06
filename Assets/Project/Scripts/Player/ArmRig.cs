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
            if (weight >= 0.999f) return;
            // Fingers settle well before the arm arrives: the animation's own finger pose is splayed and would
            // show, half-blended, while the hands come up into view. (all = upper, lower, hand, then fingers.)
            float fingerWeight = Mathf.Clamp01(weight * 3f);
            for (int i = 0; i < all.Length; i++)
                all[i].localRotation = Quaternion.Slerp(saved[i], all[i].localRotation, i < 3 ? weight : fingerWeight);
        }

        /// <summary>Two-bone IK: put the wrist at target, the elbow bending towards pole.</summary>
        public void Reach(Vector3 target, Vector3 pole)
        {
            Vector3 a0 = upper.position;
            float la = Vector3.Distance(a0, lower.position);
            float lb = Vector3.Distance(lower.position, hand.position);
            Vector3 toTarget = target - a0;
            float c = Mathf.Clamp(toTarget.magnitude, 0.05f, la + lb - 0.002f);
            Vector3 dir = toTarget.normalized;
            float cosA = Mathf.Clamp((la * la + c * c - lb * lb) / (2f * la * c), -1f, 1f);
            float angA = Mathf.Acos(cosA);
            Vector3 toPole = pole - a0;
            Vector3 perp = toPole - dir * Vector3.Dot(toPole, dir);
            if (perp.sqrMagnitude < 1e-6f) perp = Vector3.Cross(dir, Vector3.right);
            perp.Normalize();
            Vector3 elbow = a0 + dir * (Mathf.Cos(angA) * la) + perp * (Mathf.Sin(angA) * la);
            upper.rotation = Quaternion.FromToRotation(lower.position - a0, elbow - a0) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, (a0 + dir * c) - lower.position) * lower.rotation;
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

        /// <summary>Curl the four fingers towards the palm (degrees per joint; spread opens them sideways)
        /// and the thumb a little.</summary>
        public void Curl(float proximal, float middle, float distal, float spread = 0f, float thumbCurl = 15f)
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
                // Little finger curls a bit more, index a bit less: hands never curl evenly.
                float k = 0.85f + f * 0.08f;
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
                    chain[j].rotation = Quaternion.AngleAxis(perJoint[j] * (j == 0 ? 1f : k), axis.normalized) * chain[j].rotation;
                }
            }
            if (thumb[0] != null && thumb[1] != null)
            {
                Vector3 dir = (thumb[1].position - thumb[0].position).normalized;
                Vector3 axis = Vector3.Cross(dir, palm);
                if (axis.sqrMagnitude > 1e-6f)
                {
                    thumb[1].rotation = Quaternion.AngleAxis(thumbCurl, axis.normalized) * thumb[1].rotation;
                    if (thumb[2] != null) thumb[2].rotation = Quaternion.AngleAxis(thumbCurl * 0.8f, axis.normalized) * thumb[2].rotation;
                }
            }
        }
    }
}
