using System.Collections.Generic;
using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Pilote IA : suit la ligne centrale avec sa propre trajectoire, règle sa vitesse pour rester à un écart
    /// visé du joueur (qui oscille : dépassements garantis), double les karts plus lents, va au contact du joueur
    /// selon son agressivité et utilise des objets (carapace devant, banane derrière, champignon).
    /// </summary>
    [RequireComponent(typeof(KartMotor))]
    public class RivalDriver : MonoBehaviour
    {
        public RivalRoster.Pilot Pilot { get; private set; }
        public KartMotor Motor { get; private set; }
        public RouteProgress Progress { get; } = new RouteProgress();
        public bool Finished { get; private set; }
        public float TargetGap { get; private set; }

        RivalRaceDirector director;
        KartInventory itemsSource;
        int index;
        float phase, period, noiseSeed, skill;
        float lane, laneTarget, laneChangeAt;
        float stuckTime, nextItemAt, finishedAt, ramUntil, ramCooldownUntil;
        float baseAcceleration;
        readonly List<GameObject> myTraps = new List<GameObject>();
        Transform[] rollingWheels, steeringWheels;
        Quaternion[] steeringRest;
        KartSpinOut spin;
        float relocateCooldown;
        KartVoice voice;
        float lastGap; bool gapInit;

        public void Init(RivalRoster.Pilot pilot, KartMotor motor, int index, KartInventory playerInventory)
        {
            Pilot = pilot; Motor = motor; this.index = index; itemsSource = playerInventory;
            phase = Random.value * Mathf.PI * 2f;
            period = Random.Range(24f, 42f);
            noiseSeed = Random.value * 100f;
            skill = Random.Range(.97f, 1.07f);   // un peu plus rapides qu'avant : plus dur de rester premier
            baseAcceleration = motor.acceleration;
            nextItemAt = Time.time;   // aucun objet au départ
            FindWheels();
            spin = GetComponent<KartSpinOut>();
            voice = GetComponent<KartVoice>();
        }

        void Start()
        {
            director = RivalRaceDirector.Instance;
            Motor.driveLocked = true;   // immobile jusqu'au GO
        }

        void Update()
        {
            if (!director) director = RivalRaceDirector.Instance;
            if (!director || director.Route == null || !Motor.input) return;
            var route = director.Route;
            var input = default(DriveInput);

            if (!director.RaceStarted)
            {
                Motor.driveLocked = true;
                Motor.input.externalInput = input;
                SpinWheels(0);
                return;
            }
            if (Motor.driveLocked && !Motor.Resetting) Motor.driveLocked = false;

            var player = director.Player;
            float t = Time.time - director.RaceStartTime;
            float playerTop = Mathf.Max(5f, player.EffectiveTopSpeed);   // vitesse max réelle du joueur (VR comprise)
            float scale = Motor.input.XRActive ? Motor.vrSpeedScale : 1f;
            float gap = director.GapToPlayer(this);

            // ---------------- arrivée (route ouverte) : on finit sur l'élan puis on freine
            if (!route.closed && Progress.s >= director.FinishS && !Finished) { Finished = true; finishedAt = Time.time; voice?.Say(KartVoice.Kind.Happy, .8f); }
            var lapMgr = LapRaceManager.Instance;
            if (route.closed && lapMgr && Progress.laps >= lapMgr.totalLaps && Progress.total > 0 && !Finished && director.PlayerFinished) { Finished = true; finishedAt = Time.time; }

            // ---------------- écart visé avec le joueur
            float swing = director.gapSwing * Mathf.Sin(phase + t * Mathf.PI * 2f / period)
                        + 4f * (Mathf.PerlinNoise(noiseSeed, t * .05f) - .5f);
            float start = Mathf.Clamp01((t - 2f) / 10f);          // au départ, chacun garde sa place puis s'étale
            TargetGap = Mathf.Lerp(gap, Pilot.baseGap + swing, start);
            if (director.PlayerFinished) TargetGap = Pilot.baseGap > 0 ? 60f : -60f;

            // ---------------- vitesse : rattrapage élastique autour du rythme du joueur
            float pace = Mathf.Max(director.PlayerSpeedSmoothed, playerTop * .5f);
            float error = TargetGap - gap;
            // pour revenir sur le joueur : jamais plus de +12 % / +20 % de sa vitesse max (plus de « fusées » qui le rattrapent)
            float maxFactor = gap < -80f ? 1.28f : gap < 0f ? 1.18f : 1.08f;
            float wanted = Mathf.Clamp(pace + error * .35f, playerTop * .35f, playerTop * maxFactor) * skill;
            if (t < 3f) wanted = Mathf.Max(wanted, playerTop * .8f);   // vrai départ pour tout le monde
            // juste derrière le joueur : on le rattrape en douceur au lieu de lui rentrer dedans à pleine vitesse
            if (gap < 0f && gap > -14f && Mathf.Abs(Progress.lateral - director.PlayerProgress.lateral) < 2.2f)
                wanted = Mathf.Min(wanted, player.Speed + Mathf.Lerp(1.5f, 6f, Mathf.InverseLerp(-3f, -14f, gap)));
            Motor.topSpeed = wanted / Mathf.Max(.3f, scale);
            Motor.acceleration = baseAcceleration * (error > 15f ? 1.6f : 1.15f);

            // ---------------- trajectoire
            float half = Mathf.Max(1.5f, route.halfWidth - 1.6f);
            UpdateLane(route, half, gap);
            float speed = Motor.Speed;
            float look = 5f + speed * .45f;
            Vector3 aim = route.PointAt(Progress.total + look) + route.RightAt(Progress.total + look) * lane;
            Vector3 pos = Motor.Body.position;
            Vector3 to = Vector3.ProjectOnPlane(aim - pos, Vector3.up);
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            float angle = Vector3.SignedAngle(fwd, to, Vector3.up);
            input.steering = Mathf.Clamp(angle / 26f, -1f, 1f);

            // virage serré devant : on lève le pied
            float turn = route.TurnAhead(Progress.total, 10f + speed * .9f);
            float cornerCap = turn > 75f ? .55f : turn > 45f ? .78f : 1f;
            float limit = Motor.EffectiveTopSpeed * cornerCap;
            if (speed > limit + 5f) input.brake = .6f;
            else if (speed > limit + 1.5f) input.throttle = 0f;
            else input.throttle = Mathf.Abs(angle) > 70f ? .45f : 1f;
            if (Finished) { input.throttle = 0; input.brake = Time.time - finishedAt > 1.5f ? .5f : 0f; }
            if (spin && spin.Spinning) { input.throttle = 0f; input.steering = 0f; }

            // moquerie quand on double le joueur de près
            if (gapInit && lastGap < 0f && gap >= 0f && Mathf.Abs(gap) < 6f) voice?.Say(KartVoice.Kind.Taunt, .35f);
            lastGap = gap; gapInit = true;

            // ---------------- coincé contre un mur
            if (speed < 1.2f && !Motor.Resetting && !Finished) stuckTime += Time.deltaTime; else stuckTime = 0f;
            if (stuckTime > 1.2f && stuckTime < 2.4f) { input.throttle = 0; input.brake = 1; input.steering = -input.steering; }   // marche arrière
            if (stuckTime > 4f) { stuckTime = 0; Motor.BeginReset(); }

            // ---------------- perdu très loin DERRIÈRE : replacé derrière le joueur, hors de sa vue.
            // Jamais devant lui : un kart qui apparaît soudain devant le joueur n'est pas naturel.
            if (!Finished && gap < -220f && !Motor.Resetting && Time.time > relocateCooldown)
            {
                relocateCooldown = Time.time + 4f;
                float back = -Random.Range(75f, 110f);
                if (OutOfPlayerView(route, director.PlayerProgress.total + back)) Relocate(route, back);
            }

            UseItems(gap);
            Motor.input.externalInput = input;
            SpinWheels(input.steering);
        }

        void UpdateLane(RaceRoute route, float half, float gap)
        {
            // trajectoire perso qui change de temps en temps
            if (Time.time > laneChangeAt)
            {
                laneChangeAt = Time.time + Random.Range(2.5f, 6f);
                laneTarget = Random.Range(-half * .75f, half * .75f);
            }
            float target = laneTarget;
            var player = director.Player;
            float myLat = Progress.lateral;

            // au contact du joueur : de temps en temps on vient se frotter à lui (côte à côte), sans lui foncer dedans.
            // Beaucoup plus rare qu'avant, jamais pendant les 10 premières secondes, et seulement pour les pilotes agressifs.
            float pGap = gap;   // >0 : je suis devant
            float pLat = director.PlayerProgress.lateral;
            bool near = Mathf.Abs(pGap) < 7f;
            float raceTime = Time.time - director.RaceStartTime;
            float aggr = Mathf.Max(0f, Pilot.aggression - .35f) * .5f;   // Wario ≈ .3, Harmonie = 0
            if (near && raceTime > 10f && Time.time > ramCooldownUntil && Time.time > ramUntil && Random.value < aggr * Time.deltaTime)
                { ramUntil = Time.time + Random.Range(.8f, 1.6f); ramCooldownUntil = ramUntil + Random.Range(8f, 16f); }
            if (Time.time < ramUntil)
            {
                if (!near) { ramUntil = 0; ramCooldownUntil = Time.time + 6f; }
                else if (pGap > 3f && Pilot.aggression > .8f) target = pLat + Mathf.Sign(myLat - pLat + .01f) * 1.2f;   // devant : lui fait une queue de poisson, sans freiner
                else target = pLat + Mathf.Sign(myLat - pLat + .01f) * 1.55f;   // à côté : coup d'épaule
            }
            else if (near)
            {
                // le reste du temps on laisse de la place au joueur
                float clearance = 2.3f;
                if (Mathf.Abs(target - pLat) < clearance) target = pLat + Mathf.Sign(target - pLat + (myLat >= pLat ? .01f : -.01f)) * clearance;
            }

            // karts plus lents juste devant (IA ou joueur) : on déboîte pour doubler
            float blockLat = float.NaN, best = 14f;
            foreach (var other in director.Rivals)
            {
                if (!other || other == this) continue;
                float ahead = other.Progress.total - Progress.total;
                if (ahead > 0 && ahead < best && Mathf.Abs(other.Progress.lateral - target) < 1.9f && other.Motor.Speed < Motor.Speed + .5f)
                { best = ahead; blockLat = other.Progress.lateral; }
            }
            float pAhead = -gap;
            if (Time.time > ramUntil && pAhead > 0 && pAhead < best && Mathf.Abs(pLat - target) < 1.9f && player.Speed < Motor.Speed - .5f)
            { best = pAhead; blockLat = pLat; }
            if (!float.IsNaN(blockLat))
            {
                float left = blockLat - 2.3f, right = blockLat + 2.3f;
                bool goLeft = Mathf.Abs(left) <= half && (Mathf.Abs(right) > half || Mathf.Abs(left - myLat) < Mathf.Abs(right - myLat));
                target = goLeft ? left : right;
                laneTarget = target;
            }

            target = Mathf.Clamp(target, -half, half);
            lane = Mathf.MoveTowards(lane, target, 3.2f * Time.deltaTime);
        }

        // ---------------------------------------------------------------- objets

        /// <summary>Objet en réserve : les IA n'en ont QUE s'ils passent dans une boîte à objets (comme le joueur).</summary>
        public ItemKind Held { get; private set; } = ItemKind.None;
        float heldAt;

        /// <summary>Appelé par la boîte à objets (TrackZone) quand l'IA la traverse.</summary>
        public bool GiveItem()
        {
            if (Held != ItemKind.None || Finished) return false;
            bool aheadOfPlayer = director && director.GapToPlayer(this) > 0f;
            float r = Random.value;
            Held = aheadOfPlayer ? (r < .45f ? ItemKind.Banana : r < .8f ? ItemKind.GreenShell : ItemKind.Mushroom)
                                 : (r < .45f ? ItemKind.GreenShell : r < .8f ? ItemKind.Mushroom : ItemKind.Banana);
            heldAt = Time.time;
            nextItemAt = Time.time + Random.Range(1.5f, 4f);   // temps de « roulette » avant de pouvoir s'en servir
#if UNITY_EDITOR
            Debug.Log($"[DeVinci Kart] {Pilot.display} prend une boîte : {Held}");
#endif
            return true;
        }

        void UseItems(float gap)
        {
            if (Held == ItemKind.None || Time.time < nextItemAt || Finished || Motor.Resetting || !itemsSource) return;
            var player = director.Player;
            Vector3 d = player.transform.position - transform.position;
            float ahead = Vector3.Dot(d, transform.forward), side = Mathf.Abs(Vector3.Dot(d, transform.right));
            float kept = Time.time - heldAt;
            bool used = false;
            switch (Held)
            {
                case ItemKind.GreenShell:
                    if (itemsSource.boltPrefab && ((ahead > 4f && ahead < 32f && side < 2.5f) || kept > 18f))
                    { Shell(false); used = true; }
                    else if (itemsSource.boltPrefab && ahead < -4f && ahead > -16f && side < 2f && Random.value < .4f)
                    { Shell(true); used = true; }   // vers l'arrière, sur le joueur qui colle au pare-chocs
                    break;
                case ItemKind.Banana:
                    if (itemsSource.trapPrefab && ((ahead < -3f && ahead > -22f && side < 3f) || kept > 14f))
                    {
                        var trap = Instantiate(itemsSource.trapPrefab, transform.position - transform.forward * 1.9f + Vector3.up * .04f, transform.rotation);
                        ItemModels.Reskin(trap, ItemKind.Banana);
                        myTraps.Add(trap);
                        Destroy(trap, 45f);
                        while (myTraps.Count > 2) { if (myTraps[0]) Destroy(myTraps[0]); myTraps.RemoveAt(0); }
                        used = true;
                    }
                    break;
                default:   // champignon
                    if (TargetGap - gap > 8f || kept > 7f) { Motor.ApplyBoost(1.6f); used = true; }
                    break;
            }
            if (used) Held = ItemKind.None;
            nextItemAt = Time.time + (used ? 1.5f : .5f);
        }

        void Shell(bool backward)
        {
            var rot = backward ? transform.rotation * Quaternion.Euler(0, 180, 0) : transform.rotation;
            var bolt = Instantiate(itemsSource.boltPrefab, transform.position + transform.forward * (backward ? -1.7f : 1.6f) + Vector3.up * .45f, rot);
            ItemModels.Reskin(bolt, ItemKind.GreenShell);
            var proj = bolt.GetComponent<KartProjectile>();
            if (proj) proj.Launch(Motor);
        }

        // ---------------------------------------------------------------- divers

        /// <summary>Le point de la piste est-il hors du champ de vision du joueur (derrière lui ou caché) ?</summary>
        bool OutOfPlayerView(RaceRoute route, float d)
        {
            var cam = Camera.main;
            Vector3 p = route.PointAt(d) + Vector3.up;
            if (!cam) return true;
            Vector3 to = p - cam.transform.position;
            if (Vector3.Dot(cam.transform.forward, to.normalized) < .25f) return true;    // derrière / sur le côté
            return Physics.Linecast(cam.transform.position, p, Motor.groundMask, QueryTriggerInteraction.Ignore);   // caché par un bâtiment
        }

        void Relocate(RaceRoute route, float gapFromPlayer)
        {
            float d = director.PlayerProgress.total + gapFromPlayer;
            if (!route.closed) d = Mathf.Clamp(d, 5f, route.length - 5f);
            Vector3 p = route.PointAt(d) + route.RightAt(d) * lane;
            if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out var hit, 10f, Motor.groundMask, QueryTriggerInteraction.Ignore)) p = hit.point + Vector3.up * .05f;
            var rot = Quaternion.LookRotation(route.DirAt(d), Vector3.up);
            Motor.ClearForRescue();
            Motor.Body.position = p; Motor.Body.rotation = rot;
            transform.SetPositionAndRotation(p, rot);
            Motor.SetCheckpoint(p, rot);
            Progress.hint = -1;
            Progress.Update(route, p);
            Progress.AlignTo(route, d);
        }

        void FindWheels()
        {
            var roll = new List<Transform>(); var steer = new List<Transform>();
            if (Motor.visual)
                foreach (var t in Motor.visual.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Tyre rolling pivot") roll.Add(t);
                    else if (t.name == "Tyre steering pivot" && Motor.visual.InverseTransformPoint(t.position).z > 0) steer.Add(t);
                }
            rollingWheels = roll.ToArray(); steeringWheels = steer.ToArray();
            steeringRest = new Quaternion[steeringWheels.Length];
            for (int i = 0; i < steeringWheels.Length; i++) steeringRest[i] = steeringWheels[i].localRotation;
        }

        void SpinWheels(float steer)
        {
            if (rollingWheels == null) return;
            float deg = Vector3.Dot(Motor.Body.linearVelocity, transform.forward) / .28f * Mathf.Rad2Deg * Time.deltaTime;
            foreach (var w in rollingWheels) if (w) w.Rotate(deg, 0, 0, Space.Self);
            for (int i = 0; i < steeringWheels.Length; i++)
                if (steeringWheels[i]) steeringWheels[i].localRotation = steeringRest[i] * Quaternion.Euler(0, steer * 22f, 0);
        }

        void OnDestroy() { foreach (var t in myTraps) if (t) Destroy(t); }
    }
}
