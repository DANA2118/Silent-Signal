using System.Collections;
using SilentSignal.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSignal.Story
{
    /// <summary>The mast. The radio tower's own model has a ladder up its middle and, on the first platform nine
    /// metres up, an electric box with three levers. Here it is the mast's feed isolator: the station locked the
    /// antenna feed out before the October storm (a red lock-out tag still hangs on it), so with the hub powered and
    /// the coax in, the radio still has no antenna until he climbs up and throws the feed lever.
    ///
    /// The ladder is climbed for real: E at its foot, W/S to go up and down, both hands working the rails rung by
    /// rung (PlayerHands IK), rung clanks underfoot, the wind louder with height. At the top he steps off onto the
    /// grating; E at the hatch takes him back down. From up there he can see the boar ground along the cable route
    /// below, which is how he learns to give it a wide berth on the way down.</summary>
    public class TowerClimb : MonoBehaviour
    {
        public static TowerClimb Active { get; private set; }
        public static bool FeedClosed { get; private set; }
        public static bool Climbing { get; private set; }
        /// <summary>Editor play-tests only (simulated keys don't reach the game): climb input -1..1 when non-zero.</summary>
        public static float TestInput;

        public static string ObjectiveOverride
        {
            get
            {
                if (Active == null || !Active.ready || FeedClosed || Grotto.InVault) return null;
                if (ObjectiveManager.Current != ObjectiveId.RepairAntennaLink) return null;
                return Active.onPlatform ? "Throw the antenna feed isolator on the mast box" : "Climb the mast ladder to the feed isolator";
            }
        }

        bool ready, onPlatform, sawFromTop, toldWhy;
        Transform tower, ladderFoot, hatch, lever, wind;
        Vector3 ladderBase, ladderNormal, ladderRight;   // centre of the ladder face at its foot; normal toward the climber
        float ladderTop, platformY, railHalf = 0.45f;
        Vector3 exitPoint;
        float leverPos;           // 0 isolated (down) .. 1 feed on (up)
        bool leverBusy;
        FirstPersonController fpc;
        CharacterController cc;
        AudioSource windSrc;

        const float Stand = 0.3f, RungStep = 0.3f, ClimbSpeed = 1.15f;
        const float LeverDown = 140f, LeverUp = 40f;

        void OnEnable() { Active = this; FeedClosed = false; Climbing = false; TestInput = 0f; }
        void OnDisable() { if (Active == this) Active = null; Climbing = false; }

        public bool TryWaypoint(out Vector3 at, out string label)
        {
            at = default; label = null;
            if (!ready || FeedClosed || ObjectiveManager.Current != ObjectiveId.RepairAntennaLink) return false;
            at = onPlatform ? lever.position : ladderFoot.position;
            label = onPlatform ? "FEED ISOLATOR" : "MAST LADDER";
            return true;
        }

        void Update()
        {
            if (!ready)
            {
                if (StationSeven.Active == null || StationSeven.Active.HubFrame == null || Time.frameCount % 20 != 0) return;
                ready = Build();
                if (!ready) return;
            }
            Transform p = StoryKit.Player;
            if (p == null) return;
            if (fpc == null) { fpc = p.GetComponent<FirstPersonController>(); cc = p.GetComponent<CharacterController>(); }
            onPlatform = !Climbing && Mathf.Abs(p.position.y - platformY) < 0.6f &&
                         StoryKit.Flat(p.position - ladderBase).magnitude < 3.2f;
            if (onPlatform && !sawFromTop) StartCoroutine(Lookout());
            if (windSrc != null) windSrc.volume = Mathf.Lerp(0.05f, 0.6f, Mathf.InverseLerp(ladderBase.y + 1f, platformY + 1f, p.position.y));
        }

        // ------------------------------------------------------------------ build

        bool Build()
        {
            GameObject models = GameObject.Find("MODELS_GO_HERE");
            tower = models != null ? models.transform.Find("Tower") : null;
            if (tower == null) return false;
            Renderer low = Part("polySurface704"), high = Part("polySurface703"), box = Part("Electric_Box2"), deck = Part("Tower1_SectionA1_Platform");
            if (low == null || high == null || box == null || deck == null) return false;

            Bounds lb = low.bounds;
            lb.Encapsulate(high.bounds);
            platformY = deck.bounds.max.y;
            ladderTop = platformY;
            // The ladder is a thin frame: its thin horizontal axis is its normal. The climber stands on the side
            // toward the tower's middle (the open side; the lattice is behind the ladder).
            bool thinZ = lb.size.z < lb.size.x;
            Vector3 n = thinZ ? Vector3.forward : Vector3.right;
            Vector3 mid = deck.bounds.center;
            if (Vector3.Dot(StoryKit.Flat(mid - lb.center), n) < 0f) n = -n;
            ladderNormal = n;
            ladderRight = Vector3.Cross(Vector3.up, n);
            // Hands on the rungs at shoulder width (this ladder is too wide to hold by its stiles).
            railHalf = Mathf.Clamp((thinZ ? lb.extents.x : lb.extents.z) - 0.06f, 0.2f, 0.3f);
            float groundY = StoryKit.Ground(lb.center.x + n.x * Stand, lb.center.z + n.z * Stand, out RaycastHit g) ? g.point.y : lb.min.y;
            groundY = Mathf.Max(groundY, StationSite.PadTop);
            ladderBase = new Vector3(lb.center.x, groundY, lb.center.z);

            // Foot of the ladder: E to start climbing.
            ladderFoot = new GameObject("Mast ladder (climb)").transform;
            ladderFoot.SetParent(transform, false);
            ladderFoot.position = ladderBase + Vector3.up * 1.3f + n * 0.05f;
            ladderFoot.rotation = Quaternion.LookRotation(-n);
            var up = HandsUse.Add(ladderFoot.gameObject, () => Climbing || !Reached() ? "" : "Climb the ladder", UseMode.Press,
                new Vector3(0.9f, 2.2f, 0.1f));
            up.grip = () => ladderBase + Vector3.up * 1.5f + ladderRight * railHalf + n * 0.03f;
            up.onUse = () => { if (!Climbing) StartCoroutine(Climb(true)); };

            // Hatch at the top: E to climb down.
            exitPoint = FindExit();
            hatch = new GameObject("Mast ladder (down)").transform;
            hatch.SetParent(transform, false);
            hatch.position = new Vector3(ladderBase.x, platformY + 0.04f, ladderBase.z) + n * 0.3f;
            var down = HandsUse.Add(hatch.gameObject, () => Climbing ? "" : "Climb down the ladder", UseMode.Press,
                new Vector3(0.9f, 0.06f, 0.7f));
            down.grip = () => new Vector3(ladderBase.x, platformY + 0.3f, ladderBase.z) + ladderRight * railHalf;
            down.onUse = () => { if (!Climbing) StartCoroutine(Climb(false)); };

            BuildIsolator(box);

            // Wind up the mast, louder the higher he climbs.
            wind = new GameObject("Mast wind").transform;
            wind.SetParent(transform, false);
            wind.position = new Vector3(ladderBase.x, platformY + 2f, ladderBase.z);
            windSrc = SynthAudio.Source(wind, SynthAudio.WireWhistle, 0.05f, true, 4f, 30f);
            return true;
        }

        Renderer Part(string prefix)
        {
            foreach (Renderer r in tower.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith(prefix)) return r;
            return null;
        }

        bool Reached() => ObjectiveManager.Current >= ObjectiveId.RestoreHubPower || ObjectiveManager.Current == ObjectiveId.ContactEstablished;

        /// <summary>Where he stands after stepping off the top: on the grating beside the hatch, clear of the lattice.</summary>
        Vector3 FindExit()
        {
            Vector3 top = new Vector3(ladderBase.x, platformY, ladderBase.z);
            foreach (Vector3 dir in new[] { ladderNormal, ladderRight, -ladderRight, -ladderNormal })
                for (float r = 0.75f; r <= 1.3f; r += 0.15f)
                {
                    Vector3 p = top + dir * r;
                    if (!Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out RaycastHit h, 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;
                    if (Mathf.Abs(h.point.y - platformY) > 0.2f) continue;
                    if (Physics.CheckCapsule(h.point + Vector3.up * 0.45f, h.point + Vector3.up * 1.6f, 0.28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;
                    return h.point;
                }
            return top + ladderNormal * 0.9f;
        }

        // ------------------------------------------------------------------ climbing

        IEnumerator Climb(bool fromBottom)
        {
            if (fpc == null || cc == null) yield break;
            Climbing = true;
            Transform p = fpc.transform;
            fpc.SetControlEnabled(false);
            FirstPersonBodyFix.Suspended = true;
            FirstPersonBodyFix.CameraOffset = Vector3.zero;
            cc.enabled = false;
            Quaternion face = Quaternion.LookRotation(-ladderNormal);
            Vector3 onLadder(float y) => new Vector3(ladderBase.x, y, ladderBase.z) + ladderNormal * Stand;

            // Onto the ladder: from the ground a step in; from the top a turn and a careful lower through the hatch.
            float y0 = fromBottom ? ladderBase.y + 0.05f : platformY - 1.25f;
            yield return Move(p, p.position, onLadder(y0), p.rotation, face, fromBottom ? 0.45f : 0.8f, fromBottom ? 0f : 0.35f);
            float y = y0, climbed = 0f, lastRung = 0f;
            bool leftUp = true;
            float maxY = platformY - 1.1f;   // eyes come level with the deck here; then he hauls himself over
            while (true)
            {
                Keyboard k = Keyboard.current;
                Mouse m = Mouse.current;
                float input = 0f;
                if (k != null && Cursor.lockState == CursorLockMode.Locked)
                {
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) input += 1f;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) input -= 1f;
                }
                if (m != null && Cursor.lockState == CursorLockMode.Locked)
                    fpc.SetPitch(Mathf.Clamp(fpc.Pitch - m.delta.ReadValue().y * 0.12f, -70f, 75f));
                if (TestInput != 0f) input = Mathf.Clamp(TestInput, -1f, 1f);
                float dy = input * ClimbSpeed * Time.deltaTime;
                y = Mathf.Clamp(y + dy, ladderBase.y + 0.02f, maxY);
                climbed += Mathf.Abs(dy);
                p.SetPositionAndRotation(onLadder(y), face);

                // Hand over hand: each hand takes the next rung up as the other one pulls.
                if (climbed - lastRung >= RungStep) { lastRung = climbed; leftUp = !leftUp; Clank(p.position); }
                HoldRails(y, leftUp, input);

                if (input > 0f && y >= maxY - 0.001f) { yield return Over(p, face); break; }
                if (input < 0f && y <= ladderBase.y + 0.021f) { yield return Off(p, face); break; }
                yield return null;
            }
            Climbing = false;
        }

        void HoldRails(float y, bool leftUp, float input)
        {
            PlayerHands hands = PlayerHands.Active;
            if (hands == null) return;
            float shoulder = y + 1.42f;
            float bob = Mathf.Repeat(y, RungStep * 2f) / (RungStep * 2f);
            foreach (bool left in new[] { true, false })
            {
                bool high = left == leftUp;
                float h = shoulder + (high ? 0.33f : 0.06f) - bob * 0.1f;
                h = Mathf.Min(h, platformY + 0.05f);
                Vector3 rail = new Vector3(ladderBase.x, h, ladderBase.z) + ladderRight * (left ? -railHalf : railHalf) + ladderNormal * 0.03f;
                hands.Grab(left, rail, HandShape.Grip);
            }
        }

        void Clank(Vector3 at) => SynthAudio.At(SynthAudio.LeverClunk, at + Vector3.up * 0.2f, 0.18f, Random.Range(1.7f, 2.1f), 12f);

        /// <summary>At the top: hands on the deck, a heave, a knee up, and he stands on the grating.</summary>
        IEnumerator Over(Transform p, Quaternion face)
        {
            Vector3 a = p.position, b = exitPoint;
            Quaternion to = Quaternion.LookRotation(StoryKit.Flat(b - a).sqrMagnitude > 0.01f ? StoryKit.Flat(b - a).normalized : -ladderNormal);
            PlayerHands hands = PlayerHands.Active;
            InjuryFeedback.Active?.Jolt(0.12f, 0.03f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.6f));
                Vector3 pos = Vector3.Lerp(new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, b.z), Mathf.Clamp01((t - 0.35f) / 0.65f));
                pos.y = Mathf.Lerp(a.y, b.y, lift) + Mathf.Sin(t * Mathf.PI) * 0.08f;
                p.SetPositionAndRotation(pos, Quaternion.Slerp(face, to, Mathf.Clamp01((t - 0.5f) / 0.5f)));
                if (hands != null && t < 0.75f)
                {
                    Vector3 deck = new Vector3(ladderBase.x, platformY + 0.02f, ladderBase.z) - ladderNormal * 0.15f;
                    hands.Hold(true, deck - ladderRight * 0.25f, -ladderNormal, Vector3.down, HandShape.Flat);
                    hands.Hold(false, deck + ladderRight * 0.25f, -ladderNormal, Vector3.down, HandShape.Flat);
                }
                fpc.SetPitch(Mathf.Lerp(fpc.Pitch, 10f, Time.deltaTime * 3f));
                yield return null;
            }
            Release(p, b);
            if (!toldWhy && !FeedClosed)
            {
                toldWhy = true;
                StoryKit.Think("Made it. The wind's fierce up here... There's the feed box.", 2f);
            }
        }

        /// <summary>At the bottom: a last step down off the bottom rung and a step back.</summary>
        IEnumerator Off(Transform p, Quaternion face)
        {
            Vector3 a = p.position, b = a + ladderNormal * 0.35f;
            if (StoryKit.Ground(b.x, b.z, out RaycastHit h)) b.y = Mathf.Max(h.point.y, StationSite.PadTop);
            yield return Move(p, a, b, face, face, 0.35f, 0f);
            Release(p, b);
        }

        void Release(Transform p, Vector3 at)
        {
            p.position = at + Vector3.up * 0.03f;
            cc.enabled = true;
            FirstPersonBodyFix.CameraOffset = Vector3.zero;
            FirstPersonBodyFix.Suspended = false;
            fpc.ResetMotion();
            fpc.SetControlEnabled(true);
        }

        IEnumerator Move(Transform p, Vector3 a, Vector3 b, Quaternion ra, Quaternion rb, float seconds, float dip)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, seconds))
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                p.SetPositionAndRotation(Vector3.Lerp(a, b, e) + Vector3.down * Mathf.Sin(t * Mathf.PI) * dip, Quaternion.Slerp(ra, rb, e));
                yield return null;
            }
            p.SetPositionAndRotation(b, rb);
        }

        // ------------------------------------------------------------------ the isolator

        void BuildIsolator(Renderer box)
        {
            // The model's three levers stay as they are; the middle one is swapped for a working handle, and a lock-out
            // tag hangs off it.
            Renderer middle = Part("lever2");
            Bounds bb = box.bounds;
            // The box's working face is the one toward the deck where he stands.
            Vector3 toDeck = StoryKit.Flat(exitPoint - bb.center);
            Vector3 front = Mathf.Abs(toDeck.x) > Mathf.Abs(toDeck.z) ? (toDeck.x > 0f ? Vector3.right : Vector3.left)
                                                                       : (toDeck.z > 0f ? Vector3.forward : Vector3.back);
            leverFront = front;
            Vector3 at = middle != null ? middle.bounds.center : bb.center + front * bb.extents.z + Vector3.up * 0.4f;
            if (middle != null) middle.enabled = false;
            Material red = StoryKit.Colour(new Color(0.62f, 0.07f, 0.05f), 0.4f);
            Material steel = StoryKit.Colour(new Color(0.35f, 0.36f, 0.35f), 0.5f, 0.6f);

            var pivot = new GameObject("Feed isolator lever").transform;
            pivot.SetParent(transform, false);
            pivot.position = at;
            Quaternion facing = Quaternion.LookRotation(front);
            pivot.rotation = facing * Quaternion.Euler(LeverDown, 0f, 0f);
            StoryKit.Shape(PrimitiveType.Cylinder, "Isolator boss", transform, at, facing * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.09f, 0.03f, 0.09f), steel);
            var handle = StoryKit.Shape(PrimitiveType.Cylinder, "Handle", pivot, pivot.position, pivot.rotation, Vector3.one, red);
            handle.transform.localPosition = new Vector3(0f, 0.11f, 0f);
            handle.transform.localScale = new Vector3(0.035f, 0.11f, 0.035f);
            var knob = StoryKit.Shape(PrimitiveType.Sphere, "Knob", pivot, pivot.position, pivot.rotation, Vector3.one, red);
            knob.transform.localPosition = new Vector3(0f, 0.23f, 0f);
            knob.transform.localScale = Vector3.one * 0.06f;
            lever = pivot;

            // The lock-out tag (PaperInk writes on it): a card on a wire loop round the handle.
            var tag = StoryKit.Shape(PrimitiveType.Cube, "Lock-out tag", pivot, pivot.TransformPoint(new Vector3(0.05f, 0.12f, 0.03f)),
                pivot.rotation * Quaternion.Euler(-90f, 0f, 8f), new Vector3(0.075f, 0.12f, 0.003f), StoryKit.Colour(new Color(0.8f, 0.2f, 0.12f), 0.1f));
            PaperInk.Ink(tag, "DANGER", "DO NOT OPERATE. Antenna feed isolated for storm. T. Weber 13 Oct");
            Label("MAST FEED", at + Vector3.up * 0.3f + front * 0.02f, front, 0.004f);
            Label("ON ^   v ISOLATED", at - Vector3.up * 0.3f + front * 0.02f, front, 0.0025f);

            var use = HandsUse.Add(pivot.gameObject, IsolatorPrompt, UseMode.Drag, new Vector3(0.3f, 0.6f, 0.3f));
            use.grip = () => lever.TransformPoint(new Vector3(0f, 0.23f, 0f));
            use.axis = new Vector2(0f, 1f);
            use.gain = 0.004f;
            use.lean = () => CapturedMotion.LeverLean(1f - leverPos);
            use.value = () => leverPos;
            use.setValue = v => { leverPos = v; Pose(); };
            use.released = v => { if (!leverBusy) StartCoroutine(Throw(v > 0.5f)); };
            Pose();
        }

        Vector3 leverFront = Vector3.back;

        void Pose() => lever.rotation = Quaternion.LookRotation(leverFront) * Quaternion.Euler(Mathf.Lerp(LeverDown, LeverUp, leverPos), 0f, 0f);

        void Label(string text, Vector3 at, Vector3 front, float size)
        {
            var go = new GameObject("Stencil " + text);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-front));
            var tm = go.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.text = text;
            tm.fontSize = 48;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.9f, 0.88f, 0.8f);
        }

        string IsolatorPrompt()
        {
            if (leverBusy || !onPlatform) return "";
            if (FeedClosed) return "";
            return "Push the feed isolator up";
        }

        IEnumerator Throw(bool up)
        {
            leverBusy = true;
            float from = leverPos, to = up ? 1f : 0f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.2f)
            {
                leverPos = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                Pose();
                yield return null;
            }
            leverPos = to;
            Pose();
            SynthAudio.At(SynthAudio.LeverClunk, lever.position, 0.9f, 1f, 25f);
            if (up)
            {
                FeedClosed = true;
                SynthAudio.At(SynthAudio.RelayClick, lever.position, 0.7f, 0.8f, 20f);
                SynthAudio.At(SynthAudio.Spark, lever.position + Vector3.up * 0.1f, 0.4f, 1.3f, 15f);
                StationSeven st = StationSeven.Active;
                if (st != null)
                {
                    st.SetDisplay();
                    st.FeedChanged();
                }
                yield return new WaitForSeconds(0.8f);
                StoryKit.Think(st != null && st.CablePlugged && st.Powered
                    ? "Feed's live. The radio should have its antenna now. Back down."
                    : "Feed's on. Now the coax at the radio... back down the ladder.", 2f);
            }
            leverBusy = false;
        }

        /// <summary>First time on the deck: the view from up here, and the boar ground below.</summary>
        IEnumerator Lookout()
        {
            sawFromTop = true;
            yield return new WaitForSeconds(3.5f);
            StoryKit.Think("You can see half the island from up here. The cove, the wreck... and boar, rooting in the scrub down by the cable. I'll give them a wide berth going down.", 3f);
        }
    }
}
