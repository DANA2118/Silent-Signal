using System.Collections;
using System.Collections.Generic;
using SilentSignal.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.Story
{
    /// <summary>Agent.md section 7: the distress call on Rescue Watch, the landing point sent as the wreck cove's
    /// survey grid reference, the walk back to the cove at dusk carrying the hub's storm lantern, lighting the
    /// driftwood beacon that has stood on the cove since the start, the rescue boat answering with its searchlight,
    /// and the end at the water's edge. Added next to StationSeven.</summary>
    public class RescueEnding : MonoBehaviour
    {
        public static RescueEnding Active { get; private set; }

        StationSeven station;
        bool arrived;
        bool built, calling, pickerOpen, lanternTaken, fireLit, ended, notedPile;
        Transform pile, landingPoint, boat;
        Vector3 boatStop, boatStart;
        Vector2 seaward;
        Light fireLight, heldLight, searchLight;
        GameObject heldLantern;
        string wreckRef = "";
        char pickLetter = ' ';
        int pickNumber;
        string pickerNote = "";
        float duskFrom = -1f, lastThought = -99f;
        IChapterPlayer player;
        GUIStyle title, body, button;

        public bool FireLit => fireLit;
        public bool BoatArrived => arrived;
        public bool LanternTaken => lanternTaken;
        public Transform Pile => pile;
        public Transform Boat => boat;
        public Transform Landing => landingPoint;

        void OnEnable() => Active = this;
        void OnDisable() { if (Active == this) Active = null; IslandSky.Dusk = 0f; }

        void Update()
        {
            if (station == null) station = GetComponent<StationSeven>();
            if (!built)
            {
                if (station == null || station.HubFrame == null || GameObject.Find("Stranded boat") == null) return;
                built = true;
                Build();
            }
            if (player == null) player = ChapterPlayerLookup.Find();
            if (player == null) return;
            Vector3 p = player.RootTransform.position;

            // Early foreshadowing: the unlit beacon by the wreck.
            if (!notedPile && pile != null && StationSeven.ObjectiveRank() <= (int)ObjectiveId.FindSurveyClues &&
                StationSeven.ObjectiveRank() >= (int)ObjectiveId.FindIslandSurvey &&
                (StoryKit.Flat(pile.position - p)).magnitude < 5f && Time.time - lastThought > 8f && !VoiceLines.Speaking)
            {
                notedPile = true;
                Think("Somebody stacked driftwood here. A signal fire nobody ever lit.");
            }

            if (pickerOpen)
            {
                bool notebook = IslandSurvivalEpisode.Active != null && IslandSurvivalEpisode.Active.NotebookOpen;
                if (!notebook)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    player.SetControlEnabled(false);
                }
            }

            if (duskFrom > 0f)
            {
                float target = fireLit ? 1f : Mathf.Clamp01((Time.time - duskFrom) / 200f) * 0.9f;
                IslandSky.Dusk = Mathf.MoveTowards(IslandSky.Dusk, target, Time.deltaTime / 30f);
            }

            if (StationSeven.Stage(ObjectiveId.ReturnToCove) && lanternTaken && pile != null &&
                (StoryKit.Flat(pile.position - p)).magnitude < 30f)
                ObjectiveManager.Advance(ObjectiveId.LightSignal);

            if (StationSeven.Stage(ObjectiveId.MeetRescue) && arrived && !ended && landingPoint != null &&
                ((StoryKit.Flat(landingPoint.position - p)).magnitude < 3.5f || (StoryKit.Flat(boat.position - p)).magnitude < 13f))
                StartCoroutine(End());

            Flicker();
        }

        void Think(string text)
        {
            lastThought = Time.time;
            StoryKit.Think(text);
        }

        public (Transform, string) Waypoint()
        {
            switch (ObjectiveManager.Current)
            {
                case ObjectiveId.ReturnToCove:
                    return lanternTaken ? (pile, "WRECK COVE") : (station.LanternPoint, "STORM LANTERN");
                case ObjectiveId.LightSignal: return (pile, "SIGNAL BEACON");
                case ObjectiveId.MeetRescue: return (landingPoint, "RESCUE BOAT");
            }
            return (null, "");
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            Transform wreck = GameObject.Find("Stranded boat").transform;
            wreckRef = IslandSurveyNotebook.GridReference(wreck.position);
            BuildPile(wreck.position);

            // The lantern on the hub's shelf can be taken once the call is made.
            if (station.LanternPoint != null && station.LanternPoint.name == "Lantern_01")
            {
                var box = station.LanternPoint.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(0.25f, 0.4f, 0.25f) * 6f; // the kit model is small-scaled internally
                box.center = Vector3.zero;
                FitCollider(station.LanternPoint.gameObject, box);
                // He lifts the real lantern off the shelf by its bail and carries it, lit, down to the cove.
                GameObject lamp = station.LanternPoint.gameObject;
                var carry = lamp.AddComponent<Carryable>();
                carry.displayName = "the storm lantern";
                carry.canTake = () => !lanternTaken && StationSeven.ObjectiveRank() >= (int)ObjectiveId.ReturnToCove;
                carry.canPutDown = false;
                carry.shape = HandShape.Grip;
                carry.carryOffset = new Vector3(0.27f, -0.5f, 0.42f);
                if (StoryKit.Bounds(lamp, out Bounds lb))
                    carry.gripLocal = lamp.transform.InverseTransformPoint(new Vector3(lb.center.x, lb.max.y - lb.size.y * 0.04f, lb.center.z));
                carry.onTaken = TakeLantern;
            }
        }

        static void FitCollider(GameObject go, BoxCollider box)
        {
            if (!StoryKit.Bounds(go, out Bounds b)) return;
            box.center = go.transform.InverseTransformPoint(b.center);
            Vector3 s = go.transform.lossyScale;
            box.size = new Vector3(b.size.x / Mathf.Max(s.x, 1e-4f), b.size.y / Mathf.Max(s.y, 1e-4f), b.size.z / Mathf.Max(s.z, 1e-4f)) * 1.6f;
        }

        void BuildPile(Vector3 wreck)
        {
            float sea = StoryKit.SeaLevel;
            float coveLine = IslandAmbience.WaterlineNear(wreck, sea); // the cove's waterline (its beach is on a raised shelf)
            GameObject crate = GameObject.Find("Field crate");
            Vector3 best = Vector3.zero;
            float bestScore = float.MaxValue;
            for (float r = 6f; r <= 16f; r += 1f)
                for (int a = 0; a < 24; a++)
                {
                    float ang = a * Mathf.PI * 2f / 24f;
                    Vector3 q = wreck + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                    if (!StoryKit.Ground(q.x, q.z, out RaycastHit h)) continue;
                    float above = h.point.y - coveLine;
                    if (above < 0.9f || above > 4f || h.normal.y < 0.86f) continue;
                    if (crate != null && (StoryKit.Flat(crate.transform.position - h.point)).magnitude < 4f) continue;
                    float spread = 0f;
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 o = h.point + Quaternion.Euler(0f, k * 60f, 0f) * Vector3.forward * 1.1f;
                        spread += Mathf.Abs(StoryKit.Height(o.x, o.z, h.point.y) - h.point.y);
                    }
                    float score = spread + Mathf.Abs(r - 9f) * 0.08f;
                    if (score < bestScore) { bestScore = score; best = h.point; }
                }
            if (bestScore == float.MaxValue) best = wreck + Vector3.right * 8f;

            pile = new GameObject("Signal beacon").transform;
            pile.SetParent(station.transform.Find("Island content") ?? transform, false);
            pile.position = best;
            GameObject ring = StoryKit.Spawn("stone_fire_pit", pile, best, Quaternion.Euler(0f, 37f, 0f));
            if (ring != null) { StoryKit.FitLargest(ring, 1.7f); StoryKit.SitOn(ring, best.y, 0.06f); }
            Vector3 apex = best + Vector3.up * 2.1f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f + (i % 2) * 11f;
                Vector3 foot = best + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (0.7f + (i % 3) * 0.08f);
                StoryProps.Log(i % 3 == 0 ? "dead_tree_trunk_02" : "dead_tree_trunk", pile, foot + Vector3.down * 0.05f,
                    apex + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.12f, i % 3 == 0 ? 0.17f : 0.12f);
            }
            GameObject twigs = StoryKit.SpawnVariant("dry_branches_medium_01", 1, pile, best + Vector3.up * 0.1f, Quaternion.identity);
            if (twigs != null) StoryKit.FitLargest(twigs, 0.9f);
            var col = pile.gameObject.AddComponent<BoxCollider>();
            col.center = Vector3.up * 0.9f;
            col.size = new Vector3(1.5f, 1.8f, 1.5f);
            // Hold E: he crouches the lit lantern into the kindling until the twigs catch.
            var light = HandsUse.Add(pile.gameObject, PilePrompt, UseMode.Hold);
            light.whileCarrying = true;
            light.seconds = 2f;
            light.progress = k =>
            {
                Carryable held = Carryable.Held;
                Transform v = PlayerHands.Active != null ? PlayerHands.Active.View : null;
                if (held == null || v == null) return;
                Vector3 kindling = pile.position + Vector3.up * 0.45f;
                Vector3 reach = v.position + Vector3.ClampMagnitude(kindling - v.position, 1.05f);
                held.ReachTowards(reach, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 1.8f)));
                if (k > 0.55f && Random.value < 0.08f) SynthAudio.At(SynthAudio.Spark, kindling, 0.15f, 1.6f, 8f);
            };
            light.done = LightBeacon;

            // The landing: shallow water nearest the beacon, and where the boat will wait.
            var shore = IslandAmbience.Active != null ? IslandAmbience.Active.Shore : null;
            Vector2 at = new Vector2(best.x, best.z);
            if (shore != null && shore.NearestWater(at, 2.2f, 120f, out Vector3 deep, out seaward))
            {
                boatStop = deep + new Vector3(seaward.x, 0f, seaward.y) * 9f;
                Vector2 edge2 = at;
                if (shore.NearestWater(at, 0.15f, 60f, out Vector3 edge, out _)) edge2 = new Vector2(edge.x, edge.z);
                landingPoint = new GameObject("Rescue landing").transform;
                landingPoint.SetParent(pile.parent, false);
                landingPoint.position = new Vector3(edge2.x, StoryKit.Height(edge2.x, edge2.y, sea), edge2.y);
            }
            else
            {
                seaward = new Vector2(best.x - 0f, best.z - 0f).normalized;
                boatStop = new Vector3(best.x, sea, best.z) + new Vector3(seaward.x, 0f, seaward.y) * 40f;
                landingPoint = pile;
            }
            boatStart = boatStop + new Vector3(seaward.x, 0f, seaward.y) * 520f;
        }

        // ------------------------------------------------------------------ the call

        public string HandsetPrompt()
        {
            if (calling || pickerOpen || station == null) return "";
            if (StationSeven.Stage(ObjectiveId.SendLandingPoint)) return "Send the cove's grid reference";
            if (StationSeven.Stage(ObjectiveId.CallRescue)) return "Call Rescue Watch on the handset";
            if (StationSeven.Stage(ObjectiveId.TuneRescueWatch) && station.LinkUp) return "Transmit on the handset";
            return "";
        }

        public void Transmit()
        {
            if (calling) return;
            if (StationSeven.Stage(ObjectiveId.SendLandingPoint)) { OpenPicker(); return; }
            if (!station.OnRescueWatch)
            {
                station.RadioOneShot(SynthAudio.Static, 0.5f);
                Think("Only static on this channel. I need Rescue Watch.");
                return;
            }
            StartCoroutine(Call());
        }

        IEnumerator Say(string line, float min = 3f)
        {
            StoryKit.Think(line, min);
            float est = Mathf.Clamp(line.Length * 0.065f, min, 7f);
            yield return new WaitForSeconds(0.3f);
            float t = 0.3f;
            while (t < est || VoiceLines.Speaking) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.4f);
        }

        IEnumerator Call()
        {
            calling = true;
            station.RadioLoop(SynthAudio.Static, 0.08f);
            station.RadioOneShot(SynthAudio.RelayClick, 0.8f);
            yield return Say("Mayday. This is Station Seven. My boat wrecked, and I'm stranded on the island. Can anyone hear me?");
            station.RadioOneShot(SynthAudio.RelayClick, 0.8f);
            yield return new WaitForSeconds(2.2f);
            station.RadioOneShot(SynthAudio.TuneSweep, 0.35f);
            yield return Say("RESCUE WATCH: Station Seven, we hear you. Give us a landing point.");
            station.RadioOneShot(SynthAudio.RelayClick, 0.6f);
            yield return Say("There's a cove beside the wreck. I'm sending the survey reference now.");
            ObjectiveManager.Advance(ObjectiveId.SendLandingPoint);
            calling = false;
            GameEvents.Toast("Check the wreck's grid square on your survey map [M]");
            OpenPicker();
        }

        void OpenPicker()
        {
            pickerOpen = true;
            pickerNote = "";
        }

        void ClosePicker()
        {
            pickerOpen = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            player?.SetControlEnabled(true);
        }

        void SendReference()
        {
            string sent = $"{pickLetter}{pickNumber}";
            ClosePicker();
            StartCoroutine(Reply(sent));
        }

        IEnumerator Reply(string sent)
        {
            calling = true;
            station.RadioOneShot(SynthAudio.StationBeeps, 0.35f);
            yield return Say($"Grid {sent[0]} {sent.Substring(1)}. Over.", 2f);
            yield return new WaitForSeconds(1.5f);
            station.RadioOneShot(SynthAudio.TuneSweep, 0.3f);
            if (sent != wreckRef)
            {
                yield return Say("RESCUE WATCH: Say again, Station Seven. That reference puts you in open water.");
                calling = false;
                OpenPicker();
                pickerNote = "Rescue Watch could not find that square. Check where the wreck (W) sits on the grid.";
                yield break;
            }
            yield return Say("RESCUE WATCH: Received. Head back to the cove and light the signal beacon. We'll look for you there.");
            station.RadioLoop(SynthAudio.Static, 0.05f);
            calling = false;
            ObjectiveManager.Advance(ObjectiveId.ReturnToCove);
            duskFrom = Time.time;
            yield return new WaitForSeconds(1f);
            Think("It'll be dark soon. That storm lantern on the shelf... the driftwood by the wreck will take a flame. Follow the cairns down.");
        }

        void OnGUI()
        {
            if (!pickerOpen || (IslandSurvivalEpisode.Active != null && IslandSurvivalEpisode.Active.NotebookOpen)) return;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                title.normal.textColor = Color.white;
                body = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, alignment = TextAnchor.MiddleCenter };
                body.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                button = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
            }
            float s = Screen.height / 1080f;
            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;
            var panel = new Rect(w / 2f - 380f, 260f, 760f, 470f);
            Color c = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.82f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = c;
            GUI.Label(new Rect(panel.x, panel.y + 18f, panel.width, 44f), "SEND LANDING POINT", title);
            GUI.Label(new Rect(panel.x + 30f, panel.y + 64f, panel.width - 60f, 54f),
                "Give Rescue Watch the survey grid square of the wreck cove: a column letter and a row number from your map.", body);
            for (int i = 0; i < 8; i++)
            {
                char l = (char)('A' + i);
                GUI.color = pickLetter == l ? new Color(0.6f, 1f, 0.6f) : Color.white;
                if (GUI.Button(new Rect(panel.x + 40f + i * 86f, panel.y + 140f, 76f, 56f), l.ToString(), button)) pickLetter = l;
                GUI.color = pickNumber == i + 1 ? new Color(0.6f, 1f, 0.6f) : Color.white;
                if (GUI.Button(new Rect(panel.x + 40f + i * 86f, panel.y + 210f, 76f, 56f), (i + 1).ToString(), button)) pickNumber = i + 1;
            }
            GUI.color = Color.white;
            string chosen = (pickLetter == ' ' ? "_" : pickLetter.ToString()) + (pickNumber == 0 ? "_" : pickNumber.ToString());
            GUI.Label(new Rect(panel.x, panel.y + 280f, panel.width, 40f), "Grid  " + chosen, title);
            GUI.Label(new Rect(panel.x + 30f, panel.y + 320f, panel.width - 60f, 50f), pickerNote, body);
            GUI.enabled = pickLetter != ' ' && pickNumber > 0;
            if (GUI.Button(new Rect(panel.x + 40f, panel.y + 385f, 330f, 60f), "Transmit reference", button)) SendReference();
            GUI.enabled = true;
            if (GUI.Button(new Rect(panel.x + 390f, panel.y + 385f, 330f, 60f), "Put the handset down", button)) ClosePicker();
            GUI.Label(new Rect(panel.x, panel.y + panel.height + 6f, panel.width, 30f), "Press M to check the survey map", body);
            GUI.matrix = prev;
        }

        // ------------------------------------------------------------------ lantern and beacon

        void TakeLantern()
        {
            lanternTaken = true;
            Inventory.Add(ItemId.StormLantern);
            Transform src = station.LanternPoint;
            heldLantern = src.gameObject;
            // No shadows from the lamp in his own hand (it would shadow the view), and a warm light that swings with it.
            foreach (Renderer r in heldLantern.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lg = new GameObject("Lantern flame");
            lg.transform.SetParent(heldLantern.transform, false);
            lg.transform.position = StoryKit.Bounds(heldLantern, out Bounds b) ? b.center : heldLantern.transform.position;
            heldLight = lg.AddComponent<Light>();
            heldLight.type = LightType.Point;
            heldLight.color = new Color(1f, 0.72f, 0.4f);
            heldLight.range = 9f;
            heldLight.intensity = 1.4f;
            heldLight.shadows = LightShadows.None;
            SynthAudio.At(SynthAudio.Ignite, src.position, 0.4f, 1.6f, 8f);
        }

        string PilePrompt()
        {
            if (fireLit) return "";
            if (!lanternTaken) return "";
            if (!Expedition.BeaconDry) return "";   // soaked: gather dry kindling first (shown on screen)
            return StationSeven.Stage(ObjectiveId.LightSignal) || StationSeven.Stage(ObjectiveId.ReturnToCove) ? "Hold the lantern flame to the kindling" : "";
        }

        void LightBeacon()
        {
            if (fireLit || !lanternTaken || !Expedition.BeaconDry) return;
            fireLit = true;
            SynthAudio.At(SynthAudio.Ignite, pile.position + Vector3.up, 1f);
            BuildFire(pile.position);
            ObjectiveManager.Advance(ObjectiveId.MeetRescue);
            StartCoroutine(Rescue());
        }

        void BuildFire(Vector3 at)
        {
            var fire = new GameObject("Beacon fire").transform;
            fire.SetParent(pile, false);
            fire.position = at + Vector3.up * 0.25f;
            Texture2D dot = IslandAmbience.SoftDot(64, 0.3f);

            Particles(fire, "Flame core", dot, additive: true, rate: 90f, life: new Vector2(0.35f, 0.7f), speed: new Vector2(1.6f, 2.8f),
                size: new Vector2(0.25f, 0.55f), radius: 0.32f, colorA: new Color(1f, 0.82f, 0.45f, 0.85f), colorB: new Color(1f, 0.35f, 0.05f, 0f),
                gravity: -0.3f, grow: 0.25f);
            Particles(fire, "Flames", dot, additive: true, rate: 45f, life: new Vector2(0.6f, 1.1f), speed: new Vector2(1.8f, 3.2f),
                size: new Vector2(0.35f, 0.75f), radius: 0.5f, colorA: new Color(1f, 0.5f, 0.12f, 0.6f), colorB: new Color(0.7f, 0.12f, 0.03f, 0f),
                gravity: -0.2f, grow: 0.3f, noise: 0.6f);
            Particles(fire, "Embers", dot, additive: true, rate: 18f, life: new Vector2(1.5f, 3f), speed: new Vector2(2f, 4.5f),
                size: new Vector2(0.03f, 0.07f), radius: 0.4f, colorA: new Color(1f, 0.7f, 0.3f, 1f), colorB: new Color(1f, 0.3f, 0.1f, 0f),
                gravity: -0.05f, grow: 1f, noise: 1.2f);
            Particles(fire, "Smoke", dot, additive: false, rate: 9f, life: new Vector2(7f, 10f), speed: new Vector2(1.6f, 2.4f),
                size: new Vector2(1.2f, 2.2f), radius: 0.4f, colorA: new Color(0.16f, 0.15f, 0.14f, 0.55f), colorB: new Color(0.35f, 0.35f, 0.36f, 0f),
                gravity: -0.02f, grow: 3.2f, wind: new Vector3(1.4f, 0f, 0.5f), offset: 1.4f);

            var lg = new GameObject("Fire light");
            lg.transform.SetParent(fire, false);
            lg.transform.localPosition = Vector3.up * 0.8f;
            fireLight = lg.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.6f, 0.28f);
            fireLight.range = 18f;
            fireLight.intensity = 5f;
            fireLight.shadows = LightShadows.Soft;
            SynthAudio.Source(fire, SynthAudio.FireLoop, 0.9f, true, 2f, 45f);
        }

        static void Particles(Transform parent, string name, Texture2D tex, bool additive, float rate, Vector2 life, Vector2 speed,
            Vector2 size, float radius, Color colorA, Color colorB, float gravity, float grow, float noise = 0f, Vector3 wind = default, float offset = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * offset;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = colorA;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = radius;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(colorA, 0f), new GradientColorKey(Color.Lerp(colorA, colorB, 0.5f), 0.5f), new GradientColorKey(colorB, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(colorA.a, 0.12f), new GradientAlphaKey(colorA.a * 0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, grow));
            if (noise > 0f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = noise;
                n.frequency = 0.6f;
            }
            if (wind != default)
            {
                var v = ps.velocityOverLifetime;
                v.enabled = true;
                v.space = ParticleSystemSimulationSpace.World;
                v.x = new ParticleSystem.MinMaxCurve(0f, wind.x);
                v.y = new ParticleSystem.MinMaxCurve(0f, wind.y);
                v.z = new ParticleSystem.MinMaxCurve(0f, wind.z);
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial(tex, additive);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        static Material ParticleMaterial(Texture2D tex, bool additive)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = new Material(sh) { name = additive ? "Fire additive" : "Smoke" };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = 3000;
            return m;
        }

        void Flicker()
        {
            float t = Time.time;
            if (fireLight != null) fireLight.intensity = 4.2f + Mathf.PerlinNoise(t * 6f, 0.1f) * 2.6f;
            if (heldLight != null) heldLight.intensity = 1.1f + Mathf.PerlinNoise(t * 8f, 3.3f) * 0.5f;
        }

        // ------------------------------------------------------------------ rescue

        IEnumerator Rescue()
        {
            yield return new WaitForSeconds(2.5f);
            Think("Come on... see it. Please see it.");
            yield return new WaitForSeconds(9f);

            // The boat appears far out, answers with its searchlight and horn, then runs in to the cove.
            var root = new GameObject("Rescue boat").transform;
            root.SetParent(transform, false);
            boat = root;
            Vector3 heading = (boatStop - boatStart);
            heading.y = 0f;
            root.SetPositionAndRotation(boatStart, Quaternion.LookRotation(heading.normalized));
            RescueBoat.Build(root);
            // Searchlight on the wheelhouse roof, aimed at the beacon.
            var sl = new GameObject("Searchlight");
            sl.transform.SetParent(root, false);
            sl.transform.localPosition = new Vector3(0f, 3.05f, -1.6f);
            searchLight = sl.AddComponent<Light>();
            searchLight.type = LightType.Spot;
            searchLight.color = new Color(1f, 0.96f, 0.86f);
            searchLight.range = 700f;
            searchLight.spotAngle = 9f;
            searchLight.intensity = 0f;
            var lamp = StoryKit.Shape(PrimitiveType.Sphere, "Searchlight lens", sl.transform, sl.transform.position, Quaternion.identity, Vector3.one * 0.32f,
                StoryKit.Emissive(Color.white, new Color(30f, 28f, 24f)));
            GameObject beam = RescueBoat.Beam(sl.transform);
            lamp.transform.SetParent(sl.transform, true);
            beam.SetActive(false);
            NavLight(root, new Vector3(-0.85f, 1.55f, 0.4f), new Color(1f, 0.1f, 0.1f));
            NavLight(root, new Vector3(0.85f, 1.55f, 0.4f), new Color(0.1f, 1f, 0.2f));
            NavLight(root, new Vector3(0f, 3.45f, -1.6f), new Color(1f, 1f, 0.95f));
            var engine = SynthAudio.Source(root, SynthAudio.Diesel, 1f, true, 12f, 900f);
            SynthAudio.Source(root, SynthAudio.WaterLap, 0.6f, true, 4f, 60f);

            // Three flashes: we see you.
            for (int i = 0; i < 3; i++)
            {
                Aim();
                searchLight.intensity = 40f;
                lamp.SetActive(true);
                beam.SetActive(true);
                yield return new WaitForSeconds(0.6f);
                searchLight.intensity = 0f;
                lamp.SetActive(false);
                beam.SetActive(false);
                yield return new WaitForSeconds(0.5f);
            }
            SynthAudio.At(SynthAudio.Horn, root.position, 1f, 1f, 1500f);
            searchLight.intensity = 30f;
            lamp.SetActive(true);
            beam.SetActive(true);
            Think("A light! Out there... they're answering!");

            float duration = 48f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                Vector3 p = Vector3.Lerp(boatStart, boatStop, k);
                Float(root, p, Quaternion.LookRotation(heading.normalized), t);
                engine.pitch = Mathf.Lerp(1.15f, 0.82f, k);
                Aim();
                yield return null;
            }
            arrived = true;
            SynthAudio.At(SynthAudio.Horn, root.position, 0.8f, 1f, 1500f);
            yield return Say("RESCUE CREW: Over here! Wade out to us, we've got you!");
            Quaternion rest = Quaternion.LookRotation(Quaternion.Euler(0f, 70f, 0f) * heading.normalized);
            float idle = 0f;
            while (!ended)
            {
                idle += Time.deltaTime;
                Float(root, boatStop, Quaternion.Slerp(root.rotation, rest, Time.deltaTime * 0.3f), idle);
                Aim();
                yield return null;
            }
        }

        void Float(Transform root, Vector3 p, Quaternion yaw, float t)
        {
            OceanSurface ocean = OceanSurface.Instance;
            float y = ocean != null ? ocean.HeightAt(p.x, p.z) : StoryKit.SeaLevel;
            Vector3 n = ocean != null ? ocean.NormalAt(p.x, p.z) : Vector3.up;
            n = Vector3.Slerp(Vector3.up, n, 0.6f);
            Vector3 f = Vector3.ProjectOnPlane(yaw * Vector3.forward, n);
            root.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.LookRotation(f, n) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.9f) * 1.5f));
        }

        void Aim()
        {
            if (searchLight == null || pile == null) return;
            searchLight.transform.rotation = Quaternion.LookRotation(pile.position + Vector3.up * 1.5f - searchLight.transform.position);
        }

        static void NavLight(Transform root, Vector3 local, Color c)
        {
            var go = StoryKit.Shape(PrimitiveType.Sphere, "Nav light", root, root.TransformPoint(local), Quaternion.identity, Vector3.one * 0.18f,
                StoryKit.Emissive(c * 0.3f, c * 8f));
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = 6f;
            l.intensity = 1.2f;
        }

        IEnumerator End()
        {
            ended = true;
            ObjectiveManager.Advance(ObjectiveId.ContactEstablished);
            yield return Say("RESCUE CREW: Got you. You're safe now. Let's get you home.");
            GameEvents.ContactEstablished();
            yield return new WaitForSeconds(9f);
            IslandSky.Dusk = 0f;
            GameServices.ResetRun();
            SceneLoader.LoadChapter(ChapterId.MainMenu);
        }
    }
}
