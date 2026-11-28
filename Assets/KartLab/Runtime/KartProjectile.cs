using UnityEngine;

namespace KartLab
{
    /// <summary>
    /// Carapace verte (et tir de glace) : roule au ras de la piste en suivant le relief,
    /// rebondit sur les murs, touche le premier kart rencontré.
    /// Le lanceur n'est pas touché tant que la carapace n'a pas rebondi.
    /// </summary>
    public class KartProjectile : MonoBehaviour
    {
        [Tooltip("Vitesse de base (m/s).")]
        public float speed = 30;
        public float lifetime = 6;
        public int maxBounces = 3;
        public bool ice;
        public Transform spinningArt;
        [Tooltip("Rayon de collision de la carapace (m).")]
        public float radius = .25f;
        [Tooltip("Hauteur du centre de la carapace au-dessus de la piste (m).")]
        public float rideHeight = .25f;
        [Tooltip("La carapace va toujours au moins aussi vite que le kart qui la lance, plus cette marge (m/s).")]
        public float minRelativeSpeed = 14f;
        [Tooltip("Gravité quand la carapace tombe (bord de piste, saut).")]
        public float gravity = 25f;

        public int BounceCount { get; private set; }

        KartMotor owner;
        float launched, currentSpeed, verticalSpeed;
        bool launchedOnce;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Awake() { currentSpeed = speed; launched = Time.time; }

        public void Launch(KartMotor source)
        {
            owner = source;
            launched = Time.time;
            launchedOnce = true;

            // Toujours à plat : la carapace roule sur la piste, elle ne vole pas.
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = source ? source.transform.forward : Vector3.forward;
            transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);

            currentSpeed = speed;
            if (source && source.Body)
            {
                float along = Vector3.Dot(source.Body.linearVelocity, transform.forward);
                currentSpeed = Mathf.Max(speed, along + minRelativeSpeed);
            }

            // Pose sur la piste dès le départ (pas de carapace qui flotte à hauteur de main).
            if (FindGround(transform.position, out float groundY))
                transform.position = new Vector3(transform.position.x, groundY + rideHeight, transform.position.z);
            var trail = GetComponent<TrailRenderer>();
            if (trail) trail.Clear();

            Destroy(gameObject, lifetime);
        }

        void Update()
        {
            if (spinningArt) spinningArt.Rotate(0, Time.deltaTime * 480, 0, Space.Self);
        }

        void FixedUpdate()
        {
            if (!launchedOnce) { launchedOnce = true; Destroy(gameObject, lifetime); }
            float dt = Time.fixedDeltaTime;
            float distance = currentSpeed * dt;
            Vector3 forward = transform.forward;

            // 1. Avancer, en testant karts et murs sur le trajet.
            int count = Physics.SphereCastNonAlloc(transform.position, radius, forward, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, 0, count, HitComparer.Instance);
            for (int n = 0; n < count; n++)
            {
                var hit = hits[n];
                if (hit.collider.transform.IsChildOf(transform)) continue;
                var target = hit.collider.GetComponentInParent<KartMotor>();
                if (target)
                {
                    // Le lanceur est protégé tant que la carapace n'a pas rebondi (et pendant la première demi-seconde).
                    if (target == owner && (BounceCount == 0 || Time.time - launched < .5f)) continue;
                    bool applied = ice ? target.ApplyFreeze() : target.ApplyHit(.55f, 1.2f);
                    if (owner && target != owner) owner.Notify(applied ? "TARGET HIT" : "TARGET PROTECTED");
                    Destroy(gameObject);
                    return;
                }
                // Sol, pente, ou collision déjà en contact au départ : ce n'est pas un mur.
                if (hit.normal.y > .6f || hit.distance <= 0f) continue;

                // Mur : rebond (la carapace verte), ou disparition (glace / plus de rebonds).
                if (ice || BounceCount >= maxBounces) { Destroy(gameObject); return; }
                BounceCount++;
                Vector3 wallNormal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                if (wallNormal.sqrMagnitude < 1e-4f) wallNormal = -forward;
                Vector3 reflected = Vector3.ProjectOnPlane(Vector3.Reflect(forward, wallNormal), Vector3.up).normalized;
                transform.position += forward * Mathf.Max(0, hit.distance - .02f) + wallNormal * .05f;
                transform.rotation = Quaternion.LookRotation(reflected, Vector3.up);
                StickToGround(dt);
                return;
            }
            transform.position += forward * distance;

            // 2. Suivre la piste (montées, descentes, ponts) ou tomber si elle s'arrête.
            StickToGround(dt);
        }

        void StickToGround(float dt)
        {
            Vector3 p = transform.position;
            if (FindGround(p, out float groundY))
            {
                float target = groundY + rideHeight;
                if (p.y > target + .15f)
                {
                    // En l'air : elle retombe.
                    verticalSpeed -= gravity * dt;
                    p.y = Mathf.Max(target, p.y + verticalSpeed * dt);
                    if (p.y <= target) verticalSpeed = 0;
                }
                else { p.y = target; verticalSpeed = 0; }
            }
            else
            {
                verticalSpeed -= gravity * dt;
                p.y += verticalSpeed * dt;
                if (verticalSpeed < -40f) { Destroy(gameObject); return; }   // tombée hors du circuit
            }
            transform.position = p;
        }

        /// <summary>Hauteur de la piste sous la carapace (on ignore les karts et les déclencheurs).</summary>
        bool FindGround(Vector3 position, out float groundY)
        {
            groundY = 0;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * 1.2f, Vector3.down, hits, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int n = 0; n < count; n++)
            {
                var hit = hits[n];
                if (hit.normal.y < .5f || hit.distance >= best) continue;
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<KartMotor>()) continue;
                best = hit.distance;
                groundY = hit.point.y;
            }
            return best < float.MaxValue;
        }

        sealed class HitComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitComparer Instance = new();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
