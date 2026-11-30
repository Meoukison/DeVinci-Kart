using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace KartLab
{
    [System.Serializable]
    public struct DriveInput
    {
        public float steering, throttle, brake;
        public bool skill, use, reset, pause, camera, backward, forward, horn;
    }

    /// <summary>Two-hand virtual wheel; replace this adapter to integrate another input provider.</summary>
    public class KartInput : MonoBehaviour
    {
        [Tooltip("VR : angle du volant (degrés, de chaque côté) pour braquer à fond.")]
        public float wheelRange = 90f;
        [Tooltip("VR : zone morte (degrés) au centre du volant, pour rouler droit sans micro-corrections.")]
        public float wheelDeadzoneDegrees = 2f;
        public float steeringSmoothing = 8f;
        public DriveInput Current { get; private set; }
        public bool WheelHeld { get; private set; }
        public bool XRActive => XRSettings.isDeviceActive;
        public bool useExternalInput;
        public DriveInput externalInput;
        public Vector3 leftPosition, rightPosition;
        public Quaternion leftRotation, rightRotation;
        public bool leftTracked, rightTracked;
        /// <summary>Mains VR (volant à une ou deux mains). Renseigné par KartVRHands.</summary>
        [System.NonSerialized] public KartVRHands hands;
        [Tooltip("En VR, en dessous de cette valeur la gâchette est ignorée.")]
        public float triggerDeadzone = .06f;
        float neutral, steering;
        bool wasHeld;
        Quaternion wheelHeading=Quaternion.identity;

        public void Recalibrate(){wasHeld=false;steering=0;}

        public static float WheelAngle(Vector3 left, Vector3 right)
        {
            Vector3 delta = right - left;
            return Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        }

        void Update()
        {
            if (useExternalInput) { Current = externalInput; return; }
            DriveInput input = default;
            if (XRActive)
            {
                XRDevice l = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                XRDevice r = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                leftTracked = ReadPose(l, out leftPosition, out leftRotation);
                rightTracked = ReadPose(r, out rightPosition, out rightRotation);
                float target = 0;
                bool useHands = hands && hands.isActiveAndEnabled;
                if (useHands)
                {
                    // Une ou deux mains posées sur le volant : l'angle vient directement du volant.
                    WheelHeld = hands.OnWheel;
                    if (WheelHeld) target = hands.Steering;
                }
                else
                {
                    bool grips = Button(l, CommonUsages.gripButton) && Button(r, CommonUsages.gripButton);
                    WheelHeld = leftTracked && rightTracked && grips && Vector3.Distance(leftPosition, rightPosition) > .12f;
                }
                if (WheelHeld && !useHands)
                {
                    if(!wasHeld)
                    {var head=InputDevices.GetDeviceAtXRNode(XRNode.Head);if(head.TryGetFeatureValue(CommonUsages.deviceRotation,out Quaternion heading))wheelHeading=Quaternion.Euler(0,heading.eulerAngles.y,0);}
                    float angle = WheelAngle(Quaternion.Inverse(wheelHeading)*leftPosition, Quaternion.Inverse(wheelHeading)*rightPosition);
                    if (!wasHeld) neutral = angle;
                    target = Mathf.Clamp(-Mathf.DeltaAngle(neutral, angle) / wheelRange, -1, 1);
                }
                // Gâchette droite : accélérer. Gâchette gauche : freiner puis reculer.
                input.throttle = rightTracked ? Trigger(r) : 0;
                // Lâcher le volant ou perdre le suivi : le braquage revient doucement au centre.
                // Mains sur le volant : réponse directe (pas de lissage, le volant suit déjà les mains).
                if (WheelHeld && useHands) steering = target;
                else steering = Mathf.Lerp(steering, target, 1 - Mathf.Exp(-steeringSmoothing * Time.unscaledDeltaTime));
                input.steering = steering;
                // Champignon / étoile tenu dans la main gauche : sa gâchette l'active au lieu de freiner.
                bool triggerOnItem = useHands && hands.LeftTriggerOnItem;
                input.brake = leftTracked && !triggerOnItem ? Trigger(l) : 0;
                input.skill = rightTracked && Button(r, CommonUsages.primaryButton);
                input.use = leftTracked && Button(l, CommonUsages.primaryButton);
                input.backward=l.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 stick)&&stick.y<-.5f;
                // Stick gauche vers le haut + X : banane / carapace lancée DEVANT ; vers le bas + X : DERRIÈRE.
                input.forward=stick.y>.5f;
                input.reset = leftTracked && Button(l, CommonUsages.secondaryButton);
                input.pause = rightTracked && Button(r, CommonUsages.secondaryButton);
                input.horn = rightTracked && Button(r, CommonUsages.primary2DAxisClick);
                wasHeld = WheelHeld;
            }
            else
            {
                var k = Keyboard.current;
                if (k != null)
                {
                    float target = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                    steering = Mathf.MoveTowards(steering, target, Time.unscaledDeltaTime * (target==0 ? 6 : 4));
                    input.steering = steering;
                    input.throttle = k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0;
                    input.brake = k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0;
                    input.skill = k.spaceKey.isPressed;
                    // E : objet lancé DEVANT (carapace, banane en cloche) · Q : objet lâché / lancé DERRIÈRE
                    input.use = k.eKey.isPressed || k.eKey.wasPressedThisFrame || k.qKey.isPressed || k.qKey.wasPressedThisFrame;
                    input.backward=k.qKey.isPressed||k.qKey.wasPressedThisFrame;
                    input.forward=k.eKey.isPressed||k.eKey.wasPressedThisFrame;
                    input.reset = k.rKey.isPressed;
                    input.pause = k.escapeKey.isPressed || k.escapeKey.wasPressedThisFrame;
                    input.camera = k.cKey.isPressed || k.cKey.wasPressedThisFrame;
                    input.horn = k.hKey.isPressed || k.hKey.wasPressedThisFrame;
                }
                var g = Gamepad.current;
                if (g != null)
                {
                    // Manette : stick gauche = volant, RT = accélérer, LT = freiner, A = dérapage,
                    // RB / X = objet (stick vers le haut : devant, vers le bas : derrière), Y = retour piste, Start = pause.
                    Vector2 st = g.leftStick.ReadValue();
                    if (Mathf.Abs(st.x) > .12f) { steering = Mathf.MoveTowards(steering, st.x, Time.unscaledDeltaTime * 6); input.steering = steering; }
                    input.throttle = Mathf.Max(input.throttle, g.rightTrigger.ReadValue());
                    input.brake = Mathf.Max(input.brake, g.leftTrigger.ReadValue());
                    input.skill |= g.buttonSouth.isPressed;
                    bool itemBtn = g.rightShoulder.isPressed || g.buttonWest.isPressed;
                    input.use |= itemBtn;
                    if (itemBtn) { input.backward |= st.y < -.5f; input.forward |= st.y > .5f; }
                    input.reset |= g.buttonNorth.isPressed;
                    input.pause |= g.startButton.isPressed;
                    input.camera |= g.selectButton.isPressed;
                    input.horn |= g.leftStickButton.isPressed;
                }
            }
            Current = input;
        }

        float Trigger(XRDevice d)
        {
            float v = Axis(d, CommonUsages.trigger);
            return v < triggerDeadzone ? 0 : Mathf.InverseLerp(triggerDeadzone, 1, v);
        }
        static bool ReadPose(XRDevice d, out Vector3 p, out Quaternion q)
        {
            bool a = d.TryGetFeatureValue(CommonUsages.devicePosition, out p);
            bool b = d.TryGetFeatureValue(CommonUsages.deviceRotation, out q);
            // Certains runtimes OpenXR n'exposent pas isTracked : on ne l'exige que s'il existe.
            bool tracked = !d.TryGetFeatureValue(CommonUsages.isTracked, out bool t) || t;
            return d.isValid && a && b && tracked;
        }
        static bool Button(XRDevice d, InputFeatureUsage<bool> feature) => d.TryGetFeatureValue(feature, out bool v) && v;
        static float Axis(XRDevice d, InputFeatureUsage<float> feature) => d.TryGetFeatureValue(feature, out float v) ? v : 0;
        public void Haptic(float amplitude = .25f, float duration = .1f)
        {
            if (useExternalInput) return;   // karts IA : ne pas faire vibrer les manettes du joueur
            foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand })
            {
                var d = InputDevices.GetDeviceAtXRNode(node);
                if (d.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                    d.SendHapticImpulse(0, amplitude, duration);
            }
        }
    }
}
