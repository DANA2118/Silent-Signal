using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Forearm and upper-arm twist bones for the survivor (a Mixamo rig, which has none).
    /// Without them, turning a hand over rotates only the wrist and the skin wraps there like a candy wrapper,
    /// while the forearm stays still. In a real arm the forearm itself rolls (the radius turns over the ulna),
    /// a little at the elbow and more towards the wrist, and the upper arm rolls in the shoulder.
    ///
    /// At load, each arm gets two helper bones and the skin weights are spread along the arm:
    ///  - forearm twist: the forearm skin follows the hand's roll, from 0 at the elbow to all of it at the wrist;
    ///  - upper-arm twist: the skin near the shoulder holds back part of the upper arm's roll.
    /// Every frame (after all animation, IK and the body fix) the helpers read the real bone rotations, so this
    /// works for any animation clip or procedural pose, now and later. The model file is not changed (it only
    /// needs Read/Write enabled in its import settings). Installs itself on the FirstPersonController.</summary>
    [DefaultExecutionOrder(2000)]
    public class ArmTwist : MonoBehaviour
    {
        [Range(0f, 1f)] public float forearmShare = 0.85f;
        [Range(0f, 1f)] public float shoulderHold = 0.6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += (scene, mode) => Install(); }

        static void Install()
        {
            foreach (FirstPersonController c in Object.FindObjectsByType<FirstPersonController>())
                if (c.GetComponent<ArmTwist>() == null) c.gameObject.AddComponent<ArmTwist>();
        }

        class Segment
        {
            public Transform bone;      // the bone whose skin is split (forearm / upper arm)
            public Transform child;     // the next bone down the arm (hand / forearm): gives the segment's axis
            public Transform reference; // whose roll is measured: the hand for the forearm, the upper arm itself
            public Transform frame;     // ... relative to: the forearm, or the shoulder
            public Transform twist;     // the helper bone (child of bone)
            public Vector3 axisLocal;   // the segment axis in bone space
            public Vector3 restAxis;    // the axis in frame space at rest (for measuring the roll)
            public Quaternion rest;     // reference rotation in frame space at rest
            public bool upper;
        }

        readonly List<Segment> segments = new List<Segment>();
        readonly List<Mesh> made = new List<Mesh>();

        void Start()
        {
            Animator anim = GetComponent<FirstPersonController>()?.CharacterAnimator;
            if (anim == null || !anim.isHuman) { enabled = false; return; }
            foreach (bool left in new[] { true, false })
            {
                Transform shoulder = anim.GetBoneTransform(left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
                Transform upper = anim.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                Transform lower = anim.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Transform hand = anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                if (upper == null || lower == null || hand == null) continue;
                segments.Add(new Segment { bone = lower, child = hand, reference = hand, frame = lower });
                if (shoulder != null)
                    segments.Add(new Segment { bone = upper, child = lower, reference = upper, frame = shoulder, upper = true });
            }

            SkinnedMeshRenderer body = null;
            foreach (SkinnedMeshRenderer s in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null && (body == null || s.sharedMesh.vertexCount > body.sharedMesh.vertexCount)) body = s;
            if (body == null || !body.sharedMesh.isReadable)
            {
                Debug.LogWarning("ArmTwist: enable Read/Write on the character model to get forearm twist.");
                enabled = false;
                return;
            }

            // Rest pose from the bind pose of the body (the T-pose the skin was made in).
            Transform[] bodyBones = body.bones;
            Matrix4x4[] bodyBinds = body.sharedMesh.bindposes;
            Quaternion BindRot(Transform t)
            {
                int i = System.Array.IndexOf(bodyBones, t);
                if (i < 0 || i >= bodyBinds.Length) return t.rotation;
                Matrix4x4 m = bodyBinds[i].inverse;
                return Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
            }
            foreach (Segment s in segments)
            {
                s.axisLocal = s.child.localPosition.normalized;
                var go = new GameObject(s.bone.name + " Twist");
                s.twist = go.transform;
                s.twist.SetParent(s.bone, false);
                s.rest = Quaternion.Inverse(BindRot(s.frame)) * BindRot(s.reference);
                s.restAxis = s.upper ? s.rest * s.axisLocal : s.axisLocal;
            }

            foreach (SkinnedMeshRenderer smr in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Reskin(smr);
        }

        /// <summary>Splits each arm bone's skin weights between the bone and its twist helper, by how far along the
        /// segment the vertex lies.</summary>
        void Reskin(SkinnedMeshRenderer smr)
        {
            Mesh src = smr.sharedMesh;
            if (src == null || !src.isReadable) return;
            var bones = new List<Transform>(smr.bones);
            var binds = new List<Matrix4x4>(src.bindposes);
            var split = new Dictionary<int, (int twist, Vector3 start, Vector3 end, bool upper)>();
            foreach (Segment s in segments)
            {
                int i = bones.IndexOf(s.bone);
                if (i < 0 || i >= binds.Count) continue;
                Matrix4x4 boneToMesh = binds[i].inverse;
                Vector3 start = boneToMesh.MultiplyPoint3x4(Vector3.zero);
                Vector3 end = boneToMesh.MultiplyPoint3x4(s.child.localPosition);
                split[i] = (bones.Count, start, end, s.upper);
                bones.Add(s.twist);
                binds.Add(binds[i]); // the helper sits on its bone at rest
            }
            if (split.Count == 0) return;

            Vector3[] verts = src.vertices;
            NativeArray<byte> perVertex = src.GetBonesPerVertex();
            NativeArray<BoneWeight1> weights = src.GetAllBoneWeights();
            var newPer = new byte[perVertex.Length];
            var newWeights = new List<BoneWeight1>(weights.Length + verts.Length / 4);
            var tmp = new List<BoneWeight1>(8);
            bool changed = false;
            int read = 0;
            for (int v = 0; v < perVertex.Length; v++)
            {
                tmp.Clear();
                int n = perVertex[v];
                for (int k = 0; k < n; k++)
                {
                    BoneWeight1 w = weights[read + k];
                    if (split.TryGetValue(w.boneIndex, out var sp))
                    {
                        Vector3 seg = sp.end - sp.start;
                        float t = Vector3.Dot(verts[v] - sp.start, seg) / Mathf.Max(1e-8f, seg.sqrMagnitude);
                        // Forearm: none of the roll at the elbow, all of it at the wrist.
                        // Upper arm: the skin near the shoulder takes the counter-roll.
                        float f = sp.upper ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.8f, t))
                                           : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.92f, t));
                        if (f > 0.001f)
                        {
                            changed = true;
                            tmp.Add(new BoneWeight1 { boneIndex = sp.twist, weight = w.weight * f });
                            if (f < 0.999f) tmp.Add(new BoneWeight1 { boneIndex = w.boneIndex, weight = w.weight * (1f - f) });
                            continue;
                        }
                    }
                    tmp.Add(w);
                }
                read += n;
                tmp.Sort((a, b) => b.weight.CompareTo(a.weight));
                // The GPU skins with up to 4 bones: keep the strongest, renormalised.
                if (tmp.Count > 4) tmp.RemoveRange(4, tmp.Count - 4);
                float sum = 0f;
                foreach (BoneWeight1 w in tmp) sum += w.weight;
                for (int k = 0; k < tmp.Count; k++) { BoneWeight1 w = tmp[k]; w.weight /= Mathf.Max(1e-6f, sum); newWeights.Add(w); }
                newPer[v] = (byte)tmp.Count;
            }
            if (!changed) return;

            Mesh mesh = Instantiate(src);
            mesh.name = src.name + " (arm twist)";
            mesh.hideFlags = HideFlags.DontSave;
            using (var per = new NativeArray<byte>(newPer, Allocator.Temp))
            using (var all = new NativeArray<BoneWeight1>(newWeights.ToArray(), Allocator.Temp))
                mesh.SetBoneWeights(per, all);
            mesh.bindposes = binds.ToArray();
            smr.sharedMesh = mesh;
            smr.bones = bones.ToArray();
            made.Add(mesh);
        }

        void LateUpdate()
        {
            foreach (Segment s in segments)
            {
                if (s.twist == null) continue;
                Quaternion now = Quaternion.Inverse(s.frame.rotation) * s.reference.rotation;
                Quaternion delta = now * Quaternion.Inverse(s.rest);
                // Only the roll about the arm counts (bending is the bones' own job).
                float angle = Twist(s.upper ? Quaternion.Inverse(s.rest) * delta * s.rest : delta, s.axisLocal);
                float share = s.upper ? -shoulderHold : forearmShare;
                s.twist.localRotation = Quaternion.AngleAxis(angle * share, s.axisLocal);
            }
        }

        /// <summary>Signed angle of q's rotation about axis (swing-twist decomposition).</summary>
        static float Twist(Quaternion q, Vector3 axis)
        {
            Vector3 r = new Vector3(q.x, q.y, q.z);
            Vector3 p = Vector3.Project(r, axis);
            var t = new Quaternion(p.x, p.y, p.z, q.w);
            float mag = Mathf.Sqrt(t.x * t.x + t.y * t.y + t.z * t.z + t.w * t.w);
            if (mag < 1e-6f) return 0f;
            float angle = 2f * Mathf.Atan2(Vector3.Dot(p, axis) / mag, t.w / mag) * Mathf.Rad2Deg;
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            return angle;
        }

        void OnDestroy()
        {
            foreach (Mesh m in made) if (m != null) Destroy(m);
        }
    }
}
