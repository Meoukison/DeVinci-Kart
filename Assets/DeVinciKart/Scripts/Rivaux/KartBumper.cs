using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Chocs entre karts plus francs que le simple contact physique : poussée latérale, petit écart de cap,
    /// secousse de la carrosserie et son « Choc ». Ajouté au joueur et à chaque IA par RivalRaceDirector.
    /// En VR, le kart du joueur n'est pas tourné (confort) et la poussée est adoucie.
    /// </summary>
    [RequireComponent(typeof(KartMotor))]
    public class KartBumper : MonoBehaviour
    {
        public float minPush = 2.5f, maxPush = 7f, pushPerSpeed = .45f, yawKick = 7f;
        KartMotor motor;
        float next;
        static int counter;
        int id;   // départage : un seul des deux karts joue le son
        static AudioClip choc;
        static bool chocLoaded;

        void Awake() { motor = GetComponent<KartMotor>(); id = ++counter; }

        void OnCollisionEnter(Collision c)
        {
            var other = c.collider.GetComponentInParent<KartMotor>();
            if (!other || other == motor || !motor.Body || motor.Resetting || other.Resetting) return;
            if (Time.time < next) return;
            next = Time.time + .25f;

            Vector3 n = Vector3.zero;
            for (int i = 0; i < c.contactCount; i++) n += c.GetContact(i).normal;
            n = Vector3.ProjectOnPlane(n, Vector3.up);
            if (n.sqrMagnitude < 1e-4f) n = Vector3.ProjectOnPlane(motor.Body.position - other.Body.position, Vector3.up);
            n.Normalize();

            float impact = c.relativeVelocity.magnitude;
            bool playerInVR = motor.input && !motor.input.useExternalInput && motor.input.XRActive;
            float push = Mathf.Clamp(impact * pushPerSpeed, minPush, maxPush) * (playerInVR ? .55f : 1f);
            if (motor.Invincible) push *= .2f;          // l'étoile ne se laisse pas pousser
            if (other.Invincible) push *= 1.6f;
            motor.Body.linearVelocity += n * push;

            // le choc fait dévier un peu le kart (sauf joueur en VR) et secoue la carrosserie
            float side = Vector3.Dot(n, transform.right);
            if (!playerInVR && Mathf.Abs(side) > .3f)
                motor.Body.MoveRotation(motor.Body.rotation * Quaternion.Euler(0, Mathf.Sign(side) * yawKick * Mathf.Clamp01(impact / 8f), 0));
            if (motor.visual)
                motor.visual.localRotation *= Quaternion.Euler(Random.Range(-4f, 4f), Mathf.Sign(side) * 10f, -Mathf.Sign(side) * 9f);

            // un seul des deux karts joue le son
            var otherBumper = other.GetComponent<KartBumper>();
            if (!otherBumper || id < otherBumper.id)
            {
                if (!chocLoaded) { choc = Resources.Load<AudioClip>("Audio/Sfx/Choc"); chocLoaded = true; }
                if (choc) AudioSource.PlayClipAtPoint(choc, c.GetContact(0).point, Mathf.Clamp01(.35f + impact / 12f));
            }
        }
    }
}
