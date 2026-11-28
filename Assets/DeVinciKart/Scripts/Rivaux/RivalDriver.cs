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

        public void Init(RivalRoster.Pilot pilot, KartMotor motor, int index, KartInventory playerInventory)
        {
            Pilot = pilot; Motor = motor; this.index = index; itemsSource = playerInventory;
            phase = Random.value * Mathf.PI * 2f;
            period = Random.Range(24f, 42f);
            noiseSeed = Random.value * 100f;
            skill = Random.Range(.92f, 1.04f);
            baseAcceleration = motor.acceleration;
            nextItemAt = Time.time + Random.Range(10f, 20f);
            FindWheels();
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
            if (!route.closed && Progress.s >= route.length - 1f && !Finished) { Finished = true; finishedAt = Time.time; }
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
            float maxFactor = gap < -60f ? 1.75f : 1.4f;
            float wanted = Mathf.Clamp(pace + error * .35f, playerTop * .35f, playerTop * maxFactor) * skill;
            if (t < 3f) wanted = Mathf.Max(wanted, playerTop * .8f);   // vrai départ pour tout le monde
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

            // ---------------- coincé contre un mur
            if (speed < 1.2f && !Motor.Resetting && !Finished) stuckTime += Time.deltaTime; else stuckTime = 0f;
            if (stuckTime > 1.2f && stuckTime < 2.4f) { input.throttle = 0; input.brake = 1; input.steering = -input.steering; }   // marche arrière
            if (stuckTime > 4f) { stuckTime = 0; Motor.BeginReset(); }

            // ---------------- perdu très loin : replacé hors de vue près du joueur
            if (!Finished && Mathf.Abs(gap) > 260f && !Motor.Resetting) Relocate(route, Pilot.baseGap > 0 ? 90f : -90f);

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

            // au contact du joueur : on se rabat sur lui (coups d'épaule, tamponnages)
            float pGap = gap;   // >0 : je suis devant
            float pLat = director.PlayerProgress.lateral;
            bool near = Mathf.Abs(pGap) < 9f;
            if (near && Time.time > ramCooldownUntil && Time.time > ramUntil && Random.value < Pilot.aggression * Time.deltaTime * 1.6f)
                { ramUntil = Time.time + Random.Range(1.2f, 2.5f); ramCooldownUntil = ramUntil + Random.Range(1.5f, 4f) / Mathf.Max(.3f, Pilot.aggression); }
            if (Time.time < ramUntil)
            {
                if (!near) { ramUntil = 0; ramCooldownUntil = Time.time + 2f; }
                else if (pGap > 2.5f) target = pLat;                       // devant : on lui bloque la route
                else target = pLat + Mathf.Sign(myLat - pLat + .01f) * .4f; // à côté / derrière : on vient le pousser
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

        void UseItems(float gap)
        {
            if (Time.time < nextItemAt || Finished || Motor.Resetting || !itemsSource) return;
            var player = director.Player;
            Vector3 d = player.transform.position - transform.position;
            float ahead = Vector3.Dot(d, transform.forward), side = Mathf.Abs(Vector3.Dot(d, transform.right));
            bool used = false;
            if (ahead > 4f && ahead < 32f && side < 2.5f && itemsSource.boltPrefab && Random.value < .7f)
            {
                var bolt = Instantiate(itemsSource.boltPrefab, transform.position + transform.forward * 1.6f + Vector3.up * .45f, transform.rotation);
                ItemModels.Reskin(bolt, ItemKind.GreenShell);
                var proj = bolt.GetComponent<KartProjectile>();
                if (proj) proj.Launch(Motor);
                used = true;
            }
            else if (ahead < -3f && ahead > -22f && side < 3f && itemsSource.trapPrefab)
            {
                var trap = Instantiate(itemsSource.trapPrefab, transform.position - transform.forward * 1.9f + Vector3.up * .04f, transform.rotation);
                ItemModels.Reskin(trap, ItemKind.Banana);
                myTraps.Add(trap);
                Destroy(trap, 45f);
                while (myTraps.Count > 2) { if (myTraps[0]) Destroy(myTraps[0]); myTraps.RemoveAt(0); }
                used = true;
            }
            else if (TargetGap - gap > 12f && Random.value < .5f)
            {
                Motor.ApplyBoost(1.6f);
                used = true;
            }
            nextItemAt = Time.time + (used ? Random.Range(9f, 18f) : Random.Range(1.5f, 3f));
        }

        // ---------------------------------------------------------------- divers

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
