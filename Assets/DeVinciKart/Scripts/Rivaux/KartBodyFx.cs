using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Kart IA collé à la piste : il ne décolle plus sur les bosses et les changements de pente,
    /// et sa carrosserie épouse la pente (tangage / roulis) au lieu de flotter à plat.
    /// Travaille sur le pivot « Pivot » créé par RivalKartBuilder (racine → Pivot → carrosserie).
    /// </summary>
    [DefaultExecutionOrder(60)]   // après KartMotor
    [RequireComponent(typeof(KartMotor))]
    public class KartGroundStick : MonoBehaviour
    {
        [Tooltip("En dessous de cet écart (m) avec le sol, le kart est plaqué sur la piste.")] public float stickDistance = 1.4f;
        public float tiltSharpness = 8f;
        public Transform pivot;
        KartMotor motor;
        KartSpinOut spin;
        Collider chassis;
        Vector3 normal = Vector3.up;
        Quaternion tilt = Quaternion.identity;

        void Awake()
        {
            motor = GetComponent<KartMotor>();
            spin = GetComponent<KartSpinOut>();
            chassis = GetComponent<Collider>();
        }

        void FixedUpdate()
        {
            if (!motor.Body || motor.Resetting || motor.driveLocked) return;
            var body = motor.Body;
            float bottom = chassis ? chassis.bounds.min.y : body.position.y;
            if (!Physics.Raycast(body.position + Vector3.up * .6f, Vector3.down, out var hit, stickDistance + 1f, motor.groundMask, QueryTriggerInteraction.Ignore)) return;
            if (hit.normal.y < .6f) return;
            float gap = bottom - hit.point.y;
            var v = body.linearVelocity;
            if (gap > .03f && gap < stickDistance)
            {
                // plaqué vers le sol (on garde la chute naturelle si elle est déjà plus rapide)
                float pull = Mathf.Min(gap / Time.fixedDeltaTime * .45f, 14f);
                v.y = Mathf.Min(v.y, -pull);
            }
            else if (gap <= .03f)
            {
                // au contact : la vitesse verticale suit la pente, sans tremplin en haut des côtes
                Vector3 n = hit.normal;
                float slopeVy = -(n.x * v.x + n.z * v.z) / Mathf.Max(.6f, n.y);
                if (v.y > slopeVy + .25f) v.y = slopeVy + .25f;
            }
            body.linearVelocity = v;
        }

        void LateUpdate()
        {
            if (!pivot) return;
            // pente sous les roues avant / arrière / gauche / droite
            Vector3 p = transform.position + Vector3.up * .8f;
            Vector3 f = transform.forward, r = transform.right;
            if (Sample(p + f * .7f, out float hf) && Sample(p - f * .7f, out float hb) && Sample(p + r * .5f, out float hr) && Sample(p - r * .5f, out float hl))
            {
                Vector3 along = f * 1.4f + Vector3.up * (hf - hb);
                Vector3 across = r * 1.0f + Vector3.up * (hr - hl);
                Vector3 n = Vector3.Cross(along, across).normalized;
                if (n.y < 0) n = -n;
                if (n.y > .75f) normal = Vector3.Slerp(normal, n, 1f - Mathf.Exp(-tiltSharpness * Time.deltaTime));
            }
            else normal = Vector3.Slerp(normal, Vector3.up, 1f - Mathf.Exp(-2f * Time.deltaTime));
            tilt = Quaternion.FromToRotation(Vector3.up, transform.InverseTransformDirection(normal));
            float yaw = spin ? spin.Angle : 0f;
            float hop = spin ? spin.Hop : 0f;
            pivot.localRotation = tilt * Quaternion.Euler(0f, yaw, 0f);
            pivot.localPosition = Vector3.up * hop;
        }

        bool Sample(Vector3 from, out float y)
        {
            y = 0;
            if (!Physics.Raycast(from, Vector3.down, out var h, 2.2f, motor.groundMask, QueryTriggerInteraction.Ignore)) return false;
            y = h.point.y; return true;
        }
    }

    /// <summary>
    /// Toupie façon Mario Kart quand un kart IA est touché (carapace, banane, étoile, gros choc) :
    /// un tour complet sur lui-même avec un petit saut, vitesse cassée, cri du pilote.
    /// Pour le joueur : pas de toupie (confort VR), seulement une vibration des manettes.
    /// </summary>
    [RequireComponent(typeof(KartMotor))]
    public class KartSpinOut : MonoBehaviour
    {
        public float duration = .95f;
        public float Angle { get; private set; }
        public float Hop { get; private set; }
        public bool Spinning => Time.time < spinUntil;
        KartMotor motor;
        float spinStart, spinUntil, dir = 1f;
        bool isAI;

        void Awake()
        {
            motor = GetComponent<KartMotor>();
            motor.Hit += OnHit;
        }

        void Start() => isAI = GetComponent<RivalDriver>();
        void OnDestroy() { if (motor) motor.Hit -= OnHit; }

        void OnHit(float factor)
        {
            if (!isAI)
            {
                if (motor.input) motor.input.Haptic(.8f, .35f);
                return;
            }
            spinStart = Time.time; spinUntil = Time.time + duration;
            dir = Random.value < .5f ? -1f : 1f;
            if (motor.Body) { var v = motor.Body.linearVelocity; motor.Body.linearVelocity = new Vector3(v.x * .55f, v.y, v.z * .55f); }
            var hit = DKFx.Clip("Audio/Sfx/Touche");
            if (hit) AudioSource.PlayClipAtPoint(hit, transform.position, .9f);
        }

        void Update()
        {
            if (!Spinning) { Angle = 0f; Hop = 0f; return; }
            float u = (Time.time - spinStart) / duration;
            float e = 1f - Mathf.Pow(1f - u, 2.2f);          // rapide puis freine
            Angle = dir * 360f * e;
            Hop = Mathf.Sin(Mathf.Clamp01(u * 1.6f) * Mathf.PI) * .35f;
        }
    }

    /// <summary>
    /// Voix des pilotes IA (sons dans Resources/Audio/Voix/&lt;Pilote&gt;_&lt;Type&gt;_&lt;n&gt;).
    /// Touché, choc, moquerie en doublant le joueur, lancer d'objet, joie à l'arrivée.
    /// Pour remplacer une voix : déposer un .wav / .mp3 du même nom dans Assets/Resources/Audio/Voix.
    /// </summary>
    public class KartVoice : MonoBehaviour
    {
        public enum Kind { Hit, Bump, Taunt, Throw, Happy }
        /// <summary>Voix des pilotes désactivées (jugées pas terribles) : seuls les bruitages classiques restent.</summary>
        public static bool Enabled = false;
        public string pilotId;
        AudioSource source;
        float next;
        static readonly System.Collections.Generic.Dictionary<string, AudioClip[]> cache = new System.Collections.Generic.Dictionary<string, AudioClip[]>();

        public static AudioClip[] Clips(string pilot, Kind kind)
        {
            string key = pilot + "_" + kind;
            if (cache.TryGetValue(key, out var arr)) return arr;
            var list = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; i <= 4; i++)
            {
                var c = Resources.Load<AudioClip>($"Audio/Voix/{key}_{i}");
                if (c) list.Add(c);
            }
            arr = list.ToArray();
            cache[key] = arr;
            return arr;
        }

        public static AudioClip Random(string pilot, Kind kind)
        {
            if (!Enabled) return null;
            var a = Clips(pilot, kind);
            return a.Length == 0 ? null : a[UnityEngine.Random.Range(0, a.Length)];
        }

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = .85f;
            source.minDistance = 4f;
            source.maxDistance = 45f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.volume = .95f;
            source.playOnAwake = false;
        }

        /// <summary>Joue une voix (avec une probabilité) si le pilote n'est pas déjà en train de parler.</summary>
        public void Say(Kind kind, float chance = 1f)
        {
            if (!Enabled || Time.time < next || UnityEngine.Random.value > chance || string.IsNullOrEmpty(pilotId)) return;
            var clip = Random(pilotId, kind);
            if (!clip) return;
            source.pitch = UnityEngine.Random.Range(.97f, 1.04f);
            source.PlayOneShot(clip);
            next = Time.time + clip.length + (kind == Kind.Hit ? .4f : 1.5f);
        }
    }
}
