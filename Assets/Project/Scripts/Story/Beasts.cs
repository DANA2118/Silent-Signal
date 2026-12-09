using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>Shared ground locomotion for the four-legged animals: turn toward a point, step on, refuse cliffs,
    /// water and walls, and pick the walk / trot / run clip that matches the speed.</summary>
    public abstract class Beast : MonoBehaviour
    {
        protected AnimalBody body;
        protected Wildlife w;
        protected AudioSource voice;
        protected float speed;
        float stuck, sidestep = 1f;
        static readonly RaycastHit[] hits = new RaycastHit[8];

        protected Vector3 Pos => transform.position;
        protected float PlayerDistance => StoryKit.Flat(w.PlayerPos - Pos).magnitude;

        protected void Init(Wildlife wildlife, AnimalBody b)
        {
            w = wildlife;
            body = b;
            voice = SynthAudio.Source(transform, null, 1f, false, 3f, 70f, false);
            body.StickToGround();
        }

        protected void Say(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (voice == null || clip == null) return;
            voice.pitch = pitch * Random.Range(0.93f, 1.07f);
            voice.PlayOneShot(clip, volume);
        }

        protected void Face(Vector3 at, float degreesPerSecond)
        {
            Vector3 to = StoryKit.Flat(at - Pos);
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), degreesPerSecond * Time.deltaTime);
        }

        /// <summary>One frame of moving toward target at spd (m/s). Returns false when the way is blocked this frame
        /// (it then edges round to one side and tries again).</summary>
        protected bool Step(Vector3 target, float spd, float turn = 260f)
        {
            speed = spd;
            Vector3 to = StoryKit.Flat(target - Pos);
            if (to.sqrMagnitude < 0.04f) { speed = 0f; return true; }
            Quaternion want = Quaternion.LookRotation(to.normalized);
            if (stuck > 0f) want *= Quaternion.Euler(0f, 70f * sidestep, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turn * Time.deltaTime);
            Vector3 f = transform.forward;
            float ahead = Mathf.Max(1.2f, spd * 0.35f);
            if (!Passable(Pos, Pos + f * ahead))
            {
                stuck = 0.8f;
                if (Random.value < 0.02f) sidestep = -sidestep;
                speed = 0f;
                body.StickToGround();
                return false;
            }
            stuck = Mathf.Max(0f, stuck - Time.deltaTime);
            transform.position += f * spd * Time.deltaTime;
            body.StickToGround();
            return true;
        }

        /// <summary>Ground a four-legged animal can cross: no drop or wall over ~1 m in the next stride, no water, and
        /// nothing solid (a hut, the tower pad, a rock face) in the way at chest height.</summary>
        protected bool Passable(Vector3 from, Vector3 to)
        {
            if (!StoryKit.Ground(to.x, to.z, out RaycastHit h)) return false;
            if (h.point.y < StoryKit.SeaLevel + 0.2f) return false;
            float dh = h.point.y - from.y, dist = StoryKit.Flat(to - from).magnitude;
            if (Mathf.Abs(dh) > Mathf.Max(0.9f, dist * 1.1f)) return false;
            Vector3 chest = from + Vector3.up * 0.55f, dir = to + Vector3.up * 0.55f - chest;
            int n = Physics.RaycastNonAlloc(chest, dir.normalized, hits, dir.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = hits[i].collider;
                if (c is CharacterController || c.GetComponentInParent<AnimalBody>() != null) continue;
                if (StoryKit.IsTerrain(c) && hits[i].normal.y > 0.6f) continue;   // just the slope itself
                return false;
            }
            return true;
        }

        /// <summary>Plays the locomotion clip for the current speed, its rate matched to how fast the body moves.</summary>
        protected void Gait(AnimationClip idle, AnimationClip walk, float walkSpeed, AnimationClip trot, float trotSpeed,
            AnimationClip run, float runSpeed)
        {
            if (speed < 0.15f) { body.Play(idle, 0.3f); return; }
            if (speed < (walkSpeed + trotSpeed) * 0.5f || trot == null) { body.Play(walk, 0.25f, Mathf.Clamp(speed / walkSpeed, 0.6f, 1.6f)); return; }
            if (speed < (trotSpeed + runSpeed) * 0.5f || run == null) { body.Play(trot, 0.2f, Mathf.Clamp(speed / trotSpeed, 0.7f, 1.5f)); return; }
            body.Play(run, 0.15f, Mathf.Clamp(speed / runSpeed, 0.75f, 1.4f));
        }
    }

    // ====================================================================== boar

    /// <summary>A wild boar: grazes its ground, watches and listens for him, charges when it has him; in the last act
    /// hunts him down to the cove, circles the fire and flees the boat.</summary>
    public class Boar : Beast
    {
        enum S { Graze, Wander, Alert, Charge, Recover, Return, Stalk, Circle, Flee, Gone }
        S state;
        public float Awareness { get; private set; }
        public bool Hunting => hunter;
        bool hunter;
        Vector3 home, goal, fleeFrom;
        float roam, timer, cooldown, chargeTime, nextGrunt, nextSnort;
        float circleSign = 1f;
        bool hitThisCharge;
        AudioSource hooves;
        AnimationClip idleA, idleB, idleC, walk, trot, run, sprint, alert, attack, shake;
        static Boar charger;   // one boar at a time dashes at him (on the trail, and at the fire)
        static readonly System.Collections.Generic.List<Boar> all = new System.Collections.Generic.List<Boar>();
        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() { all.Remove(this); if (charger == this) charger = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBoars() { all.Clear(); charger = null; }

        /// <summary>Nudge apart from any other boar closer than a body length, so a pack never stacks into one.</summary>
        void Separate()
        {
            foreach (Boar o in all)
            {
                if (o == this) continue;
                Vector3 away = StoryKit.Flat(Pos - o.Pos);
                float m = away.magnitude;
                if (m > 1.7f) continue;
                Vector3 push = (m > 0.01f ? away / m : transform.right) * (1.7f - m) * Mathf.Min(1f, Time.deltaTime * 4f);
                if (Passable(Pos, Pos + push.normalized * 0.6f)) transform.position += push;
            }
        }

        const float WalkSpeed = 1.1f, TrotSpeed = 2.8f, RunSpeed = 5.2f;

        public static Boar Spawn(Wildlife w, Transform parent, Vector3 at, float yaw, Vector3 home, float roam, bool hunter = false)
        {
            AnimalBody b = AnimalBody.Create("boar", parent, at, yaw, Random.Range(1.35f, 1.55f));
            if (b == null) return null;
            var boar = b.gameObject.AddComponent<Boar>();
            boar.Init(w, b);
            boar.home = home;
            boar.roam = roam;
            boar.hunter = hunter;
            StoryArt.Animal k = b.Kind;
            boar.idleA = k.Clip("idle_eat_grazing_01");
            boar.idleB = k.Clip("idle_eat_look_around_01", "idle_eat_grazing_01");
            boar.idleC = k.Clip("idle_smell_01", "idle_eat_grazing_01");
            boar.walk = k.Clip("wild_boar_walk_fwd_01");
            boar.trot = k.Clip("wild_boar_trot_fwd_01");
            boar.run = k.Clip("wild_boar_run_fwd_01");
            boar.sprint = k.Clip("wild_boar_sprint_fwd_01", "wild_boar_run_fwd_01");
            boar.alert = k.Clip("idle_alerted_bark_01");
            boar.attack = k.Clip("wild_boar_attack_02");
            boar.shake = k.Clip("idle_shake_head_01", "idle_alerted_bark_01");
            boar.hooves = SynthAudio.Source(b.transform, SynthAudio.Hooves, 0f, true, 3f, 50f);
            boar.state = hunter ? S.Stalk : S.Graze;
            boar.timer = Random.Range(2f, 8f);
            boar.circleSign = Random.value < 0.5f ? -1f : 1f;
            boar.nextGrunt = Time.time + Random.Range(2f, 10f);
            if (hunter) boar.Awareness = 1f;
            return boar;
        }

        public void JoinHunt() { hunter = true; Awareness = 1f; state = S.Stalk; cooldown = Random.Range(1f, 3f); }

        public void Stare(float seconds) { state = S.Alert; timer = seconds; body.Play(alert, 0.15f); }

        public void Startle(Vector3 fire)
        {
            fleeFrom = fire;
            state = S.Flee;
            timer = 1.8f;
            Say(SynthAudio.BoarSqueal, 0.7f, 1.1f);
        }

        public void Flee(Vector3 from)
        {
            fleeFrom = from;
            state = S.Flee;
            timer = 7f;
            hunter = false;
            Awareness = 0f;
            Say(SynthAudio.BoarSqueal, 1f, Random.Range(1.05f, 1.25f));
        }

        public void Reset(Vector3 player)
        {
            if (state == S.Gone) return;
            if (charger == this) charger = null;
            if (!hunter)
            {
                transform.position = home;
                Awareness = 0f;
                state = S.Graze;
                timer = 4f;
            }
            else
            {
                Vector3 back = StoryKit.Flat(Pos - player);
                back = back.sqrMagnitude > 1f ? back.normalized : Vector3.forward;
                Vector3 p = player + back * 38f;
                if (StoryKit.Ground(p.x, p.z, out RaycastHit h) && h.point.y > StoryKit.SeaLevel + 0.3f) transform.position = h.point;
                state = S.Stalk;
                cooldown = 5f;
            }
            body.StickToGround();
        }

        void Update()
        {
            if (w == null || w.Player == null || state == S.Gone) return;
            float dt = Time.deltaTime;
            cooldown -= dt;
            timer -= dt;
            float d = PlayerDistance;
            if (!hunter) Sense(d, dt);

            switch (state)
            {
                case S.Graze:
                    speed = 0f;
                    body.Play(timer % 9f > 6f ? idleB : timer % 9f > 3f ? idleC : idleA, 0.4f);
                    if (timer <= 0f)
                    {
                        Vector2 r = Random.insideUnitCircle * roam;
                        goal = home + new Vector3(r.x, 0f, r.y);
                        state = S.Wander;
                        timer = 12f;
                    }
                    if (Awareness > 0.35f) EnterAlert();
                    break;
                case S.Wander:
                    if (!Step(goal, WalkSpeed, 120f) && timer < 8f) timer = 0f;
                    Gait(idleA, walk, WalkSpeed, trot, TrotSpeed, run, RunSpeed);
                    if (StoryKit.Flat(goal - Pos).magnitude < 0.6f || timer <= 0f) { state = S.Graze; timer = Random.Range(5f, 12f); }
                    if (Awareness > 0.35f) EnterAlert();
                    break;
                case S.Alert:
                    speed = 0f;
                    Face(w.PlayerPos, 200f);
                    body.Play(alert, 0.2f);
                    body.StickToGround();
                    if (hunter) { if (timer <= 0f) { if (charger == null || charger == this) { charger = this; StartCharge(); } else state = S.Stalk; } break; }
                    if (Awareness >= 1f) { StartCharge(); w.Spotted(this); }
                    else if (Awareness < 0.15f) { state = S.Graze; timer = 3f; }
                    break;
                case S.Charge:
                    Charge(d, dt);
                    break;
                case S.Recover:
                    speed = 0f;
                    body.Play(shake, 0.25f);
                    Face(w.PlayerPos, 90f);
                    body.StickToGround();
                    if (timer <= 0f)
                    {
                        if (hunter) { state = w.Now == Wildlife.Phase.Defend ? S.Circle : S.Stalk; cooldown = Random.Range(2.5f, 4.5f); }
                        else { state = S.Return; Awareness = Mathf.Min(Awareness, 0.5f); }
                    }
                    break;
                case S.Return:
                    Step(home, TrotSpeed * 0.8f, 160f);
                    Gait(idleA, walk, WalkSpeed, trot, TrotSpeed, run, RunSpeed);
                    if (StoryKit.Flat(home - Pos).magnitude < 1.5f) { state = S.Graze; timer = Random.Range(4f, 9f); }
                    if (Awareness >= 1f) { StartCharge(); w.Spotted(this); }
                    break;
                case S.Stalk:
                    Stalk(d);
                    break;
                case S.Circle:
                    Circle(d);
                    break;
                case S.Flee:
                    Vector3 away = StoryKit.Flat(Pos - fleeFrom);
                    away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
                    Step(Pos + away * 10f, RunSpeed * 1.1f, 300f);
                    Gait(idleA, walk, WalkSpeed, trot, TrotSpeed, sprint, RunSpeed);
                    if (timer <= 0f)
                    {
                        if (w.Now == Wildlife.Phase.Over) { state = S.Gone; gameObject.SetActive(false); }
                        else state = hunter ? (w.Now == Wildlife.Phase.Defend ? S.Circle : S.Stalk) : S.Return;
                    }
                    break;
            }

            hooves.volume = Mathf.MoveTowards(hooves.volume, speed > 3.5f ? 0.8f : 0f, dt * 3f);
            if (Time.time > nextGrunt && state != S.Charge)
            {
                nextGrunt = Time.time + Random.Range(5f, 12f);
                Say(SynthAudio.BoarGrunt, state == S.Graze || state == S.Wander ? 0.55f : 0.9f);
            }
        }

        void EnterAlert()
        {
            state = S.Alert;
            if (Time.time > nextSnort) { nextSnort = Time.time + 6f; Say(SynthAudio.BoarBark, 0.9f); }
        }

        /// <summary>Calm boars only: sight (forward cone, cut by anything solid) and hearing (his footfalls).</summary>
        void Sense(float d, float dt)
        {
            if (w.Busy && state != S.Charge) return;
            bool sneaking = PlayerSneak.Sneaking, running = w.PlayerRunning, moving = w.PlayerSpeed > 0.4f;
            float sight = sneaking ? 9f : running ? 26f : 20f;
            float gain = 0f;
            if (d < sight && !w.PlayerOutOfReach(Pos))
            {
                Vector3 to = StoryKit.Flat(w.PlayerPos - Pos);
                bool cone = d < 3.5f || Vector3.Angle(transform.forward, to) < 65f;
                if (cone && w.Clear(Pos + Vector3.up * 0.7f, w.PlayerChest))
                    gain += Mathf.Lerp(1.5f, 0.3f, d / sight) * (moving ? 1f : 0.55f);
            }
            float hear = running ? 18f : sneaking ? 2.5f : moving ? 8f : 3f;
            if (d < hear) gain += Mathf.Lerp(1.1f, 0.25f, d / hear);
            Awareness = gain > 0f ? Mathf.Min(1f, Awareness + gain * dt) : Mathf.Max(0f, Awareness - 0.16f * dt);
        }

        void StartCharge()
        {
            state = S.Charge;
            chargeTime = 0f;
            hitThisCharge = false;
            Say(SynthAudio.BoarSqueal, 1f);
        }

        void Charge(float d, float dt)
        {
            chargeTime += dt;
            bool defend = w.Now == Wildlife.Phase.Defend;
            Transform pile = RescueEnding.Active != null ? RescueEnding.Active.Pile : null;
            float top = hunter ? 5.9f : 6.2f;
            float spd = Mathf.Lerp(TrotSpeed, top, Mathf.Clamp01(chargeTime / 0.7f));
            // Aim a little ahead of where he's going, so running straight away doesn't simply work.
            Vector3 lead = w.PlayerPos + StoryKit.Flat(w.Player.forward) * Mathf.Min(w.PlayerSpeed, 5f) * 0.25f;
            Step(lead, spd, hitThisCharge ? 40f : 300f);
            Gait(alert, walk, WalkSpeed, trot, TrotSpeed, sprint, RunSpeed);

            if (!hitThisCharge && d < 1.45f && Mathf.Abs(w.PlayerPos.y - Pos.y) < 1.4f && !w.PlayerOutOfReach(Pos))
            {
                hitThisCharge = true;
                body.Play(attack, 0.08f, 1f, true);
                w.Gored(this, hunter ? 14f : 18f);
                timer = 0.9f;   // carry on through him, then pull up
            }
            bool fireScares = defend && pile != null && StoryKit.Flat(pile.position - Pos).magnitude < 6.5f &&
                              StoryKit.Flat(pile.position - w.PlayerPos).magnitude < 9f;
            bool lost = !hunter && (StoryKit.Flat(Pos - home).magnitude > roam + 30f || w.PlayerOutOfReach(Pos));
            if (fireScares)
            {
                Say(SynthAudio.BoarBark, 1f);
                Startle(pile.position);
                if (charger == this) charger = null;
                return;
            }
            if ((hitThisCharge && timer <= 0f) || chargeTime > (hunter ? 4.2f : 6f) || lost || (hunter && w.PlayerOutOfReach(Pos)))
            {
                state = S.Recover;
                timer = hunter ? Random.Range(1.6f, 2.6f) : 2.5f;
                if (charger == this) charger = null;
            }
        }

        void Stalk(float d)
        {
            if (w.Now == Wildlife.Phase.Defend) { state = S.Circle; return; }
            // Fallen far behind and out of sight: it cuts through the scrub and turns up behind him again.
            if (d > 55f && !Visible())
            {
                Vector3 back = -StoryKit.Flat(w.Player.forward).normalized;
                Vector3 p = w.PlayerPos + back * 30f + Vector3.Cross(Vector3.up, back) * Random.Range(-6f, 6f);
                if (StoryKit.Ground(p.x, p.z, out RaycastHit h) && h.point.y > StoryKit.SeaLevel + 0.4f && h.normal.y > 0.7f)
                {
                    transform.position = h.point;
                    body.StickToGround();
                }
            }
            float pace = d > 25f ? RunSpeed * 0.9f : TrotSpeed * 1.15f;
            if (w.PlayerOutOfReach(Pos) && d < 4f) { speed = 0f; Face(w.PlayerPos, 200f); body.Play(alert, 0.2f); return; }
            // Far off, it follows his trail (the path down to the cove) rather than a straight line into a cliff.
            Vector3 goal = d > 12f ? TrailToward(w.PlayerPos) : w.PlayerPos;
            bool mine = charger == null || charger == this;
            if (!mine && d < 9f)
            {
                // Another one is going for him: this one keeps pace off his flank, grunting, waiting its turn.
                Vector3 side = StoryKit.Flat(Pos - w.PlayerPos);
                side = side.sqrMagnitude > 0.01f ? side.normalized : transform.right;
                goal = w.PlayerPos + Quaternion.Euler(0f, 25f * circleSign, 0f) * side * 7.5f;
                pace = Mathf.Max(w.PlayerSpeed, TrotSpeed * 0.8f);
            }
            if (!Step(goal, pace, 220f)) blocked += Time.deltaTime; else blocked = Mathf.Max(0f, blocked - Time.deltaTime);
            // Wedged against rock where he can't see: it finds another way round and turns up on the trail behind him.
            if (blocked > 1.5f && (d > 18f || !Visible()))
            {
                blocked = 0f;
                Vector3 back = -StoryKit.Flat(w.Player.forward).normalized;
                Vector3 p = w.PlayerPos + back * Mathf.Clamp(d * 0.7f, 16f, 26f);
                if (StoryKit.Ground(p.x, p.z, out RaycastHit h) && h.point.y > StoryKit.SeaLevel + 0.4f && h.normal.y > 0.7f
                    && !Visible(h.point))
                {
                    transform.position = h.point;
                    body.StickToGround();
                }
            }
            Separate();
            Gait(alert, walk, WalkSpeed, trot, TrotSpeed, run, RunSpeed);
            if (d < 15f && cooldown <= 0f && !w.Busy && mine) { charger = this; StartCharge(); }
        }

        float blocked;

        /// <summary>The next point of the return trail from here toward him, or him once it's on his stretch.</summary>
        Vector3 TrailToward(Vector3 player)
        {
            Vector2[] r = StationSeven.ReturnRoute;
            int iMe = 0, iHim = 0;
            float dMe = float.MaxValue, dHim = float.MaxValue;
            for (int i = 0; i < r.Length; i++)
            {
                float a = (new Vector2(Pos.x, Pos.z) - r[i]).sqrMagnitude, b = (new Vector2(player.x, player.z) - r[i]).sqrMagnitude;
                if (a < dMe) { dMe = a; iMe = i; }
                if (b < dHim) { dHim = b; iHim = i; }
            }
            if (iMe == iHim || dMe > 30f * 30f) return player;
            int next = iMe + (iHim > iMe ? 1 : -1);
            // Already at the waypoint: aim at the one after.
            if ((new Vector2(Pos.x, Pos.z) - r[iMe]).sqrMagnitude < 9f) iMe = next;
            Vector2 t = r[iMe];
            return StoryKit.Ground(t.x, t.y, out RaycastHit h) ? h.point : new Vector3(t.x, Pos.y, t.y);
        }

        void Circle(float d)
        {
            Transform pile = RescueEnding.Active != null ? RescueEnding.Active.Pile : null;
            if (pile == null) { state = S.Stalk; return; }
            Vector3 c = pile.position;
            Vector3 from = StoryKit.Flat(Pos - c);
            float r = from.magnitude;
            if (r < 0.1f) from = Vector3.forward;
            // Left far behind (he ran to the cove ahead of them): it arrives at the edge of the firelight unseen.
            if (r > 40f && !Visible())
            {
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(15f, 19f);
                Vector3 p = c + new Vector3(o.x, 0f, o.y);
                if (StoryKit.Ground(p.x, p.z, out RaycastHit h) && h.point.y > StoryKit.SeaLevel + 0.3f && h.normal.y > 0.7f && !Visible(h.point))
                {
                    transform.position = h.point;
                    body.StickToGround();
                    return;
                }
            }
            Vector3 radial = from.normalized, tangent = Vector3.Cross(Vector3.up, radial) * circleSign;
            Vector3 target = c + radial * 13f + tangent * 4f;
            Step(target, r < 9f ? TrotSpeed * 1.2f : WalkSpeed * 1.6f, 200f);
            Separate();
            Gait(idleA, walk, WalkSpeed, trot, TrotSpeed, run, RunSpeed);
            if (Random.value < 0.003f) circleSign = -circleSign;
            // One at a time they try their luck: always if he strays from the fire, now and then if he doesn't.
            bool strayed = StoryKit.Flat(w.PlayerPos - c).magnitude > 11f;
            if (cooldown <= 0f && (charger == null || charger == this) && d < 20f && (strayed || Random.value < 0.004f))
            {
                charger = this;
                StartCharge();
            }
        }

        bool Visible() => Visible(Pos);

        static bool Visible(Vector3 at)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(at + Vector3.up * 0.5f);
            return v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
        }
    }

    // ====================================================================== snake

    /// <summary>A big snake coiled in the grass by a path: rears and hisses when he comes near, strikes if he
    /// keeps coming, then slides off a few metres and settles again. It never chases.</summary>
    public class Snake : Beast
    {
        enum S { Coiled, Warn, Strike, Retreat }
        S state;
        float timer, close, cooldown, nextHiss;
        bool bit;
        AnimationClip idle, rise, hiss, strike, slide;

        public static Snake Spawn(Wildlife w, Transform parent, Vector3 at, float yaw)
        {
            AnimalBody b = AnimalBody.Create("anaconda", parent, at, yaw, 3.6f);
            if (b == null) return null;
            var s = b.gameObject.AddComponent<Snake>();
            s.Init(w, b);
            StoryArt.Animal k = b.Kind;
            s.idle = k.Clip("AnacondaALL_Idle2", "AnacondaALL_Idle");
            s.rise = k.Clip("AnacondaALL_Rise2", "AnacondaALL_Rise");
            s.hiss = k.Clip("AnacondaALL_Hiss");
            s.strike = k.Clip("AnacondaALL_Strike2", "AnacondaALL_Strike");
            s.slide = k.Clip("AnacondaALL_WalkSLow", "AnacondaALL_Sneaky");
            b.Play(s.idle, 0f);
            return s;
        }

        void Update()
        {
            if (w == null || w.Player == null) return;
            float d = PlayerDistance, dt = Time.deltaTime;
            timer -= dt;
            cooldown -= dt;
            switch (state)
            {
                case S.Coiled:
                    body.Play(idle, 0.4f);
                    if (d < 6.5f && cooldown <= 0f) { state = S.Warn; timer = 0f; body.Play(rise, 0.2f); w.SnakeWarning(); }
                    break;
                case S.Warn:
                    Face(w.PlayerPos, 60f);
                    if (body.Current == rise && body.ClipDone) body.Play(hiss, 0.25f);
                    if (Time.time > nextHiss) { nextHiss = Time.time + 2.3f; Say(SynthAudio.Hiss, 0.9f); }
                    close = d < 2.4f ? close + dt : 0f;
                    if (close > 0.45f) { state = S.Strike; timer = 1.2f; bit = false; body.Play(strike, 0.06f, 1.3f, true); }
                    else if (d > 9f) { state = S.Coiled; body.Play(idle, 0.5f); }
                    break;
                case S.Strike:
                    Face(w.PlayerPos, 240f);
                    if (!bit && timer < 0.85f)
                    {
                        bit = true;
                        if (d < 2.9f) w.SnakeBite(Pos);
                    }
                    if (timer <= 0f) { state = S.Retreat; timer = 3.5f; }
                    break;
                case S.Retreat:
                    Vector3 away = StoryKit.Flat(Pos - w.PlayerPos).normalized;
                    Step(Pos + away * 5f, 0.9f, 90f);
                    body.Play(slide, 0.3f);
                    if (timer <= 0f) { state = S.Coiled; cooldown = 5f; }
                    break;
            }
        }
    }

    // ====================================================================== deer

    /// <summary>A stag grazing the open ground: lifts its head when he's near and bolts if he comes on or runs.</summary>
    public class Stag : Beast
    {
        float timer;
        bool fleeing;
        Vector3 goal;
        AnimationClip idle, run;

        public static Stag Spawn(Wildlife w, Transform parent, Vector3 at, float yaw)
        {
            AnimalBody b = AnimalBody.Create("stag", parent, at, yaw, Random.Range(1.9f, 2.2f));
            if (b == null) return null;
            var s = b.gameObject.AddComponent<Stag>();
            s.Init(w, b);
            s.idle = b.Kind.Clip("idle");
            s.run = b.Kind.Clip("run");
            b.Play(s.idle, 0f, Random.Range(0.85f, 1.1f));
            return s;
        }

        void Update()
        {
            if (w == null || w.Player == null) return;
            float d = PlayerDistance;
            timer -= Time.deltaTime;
            if (!fleeing)
            {
                speed = 0f;
                body.Play(idle, 0.4f);
                body.StickToGround();
                if (d < 30f && w.Clear(Pos + Vector3.up * 1.4f, w.PlayerChest)) w.DeerSeen();
                float startle = w.PlayerRunning ? 28f : PlayerSneak.Sneaking ? 7f : 15f;
                if (d < startle || w.Now == Wildlife.Phase.Hunt && d < 35f)
                {
                    fleeing = true;
                    timer = 6f;
                    Vector3 away = StoryKit.Flat(Pos - w.PlayerPos).normalized;
                    goal = Pos + Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away * 40f;
                    SynthAudio.At(SynthAudio.Hooves, Pos, 0.8f, 1.2f, 60f);
                }
                return;
            }
            Step(goal, 7.5f, 220f);
            if (speed > 0.1f) body.Play(run, 0.15f, Mathf.Clamp(speed / 7.5f, 0.8f, 1.3f)); else body.Play(idle, 0.3f);
            if (timer <= 0f || StoryKit.Flat(goal - Pos).magnitude < 2f) { fleeing = false; timer = 3f; }
        }
    }

    // ====================================================================== bird

    /// <summary>A robin hopping on the ground: sings now and then, and clatters off into the air when he comes close.</summary>
    public class Bird : Beast
    {
        Vector3 home, flyDir;
        float timer, nextSong;
        bool flying;
        AnimationClip idle, hop, fly;

        public static Bird Spawn(Wildlife w, Transform parent, Vector3 at)
        {
            AnimalBody b = AnimalBody.Create("robin", parent, at, Random.Range(0f, 360f), 0.24f, 0f, pinRoot: false);
            if (b == null) return null;
            var s = b.gameObject.AddComponent<Bird>();
            s.Init(w, b);
            s.home = at;
            s.idle = b.Kind.Clip("land_idle_A1", "land_idle");
            s.hop = b.Kind.Clip("land_hop_1");
            s.fly = b.Kind.Clip("air_fly_A0", "air_fly");
            b.Play(s.idle, 0f);
            s.nextSong = Time.time + Random.Range(3f, 15f);
            return s;
        }

        void Update()
        {
            if (w == null || w.Player == null) return;
            float d = PlayerDistance, dt = Time.deltaTime;
            timer -= dt;
            if (flying)
            {
                transform.position += (flyDir * 5f + Vector3.up * 2.4f) * dt;
                if (timer <= 0f)
                {
                    // Gone into the trees; later another settles where it was, once he has moved on.
                    if (d > 25f && Random.value < 0.01f)
                    {
                        flying = false;
                        transform.position = home;
                        body.StickToGround();
                        body.Play(idle, 0f);
                    }
                    else body.Model.gameObject.SetActive(false);
                }
                return;
            }
            if (!body.Model.gameObject.activeSelf) body.Model.gameObject.SetActive(true);
            if (timer <= 0f)
            {
                // A hop or two, a look round.
                timer = Random.Range(1.5f, 4f);
                if (Random.value < 0.5f)
                {
                    transform.rotation *= Quaternion.Euler(0f, Random.Range(-90f, 90f), 0f);
                    Vector3 p = transform.position + transform.forward * 0.12f;
                    if (StoryKit.Flat(p - home).magnitude < 1.5f) transform.position = p;
                    body.Play(hop, 0.05f, 1f, true);
                }
                else body.Play(idle, 0.2f);
                body.StickToGround(0.2f);
            }
            if (Time.time > nextSong && d < 30f)
            {
                nextSong = Time.time + Random.Range(6f, 16f);
                Say(SynthAudio.Birdsong, 0.35f, Random.Range(0.9f, 1.15f));
            }
            if (d < (w.PlayerRunning ? 9f : PlayerSneak.Sneaking ? 2.5f : 5f) || w.Now == Wildlife.Phase.Hunt && d < 12f)
            {
                flying = true;
                timer = 4f;
                flyDir = (StoryKit.Flat(Pos - w.PlayerPos).normalized + Random.insideUnitSphere * 0.3f).normalized;
                flyDir.y = 0f;
                transform.rotation = Quaternion.LookRotation(flyDir);
                body.Play(fly, 0.05f);
                Say(SynthAudio.WingFlap, 0.6f);
            }
        }
    }
}
