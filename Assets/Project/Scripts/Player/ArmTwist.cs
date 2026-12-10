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
    /// At load, each arm gets a short chain of helper bones per segment (five along the forearm, four along the
    /// upper arm) and the skin weights are spread along them, so even a half turn of the hand is shared out in
    /// small steps instead of one big twist (which pinches the skin flat and snaps when the angle passes 180):
    ///  - forearm twist: the skin rolls progressively from none at the elbow to the whole roll of the forearm
    ///    bone plus the hand at the wrist. The forearm bone's own roll is cancelled at the elbow end, so turning
    ///    the arm from the shoulder or elbow never wraps the skin there;
    ///  - upper-arm twist: the skin near the shoulder holds back part of the upper arm's roll.
    /// The measured angles are unwrapped frame to frame so a real half-turn does not pop, then folded
    /// back into range. A one-frame sign flip at the ±180 cut (the wrist turning over as he takes or
    /// puts down a page) used to lock in a full extra turn, and the next object did it again, so the
    /// right forearm stayed corkscrewed after the hand had gone back to his side.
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
            public Transform[] twists;  // the helper bones (children of bone), from the start of the segment to its end
            public Transform parent;    // forearm only: the upper arm (the forearm bone's own roll is measured against it)
            public Quaternion restParent;   // forearm only: the forearm bone's rotation in the upper arm's frame at rest
            public Vector3 parentAxis;      // forearm only: the forearm axis in the upper arm's frame at rest
            public float handRoll, boneRoll, upperRoll;   // unwrapped, degrees
            public Vector3 axisLocal;   // the segment axis in bone space
            public Vector3 restAxis;    // the axis in frame space at rest (for measuring the roll)
            public Quaternion rest;     // reference rotation in frame space at rest
            public bool upper;
        }

        const int ForearmHelpers = 5, UpperHelpers = 4;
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
                segments.Add(new Segment { bone = lower, child = hand, reference = hand, frame = lower, parent = upper });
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
                s.twists = new Transform[s.upper ? UpperHelpers : ForearmHelpers];
                for (int k = 0; k < s.twists.Length; k++)
                {
                    var go = new GameObject(s.bone.name + " Twist " + k);
                    s.twists[k] = go.transform;
                    s.twists[k].SetParent(s.bone, false);
                }
                s.rest = Quaternion.Inverse(BindRot(s.frame)) * BindRot(s.reference);
                s.restAxis = s.upper ? s.rest * s.axisLocal : s.axisLocal;
                if (s.parent != null)
                {
                    s.restParent = Quaternion.Inverse(BindRot(s.parent)) * BindRot(s.bone);
                    s.parentAxis = s.restParent * s.axisLocal;
                }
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
            var split = new Dictionary<int, (int first, int count, Vector3 start, Vector3 end, bool upper)>();
            foreach (Segment s in segments)
            {
                int i = bones.IndexOf(s.bone);
                if (i < 0 || i >= binds.Count) continue;
                Matrix4x4 boneToMesh = binds[i].inverse;
                Vector3 start = boneToMesh.MultiplyPoint3x4(Vector3.zero);
                Vector3 end = boneToMesh.MultiplyPoint3x4(s.child.localPosition);
                split[i] = (bones.Count, s.twists.Length, start, end, s.upper);
                foreach (Transform helper in s.twists)
                {
                    bones.Add(helper);
                    binds.Add(binds[i]); // each helper sits on its bone at rest
                }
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
                        // Position along the helper chain. Forearm: none of the roll at the elbow, all of it at the
                        // wrist. Upper arm: the skin near the shoulder takes the counter-roll.
                        float along = sp.upper ? Mathf.InverseLerp(0f, 0.8f, t)
                                               : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.92f, t));
                        float pos = Mathf.Clamp01(along) * (sp.count - 1);
                        int link = Mathf.Min(sp.count - 2, (int)pos);
                        float fr = pos - link;
                        changed = true;
                        tmp.Add(new BoneWeight1 { boneIndex = sp.first + link, weight = w.weight * (1f - fr) });
                        if (fr > 0.001f) tmp.Add(new BoneWeight1 { boneIndex = sp.first + link + 1, weight = w.weight * fr });
                        continue;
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
                if (s.twists == null) continue;
                int last = s.twists.Length - 1;
                Quaternion now = Quaternion.Inverse(s.frame.rotation) * s.reference.rotation;
                Quaternion delta = now * Quaternion.Inverse(s.rest);
                if (s.upper)
                {
                    // Only the roll about the arm counts (bending is the bones' own job).
                    float u = Twist(Quaternion.Inverse(s.rest) * delta * s.rest, s.axisLocal);
                    s.upperRoll = AdvanceRoll(s.upperRoll, u);
                    for (int k = 0; k <= last; k++)
                    {
                        float f = Mathf.SmoothStep(0f, 1f, k / (float)last);    // 0 at the shoulder, 1 at the elbow
                        s.twists[k].localRotation = Quaternion.AngleAxis(-shoulderHold * s.upperRoll * (1f - f), s.axisLocal);
                    }
                    continue;
                }
                // Forearm: the hand's roll against the forearm bone (wrist) and the forearm bone's own roll against
                // the upper arm. The skin should roll from 0 at the elbow to both of them at the wrist.
                float h = Twist(delta, s.axisLocal);
                s.handRoll = AdvanceRoll(s.handRoll, h);
                float l = 0f;
                if (s.parent != null)
                {
                    Quaternion nowBone = Quaternion.Inverse(s.parent.rotation) * s.bone.rotation;
                    l = Twist(nowBone * Quaternion.Inverse(s.restParent), s.parentAxis);
                    s.boneRoll = AdvanceRoll(s.boneRoll, l);
                }
                float total = s.boneRoll + s.handRoll * forearmShare;
                for (int k = 0; k <= last; k++)
                {
                    // Helpers hang off the forearm bone, so take its own roll back off.
                    float angle = total * (k / (float)last) - s.boneRoll;
                    s.twists[k].localRotation = Quaternion.AngleAxis(angle, s.axisLocal);
                }
            }
        }

        /// <summary>Continues <paramref name="previous"/> toward this frame's wrapped twist, then drops
        /// extra full turns. A forearm or shoulder holds at most about half a turn; past that the
        /// ±180 measurement flipped and the short way back is the real pose. Leaving the extra turn
        /// in winds the skin (ends look normal, the middle of the arm is flipped) and the next
        /// object adds another turn.</summary>
        static float AdvanceRoll(float previous, float measured)
        {
            float next = previous + Mathf.DeltaAngle(previous, measured);
            const float Limit = 200f;
            if (next > Limit || next < -Limit) next = measured;
            return next;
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
