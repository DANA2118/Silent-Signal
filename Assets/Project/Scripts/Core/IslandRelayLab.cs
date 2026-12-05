using System;
using UnityEngine;

namespace SilentSignal
{
    // The scanned terrain cannot be hollowed without replacing its colliders.
    // This interior is joined to the spillway by the entrance interaction.
    sealed class IslandRelayLab
    {
        static readonly Vector3 Origin = new Vector3(1350f, 240f, 0f);
        static readonly Color Concrete = new Color(0.32f, 0.34f, 0.34f);
        static readonly Color Steel = new Color(0.20f, 0.30f, 0.32f);
        static readonly Color Yellow = new Color(0.82f, 0.60f, 0.23f);

        readonly Transform root;
        readonly Renderer[] socketLights = new Renderer[3];
        readonly Light relayLight;
        readonly Transform powerLead;
        readonly Transform radio;
        readonly Transform exit;
        readonly IslandSurvivalEpisode episode;
        bool relayPowered;
        bool distressSent;
        public Vector3 EntryPoint => Origin + new Vector3(0f, 0.08f, 1.3f);
        public Transform Exit => exit;

        public IslandRelayLab(Transform parent, IslandSurvivalEpisode episode, GameObject radioPrefab)
        {
            this.episode = episode;
            var chamber = new GameObject("Station Seven service tunnel and lab");
            root = chamber.transform;
            root.SetParent(parent, false);
            root.position = Origin;
            Block("Service floor", new Vector3(0, -0.15f, 8), new Vector3(6, 0.3f, 16), Concrete);
            Block("Service roof", new Vector3(0, 2.95f, 8), new Vector3(6, 0.24f, 16), Concrete);
            Block("End wall", new Vector3(0, 1.45f, 16), new Vector3(6, 2.9f, 0.22f), Concrete);
            Block("West wall", new Vector3(-3, 1.45f, 8), new Vector3(0.25f, 2.9f, 16), Concrete);
            Block("East wall", new Vector3(3, 1.45f, 8), new Vector3(0.25f, 2.9f, 16), Concrete);
            Block("West tunnel liner", new Vector3(-2.25f, 1.45f, 2.8f), new Vector3(1.45f, 2.9f, 5.6f), Concrete);
            Block("East tunnel liner", new Vector3(2.25f, 1.45f, 2.8f), new Vector3(1.45f, 2.9f, 5.6f), Concrete);
            var hatch = Block("Hatch back to the coast", new Vector3(0, 1.05f, 0.1f), new Vector3(2.9f, 2.1f, 0.24f), Steel);
            exit = hatch.transform;
            Bind(hatch, () => "Return to the coast", episode.ExitLab);
            Sign("EXIT TO COAST", new Vector3(0, 1.7f, 0.24f), 180f);
            Sign("STATION SEVEN  /  SERVICE ACCESS", new Vector3(0, 2.54f, 5.61f), 0f);

            PlaceLight(new Vector3(0, 2.45f, 3), new Color(1f, 0.78f, 0.52f), 4f, 8f);
            PlaceLight(new Vector3(0, 2.5f, 8), new Color(0.68f, 0.79f, 0.85f), 4f, 10f);
            PlaceLight(new Vector3(0, 2.45f, 13.4f), new Color(0.72f, 0.83f, 0.87f), 3.5f, 7f);
            relayLight = PlaceLight(new Vector3(0, 2.45f, 13), new Color(0.50f, 0.93f, 0.65f), 0f, 8f);

            var instruction = Block("Maintenance card", new Vector3(-1.8f, 1.25f, 7), new Vector3(0.9f, 1.1f, 0.15f), Yellow);
            Bind(instruction, () => "Read maintenance card",
                () => GameEvents.Subtitle("MAINTENANCE: Backup power can run one circuit. Patch the lead into B to power the antenna relay.", 7f));
            Sign("MAINTENANCE", new Vector3(-1.8f, 1.57f, 6.91f), 0f);

            Block("Power panel", new Vector3(-1.7f, 1.2f, 9.8f), new Vector3(2.1f, 1.2f, 0.28f), Steel);
            Sign("BACKUP POWER", new Vector3(-1.7f, 1.67f, 9.64f), 0f);
            string[] circuits = { "A  LIGHTS", "B  RELAY", "C  PUMP" };
            for (int i = 0; i < circuits.Length; i++)
            {
                int socket = i;
                var position = new Vector3(-2.37f + i * 0.67f, 1.15f, 9.56f);
                var jack = Block(circuits[i], position, new Vector3(0.46f, 0.32f, 0.18f), Yellow);
                socketLights[i] = jack.GetComponent<Renderer>();
                Bind(jack, () => distressSent ? "" : $"Connect lead to {circuits[socket]}", () => Connect(socket));
                Sign(circuits[i], position + new Vector3(0f, 0.29f, -0.17f), 0f);
            }
            var cable = Block("Backup power lead", new Vector3(-1.7f, 0.79f, 9.55f),
                new Vector3(0.07f, 0.65f, 0.07f), Yellow, false);
            powerLead = cable.transform;

            Block("Communications desk", new Vector3(0, 0.46f, 14.5f), new Vector3(3.4f, 0.92f, 0.85f), Steel);
            var transceiver = Block("Station radio", new Vector3(0, 1.16f, 14.52f), new Vector3(1.10f, 0.48f, 0.56f), Steel);
            radio = transceiver.transform;
            if (radioPrefab != null)
                IslandSurvivalEpisode.FitPropVisual(transceiver, radioPrefab, radio.localScale);
            Bind(transceiver, () => distressSent ? "" : "Check station radio", () =>
                GameEvents.Toast(relayPowered ? "Choose a channel using the radio controls." : "The radio needs antenna relay power."));
            Sign("COMMUNICATIONS", new Vector3(0, 1.9f, 14.2f), 0f);
            var stationLog = Block("Channel log", new Vector3(-1.24f, 1.1f, 14.3f), new Vector3(0.5f, 0.36f, 0.26f), Yellow);
            Bind(stationLog, () => "Read channel log", () =>
                GameEvents.Subtitle("CHANNEL LOG: 1 weather. 2 local instruments. 3 mainland rescue watch. Landing: wreck cove.", 7f));

            for (int i = 1; i <= 3; i++)
            {
                int channel = i;
                var control = Block("Channel " + channel, new Vector3(0.08f + (i - 2) * 0.48f, 1.05f, 13.98f),
                    new Vector3(0.31f, 0.23f, 0.18f), Yellow);
                Sign(channel.ToString(), control.transform.localPosition + new Vector3(0f, 0.13f, -0.1f), 0f);
                Bind(control, () => distressSent ? "" : "Transmit on channel " + channel, () => Transmit(channel));
            }
            chamber.SetActive(false);
        }

        public void SetVisible(bool visible) => root.gameObject.SetActive(visible);

        void Connect(int socket)
        {
            if (distressSent) return;
            relayPowered = socket == 1;
            for (int i = 0; i < socketLights.Length; i++)
                ColorBlock(socketLights[i], i == socket ? Color.green : Yellow);
            powerLead.localPosition = new Vector3(-2.37f + socket * 0.67f, 0.79f, 9.55f);
            relayLight.intensity = relayPowered ? 3f : 0f;
            ObjectiveManager.Set(relayPowered ? ObjectiveId.TuneStationRadio : ObjectiveId.RestoreStationRelay);
            GameEvents.Toast(relayPowered ? "Antenna relay powered. Check the channel log." : "This circuit does not power the antenna.");
        }

        void Transmit(int channel)
        {
            if (distressSent) return;
            if (!relayPowered)
            {
                GameEvents.Toast("No transmission. Power the antenna relay first.");
                return;
            }
            if (channel != 3)
            {
                GameEvents.Toast(channel == 1 ? "Weather broadcast only. No reply." : "Local telemetry. No reply.");
                return;
            }
            distressSent = true;
            episode.DistressAcknowledged();
        }

        GameObject Block(string name, Vector3 position, Vector3 size, Color color, bool collision = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<BoxCollider>().enabled = collision;
            ColorBlock(go.GetComponent<Renderer>(), color);
            return go;
        }

        internal static void ColorBlock(Renderer renderer, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        void Sign(string label, Vector3 position, float yaw)
        {
            var go = new GameObject(label);
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            IslandSurvivalEpisode.WriteSign(go, label, 0.035f);
        }

        Light PlaceLight(Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject("Work light");
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        internal static void Bind(GameObject target, Func<string> prompt, Action interact)
        {
            target.AddComponent<IslandStoryInteraction>().SetAction(prompt, interact);
        }
    }
}
