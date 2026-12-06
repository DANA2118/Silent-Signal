using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>The survivor's skin after being thrown onto the rocks by a storm, and the skin shader that shows it.
    ///  - Injuries: cuts and scabs on the backs of the hands and fingers, palms grazed from catching himself, raw
    ///    knuckles, scratched forearms, a grazed knee and cut shins, bruises, sand and dirt under the fingertips.
    ///    Painted at runtime into a copy of the skin texture plus a wound mask (the character's files are not
    ///    changed), each placed on the posed body in 3D so it crosses UV seams cleanly.
    ///  - The body gets the SilentSignal/Survivor Skin shader (scattering, pores, wound relief, wetness), the
    ///    skin starting wet from the sea and drying over the first minutes; wading wets it again.
    /// Installs itself on the FirstPersonController at scene load. Settings: Resources/PlayerAudioSettings (Look).</summary>
    public class SkinWounds : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += (scene, mode) => Install(); }

        static void Install()
        {
            PlayerAudioSettings s = PlayerAudioSettings.Load();
            if (s == null || !s.scratches || s.skinWoundsShader == null) return;
            foreach (FirstPersonController c in Object.FindObjectsByType<FirstPersonController>())
                if (c.GetComponent<SkinWounds>() == null) c.gameObject.AddComponent<SkinWounds>();
        }

        const int MaxScratches = 48, MaxGrime = 24, MaxBruises = 12;

        PlayerAudioSettings settings;
        RenderTexture rt, mask;
        Material bakeMaterial, skinMaterial;
        Mesh baked;
        float wetness, born;

        readonly List<Vector4[]> scratches = new List<Vector4[]>();
        readonly List<Vector4> grime = new List<Vector4>();
        readonly List<Vector4> bruises = new List<Vector4>();
        Vector3[] verts, normals;
        System.Random rng;

        IEnumerator Start()
        {
            settings = PlayerAudioSettings.Load();
            wetness = settings.startWetness;
            born = Time.time;
            // Let the Animator pose the body first (the bind pose would put the wounds in odd places).
            yield return null;
            yield return null;
            Animator anim = GetComponent<FirstPersonController>()?.CharacterAnimator;
            if (anim == null || !anim.isHuman) yield break;
            SkinnedMeshRenderer skin = FindSkin(anim);
            if (skin == null) yield break;
            Texture source = skin.sharedMaterial.GetTexture("_BaseMap");
            if (source == null) source = skin.sharedMaterial.mainTexture;
            if (source == null) yield break;

            baked = new Mesh { name = "Survivor skin (baked)", hideFlags = HideFlags.DontSave };
            skin.BakeMesh(baked, true);
            verts = baked.vertices;
            normals = baked.normals;
            if (verts.Length == 0) yield break;
            Matrix4x4 toBaked = BakedToWorld(skin, verts, anim).inverse;
            rng = new System.Random(1207);
            Vector3 B(HumanBodyBones b) => toBaked.MultiplyPoint3x4(anim.GetBoneTransform(b).position);
            Vector3 D(Vector3 worldDir) => toBaked.MultiplyVector(worldDir).normalized;

            foreach (bool left in new[] { true, false })
            {
                var arm = new ArmRig(anim, left);
                if (!arm.Valid) continue;
                Vector3 elbow = B(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Vector3 wrist = B(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Vector3 palm = D(arm.Palm);
                Vector3 back = -palm;
                Vector3 fingers = D(arm.FingerDirection);
                Vector3 across = Vector3.Cross(fingers, back).normalized;
                Vector3 axis = (wrist - elbow).normalized;
                float outer = left ? -1f : 1f; // little-finger side

                // Forearm: two scratches and a long graze, mostly on the outer/back side; a bruise.
                for (int i = 0; i < 3; i++)
                {
                    Vector3 at = Vector3.Lerp(elbow, wrist, 0.25f + 0.6f * R());
                    Vector3 outward = Quaternion.AngleAxis(Rand(-75f, 75f), axis) * back;
                    bool graze = i == 2;
                    Add(at + outward * 0.06f, axis, graze ? 0.09f : Rand(0.035f, 0.07f), graze ? 0.0016f : Rand(0.0008f, 0.0013f),
                        graze ? 0.25f : Rand(0.6f, 1f), graze ? 4 : (R() < 0.5f ? 2 : 1), 40f, graze ? 0.45f : Rand(0.5f, 0.85f), axis);
                }
                // A deep gash on the outer forearm, still bleeding, blood run toward the wrist.
                Add(Vector3.Lerp(elbow, wrist, left ? 0.55f : 0.35f) + Quaternion.AngleAxis(50f * outer, axis) * back * 0.06f,
                    axis + across * 0.5f, left ? 0.06f : 0.045f, 0.0032f, 1f, 1, 15f, 1f, axis);
                AddBlob(bruises, Vector3.Lerp(elbow, wrist, 0.45f) + back * 0.05f, 0.05f);

                // Back of the hand: two cuts, raw knuckles, the outer edge scraped, a bruise rising over the knuckles.
                Add(wrist + fingers * 0.05f + back * 0.03f, fingers + across * 0.6f, Rand(0.035f, 0.05f), 0.0024f, 1f, 1, 25f, 0.95f, fingers);
                Add(wrist + fingers * 0.035f + back * 0.03f + across * 0.02f, fingers - across * 0.4f, Rand(0.025f, 0.035f), 0.0014f, 0.75f, 2, 25f, 0.6f, fingers);
                Add(wrist + fingers * 0.09f + back * 0.02f, across, 0.06f, 0.0024f, 0.2f, 4, 10f, 0.55f, fingers);
                Add(wrist + fingers * 0.06f + across * (0.045f * outer), fingers, 0.045f, 0.0019f, 0.3f, 3, 20f, 0.4f, fingers);
                // Split skin between thumb and index on the back of the hand.
                Add(wrist + fingers * 0.055f - across * (0.03f * outer) + back * 0.025f, fingers - across * 0.8f * outer, 0.03f, 0.003f, 1f, 1, 15f, 0.9f, fingers);
                AddBlob(bruises, wrist + fingers * 0.075f + back * 0.03f, 0.035f);

                // Palm: the heel of the hand grazed from catching himself on the rocks, and one cut across it.
                Add(wrist + fingers * 0.025f + palm * 0.025f, across, 0.045f, 0.0026f, 0.15f, 5, 15f, 0.7f, -fingers);
                Add(wrist + fingers * 0.06f + palm * 0.02f, across + fingers * 0.3f, 0.035f, 0.0016f, 0.9f, 1, 20f, 0.8f, -fingers);

                // Fingers: small cuts on the backs of two of them; dirt under every nail and in the creases.
                HumanBodyBones[] mids = left
                    ? new[] { HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftRingIntermediate }
                    : new[] { HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightRingIntermediate };
                for (int f = 0; f < 2; f++)
                {
                    Transform mid = anim.GetBoneTransform(mids[f + (left ? 0 : 1)]);
                    if (mid != null) Add(toBaked.MultiplyPoint3x4(mid.position) + back * 0.008f, fingers, 0.016f, 0.0011f, 0.85f, 1, 30f, 0.6f, fingers);
                }
                HumanBodyBones[] tips = left
                    ? new[] { HumanBodyBones.LeftThumbDistal, HumanBodyBones.LeftIndexDistal, HumanBodyBones.LeftMiddleDistal, HumanBodyBones.LeftRingDistal, HumanBodyBones.LeftLittleDistal }
                    : new[] { HumanBodyBones.RightThumbDistal, HumanBodyBones.RightIndexDistal, HumanBodyBones.RightMiddleDistal, HumanBodyBones.RightRingDistal, HumanBodyBones.RightLittleDistal };
                foreach (HumanBodyBones tip in tips)
                {
                    Transform t = anim.GetBoneTransform(tip);
                    if (t != null) AddBlob(grime, toBaked.MultiplyPoint3x4(t.position), 0.022f);
                }
                AddBlob(grime, wrist + fingers * 0.05f + palm * 0.02f, 0.07f);
                AddBlob(grime, wrist + fingers * 0.06f + back * 0.02f, 0.06f);
                AddBlob(grime, elbow, 0.06f);
            }

            Vector3 forward = D(transform.forward);
            foreach (bool left in new[] { true, false })
            {
                Vector3 knee = B(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                Vector3 ankle = B(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                Vector3 axis = (ankle - knee).normalized;
                // Shins took the rocks: a graze on the knee and a couple of cuts down the shin, a bruise.
                // Knee scraped raw and bleeding down the shin.
                Add(knee + forward * 0.06f, Vector3.Cross(axis, forward), 0.05f, 0.0022f, 0.35f, 4, 25f, 0.85f, axis);
                Add(knee + forward * 0.06f - axis * 0.01f, Vector3.Cross(axis, forward), 0.03f, 0.0026f, 1f, 1, 30f, 0.9f, axis);
                for (int i = 0; i < 2; i++)
                    Add(Vector3.Lerp(knee, ankle, 0.3f + 0.4f * R()) + forward * 0.06f, axis, Rand(0.05f, 0.09f),
                        Rand(0.0009f, 0.0015f), Rand(0.6f, 1f), R() < 0.4f ? 3 : 1, 35f, Rand(0.4f, 0.8f), axis);
                // One shin split open on the rocks.
                if (left) Add(Vector3.Lerp(knee, ankle, 0.45f) + forward * 0.06f, axis + Vector3.Cross(axis, forward) * 0.6f, 0.06f, 0.0034f, 1f, 1, 15f, 1f, axis);
                AddBlob(bruises, Vector3.Lerp(knee, ankle, 0.35f) + forward * 0.05f, 0.06f);
                AddBlob(grime, knee, 0.13f);
                AddBlob(grime, ankle, 0.12f);
            }

            Bake(skin, source);
        }

        void Update()
        {
            if (skinMaterial == null) return;
            // Dries from the sea over the first minutes (never fully: sweat, damp air); wading soaks him again.
            float dry = Mathf.Lerp(settings.startWetness, 0.15f, Mathf.Clamp01((Time.time - born) / Mathf.Max(1f, settings.dryTime)));
            float sea = World.IslandAmbience.Active != null ? World.IslandAmbience.Active.SeaLevel : float.NaN;
            bool inWater = !float.IsNaN(sea) && transform.position.y < sea + 0.05f;
            wetness = inWater ? Mathf.MoveTowards(wetness, 0.9f, Time.deltaTime * 0.5f) : Mathf.MoveTowards(wetness, dry, Time.deltaTime * 0.01f);
            if (!inWater && wetness < dry) wetness = dry;
            skinMaterial.SetFloat("_Wetness", wetness);
        }

        float R() => (float)rng.NextDouble();
        float Rand(float a, float b) => a + R() * (b - a);
        static void AddBlob(List<Vector4> list, Vector3 p, float radius) => list.Add(new Vector4(p.x, p.y, p.z, radius));

        static SkinnedMeshRenderer FindSkin(Animator anim)
        {
            SkinnedMeshRenderer best = null;
            foreach (SkinnedMeshRenderer s in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s.sharedMesh == null || s.sharedMaterial == null) continue;
                string n = s.name.ToLowerInvariant();
                if (n.Contains("body")) return s;
                if (best == null || s.sharedMesh.vertexCount > best.sharedMesh.vertexCount) best = s;
            }
            return best;
        }

        /// <summary>BakeMesh output is in the renderer's space; work out which matrix maps it to the world by
        /// checking which one puts skin next to the wrist bone.</summary>
        static Matrix4x4 BakedToWorld(SkinnedMeshRenderer skin, Vector3[] verts, Animator anim)
        {
            Vector3 wrist = anim.GetBoneTransform(HumanBodyBones.RightHand).position;
            Matrix4x4[] options =
            {
                Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one),
                skin.transform.localToWorldMatrix,
            };
            Matrix4x4 best = options[0];
            float bestDist = float.MaxValue;
            foreach (Matrix4x4 m in options)
            {
                float d = float.MaxValue;
                for (int i = 0; i < verts.Length; i += 3) d = Mathf.Min(d, (m.MultiplyPoint3x4(verts[i]) - wrist).sqrMagnitude);
                if (d < bestDist) { bestDist = d; best = m; }
            }
            return best;
        }

        /// <summary>One cut or graze: snapped to the skin nearest the wanted spot, running along dir (tilted a
        /// little at random) in the skin's surface.</summary>
        /// <param name="fresh">0 a dry scab .. 1 still bleeding (blood smeared round it and running along flow).</param>
        void Add(Vector3 near, Vector3 dir, float length, float width, float depth, int lines, float wobbleDegrees,
                 float fresh = 0f, Vector3 flow = default)
        {
            if (scratches.Count >= MaxScratches) return;
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                float d = (verts[i] - near).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = i; }
            }
            if (best < 0 || bestDist > 0.08f * 0.08f) return;
            Vector3 p = verts[best];
            Vector3 n = normals.Length == verts.Length ? normals[best].normalized : Vector3.up;
            Vector3 d0 = Vector3.ProjectOnPlane(dir, n);
            if (d0.sqrMagnitude < 1e-6f) d0 = Vector3.Cross(n, Vector3.right);
            d0 = Quaternion.AngleAxis(Rand(-wobbleDegrees, wobbleDegrees), n) * d0.normalized;
            Vector3 side = Vector3.Cross(n, d0).normalized;
            Vector3 start = p - d0 * (length * 0.5f);
            Vector3 run = Vector3.ProjectOnPlane(flow, n);
            run = run.sqrMagnitude > 1e-6f ? run.normalized : Vector3.zero;
            scratches.Add(new[]
            {
                new Vector4(start.x, start.y, start.z, length),
                new Vector4(d0.x, d0.y, d0.z, width),
                new Vector4(side.x, side.y, side.z, depth),
                new Vector4(lines, R() * 50f, 0f, 0f),
                new Vector4(run.x, run.y, run.z, fresh),
            });
        }

        static Vector4[] Pad(List<Vector4> list, int size)
        {
            var a = new Vector4[size];
            for (int i = 0; i < Mathf.Min(size, list.Count); i++) a[i] = list[i];
            return a;
        }

        void Bake(SkinnedMeshRenderer skin, Texture source)
        {
            bakeMaterial = new Material(settings.skinWoundsShader) { hideFlags = HideFlags.DontSave };
            int count = Mathf.Min(MaxScratches, scratches.Count);
            var a = new Vector4[MaxScratches]; var b = new Vector4[MaxScratches]; var c = new Vector4[MaxScratches]; var d = new Vector4[MaxScratches]; var e = new Vector4[MaxScratches];
            for (int i = 0; i < count; i++) { a[i] = scratches[i][0]; b[i] = scratches[i][1]; c[i] = scratches[i][2]; d[i] = scratches[i][3]; e[i] = scratches[i][4]; }
            bakeMaterial.SetVectorArray("_ScratchA", a);
            bakeMaterial.SetVectorArray("_ScratchB", b);
            bakeMaterial.SetVectorArray("_ScratchC", c);
            bakeMaterial.SetVectorArray("_ScratchD", d);
            bakeMaterial.SetVectorArray("_ScratchE", e);
            bakeMaterial.SetInt("_ScratchCount", count);
            bakeMaterial.SetVectorArray("_Grime", Pad(grime, MaxGrime));
            bakeMaterial.SetInt("_GrimeCount", Mathf.Min(MaxGrime, grime.Count));
            bakeMaterial.SetVectorArray("_Bruise", Pad(bruises, MaxBruises));
            bakeMaterial.SetInt("_BruiseCount", Mathf.Min(MaxBruises, bruises.Count));

            rt = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Survivor skin (injured)", useMipMap = true, autoGenerateMips = false,
                wrapMode = source.wrapMode, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave
            };
            rt.Create();
            mask = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Survivor wound mask", useMipMap = true, autoGenerateMips = false,
                wrapMode = source.wrapMode, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave
            };
            mask.Create();
            Graphics.Blit(source, rt);
            var cmd = new CommandBuffer { name = "Bake skin wounds" };
            cmd.SetRenderTarget(rt);
            cmd.DrawMesh(baked, Matrix4x4.identity, bakeMaterial, 0, 0);
            cmd.SetRenderTarget(mask);
            cmd.ClearRenderTarget(false, true, Color.clear);
            cmd.DrawMesh(baked, Matrix4x4.identity, bakeMaterial, 0, 1);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();
            rt.GenerateMips();
            mask.GenerateMips();

            Material original = skin.sharedMaterial;
            if (settings.skinShader != null && settings.skinShader.isSupported)
            {
                skinMaterial = new Material(settings.skinShader) { name = "Survivor Skin", hideFlags = HideFlags.DontSave };
                skinMaterial.SetTexture("_BaseMap", rt);
                if (original.HasProperty("_BumpMap")) skinMaterial.SetTexture("_BumpMap", original.GetTexture("_BumpMap"));
                if (settings.skinGloss != null) skinMaterial.SetTexture("_GlossMap", settings.skinGloss);
                skinMaterial.SetTexture("_WoundMask", mask);
                skinMaterial.SetFloat("_Wetness", wetness);
            }
            else
            {
                skinMaterial = new Material(original) { name = original.name + " (injured)", hideFlags = HideFlags.DontSave };
                if (skinMaterial.HasProperty("_BaseMap")) skinMaterial.SetTexture("_BaseMap", rt);
                if (skinMaterial.HasProperty("_MainTex")) skinMaterial.SetTexture("_MainTex", rt);
            }
            Material[] mats = skin.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) if (mats[i] == original) mats[i] = skinMaterial;
            skin.sharedMaterials = mats;
        }

        void OnDestroy()
        {
            if (rt != null) { rt.Release(); Destroy(rt); }
            if (mask != null) { mask.Release(); Destroy(mask); }
            if (bakeMaterial != null) Destroy(bakeMaterial);
            if (skinMaterial != null) Destroy(skinMaterial);
            if (baked != null) Destroy(baked);
        }
    }
}
