using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using XRDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace KartLab
{
    /// <summary>
    /// Mains VR du pilote (Meta Quest, manettes Touch).
    /// Bouton de prise (grip) près du volant : la main tient le volant, à une ou deux mains.
    /// Objet de course (support à gauche du volant) : on le prend avec la main gauche (bouton de prise).
    /// Carapace / banane : il suffit de lâcher le bouton de prise pour le lancer ou le poser.
    /// Champignon / étoile : on l'active avec la gâchette gauche (index) pendant qu'on le tient.
    /// Objet physique : la main l'attrape, et le relâcher le lance avec la vitesse de la main.
    /// Ajouté automatiquement par KartView sur le kart du joueur.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class KartVRHands : MonoBehaviour
    {
        [Header("Volant")]
        [Tooltip("Distance (m) au-delà du bord du volant dans laquelle une main peut encore l'attraper.")]
        public float wheelGrabMargin = .2f;
        [Tooltip("Distance (m) devant / derrière le plan du volant tolérée pour l'attraper.")]
        public float wheelDepthTolerance = .22f;
        [Tooltip("Une main seule : en dessous de cette part du rayon (main près du centre), on suit la rotation du poignet plutôt que la position.")]
        public float wheelTwistBelow = .7f;
        [Tooltip("Angle (degrés, 0 = 3 h, 90 = midi) où se pose la main gauche sur la jante. 150 = 10 h.")]
        public float wheelLeftClock = 150f;
        [Tooltip("Angle (degrés) où se pose la main droite sur la jante. 30 = 2 h.")]
        public float wheelRightClock = 30f;

        [Header("Objets")]
        [Tooltip("Rayon (m) autour de l'objet du tableau de bord pour l'attraper.")]
        public float itemGrabRadius = .2f;
        [Tooltip("Rayon (m) pour la main gauche : l'objet attend dans son support à gauche du volant.")]
        public float leftHandItemRadius = .3f;
        [Tooltip("Position du support d'objet dans le kart en VR (à gauche du volant, à portée de la main gauche).")]
        public Vector3 vrItemHolderPosition = new Vector3(-.32f, .70f, .22f);
        [Tooltip("Gâchette gauche : seuil (0-1) pour activer le champignon / l'étoile tenu en main.")]
        public float itemTriggerThreshold = .55f;
        [Tooltip("Rayon (m) autour de la main pour attraper un objet physique (Rigidbody).")]
        public float objectGrabRadius = .12f;
        public float maxObjectMass = 25f;
        [Tooltip("Multiplie la vitesse de la main au moment du lancer.")]
        public float throwMultiplier = 1.5f;
        [Tooltip("Mode test : en VR, le bouton X sans objet en réserve donne un objet au hasard (les circuits n'ont pas tous des boîtes à objets). À décocher pour une vraie course.")]
        public bool testItemOnX = false;

        [Tooltip("Main sur le volant : écart (m) entre le centre de la paume et l'axe de la jante (épaisseur de la main + de la jante).")]
        public float wheelPalmLift = .035f;
        [Tooltip("Main sur le volant : part des doigts dirigée vers l'extérieur du volant.")]
        public float wheelFingerOut = .6f;
        [Tooltip("Main sur le volant : part des doigts dirigée vers l'avant (ils passent par-dessus la jante).")]
        public float wheelFingerForward = .8f;

        [Header("Apparence")]
        [Tooltip("Gants (Resources/VR/GantGauche et GantDroit). Repère : doigts +Z, dos de la main +Y, origine au centre de la paume.")]
        public string leftGloveResource = "VR/GantGauche", rightGloveResource = "VR/GantDroit";
        [Tooltip("Décalage du gant par rapport à la manette (repère du gant).")]
        public Vector3 gloveOffset = new(0, 0, -.03f);
        [Tooltip("Taille des gants (1 = environ 23 cm de la manchette au bout des doigts).")]
        public float gloveScale = .9f;
        public Color skinColor = new(.93f, .74f, .6f);
        public Color gloveColor = new(.13f, .13f, .15f);

        public bool OnWheel => hands != null && (hands[0].mode == Mode.Wheel || hands[1].mode == Mode.Wheel);
        public bool HoldingItem => hands != null && (hands[0].mode == Mode.Item || hands[1].mode == Mode.Item);
        /// <summary>
        /// Vrai quand la main gauche tient un champignon / une étoile : sa gâchette sert alors à l'activer,
        /// et KartInput ne s'en sert plus pour freiner.
        /// </summary>
        public bool LeftTriggerOnItem => hands != null &&
            (holdBrakeUntilTriggerUp || hands[0].mode == Mode.Item && hands[0].triggerArmed && inventory && IsActivated(inventory.Held));
        // Après avoir activé un champignon, la gâchette encore enfoncée ne doit pas freiner.
        bool holdBrakeUntilTriggerUp;

        /// <summary>Objets qu'on ne lance pas : ils s'activent à la gâchette.</summary>
        static bool IsActivated(ItemKind kind) => kind == ItemKind.Mushroom || kind == ItemKind.GoldenMushroom || kind == ItemKind.Star;
        /// <summary>Braquage demandé par les mains sur le volant, de -1 (gauche) à 1 (droite).</summary>
        public float Steering { get; private set; }

        enum Mode { Free, Wheel, Item, Object }

        class Hand
        {
            public XRNode node;
            public float side;
            public XRDevice device;
            public bool tracked, grip, previousGrip;
            public float trigger;
            public bool triggerArmed;          // la gâchette a été relâchée depuis la prise de l'objet
            public Vector3 position;           // monde
            public Quaternion rotation = Quaternion.identity;
            public Mode mode;
            public float prevAngle;            // angle de la main autour du centre du volant, image précédente
            public Quaternion prevTwist;       // orientation de la manette dans le repère du kart, image précédente
            public Vector3 rimOnWheel;         // point d'accroche, repère local du volant
            public Rigidbody body;
            public bool bodyWasKinematic;
            public Vector3 bodyOffset;
            public Quaternion bodyRotationOffset;
            public GameObject itemVisual;
            public Transform root;
            public Transform[] fingerBases;
            public Transform thumb;
            public float curl;
            public readonly Vector3[] history = new Vector3[8]; // positions dans le repère du kart
            public readonly float[] historyTime = new float[8];
            public int historyIndex, historyCount;
        }

        Hand[] hands;
        KartView view;
        KartMotor motor;
        KartCockpit cockpit;
        KartInventory inventory;
        Transform wheel;
        float wheelRadius = .17f, wheelAngle;
        float pairPrevAngle;
        bool pairValid;
        Matrix4x4 trackingToKart = Matrix4x4.identity;
        bool haveTracking;
        Material skin, glove;
        bool previousUse;
        readonly List<Collider> kartColliders = new();
        readonly Collider[] overlap = new Collider[24];

        public void Init(KartView source)
        {
            view = source;
            motor = source.motor;
            inventory = motor.GetComponent<KartInventory>();
            cockpit = motor.GetComponent<KartCockpit>();
            if (!cockpit) cockpit = motor.GetComponentInChildren<KartCockpit>(true);
            wheel = cockpit && cockpit.wheel ? cockpit.wheel : source.wheel;
            motor.input.hands = this;
            motor.GetComponentsInChildren(true, kartColliders);
            wheelRadius = MeasureWheel();
            skin = MakeMaterial(skinColor);
            glove = MakeMaterial(gloveColor);
            hands = new[] { new Hand { node = XRNode.LeftHand, side = -1 }, new Hand { node = XRNode.RightHand, side = 1 } };
            foreach (var hand in hands) BuildHand(hand);
            BuildItemHolder();
        }

        ItemKind lastHeld;

        /// <summary>
        /// En VR, l'objet obtenu attend dans un support lumineux à gauche du volant :
        /// on le prend avec la main gauche (bouton de prise), puis on le lâche (carapace, banane)
        /// ou on appuie sur la gâchette gauche (champignon, étoile).
        /// </summary>
        void BuildItemHolder()
        {
            if (!cockpit || !cockpit.heldMount || cockpit.heldMount.Find("Support objet")) return;
            var mount = cockpit.heldMount;
            mount.position = motor.transform.TransformPoint(vrItemHolderPosition);
            var prefab = Resources.Load<GameObject>("Cadeaux/Cadeau");
            if (!prefab) return;
            var holder = Instantiate(prefab, mount, false);
            holder.name = "Support objet";
            foreach (var t in holder.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Cristal") || t.name.StartsWith("Coeur")) t.gameObject.SetActive(false);
            foreach (var c in holder.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            holder.transform.localScale = Vector3.one * .22f;
        }

        // ------------------------------------------------------------------ lecture des manettes

        void Update()
        {
            if (hands == null) return;
            bool active = motor.input.XRActive && haveTracking && Time.timeScale > 0 && !motor.Resetting;
            foreach (var hand in hands)
            {
                ReadHand(hand);
                if (!active || !hand.tracked) { Release(hand, false); hand.previousGrip = hand.grip; continue; }
                RecordHistory(hand);
                if (hand.grip && !hand.previousGrip) TryGrab(hand);
                else if (!hand.grip && hand.previousGrip) Release(hand, true);
                hand.previousGrip = hand.grip;
                if (hand.mode == Mode.Item) UpdateHeldItem(hand);
            }
            if (holdBrakeUntilTriggerUp && hands[0].trigger < itemTriggerThreshold * .5f) holdBrakeUntilTriggerUp = false;
            UpdateWheel();

            // Petite vibration dans la main gauche quand un objet arrive dans le support.
            if (inventory && active)
            {
                if (inventory.Held != ItemKind.None && lastHeld == ItemKind.None && !inventory.Rolling) Pulse(hands[0], .4f, .1f);
                lastHeld = inventory.Rolling ? ItemKind.None : inventory.Held;
            }

            bool use = motor.input.Current.use;
            if (testItemOnX && active && use && !previousUse && inventory && inventory.Held == ItemKind.None && !inventory.Rolling)
                inventory.Pickup();
            previousUse = use;
        }

        void LateUpdate()
        {
            if (hands == null) return;
            bool xr = motor.input.XRActive;
            if (xr && view.trackingSpace && view.view && view.view.transform.parent == view.trackingSpace)
            {
                trackingToKart = motor.transform.worldToLocalMatrix * view.trackingSpace.localToWorldMatrix;
                haveTracking = true;
            }
            foreach (var hand in hands)
            {
                if (!xr) { if (hand.root) hand.root.gameObject.SetActive(false); continue; }
                ReadHand(hand);
                UpdateVisual(hand);
                if (hand.mode == Mode.Object && hand.body) HoldBody(hand);
            }
        }

        void ReadHand(Hand hand)
        {
            hand.device = InputDevices.GetDeviceAtXRNode(hand.node);
            bool hasPosition = hand.device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p);
            bool hasRotation = hand.device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q);
            bool trackedFlag = !hand.device.TryGetFeatureValue(CommonUsages.isTracked, out bool t) || t;
            hand.tracked = haveTracking && hand.device.isValid && hasPosition && hasRotation && trackedFlag;
            bool gripButton = hand.device.TryGetFeatureValue(CommonUsages.gripButton, out bool g) && g;
            float gripAxis = hand.device.TryGetFeatureValue(CommonUsages.grip, out float ga) ? ga : 0;
            // Petite hystérésis pour ne pas lâcher le volant en relâchant légèrement la pression.
            hand.grip = gripButton || gripAxis > (hand.previousGrip ? .35f : .6f);
            hand.trigger = hand.device.TryGetFeatureValue(CommonUsages.trigger, out float tv) ? tv : 0;
            if (!hand.tracked) return;
            Vector3 local = trackingToKart.MultiplyPoint3x4(p);
            hand.position = motor.transform.TransformPoint(local);
            hand.rotation = motor.transform.rotation * trackingToKart.rotation * q;
        }

        void RecordHistory(Hand hand)
        {
            hand.history[hand.historyIndex] = motor.transform.InverseTransformPoint(hand.position);
            hand.historyTime[hand.historyIndex] = Time.time;
            hand.historyIndex = (hand.historyIndex + 1) % hand.history.Length;
            hand.historyCount = Mathf.Min(hand.historyCount + 1, hand.history.Length);
        }

        /// <summary>Vitesse de la main dans le monde (mouvement du bras + vitesse du kart).</summary>
        Vector3 HandVelocity(Hand hand)
        {
            Vector3 kartVelocity = motor.Body ? motor.Body.linearVelocity : Vector3.zero;
            if (hand.historyCount < 2) return kartVelocity;
            int newest = (hand.historyIndex - 1 + hand.history.Length) % hand.history.Length;
            int oldest = newest;
            // Prend l'échantillon le plus ancien dans les 90 dernières millisecondes.
            for (int n = 1; n < hand.historyCount; n++)
            {
                int index = (newest - n + hand.history.Length) % hand.history.Length;
                if (hand.historyTime[newest] - hand.historyTime[index] > .09f) break;
                oldest = index;
            }
            float dt = hand.historyTime[newest] - hand.historyTime[oldest];
            if (dt < .005f) return kartVelocity;
            Vector3 local = (hand.history[newest] - hand.history[oldest]) / dt;
            return kartVelocity + motor.transform.rotation * local;
        }

        // ------------------------------------------------------------------ prise / lâcher

        void TryGrab(Hand hand)
        {
            Hand other = hand == hands[0] ? hands[1] : hands[0];

            // 1. L'objet du support (carapace, banane, champignon...) : main gauche seulement.
            //    Il suffit d'appuyer sur la prise (grip) avec la main gauche hors du volant, l'objet vient dans la main ;
            //    près du support, ça marche aussi.
            bool leftHand = hand.side < 0;
            bool itemReady = leftHand && inventory && !inventory.Rolling && inventory.Held != ItemKind.None && other.mode != Mode.Item;
            bool nearHolder = cockpit && cockpit.heldMount && Vector3.Distance(hand.position, cockpit.heldMount.position) < leftHandItemRadius;
            bool leftHandFree = !(wheel && NearWheel(hand.position, out _));
            if (itemReady && (nearHolder || leftHandFree))
            {
                hand.mode = Mode.Item;
                // Si on freinait déjà en prenant l'objet, il faut relâcher la gâchette avant de pouvoir l'activer.
                hand.triggerArmed = hand.trigger < itemTriggerThreshold * .5f;
                hand.itemVisual = MakeItemVisual(hand);
                cockpit.itemInHand = true;
                Pulse(hand, .35f, .08f);
                return;
            }

            // 2. Le volant.
            if (wheel && NearWheel(hand.position, out _))
            {
                hand.mode = Mode.Wheel;
                // Position de conduite classique « 10 h 10 » : main gauche à 10 h, main droite à 2 h,
                // sur la jante et dans le repère du volant (les mains tournent avec lui).
                // Calculé dans le repère du kart puis accroché au volant : 10 h 10 vu du pilote, quel que soit l'angle actuel du volant.
                float clock = (hand.side < 0 ? wheelLeftClock : wheelRightClock) * Mathf.Deg2Rad;
                Vector3 rimWorld = wheel.position + WheelRest * (new Vector3(Mathf.Cos(clock), Mathf.Sin(clock), 0) * wheelRadius);
                hand.rimOnWheel = wheel.InverseTransformPoint(rimWorld);
#if UNITY_EDITOR
                Vector3 seen = motor.transform.InverseTransformDirection(rimWorld - wheel.position);
                Debug.Log($"[VR HANDS] main {(hand.side < 0 ? "gauche" : "droite")} sur le volant : rayon {wheelRadius:0.000} m, position dans le kart x={seen.x:0.00} y={seen.y:0.00} (attendu : {(hand.side < 0 ? "x<0" : "x>0")}, y>0)");
#endif
                ReanchorWheel();
                Pulse(hand, .25f, .05f);
                return;
            }

            // 3. Un objet physique à portée.
            Rigidbody best = null;
            float bestDistance = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(hand.position, objectGrabRadius, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int n = 0; n < count; n++)
            {
                var body = overlap[n].attachedRigidbody;
                if (!body || body.isKinematic || body.mass > maxObjectMass) continue;
                if (body.GetComponentInParent<KartMotor>()) continue;
                if (other.mode == Mode.Object && other.body == body) continue;
                float distance = Vector3.Distance(overlap[n].ClosestPoint(hand.position), hand.position);
                if (distance < bestDistance) { bestDistance = distance; best = body; }
            }
            if (best)
            {
                hand.mode = Mode.Object;
                hand.body = best;
                hand.bodyWasKinematic = best.isKinematic;
                best.isKinematic = true;
                SetKartCollision(best, true);
                Quaternion inverse = Quaternion.Inverse(hand.rotation);
                hand.bodyOffset = inverse * (best.position - hand.position);
                hand.bodyRotationOffset = inverse * best.rotation;
                Pulse(hand, .3f, .06f);
            }
        }

        void Release(Hand hand, bool throwIt)
        {
            switch (hand.mode)
            {
                case Mode.Wheel:
                    hand.mode = Mode.Free;
                    ReanchorWheel();
                    break;
                case Mode.Item:
                    hand.mode = Mode.Free;
                    if (hand.itemVisual) Destroy(hand.itemVisual);
                    if (cockpit) cockpit.itemInHand = false;
                    // Champignon / étoile : lâcher ne fait rien, l'objet retourne dans son support.
                    if (throwIt && inventory && !IsActivated(inventory.Held) && inventory.Throw(hand.position, HandVelocity(hand) * throwMultiplier))
                        Pulse(hand, .6f, .12f);
                    break;
                case Mode.Object:
                    hand.mode = Mode.Free;
                    if (hand.body)
                    {
                        var body = hand.body;
                        body.isKinematic = hand.bodyWasKinematic;
                        if (!body.isKinematic)
                        {
                            Vector3 kartVelocity = motor.Body ? motor.Body.linearVelocity : Vector3.zero;
                            Vector3 velocity = throwIt ? HandVelocity(hand) : kartVelocity;
                            body.linearVelocity = kartVelocity + (velocity - kartVelocity) * throwMultiplier;
                            body.angularVelocity = Random.insideUnitSphere * 3;
                        }
                        StartCoroutine(RestoreCollision(body, .35f));
                    }
                    hand.body = null;
                    break;
            }
        }

        /// <summary>
        /// Objet tenu : gâchette (index) de la main qui le tient pour activer un champignon / une étoile.
        /// Le champignon doré reste en main tant qu'il lui reste des turbos.
        /// </summary>
        void UpdateHeldItem(Hand hand)
        {
            if (!inventory || inventory.Held == ItemKind.None || inventory.Rolling)
            {
                // Objet utilisé autrement (bouton X...) : la main se vide.
                Release(hand, false);
                return;
            }
            if (!IsActivated(inventory.Held)) return;
            if (!hand.triggerArmed)
            {
                if (hand.trigger < itemTriggerThreshold * .5f) hand.triggerArmed = true;
                return;
            }
            if (hand.trigger < itemTriggerThreshold) return;
            hand.triggerArmed = false;
            holdBrakeUntilTriggerUp = true;
            if (!inventory.Use()) return;
            Pulse(hand, .6f, .12f);
            if (inventory.Held == ItemKind.None) Release(hand, false);
        }

        void HoldBody(Hand hand)
        {
            hand.body.transform.SetPositionAndRotation(hand.position + hand.rotation * hand.bodyOffset, hand.rotation * hand.bodyRotationOffset);
        }

        void SetKartCollision(Rigidbody body, bool ignore)
        {
            if (!body) return;
            foreach (var mine in body.GetComponentsInChildren<Collider>())
                foreach (var kart in kartColliders)
                    if (kart && mine) Physics.IgnoreCollision(mine, kart, ignore);
        }

        IEnumerator RestoreCollision(Rigidbody body, float delay)
        {
            yield return new WaitForSeconds(delay);
            foreach (var hand in hands) if (hand.body == body) yield break;
            SetKartCollision(body, false);
        }

        // ------------------------------------------------------------------ volant

        /// <summary>
        /// Repère du volant au repos, construit depuis le kart : X = droite du kart, Z = perpendiculaire au volant
        /// en s'éloignant du pilote, Y = haut du volant. Ne dépend ni de l'objet parent ni de l'angle actuel du volant.
        /// </summary>
        Quaternion WheelRest
        {
            get
            {
                Vector3 axis = wheel.forward;
                if (view && view.view && Vector3.Dot(axis, view.view.transform.position - wheel.position) > 0) axis = -axis;
                Vector3 right = Vector3.ProjectOnPlane(motor.transform.right, axis);
                if (right.sqrMagnitude < 1e-4f) right = wheel.right;
                return Quaternion.LookRotation(axis, Vector3.Cross(axis, right.normalized));
            }
        }

        Vector3 WheelLocal(Vector3 world) => Quaternion.Inverse(WheelRest) * (world - wheel.position);

        bool NearWheel(Vector3 world, out Vector3 local)
        {
            local = WheelLocal(world);
            float planar = new Vector2(local.x, local.y).magnitude;
            return planar < wheelRadius + wheelGrabMargin && planar > wheelRadius * .1f && Mathf.Abs(local.z) < wheelDepthTolerance;
        }

        Vector3 RimPoint(Vector3 world)
        {
            Vector3 local = WheelLocal(world);
            Vector2 planar = new(local.x, local.y);
            if (planar.sqrMagnitude < 1e-4f) planar = Vector2.up;
            planar = planar.normalized * wheelRadius;
            return wheel.position + WheelRest * new Vector3(planar.x, planar.y, 0);
        }

        float HandAngle(Hand hand)
        {
            Vector3 local = WheelLocal(hand.position);
            return Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
        }

        /// <summary>Quand une main prend ou lâche le volant : on repart des positions actuelles, sans à-coup.</summary>
        void ReanchorWheel()
        {
            foreach (var hand in hands) if (hand.mode == Mode.Wheel) StartTracking(hand);
            pairValid = false;
        }

        void StartTracking(Hand hand)
        {
            hand.prevAngle = HandAngle(hand);
            hand.prevTwist = KartLocalRotation(hand);
        }

        Quaternion KartLocalRotation(Hand hand) => Quaternion.Inverse(motor.transform.rotation) * hand.rotation;

        /// <summary>Axe du volant (vers l'avant, à travers le volant) dans le repère du kart.</summary>
        Vector3 WheelAxisKart => Quaternion.Inverse(motor.transform.rotation) * (WheelRest * Vector3.forward);

        /// <summary>Rotation de la manette autour de l'axe du volant depuis l'image précédente (degrés).</summary>
        float TwistDelta(Hand hand, Quaternion current)
        {
            Quaternion delta = current * Quaternion.Inverse(hand.prevTwist);
            Vector3 axis = WheelAxisKart.normalized;
            float along = Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), axis);
            float angle = 2f * Mathf.Atan2(along, delta.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0, angle);
        }

        /// <summary>
        /// Le volant tourne exactement comme les mains, image par image :
        /// - deux mains : angle de la ligne main gauche → main droite (très stable : avancer, reculer
        ///   ou écarter les mains ne fait pas tourner le volant) ;
        /// - une main près de la jante : sa position autour du centre ;
        /// - une main près du centre : la rotation du poignet.
        /// Le volant affiché suit cet angle directement (sans retard), et le braquage du kart lui est proportionnel.
        /// </summary>
        void UpdateWheel()
        {
            float range = Mathf.Max(10, motor.input.wheelRange);
            if (!OnWheel || !wheel)
            {
                // Le volant revient au centre avec le braquage du kart.
                wheelAngle = -motor.input.Current.steering * range;
                Steering = 0;
                pairValid = false;
                if (cockpit) cockpit.handsOnWheel = false;
                return;
            }

            float delta;
            bool both = hands[0].mode == Mode.Wheel && hands[1].mode == Mode.Wheel;
            if (both)
            {
                Vector3 l = WheelLocal(hands[0].position), r = WheelLocal(hands[1].position);
                Vector2 span = new(r.x - l.x, r.y - l.y);
                float pairAngle = Mathf.Atan2(span.y, span.x) * Mathf.Rad2Deg;
                // Mains trop proches l'une de l'autre : la ligne entre elles n'est pas fiable.
                delta = pairValid && span.magnitude > wheelRadius * .5f ? Mathf.DeltaAngle(pairPrevAngle, pairAngle) : 0;
                pairPrevAngle = pairAngle;
                pairValid = span.magnitude > wheelRadius * .5f;
                foreach (var hand in hands) { hand.prevAngle = HandAngle(hand); hand.prevTwist = KartLocalRotation(hand); }
            }
            else
            {
                pairValid = false;
                var hand = hands[0].mode == Mode.Wheel ? hands[0] : hands[1];
                Vector3 local = WheelLocal(hand.position);
                float radius = new Vector2(local.x, local.y).magnitude;
                float angle = HandAngle(hand);
                Quaternion twist = KartLocalRotation(hand);
                float positional = Mathf.DeltaAngle(hand.prevAngle, angle);
                float wrist = TwistDelta(hand, twist);
                float trust = Mathf.InverseLerp(wheelRadius * .3f, wheelRadius * Mathf.Max(.35f, wheelTwistBelow), radius);
                delta = Mathf.Lerp(wrist, positional, trust);
                hand.prevAngle = angle;
                hand.prevTwist = twist;
            }
            // Un saut énorme en une image = perte de suivi de la manette : on l'ignore.
            if (Mathf.Abs(delta) > 45f) delta = 0;
            wheelAngle = Mathf.Clamp(wheelAngle + delta, -range, range);

            // Braquage proportionnel à l'angle du volant, avec une toute petite zone morte au centre.
            float dead = Mathf.Clamp(motor.input.wheelDeadzoneDegrees, 0, range * .5f);
            float magnitude = Mathf.InverseLerp(dead, range, Mathf.Abs(wheelAngle));
            Steering = -Mathf.Sign(wheelAngle) * magnitude;

            if (cockpit) { cockpit.handsOnWheel = true; cockpit.handWheelAngle = wheelAngle; }
        }

        float MeasureWheel()
        {
            if (!wheel) return .17f;
            float radius = 0;
            // Seulement les maillages visibles : l'ancien volant caché sous le volant DeVinci fausserait la mesure.
            foreach (var filter in wheel.GetComponentsInChildren<MeshFilter>(false))
            {
                if (!filter.sharedMesh) continue;
                var meshRenderer = filter.GetComponent<MeshRenderer>();
                if (!meshRenderer || !meshRenderer.enabled) continue;
                var b = filter.sharedMesh.bounds;
                for (int n = 0; n < 8; n++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((n & 1) == 0 ? -1 : 1, (n & 2) == 0 ? -1 : 1, (n & 4) == 0 ? -1 : 1));
                    Vector3 local = wheel.InverseTransformPoint(filter.transform.TransformPoint(corner));
                    radius = Mathf.Max(radius, Mathf.Abs(local.x), Mathf.Abs(local.y));
                }
            }
            // La boîte englobante donne le bord extérieur : on vise le milieu de la jante.
            return radius > .05f ? Mathf.Clamp(radius * .88f, .1f, .3f) : .17f;
        }

        // ------------------------------------------------------------------ visuels

        GameObject MakeItemVisual(Hand hand)
        {
            GameObject source = null;
            if (cockpit && cockpit.itemModels != null && (int)inventory.Held < cockpit.itemModels.Length)
                source = cockpit.itemModels[(int)inventory.Held];
            GameObject copy;
            if (source)
            {
                copy = Instantiate(source);
                copy.SetActive(true);
                foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var b in copy.GetComponentsInChildren<Rigidbody>(true)) Destroy(b);
                foreach (var m in copy.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(m);
                copy.transform.localScale = source.transform.lossyScale;
            }
            else
            {
                copy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(copy.GetComponent<Collider>());
                copy.transform.localScale = Vector3.one * .12f;
            }
            copy.name = "Objet en main";
            copy.transform.SetParent(hand.root, true);
            copy.transform.localPosition = new Vector3(0, -.03f, .06f);
            copy.transform.localRotation = Quaternion.identity;
            return copy;
        }

        void UpdateVisual(Hand hand)
        {
            if (!hand.root) return;
            bool show = hand.tracked && haveTracking;
            hand.root.gameObject.SetActive(show);
            if (!show) return;
            float targetCurl = hand.mode != Mode.Free ? 1 : hand.grip ? .8f : .1f;
            float trigger = hand.device.TryGetFeatureValue(CommonUsages.trigger, out float tr) ? tr : 0;
            hand.curl = Mathf.MoveTowards(hand.curl, targetCurl, Time.deltaTime * 8);
            if (hand.mode == Mode.Wheel && wheel)
            {
                // Prise de jante : paume côté pilote, doigts vers l'extérieur qui s'enroulent autour de la jante.
                Vector3 rim = wheel.TransformPoint(hand.rimOnWheel);
                Vector3 axis = WheelRest * Vector3.forward;   // perpendiculaire au volant, en s'éloignant du pilote
                Vector3 radial = Vector3.ProjectOnPlane(rim - wheel.position, axis);
                radial = radial.sqrMagnitude > 1e-6f ? radial.normalized : wheel.up;
                // Doigts : vers l'extérieur et vers l'avant, pour envelopper la jante.
                // Dos de la main : vers le pilote et vers l'extérieur. La paume repose sur la jante.
                Vector3 fingers = (radial * wheelFingerOut + axis * wheelFingerForward).normalized;
                Vector3 back = (radial * wheelFingerForward - axis * wheelFingerOut).normalized;
                hand.root.SetPositionAndRotation(rim + back * wheelPalmLift, Quaternion.LookRotation(fingers, back));
            }
            else
            {
                // Repère « grip » OpenXR : doigts vers l'avant de la manette, paume tournée vers l'intérieur.
                hand.root.SetPositionAndRotation(hand.position, hand.rotation * Quaternion.Euler(0, 0, -hand.side * 90));
            }
            for (int n = 0; n < hand.fingerBases.Length; n++)
            {
                // L'index suit aussi la gâchette.
                float c = n == 0 ? Mathf.Max(hand.curl * .85f, trigger) : hand.curl;
                hand.fingerBases[n].localRotation = Quaternion.Euler(c * 75, 0, 0);
                var middle = hand.fingerBases[n].GetChild(0);
                if (middle) middle.localRotation = Quaternion.Euler(c * 80, 0, 0);
            }
            if (hand.thumb) hand.thumb.localRotation = Quaternion.Euler(0, -hand.side * (25 + hand.curl * 30), hand.side * hand.curl * 35);
        }

        void BuildHand(Hand hand)
        {
            var root = new GameObject(hand.side < 0 ? "Main VR gauche" : "Main VR droite").transform;
            root.SetParent(motor.transform.parent, false);
            hand.root = root;
            hand.fingerBases = new Transform[0];
            // Gants du projet si présents, sinon mains simples en blocs.
            var glovePrefab = Resources.Load<GameObject>(hand.side < 0 ? leftGloveResource : rightGloveResource);
            if (glovePrefab)
            {
                var glove = Instantiate(glovePrefab, root, false);
                glove.name = "Gant";
                glove.transform.localPosition = gloveOffset;
                glove.transform.localRotation = Quaternion.identity;
                glove.transform.localScale = Vector3.one * gloveScale;
                foreach (var c in glove.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in glove.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                root.gameObject.SetActive(false);
                return;
            }
            // Repère "grip" OpenXR : origine dans la paume, +Z vers l'avant de la manette.
            Part(root, glove, new Vector3(0, -.005f, -.01f), new Vector3(.08f, .028f, .095f), "Paume");
            Part(root, glove, new Vector3(0, -.005f, -.07f), new Vector3(.065f, .03f, .035f), "Poignet");
            hand.fingerBases = new Transform[4];
            for (int n = 0; n < 4; n++)
            {
                float x = hand.side * (.03f - n * .02f);
                float length = n == 1 ? .05f : n == 3 ? .036f : .045f;
                var joint = new GameObject("Doigt " + (n + 1)).transform;
                joint.SetParent(root, false);
                joint.localPosition = new Vector3(x, -.005f, .037f);
                Part(joint, skin, new Vector3(0, 0, length * .5f), new Vector3(.017f, .017f, length), "Phalange");
                var middle = new GameObject("Articulation").transform;
                middle.SetParent(joint, false);
                middle.localPosition = new Vector3(0, 0, length);
                Part(middle, skin, new Vector3(0, 0, length * .4f), new Vector3(.016f, .016f, length * .8f), "Bout");
                // GetChild(0) doit être l'articulation : on la place en premier.
                middle.SetSiblingIndex(0);
                hand.fingerBases[n] = joint;
            }
            var thumb = new GameObject("Pouce").transform;
            thumb.SetParent(root, false);
            thumb.localPosition = new Vector3(hand.side * .045f, -.01f, -.015f);
            Part(thumb, skin, new Vector3(hand.side * .012f, 0, .025f), new Vector3(.019f, .019f, .05f), "Pouce");
            hand.thumb = thumb;
            root.gameObject.SetActive(false);
        }

        static void Part(Transform parent, Material material, Vector3 position, Vector3 scale, string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material MakeMaterial(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = "Main VR" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            material.color = color;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .25f);
            return material;
        }

        static void Pulse(Hand hand, float amplitude, float duration)
        {
            if (hand.device.isValid && hand.device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                hand.device.SendHapticImpulse(0, amplitude, duration);
        }

        void OnDisable()
        {
            if (hands == null) return;
            foreach (var hand in hands) Release(hand, false);
        }

        void OnDestroy()
        {
            if (hands != null) foreach (var hand in hands) if (hand.root) Destroy(hand.root.gameObject);
            if (skin) Destroy(skin);
            if (glove) Destroy(glove);
        }
    }
}
