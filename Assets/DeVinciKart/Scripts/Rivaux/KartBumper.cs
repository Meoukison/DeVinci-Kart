using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Chocs entre karts calculés selon la VITESSE de rapprochement (pas un simple contact physique) :
    ///  - frottement / petite touchette (&lt; softSpeed m/s) : on se décale doucement, presque rien ;
    ///  - choc moyen : poussée proportionnelle, le kart percuté perd un peu de vitesse, la carrosserie tangue ;
    ///  - gros choc (≥ spinSpeed m/s, ex. on arrive vite dans l'arrière d'une IA) : l'IA percutée ralentit fort
    ///    et fait un tour complet sur elle-même (KartSpinOut). Le kart qui frappe perd lui aussi un peu d'élan.
    /// Le joueur n'est jamais mis en toupie (confort VR) et ses poussées sont adoucies dans le casque.
    /// Une étoile gagne toujours le choc.
    /// </summary>
    [DefaultExecutionOrder(100)]   // après KartMotor : mémorise la vitesse voulue AVANT la résolution physique
    [RequireComponent(typeof(KartMotor))]
    public class KartBumper : MonoBehaviour
    {
        [Tooltip("En dessous (m/s de rapprochement) : simple frottement.")] public float softSpeed = 2.5f;
        [Tooltip("Au-dessus : l'IA percutée part en toupie.")] public float spinSpeed = 6.5f;
        public float maxPush = 6f;
        KartMotor motor;
        public Vector3 PreVelocity { get; private set; }
        float next;
        static int counter;
        int id;   // départage : un seul des deux karts joue le son
        static AudioClip choc;
        static bool chocLoaded;

        void Awake() { motor = GetComponent<KartMotor>(); id = ++counter; }

        void FixedUpdate() { if (motor.Body) PreVelocity = motor.Body.linearVelocity; }

        bool IsPlayer => motor.input && !motor.input.useExternalInput;

        void OnCollisionEnter(Collision c)
        {
            var other = c.collider.GetComponentInParent<KartMotor>();
            if (!other || other == motor || !motor.Body || !other.Body || motor.Resetting || other.Resetting) return;
            if (Time.time < next) return;
            next = Time.time + .3f;

            var otherBumper = other.GetComponent<KartBumper>();
            Vector3 myV = Vector3.ProjectOnPlane(PreVelocity, Vector3.up);
            Vector3 otV = Vector3.ProjectOnPlane(otherBumper ? otherBumper.PreVelocity : other.Body.linearVelocity, Vector3.up);

            // direction qui m'éloigne de l'autre kart
            Vector3 n = Vector3.ProjectOnPlane(motor.Body.position - other.Body.position, Vector3.up);
            if (n.sqrMagnitude < 1e-4f) n = -transform.forward;
            n.Normalize();

            float myIn = Vector3.Dot(myV, -n);    // je fonce vers lui
            float otIn = Vector3.Dot(otV, n);     // il fonce vers moi
            float closing = Mathf.Max(0f, myIn + otIn);
            bool struck = otIn > myIn + .5f;       // c'est lui qui me rentre dedans
            bool playerVR = IsPlayer && motor.input.XRActive;

            // --- poussée latérale, selon la vitesse de rapprochement
            float push;
            if (closing < softSpeed) push = Mathf.Lerp(.6f, 1.4f, closing / softSpeed);
            else push = Mathf.Min(maxPush, 1.4f + (closing - softSpeed) * (struck ? .75f : .35f));
            if (motor.Invincible) push *= .15f;
            if (other.Invincible) push *= 1.6f;
            if (playerVR) push *= .5f;
            var v = motor.Body.linearVelocity;
            v += n * push;

            // --- perte de vitesse
            float fwdSpeed = Vector3.Dot(v, transform.forward);
            float loss = 0f;
            if (closing >= softSpeed)
                loss = struck ? Mathf.Lerp(.08f, .3f, Mathf.InverseLerp(softSpeed, spinSpeed, closing)) : .1f;
            if (motor.Invincible) loss = 0f;
            if (IsPlayer) loss *= .6f;
            v -= transform.forward * fwdSpeed * loss;
            motor.Body.linearVelocity = v;

            // --- gros choc : l'IA percutée part en toupie et ralentit fort
            bool spin = !IsPlayer && !motor.Invincible && (other.Invincible || (struck && closing >= spinSpeed));
            if (spin) motor.ApplyHit(.45f, 1.4f);   // déclenche KartSpinOut (tour complet) + voix

            // --- secousse de la carrosserie (sauf vue du joueur en VR)
            float side = Vector3.Dot(n, transform.right);
            if (motor.visual && !playerVR)
            {
                float k = Mathf.Clamp01(closing / spinSpeed);
                motor.visual.localRotation *= Quaternion.Euler(Random.Range(-3f, 3f) * k, Mathf.Sign(side) * 10f * k, -Mathf.Sign(side) * 9f * k);
            }
            if (IsPlayer) motor.input.Haptic(Mathf.Clamp(.2f + closing * .07f, .2f, .9f), .12f);

            // un seul des deux karts joue le son
            if (!otherBumper || id < otherBumper.id)
            {
                if (!chocLoaded) { choc = Resources.Load<AudioClip>("Audio/Sfx/ChocVoiture"); if (!choc) choc = Resources.Load<AudioClip>("Audio/Sfx/Choc"); chocLoaded = true; }
                float vol = Mathf.Clamp01(.45f + closing / 9f);
                bool withPlayer = IsPlayer || (other.input && !other.input.useExternalInput);
                // choc qui implique le joueur : son « dans le cockpit » (2D), bien audible ; sinon son placé dans le décor
                if (choc && closing > .5f) { if (withPlayer) DKFx.Play2D(choc, vol, Random.Range(.92f, 1.08f)); else AudioSource.PlayClipAtPoint(choc, c.GetContact(0).point, vol); }
            }
        }
    }
}
