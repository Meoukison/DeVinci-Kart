using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using XRDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace DeVinciKart
{
    /// <summary>
    /// Rend le menu principal (Menu_Principal) jouable dans le casque :
    ///  - l'interface écran devient un grand panneau 3D posé à 2,6 m devant le joueur ;
    ///  - un rayon laser part de chaque manette, la gâchette ou A clique sur le bouton visé ;
    ///  - la tête est suivie (rotation + position) sans jamais bouger toute seule.
    /// Branche aussi les boutons Contre-la-montre et Multijoueur.
    /// Rien à câbler dans la scène : s'installe tout seul.
    /// </summary>
    public class MenuVR : MonoBehaviour
    {
        [Tooltip("Distance (m) de l'écran du menu en VR.")] public float screenDistance = 1.9f;
        [Tooltip("Rayon de courbure de l'écran (m). Très grand = écran plat.")] public float curveRadius = 500f;
        [Tooltip("Largeur (m) de l'écran du menu en VR (2,8 m à 2 m ≈ 70° : il remplit la vue sans déformation).")] public float screenWidth = 4.4f;
        [Tooltip("Hauteur du centre de l'écran par rapport aux yeux (m).")] public float screenHeight = -.1f;
        RenderTexture menuRT; Camera uiCam; Transform screen;
        GameObject floor; MenuShowcase showcase;
        [Tooltip("Hauteur des yeux au-dessus du sol virtuel si le casque ne la donne pas (assis dans un kart ≈ 1,2 m).")]
        public float defaultEyeHeight = 1.2f;

        /// <summary>
        /// Pose le sol virtuel à la vraie hauteur de la tête (origine « sol » du Quest), sinon à hauteur d'un pilote assis :
        /// avant, le sol était 1,65 m sous les yeux et on avait l'impression d'être perché.
        /// </summary>
        void PlaceWorld(float eyeHeight)
        {
            eyeHeight = Mathf.Clamp(eyeHeight, .9f, 1.9f);
            float floorY = cam.transform.position.y - eyeHeight;
            if (floor) floor.transform.position = new Vector3(cam.transform.position.x, floorY, cam.transform.position.z);
            Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (f.sqrMagnitude < .1f) f = rig.forward;
            if (showcase) Destroy(showcase);
            showcase = gameObject.AddComponent<MenuShowcase>();
            showcase.Build(cam.transform.position, f, floorY);
            if (screen)
            {
                // le bas du panneau ne passe jamais sous le sol
                float h = screenWidth * 1080f / 1920f;
                float minCenter = floorY + h * .5f + .05f;
                if (screen.position.y < minCenter) screen.position = new Vector3(screen.position.x, minCenter, screen.position.z);
            }
        }
        [Tooltip("Menu VR en vraie 3D (stand Mario Kart avec panneaux 3D). Décoché : ancien écran incurvé.")]
        public bool use3DMenu = false;
        Menu3D menu3D;
        bool stickHeld, autoCentered;
        Board3D lastHover3;
        static XRDevice r0() => InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

        /// <summary>Remet l'écran du menu face au regard du joueur, à hauteur des yeux.</summary>
        void Recenter()
        {
            if (!screen || !cam) return;
            Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (f.sqrMagnitude < .1f) return;
            screen.SetPositionAndRotation(cam.transform.position + f * screenDistance + Vector3.up * screenHeight, Quaternion.LookRotation(f, Vector3.up));
        }

        EsilvMenuSimple menu;
        Canvas canvas;
        Camera cam;
        Transform rig;
        bool vr, headSet;
        Vector3 headOrigin;
        Quaternion headYaw = Quaternion.identity;
        readonly LineRenderer[] lasers = new LineRenderer[2];
        readonly Transform[] dots = new Transform[2];
        readonly bool[] wasPressed = new bool[2];
        Button hovered;
        readonly Dictionary<Button, Vector3> baseScale = new Dictionary<Button, Vector3>();
        AudioClip clickClip, hoverClip;
        int activeHand = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<MenuVR>()) return;
            var m = FindAnyObjectByType<EsilvMenuSimple>();
            if (!m) return;
            var go = new GameObject("MenuVR (casque + boutons)");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<MenuVR>().menu = m;
            MenuStyler.Install(m);
        }

        IEnumerator Start()
        {
            canvas = menu.GetComponentInParent<Canvas>();
            if (!canvas) canvas = FindAnyObjectByType<Canvas>();
            cam = Camera.main;
            clickClip = DKFx.Clip("Audio/Sfx/ObjetPret");
            hoverClip = DKFx.Clip("Audio/Sfx/Plot");
            WireButtons();

            // Le casque démarre un peu après la scène : on l'attend quelques secondes.
            var xr = UnityEngine.XR.Management.XRGeneralSettings.Instance;
            if (xr && xr.Manager && xr.Manager.activeLoader)
            {
                float until = Time.realtimeSinceStartup + 4f;
                while (!XRSettings.isDeviceActive && Time.realtimeSinceStartup < until) yield return null;
            }
            vr = XRSettings.isDeviceActive;
            if (vr && canvas && cam) SetupVR();
        }

        // ------------------------------------------------------------------ boutons

        void WireButtons()
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = b.name.ToLowerInvariant();
                string label = Label(b).ToLowerInvariant();
                if (n.Contains("contre") || label.Contains("contre"))
                {
                    b.onClick.RemoveAllListeners();
                    b.onClick.AddListener(menu.OuvrirContreLaMontre);
                }
                else if (n.Contains("multi") || label.Contains("multi"))
                {
                    b.onClick.RemoveAllListeners();
                    var btn = b;
                    b.onClick.AddListener(() => StartCoroutine(Toast(btn, "Bientôt !")));
                }
            }
        }

        static string Label(Button b)
        {
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (t) return t.text;
            var u = b.GetComponentInChildren<Text>(true);
            return u ? u.text : "";
        }

        IEnumerator Toast(Button b, string text)
        {
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (!t) yield break;
            string old = t.text;
            t.text = text;
            yield return new WaitForSecondsRealtime(1.4f);
            t.text = old;
        }

        // ------------------------------------------------------------------ VR

        void SetupVR()
        {
            // rig : la caméra devient la tête du joueur
            rig = new GameObject("Rig_VR_Menu").transform;
            rig.SetPositionAndRotation(cam.transform.position, Quaternion.Euler(0, cam.transform.eulerAngles.y, 0));
            cam.transform.SetParent(rig, true);
            cam.nearClipPlane = .05f;

            // Menu en vraie 3D (stand, karts, panneaux) : voir Menu3D.
            if (use3DMenu)
            {
                canvas.enabled = false;
                menu3D = gameObject.AddComponent<Menu3D>();
                menu3D.Init(menu, rig, cam);
            }
            else
            {
            // Ancienne version : le menu est rendu dans une texture par une caméra dédiée (hors casque), puis affiché sur un grand écran 3D.
            // Ainsi il est identique dans les DEUX yeux (certains shaders d'interface ne gèrent pas le rendu stéréo
            // « single pass instanced » du Quest et n'apparaissaient que dans un œil).
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < .1f) fwd = Vector3.forward;
            int uiLayer = LayerMask.NameToLayer("UI"); if (uiLayer < 0) uiLayer = 5;
            menuRT = new RenderTexture(2560, 1440, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Menu_VR" };
            var uiGo = new GameObject("Camera_Menu_Texture");
            uiGo.transform.position = new Vector3(0, -3000, 0);
            uiCam = uiGo.AddComponent<Camera>();
            uiCam.clearFlags = CameraClearFlags.SolidColor;
            uiCam.backgroundColor = new Color(.1f, .04f, .16f, 1f);
            uiCam.cullingMask = 1 << uiLayer;
            uiCam.orthographic = false; uiCam.nearClipPlane = .1f; uiCam.farClipPlane = 10f;
            uiCam.stereoTargetEye = StereoTargetEyeMask.None;
            uiCam.targetTexture = menuRT;
            var uiData = uiGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            uiData.renderPostProcessing = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = uiCam;
            canvas.planeDistance = 1f;
            cam.cullingMask &= ~(1 << uiLayer);
            foreach (var t in canvas.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = uiLayer;

            // grand écran incurvé façon cinéma, ~75° de champ : lisible sans effort
            screen = new GameObject("Ecran_Menu").transform;
            screen.SetPositionAndRotation(rig.position + fwd * screenDistance + Vector3.up * screenHeight, Quaternion.LookRotation(fwd, Vector3.up));
            var mf = screen.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = CurvedScreen(screenWidth, screenWidth * 1080f / 1920f, curveRadius, 32);
            var mr = screen.gameObject.AddComponent<MeshRenderer>();
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (!unlit) unlit = Resources.Load<Shader>("Shaders/DK_Sprite3D");   // export : shader toujours présent
            var m = new Material(unlit);
            m.SetTexture("_BaseMap", menuRT); m.mainTexture = menuRT;
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // cadre lumineux
            var frame = new GameObject("Cadre").transform;
            frame.SetParent(screen, false);
            frame.localPosition = new Vector3(0, 0, .03f);
            frame.gameObject.AddComponent<MeshFilter>().sharedMesh = CurvedScreen(screenWidth + .08f, screenWidth * 1080f / 1920f + .08f, curveRadius, 32);
            var fm = new Material(unlit); fm.SetColor("_BaseColor", new Color(1f, .3f, .7f)); fm.color = new Color(1f, .3f, .7f);
            frame.gameObject.AddComponent<MeshRenderer>().sharedMaterial = fm;

            // un sol et un ciel doux pour ne pas flotter dans le vide
            floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Sol_Menu";
            Destroy(floor.GetComponent<Collider>());
            floor.transform.position = rig.position + Vector3.down * 1.65f;
            floor.transform.localScale = new Vector3(14f, .02f, 14f);
            floor.GetComponent<Renderer>().sharedMaterial = DKFx.LitMat(new Color(.16f, .2f, .32f), 0f, .3f);

            // modèles 3D autour du panneau : construits quand la hauteur réelle de la tête est connue (PlaceWorld)
            if (!XRSettings.isDeviceActive) PlaceWorld(defaultEyeHeight);
            }

            for (int h = 0; h < 2; h++)
            {
                var lr = new GameObject(h == 0 ? "Laser_G" : "Laser_D").AddComponent<LineRenderer>();
                lr.transform.SetParent(rig, false);
                lr.positionCount = 2; lr.useWorldSpace = true;
                lr.widthCurve = new AnimationCurve(new Keyframe(0, .006f), new Keyframe(1, .002f));
                lr.sharedMaterial = DKFx.SpriteMat(Color.white);
                lr.startColor = new Color(1f, .85f, .3f, .9f); lr.endColor = new Color(1f, .5f, .9f, .2f);
                lasers[h] = lr;
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(dot.GetComponent<Collider>());
                dot.transform.localScale = Vector3.one * .045f;
                dot.GetComponent<Renderer>().sharedMaterial = DKFx.SpriteMat(new Color(1f, .9f, .3f));
                dots[h] = dot.transform;
            }
            Debug.Log("[DeVinci Kart] Menu en VR : vise un bouton et appuie sur la gâchette (ou A).");
        }

        void Update()
        {
#if UNITY_EDITOR
            // Test sans casque (éditeur) : F10 affiche le menu comme dans le casque (écran incurvé).
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (!vr && kb != null && kb.f10Key.wasPressedThisFrame && canvas && cam) { vr = true; SetupVR(); }
#endif
            if (!vr || !rig) return;
#if UNITY_EDITOR
            // Test sans casque : la souris vise et clique dans le menu 3D.
            if (menu3D && !XRSettings.isDeviceActive)
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse != null)
                {
                    var bm = menu3D.Pick(cam.ScreenPointToRay(mouse.position.ReadValue()), out _);
                    menu3D.Hover(bm);
                    if (mouse.leftButton.wasPressedThisFrame) menu3D.Press(bm);
                    if (mouse.rightButton.wasPressedThisFrame) menu3D.Back();
                }
            }
#endif

            // tête
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 hp) &&
                head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion hr))
            {
                if (!headSet) { headOrigin = hp; headYaw = Quaternion.Euler(0, hr.eulerAngles.y, 0); headSet = true; }
                cam.transform.localPosition = Quaternion.Inverse(headYaw) * (hp - headOrigin);
                cam.transform.localRotation = Quaternion.Inverse(headYaw) * hr;
                if (!autoCentered)
                {
                    autoCentered = true;
                    if (menu3D) menu3D.Recenter(cam.transform.position, cam.transform.forward);
                    else
                    {
                        Recenter();
                        // origine « sol » : la position de la tête donne la vraie hauteur des yeux
                        PlaceWorld(hp.y > .8f && hp.y < 2.1f ? hp.y : defaultEyeHeight);
                    }
                }
            }

            Button target = null; int targetHand = -1;
            for (int h = 0; h < 2; h++)
            {
                var dev = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
                bool ok = AimPose(h == 0, dev, out Vector3 p, out Quaternion q);
                lasers[h].enabled = ok; dots[h].gameObject.SetActive(false);
                if (!ok) continue;
                Vector3 origin = rig.TransformPoint(Quaternion.Inverse(headYaw) * (p - headOrigin));
                Vector3 dir = rig.rotation * (Quaternion.Inverse(headYaw) * q) * Vector3.forward;
                Vector3 end = origin + dir * 4f;
                bool pressed3 = Axis(dev, CommonUsages.trigger) > .6f || Btn(dev, CommonUsages.primaryButton);
                if (menu3D)
                {
                    var b3 = menu3D.Pick(new Ray(origin, dir), out Vector3 hit3);
                    if (hit3 != Vector3.zero) end = hit3;
                    lasers[h].SetPosition(0, origin); lasers[h].SetPosition(1, end);
                    lasers[h].widthMultiplier = h == activeHand ? 1f : .5f;
                    if (hit3 != Vector3.zero) { dots[h].gameObject.SetActive(true); dots[h].position = end; }
                    if (pressed3 && !wasPressed[h])
                    {
                        activeHand = h;
                        if (menu3D.Press(b3) && dev.TryGetHapticCapabilities(out var c3) && c3.supportsImpulse) dev.SendHapticImpulse(0, .5f, .08f);
                    }
                    wasPressed[h] = pressed3;
                    if (h == activeHand)
                    {
                        if (b3 && dev.TryGetHapticCapabilities(out var c4) && c4.supportsImpulse && b3 != lastHover3) dev.SendHapticImpulse(0, .15f, .03f);
                        lastHover3 = b3;
                        menu3D.Hover(b3);
                    }
                    continue;
                }
                var b = Pick(origin, dir, out Vector3 hit);
                if (b != null || hit != Vector3.zero) end = hit;
                lasers[h].SetPosition(0, origin); lasers[h].SetPosition(1, end);
                lasers[h].widthMultiplier = h == activeHand ? 1f : .5f;
                if (hit != Vector3.zero) { dots[h].gameObject.SetActive(true); dots[h].position = end; }
                bool pressed = Axis(dev, CommonUsages.trigger) > .6f || Btn(dev, CommonUsages.primaryButton);
                if (pressed && !wasPressed[h]) { activeHand = h; if (b) { target = b; targetHand = h; } }
                wasPressed[h] = pressed;
                if (h == activeHand && b) Hover(b);
                else if (h == activeHand && !b) Hover(null);
            }
            if (target && !MenuStyler.TitleShowing)
            {
                DKFx.Play2D(clickClip, .7f, 1.2f);
                var dev = InputDevices.GetDeviceAtXRNode(targetHand == 0 ? XRNode.LeftHand : XRNode.RightHand);
                if (dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse) dev.SendHapticImpulse(0, .5f, .08f);
                target.onClick.Invoke();
            }

            // clic d'un joystick : replace l'écran droit devant le regard
            var lh = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            bool stick = Btn(r0(), CommonUsages.primary2DAxisClick) || Btn(lh, CommonUsages.primary2DAxisClick);
            if (stick && !stickHeld) { if (menu3D) menu3D.Recenter(cam.transform.position, cam.transform.forward); else Recenter(); }
            stickHeld = stick;

            // B / Y : retour à l'accueil
            var r = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (Btn(r, CommonUsages.secondaryButton)) { if (menu3D) menu3D.Back(); else menu.AfficherAccueil(); }
        }

        Button Pick(Vector3 origin, Vector3 dir, out Vector3 hit)
        {
            hit = Vector3.zero;
            if (!screen) return null;
            // rayon contre le cylindre de l'écran (dans le repère de l'écran : centre du cylindre en z = -R)
            Vector3 o = screen.InverseTransformPoint(origin), dd = screen.InverseTransformDirection(dir);
            float R = curveRadius;
            Vector3 c = new Vector3(0, 0, -R);
            float a = dd.x * dd.x + dd.z * dd.z;
            float b2 = 2f * ((o.x - c.x) * dd.x + (o.z - c.z) * dd.z);
            float cc = (o.x - c.x) * (o.x - c.x) + (o.z - c.z) * (o.z - c.z) - R * R;
            float disc = b2 * b2 - 4f * a * cc;
            if (a < 1e-6f || disc < 0) return null;
            float t = (-b2 + Mathf.Sqrt(disc)) / (2f * a);
            if (t < 0 || t > 20f) return null;
            Vector3 lp = o + dd * t;
            float ang = Mathf.Atan2(lp.x, lp.z + R);
            float half = screenWidth * .5f / R;
            float h = screenWidth * 1080f / 1920f;
            float u = ang / (2f * half) + .5f, v = lp.y / h + .5f;
            if (u < 0 || u > 1 || v < 0 || v > 1) return null;
            hit = screen.TransformPoint(lp + new Vector3(0, 0, -.01f));
            Vector2 sp = new Vector2(u * menuRT.width, v * menuRT.height);
            Button best = null;
            foreach (var btn in canvas.GetComponentsInChildren<Button>())
            {
                if (!btn.interactable || !btn.isActiveAndEnabled) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)btn.transform, sp, uiCam)) best = btn;
            }
            return best;
        }

        /// <summary>Écran incurvé (portion de cylindre de rayon R centré sur le joueur), UV 0..1.</summary>
        static Mesh CurvedScreen(float width, float height, float R, int seg)
        {
            var mesh = new Mesh { name = "Ecran_incurve" };
            var verts = new Vector3[(seg + 1) * 2]; var uv = new Vector2[verts.Length]; var tris = new int[seg * 6];
            float half = width * .5f / R;
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg, ang = Mathf.Lerp(-half, half, u);
                float x = Mathf.Sin(ang) * R, z = Mathf.Cos(ang) * R - R;
                verts[i * 2] = new Vector3(x, -height * .5f, z); verts[i * 2 + 1] = new Vector3(x, height * .5f, z);
                uv[i * 2] = new Vector2(u, 0); uv[i * 2 + 1] = new Vector2(u, 1);
                if (i < seg) { int k = i * 6, v0 = i * 2; tris[k] = v0; tris[k + 1] = v0 + 1; tris[k + 2] = v0 + 2; tris[k + 3] = v0 + 1; tris[k + 4] = v0 + 3; tris[k + 5] = v0 + 2; }
            }
            mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        void Hover(Button b)
        {
            if (b == hovered) { if (b) Pulse(b); return; }
            hovered = b;
            if (!b) return;
            if (!baseScale.ContainsKey(b)) baseScale[b] = b.transform.localScale;
            DKFx.Play2D(hoverClip, .25f, 1.6f);
            var dev = InputDevices.GetDeviceAtXRNode(activeHand == 0 ? XRNode.LeftHand : XRNode.RightHand);
            if (dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse) dev.SendHapticImpulse(0, .15f, .03f);
            b.Select();
        }

        void Pulse(Button b) { }   // l'animation de survol est faite par MenuButtonFx

        // Pose de visée : OpenXR expose « PointerPosition / PointerRotation » (rayon du doigt) ; sinon, la pose de la poignée inclinée.
        static readonly InputFeatureUsage<Vector3> PointerPos = new InputFeatureUsage<Vector3>("PointerPosition");
        static readonly InputFeatureUsage<Quaternion> PointerRot = new InputFeatureUsage<Quaternion>("PointerRotation");

        /// <summary>
        /// Pose de visée de la manette (rayon qui sort du bout de la manette, comme dans le menu du Quest) :
        /// contrôles « pointerPosition / pointerRotation » d'OpenXR via l'Input System, sinon pose de la poignée inclinée.
        /// </summary>
        static bool AimPose(bool left, XRDevice legacy, out Vector3 p, out Quaternion q)
        {
            var dev = left ? UnityEngine.InputSystem.XR.XRController.leftHand : UnityEngine.InputSystem.XR.XRController.rightHand;
            if (dev != null)
            {
                var pp = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>("pointerPosition");
                var pr = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>("pointerRotation");
                if (pp != null && pr != null)
                {
                    p = pp.ReadValue(); q = pr.ReadValue();
                    if (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > .5f && p != Vector3.zero) return true;
                }
            }
            return Pose(legacy, out p, out q);
        }

        static bool Pose(XRDevice d, out Vector3 p, out Quaternion q)
        {
            if (!d.isValid) { p = default; q = Quaternion.identity; return false; }
            if (d.TryGetFeatureValue(PointerPos, out p) && d.TryGetFeatureValue(PointerRot, out q) && (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w) > .5f) return true;
            bool a = d.TryGetFeatureValue(CommonUsages.devicePosition, out p);
            bool b = d.TryGetFeatureValue(CommonUsages.deviceRotation, out q);
            q *= Quaternion.Euler(35f, 0, 0);
            return a && b;
        }

        static bool Btn(XRDevice d, InputFeatureUsage<bool> f) => d.TryGetFeatureValue(f, out bool v) && v;
        static float Axis(XRDevice d, InputFeatureUsage<float> f) => d.TryGetFeatureValue(f, out float v) ? v : 0f;
    }
}
