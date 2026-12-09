using SilentSignal.Story;
using SilentSignal.World;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>The bridge door into the tunnel (Docs/HandSpecs.md row 4): an old swollen plank door. Hold E: the pry bar
    /// goes into the gap at the latch side and he levers it (left palm flat on the planks), then both palms flat and
    /// three shoulder shoves, each moving it a little, and on the last it bursts in on its hinge.</summary>
    sealed class IslandSpillwayEntrance : HandsInteractable
    {
        public IslandSurvivalEpisode Episode { get; set; }
        const float Seconds = 3.4f;
        const float PryEnd = 0.34f, ShoveEnd = 0.78f;
        const float Width = 1.45f, Height = 2.3f;
        float t, nextCreak;
        bool pushing, built, open;
        Transform hinge, leaf, bar;
        Vector3 barAxis;

        bool Ready => Episode != null && Episode.SpillwayReady;
        public override string Prompt => Episode == null || open ? "" : Ready ? "Force the bridge door open" : Episode.SpillwayPrompt;
        public override UseMode Mode => Ready ? UseMode.Hold : UseMode.Press;
        public override float Progress => pushing ? t : -1f;
        public override bool Engaged => BothReached;

        Vector3 F => transform.forward;                         // into the tunnel
        Vector3 R => Vector3.Cross(Vector3.up, F).normalized;   // his right as he faces the door
        Vector3 Centre => transform.position;
        Vector3 LatchEdge => leaf.position + leaf.right * (Width * 0.5f - 0.04f);

        void Start() => Build();

        void Build()
        {
            if (built) return;
            built = true;
            Material planks = StoryKit.Art.oldPlanks != null ? StoryKit.Art.oldPlanks : StoryKit.Colour(new Color(0.35f, 0.18f, 0.12f));
            hinge = new GameObject("Bridge door hinge").transform;
            hinge.SetParent(transform.parent, false);
            hinge.SetPositionAndRotation(Centre - R * (Width * 0.5f), Quaternion.LookRotation(F));
            leaf = StoryKit.Slab("Bridge door", hinge, Centre, Quaternion.LookRotation(F), new Vector3(Width, Height, 0.07f), planks, 1f).transform;
            leaf.SetParent(hinge, true);
            // Iron straps across the planks.
            Material iron = StoryKit.Art.rustedMetal != null ? StoryKit.Art.rustedMetal : StoryKit.Colour(new Color(0.3f, 0.16f, 0.1f), 0.3f, 0.6f);
            foreach (float y in new[] { -0.8f, 0.75f })
                StoryKit.Slab("Door strap", leaf, leaf.TransformPoint(new Vector3(0f, y, -0.04f)), leaf.rotation, new Vector3(Width - 0.06f, 0.08f, 0.012f), iron, 0.5f, false);

            GameObject crowbar = StoryKit.Model("crowbar", transform.parent, Centre, 0f, 0.6f, false);
            if (crowbar != null && StoryKit.Bounds(crowbar, out Bounds b))
            {
                bar = crowbar.transform;
                // Which way the bar runs in its own space: its longest side.
                Vector3 s = b.size;
                Vector3 world = s.x >= s.y && s.x >= s.z ? Vector3.right : s.y >= s.z ? Vector3.up : Vector3.forward;
                barAxis = Quaternion.Inverse(bar.rotation) * world;
                bar.gameObject.SetActive(false);
            }
        }

        public override void Begin()
        {
            Build();
            if (Ready && !open) pushing = true;
        }

        public override bool Tick(float dt, Vector2 mouse)
        {
            if (!pushing) return true;
            if (Hands != null && Hands.View != null) Pose();
            if (!Engaged && t < ShoveEnd) return false;   // stepping up to the door (once it gives, it swings on alone)
            t = Mathf.Clamp01(t + dt / Seconds);
            Door();
            if (t < 1f) return false;
            pushing = false;
            open = true;
            if (bar != null) bar.gameObject.SetActive(false);
            Episode.ReachSpillway();
            return true;
        }

        /// <summary>The leaf's swing at this much of the work: a crack from the bar, three shoves, then it gives.</summary>
        float Swing(float k)
        {
            if (k < PryEnd) return Mathf.Sin(Mathf.PI * Mathf.Repeat(k / (PryEnd / 2f), 1f)) * 1.2f;
            if (k < ShoveEnd)
            {
                float u = (k - PryEnd) / (ShoveEnd - PryEnd) * 3f;
                return 1.5f + Mathf.Floor(u) * 3f + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u % 1f) * 3f - 1.2f)) * 3f;
            }
            return Mathf.Lerp(10.5f, 82f, Mathf.SmoothStep(0f, 1f, (k - ShoveEnd) / (1f - ShoveEnd)));
        }

        void Door()
        {
            hinge.rotation = Quaternion.AngleAxis(-Swing(t), Vector3.up) * Quaternion.LookRotation(F);
            if (Time.time < nextCreak) return;
            bool shoving = t > PryEnd && t < ShoveEnd;
            nextCreak = Time.time + (shoving ? 0.5f : 0.35f);
            SynthAudio.At(t < ShoveEnd ? SynthAudio.LeverClunk : SynthAudio.BreakerTrip, LatchEdge, shoving ? 0.6f : 0.35f, t < PryEnd ? 1.6f : 0.55f, 15f);
        }

        void Pose()
        {
            Vector3 n = -F;   // out of the door, towards him
            if (t < PryEnd && bar != null)
            {
                // The bar's claw in the gap at the latch edge, its shaft angled back to his right hand; levering rocks it.
                float rock = Mathf.Sin(Mathf.PI * Mathf.Repeat(t / (PryEnd / 2f), 1f)) * 18f;
                Vector3 claw = LatchEdge + Vector3.down * 0.15f;
                // The latch is at his right; the shaft comes back from it across towards his right hip, in reach.
                Vector3 dir = Quaternion.AngleAxis(rock, Vector3.up) * (n * 0.75f - R * 0.5f - Vector3.up * 0.1f).normalized;
                bar.gameObject.SetActive(true);
                bar.rotation = Quaternion.FromToRotation(bar.rotation * barAxis, dir) * bar.rotation;
                if (StoryKit.Bounds(bar.gameObject, out Bounds bb)) bar.position += claw + dir * 0.27f - bb.center;
                Vector3 grip = claw + dir * 0.46f;
                Hands.Hold(false, grip, (Vector3.Cross(dir, Vector3.up) * -1f + Vector3.down * 0.2f).normalized, -Vector3.Cross(dir, R).normalized, HandShape.Grip);
                Hands.Hold(true, leaf.position - leaf.right * 0.1f + Vector3.up * 0.05f + n * 0.04f, (Vector3.up - R * 0.15f).normalized, -n, HandShape.Flat);
                return;
            }
            if (bar != null) bar.gameObject.SetActive(false);
            if (t >= ShoveEnd) { Hands.LeanInto(0f); return; }   // it gives: his hands come off as it swings away
            // Palms flat on the planks at chest height, shoulder width; each shove leans him in.
            float u = Mathf.Clamp01((t - PryEnd) / (ShoveEnd - PryEnd)) * 3f;
            float shove = t < ShoveEnd ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((u % 1f) * 1.4f)) : 0f;
            Hands.LeanInto(12f * shove);
            Vector3 chest = leaf.position + Vector3.up * 0.15f;
            Vector3 face = leaf.forward * -1f;
            Hands.Hold(true, chest - leaf.right * 0.22f + face * 0.04f, (Vector3.up - leaf.right * 0.15f).normalized, -face, HandShape.Flat);
            Hands.Hold(false, chest + leaf.right * 0.22f + face * 0.04f, (Vector3.up + leaf.right * 0.15f).normalized, -face, HandShape.Flat);
        }

        public override void Release() { pushing = false; }

        // His eyes sit ahead of his shoulders; with both palms on the planks they would be in the wood.
        // Ease the view back a little while he works the door (a delta, as the other camera layers do).
        float viewBack;
        Vector3 viewApplied;

        void LateUpdate()
        {
            viewBack = Mathf.MoveTowards(viewBack, pushing ? 1f : 0f, Time.deltaTime * 2.5f);
            Vector3 want = -F * (0.18f * Mathf.SmoothStep(0f, 1f, viewBack));
            FirstPersonBodyFix.CameraOffset += want - viewApplied;
            viewApplied = want;
        }

        void OnDisable()
        {
            FirstPersonBodyFix.CameraOffset -= viewApplied;
            viewApplied = Vector3.zero;
            viewBack = 0f;
        }

        void Update()
        {
            if (pushing || open || t <= 0f || hinge == null) return;
            t = Mathf.Max(0f, t - Time.deltaTime * 0.5f);
            hinge.rotation = Quaternion.AngleAxis(-Swing(t), Vector3.up) * Quaternion.LookRotation(F);
        }
    }
}
