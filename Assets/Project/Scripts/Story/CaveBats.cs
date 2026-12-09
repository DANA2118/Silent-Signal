using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>The vault's only life: small bats built from primitives. Some hang folded from the roof and sway;
    /// some flutter in quick, jinking loops under it; now and then a sleeper drops, flies a while and hangs up again.
    /// Faint chitters come from whichever is nearest. Keeps the sealed room feeling lived-in and lonely at once.</summary>
    public class CaveBats : MonoBehaviour
    {
        class Bat
        {
            public Transform body, wingL, wingR;
            public Vector3 roost;       // where it hangs (on the roof)
            public bool flying, hangs;
            public float phase, speed, radius, height, until, flap;
            public Vector3 centre;
        }

        readonly List<Bat> bats = new List<Bat>();
        Vector3 floor;
        float ceiling, nextChitter, nextDrop;
        Material skin, membrane;

        public void Init(Vector3 floorPoint, List<Vector3> perches)
        {
            floor = floorPoint;
            bool roof = Physics.Raycast(floorPoint + Vector3.up * 0.5f, Vector3.up, 15f);
            // The roof above where he stands: flight stays below it, roosts hang from it.
            ceiling = Physics.Raycast(floor + Vector3.up * 0.5f, Vector3.up, out RaycastHit up, 15f) ? up.point.y : floor.y + 5f;
            skin = StoryKit.Colour(new Color(0.16f, 0.12f, 0.1f), 0.25f);
            membrane = StoryKit.Colour(new Color(0.11f, 0.08f, 0.07f), 0.35f);

            var rng = new System.Random(7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 9; i++)
            {
                Bat b = Make(i);
                b.phase = R(0f, 100f);
                b.speed = R(0.7f, 1.2f);
                b.radius = R(1.6f, 4f);
                b.height = R(0.35f, 0.75f);
                b.centre = floor + new Vector3(R(-2.5f, 2.5f), 0f, R(-2.5f, 2.5f));
                // Roost: the roof straight above a spot near the middle.
                // Roost: hanging under the roof if there is one overhead, else settled on top of a boulder.
                Vector3 from = floor + new Vector3(R(-4f, 4f), 0.5f, R(-4f, 4f));
                RaycastHit h = default;
                b.hangs = roof && Physics.Raycast(from, Vector3.up, out h, 15f);
                b.roost = b.hangs ? h.point : perches.Count > 0 ? perches[i % perches.Count] : from + Vector3.up * 3f;
                b.flying = i < 3;   // three awake when he arrives
                b.until = Time.time + R(8f, 20f);
                bats.Add(b);
            }
            nextDrop = Time.time + 10f;
        }

        Bat Make(int i)
        {
            var b = new Bat { body = new GameObject("Bat " + i).transform };
            b.body.SetParent(transform, false);
            StoryKit.Shape(PrimitiveType.Sphere, "Torso", b.body, b.body.position, Quaternion.identity, new Vector3(0.05f, 0.045f, 0.085f), skin);
            StoryKit.Shape(PrimitiveType.Sphere, "Head", b.body, b.body.TransformPoint(new Vector3(0f, 0.01f, 0.05f)), Quaternion.identity, Vector3.one * 0.035f, skin);
            for (int s = -1; s <= 1; s += 2)
                StoryKit.Shape(PrimitiveType.Cube, "Ear", b.body, b.body.TransformPoint(new Vector3(0.011f * s, 0.032f, 0.055f)),
                    Quaternion.Euler(0f, 0f, -15f * s), new Vector3(0.008f, 0.02f, 0.004f), skin);
            b.wingL = Wing(b.body, -1);
            b.wingR = Wing(b.body, 1);
            foreach (Collider c in b.body.GetComponentsInChildren<Collider>()) Destroy(c);
            return b;
        }

        Transform Wing(Transform body, int side)
        {
            var pivot = new GameObject(side < 0 ? "Wing L" : "Wing R").transform;
            pivot.SetParent(body, false);
            pivot.localPosition = new Vector3(0.02f * side, 0.005f, 0.01f);
            StoryKit.Shape(PrimitiveType.Cube, "Membrane", pivot, pivot.TransformPoint(new Vector3(0.085f * side, 0f, -0.01f)),
                pivot.rotation, new Vector3(0.17f, 0.004f, 0.09f), membrane);
            return pivot;
        }

        void Update()
        {
            float now = Time.time;
            Transform listener = PlayerHands.Active != null && PlayerHands.Active.View != null ? PlayerHands.Active.View : null;
            Bat nearest = null;
            float nearestD = float.MaxValue;

            // Now and then one sleeper drops and flies; one flier goes back up.
            if (now > nextDrop)
            {
                nextDrop = now + Random.Range(9f, 18f);
                Bat sleeper = bats.Find(x => !x.flying);
                if (sleeper != null) { sleeper.flying = true; sleeper.until = now + Random.Range(10f, 22f); }
            }

            foreach (Bat b in bats)
            {
                if (b.flying && now > b.until && bats.FindAll(x => x.flying).Count > 2) b.flying = false;
                Vector3 want;
                Quaternion face;
                if (b.flying)
                {
                    // Quick, jinking loops: a circle with wobble in radius and height, the way bats work a space.
                    float t = now * b.speed + b.phase;
                    float r = b.radius * (1f + 0.25f * Mathf.Sin(t * 2.3f));
                    float y = Mathf.Lerp(floor.y + 1.8f, ceiling - 0.6f, b.height) + Mathf.Sin(t * 3.1f) * 0.35f;
                    want = new Vector3(b.centre.x + Mathf.Cos(t) * r, y, b.centre.z + Mathf.Sin(t * 1.15f) * r);
                    Vector3 v = want - b.body.position;
                    face = v.sqrMagnitude > 1e-5f
                        ? Quaternion.LookRotation(v, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2f) * 25f)
                        : b.body.rotation;
                    b.flap += Time.deltaTime * 15f;
                    float beat = Mathf.Sin(b.flap) * 60f;
                    b.wingL.localRotation = Quaternion.Euler(0f, 0f, -beat);
                    b.wingR.localRotation = Quaternion.Euler(0f, 0f, beat);
                    b.body.position = Vector3.Lerp(b.body.position, want, 1f - Mathf.Exp(-Time.deltaTime * 6f));
                }
                else
                {
                    // Hanging head-down from the roof (or hunched on a boulder), wings wrapped, a slow sway.
                    want = b.roost + (b.hangs ? Vector3.down * 0.07f : Vector3.up * 0.03f);
                    face = Quaternion.Euler((b.hangs ? 180f : -10f) + Mathf.Sin(now * 0.7f + b.phase) * 6f, b.phase * 40f, 0f);
                    b.wingL.localRotation = Quaternion.Euler(0f, 0f, 75f);
                    b.wingR.localRotation = Quaternion.Euler(0f, 0f, -75f);
                    b.body.position = Vector3.MoveTowards(b.body.position, want, Time.deltaTime * 2.5f);
                }
                b.body.rotation = Quaternion.Slerp(b.body.rotation, face, 1f - Mathf.Exp(-Time.deltaTime * 8f));

                if (b.flying && listener != null)
                {
                    float d = (b.body.position - listener.position).sqrMagnitude;
                    if (d < nearestD) { nearestD = d; nearest = b; }
                }
            }

            if (nearest != null && now > nextChitter)
            {
                nextChitter = now + Random.Range(2.5f, 6f);
                SynthAudio.At(SynthAudio.BatChitter, nearest.body.position, 0.35f, Random.Range(0.9f, 1.15f), 18f);
            }
        }
    }
}
