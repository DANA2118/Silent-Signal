using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace SilentSignal.Story
{
    /// <summary>An imported, rigged animal (Art/Models/Animals) standing on the island: its clips played through a
    /// two-slot Playables mixer so one motion cross-fades into the next, the body kept on the ground and tilted with
    /// the slope, and the clips' own root travel pinned so the body only goes where the AI moves it.</summary>
    public class AnimalBody : MonoBehaviour
    {
        public StoryArt.Animal Kind { get; private set; }
        public Transform Model { get; private set; }
        public AnimationClip Current { get; private set; }
        public float Length { get; private set; }

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable a, b;
        bool aActive = true;
        float fade = 1f, fadeTime = 0.25f;
        Transform hips, tilt;
        Vector3 hipsBind;
        bool pin;
        float yawOffset;
        Vector3 groundNormal = Vector3.up;

        /// <summary>Spawns the animal's model under a new root at position, sized so its longest side is length metres.
        /// yawOffset turns the model inside the root so its head points along the root's forward.</summary>
        public static AnimalBody Create(string id, Transform parent, Vector3 position, float yaw, float length, float yawOffset = 0f,
            bool pinRoot = true)
        {
            StoryArt.Animal kind = StoryKit.Art.GetAnimal(id);
            if (kind == null) return null;
            var root = new GameObject(id).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var tilt = new GameObject("Tilt").transform;
            tilt.SetParent(root, false);
            GameObject model = Instantiate(kind.prefab, tilt);
            model.name = id + " model";
            model.transform.localRotation = kind.prefab.transform.localRotation;
            // Turn the model so its head (a bone named "head") points along the root's forward, whatever axis the
            // artist built it on; yawOffset is added on top.
            Transform head = null;
            foreach (Transform t in model.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("head") && !n.Contains("end")) { head = t; break; }
            }
            if (head != null && StoryKit.Bounds(model, out Bounds hb))
            {
                Vector3 toHead = tilt.InverseTransformDirection(head.position - hb.center);
                toHead.y = 0f;
                if (toHead.sqrMagnitude > 1e-6f)
                    yawOffset += -Mathf.Atan2(toHead.x, toHead.z) * Mathf.Rad2Deg;
            }
            model.transform.localRotation = Quaternion.Euler(0f, yawOffset, 0f) * kind.prefab.transform.localRotation;
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = false;
            }
            var body = root.gameObject.AddComponent<AnimalBody>();
            body.Kind = kind;
            body.Model = model.transform;
            body.tilt = tilt;
            body.yawOffset = yawOffset;
            body.pin = pinRoot;
            body.Fit(length);
            return body;
        }

        void Fit(float length)
        {
            if (!StoryKit.Bounds(Model.gameObject, out Bounds bb)) return;
            float largest = Mathf.Max(bb.size.x, bb.size.z);
            if (largest > 1e-4f) Model.localScale *= length / largest;
            StoryKit.Bounds(Model.gameObject, out bb);
            // Feet on the root: the bounds' bottom at the root's height, centred over it.
            Vector3 off = transform.position - new Vector3(bb.center.x, bb.min.y, bb.center.z);
            Model.position += off;
            Length = length;
            var smr = Model.GetComponentInChildren<SkinnedMeshRenderer>();
            hips = smr != null ? smr.rootBone : null;
            if (hips != null) hipsBind = Model.InverseTransformPoint(hips.position);

            Animator anim = Model.GetComponentInChildren<Animator>();
            if (anim == null) anim = Model.gameObject.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            graph = PlayableGraph.Create(name + " animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(graph, "out", anim);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }

        /// <summary>Cross-fades to clip (no-op if it is already playing, unless restart). speed scales playback.</summary>
        public void Play(AnimationClip clip, float fadeSeconds = 0.25f, float speed = 1f, bool restart = false)
        {
            if (clip == null || !graph.IsValid()) return;
            if (clip == Current && !restart) { SetSpeed(speed); return; }
            Current = clip;
            aActive = !aActive;
            int slot = aActive ? 0 : 1;
            ref AnimationClipPlayable p = ref aActive ? ref a : ref b;
            if (p.IsValid()) { graph.Disconnect(mixer, slot); p.Destroy(); }
            p = AnimationClipPlayable.Create(graph, clip);
            p.SetApplyFootIK(false);
            p.SetSpeed(speed);
            graph.Connect(p, 0, mixer, slot);
            fade = 0f;
            fadeTime = Mathf.Max(0.01f, fadeSeconds);
            Blend();
        }

        public void SetSpeed(float speed)
        {
            ref AnimationClipPlayable p = ref aActive ? ref a : ref b;
            if (p.IsValid()) p.SetSpeed(speed);
        }

        /// <summary>Seconds into the current clip.</summary>
        public float ClipTime
        {
            get
            {
                AnimationClipPlayable p = aActive ? a : b;
                return p.IsValid() ? (float)p.GetTime() : 0f;
            }
        }

        public bool ClipDone => Current != null && ClipTime >= Current.length - 0.05f;

        void Blend()
        {
            float w = Mathf.SmoothStep(0f, 1f, fade);
            mixer.SetInputWeight(aActive ? 0 : 1, w);
            mixer.SetInputWeight(aActive ? 1 : 0, 1f - w);
        }

        void Update()
        {
            if (fade < 1f) { fade = Mathf.Min(1f, fade + Time.deltaTime / fadeTime); Blend(); }
        }

        void LateUpdate()
        {
            // The clips walk their own root forward and snap back each loop: keep the body over the root instead.
            if (pin && hips != null)
            {
                Vector3 local = Model.InverseTransformPoint(hips.position);
                local.x = hipsBind.x;
                local.z = hipsBind.z;
                hips.position = Model.TransformPoint(local);
            }
        }

        /// <summary>Drops the root onto the ground under it and leans the body with the slope (smoothed).
        /// Returns false over water or off the island.</summary>
        public bool StickToGround(float lean = 0.7f)
        {
            Vector3 p = transform.position;
            if (!StoryKit.Ground(p.x, p.z, out RaycastHit h)) return false;
            transform.position = new Vector3(p.x, h.point.y, p.z);
            groundNormal = Vector3.Slerp(groundNormal, Vector3.Slerp(Vector3.up, h.normal, lean), Time.deltaTime * 6f);
            tilt.rotation = Quaternion.FromToRotation(Vector3.up, groundNormal) * transform.rotation;
            return h.point.y > StoryKit.SeaLevel + 0.15f;
        }
    }
}
