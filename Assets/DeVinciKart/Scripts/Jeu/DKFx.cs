using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace DeVinciKart
{
    /// <summary>
    /// Petits outils partagés par le menu VR, l'intro, le podium et les crédits :
    /// matériaux, textes 3D façon Mario Kart, fondus au noir visibles dans le casque,
    /// caméra de cinématique confortable en VR, sons 2D, confettis et feux d'artifice.
    /// </summary>
    public static class DKFx
    {
        public static bool VR => XRSettings.isDeviceActive;

        // ------------------------------------------------------------------ matériaux

        static Shader spriteShader, litShader;

        /// <summary>Matériau transparent non éclairé, visible dans les deux yeux du casque.</summary>
        public static Material SpriteMat(Color c)
        {
            if (!spriteShader) spriteShader = Resources.Load<Shader>("Shaders/DK_Sprite3D");
            if (!spriteShader || !spriteShader.isSupported) spriteShader = Shader.Find("Sprites/Default");
            var m = new Material(spriteShader) { color = c };
            return m;
        }

        public static Material LitMat(Color c, float metallic = 0f, float smoothness = .5f, Color? emission = null)
        {
            if (!litShader) litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(litShader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        // ------------------------------------------------------------------ rendu stéréo (les deux yeux)

        static Shader textShader;
        static readonly Dictionary<Font, Material> textMats = new Dictionary<Font, Material>();
        static Material spriteStereo;

        /// <summary>Matériau de texte 3D (TextMesh) visible dans les deux yeux (remplace « GUI/Text Shader »).</summary>
        public static Material TextMat(Font f)
        {
            if (!f) return null;
            if (textMats.TryGetValue(f, out var m) && m) return m;
            if (!textShader) textShader = Resources.Load<Shader>("Shaders/DK_Texte3D");
            if (!textShader || !textShader.isSupported) return f.material;
            m = new Material(textShader) { name = "Texte3D_" + f.name, mainTexture = f.material ? f.material.mainTexture : null };
            textMats[f] = m;
            return m;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void StereoInit()
        {
            textMats.Clear();
            Font.textureRebuilt -= OnFontRebuilt;
            Font.textureRebuilt += OnFontRebuilt;
        }

        static void OnFontRebuilt(Font f)
        {
            if (f && textMats.TryGetValue(f, out var m) && m && f.material) m.mainTexture = f.material.mainTexture;
        }

        /// <summary>Passe tous les textes 3D et sprites de la scène sur des shaders compatibles stéréo.</summary>
        public static void FixStereo()
        {
            foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
            {
                var r = tm.GetComponent<MeshRenderer>();
                if (!r || !tm.font) continue;
                var cur = r.sharedMaterial;
                if (cur && cur.shader && cur.shader.name.StartsWith("DeVinciKart/")) continue;
                var m = TextMat(tm.font);
                if (m) r.sharedMaterial = m;
            }
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                var cur = sr.sharedMaterial;
                if (cur && cur.shader && cur.shader.name != "Sprites/Default") continue;
                if (!spriteStereo) spriteStereo = SpriteMat(Color.white);
                sr.sharedMaterial = spriteStereo;
            }
        }

        // ------------------------------------------------------------------ textes 3D

        static Font font;
        public static Font Font => font ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>
        /// Texte 3D avec contour foncé épais et ombre portée (style titres Mario Kart).
        /// Renvoie la racine ; height = hauteur d'une ligne en mètres.
        /// </summary>
        public static Transform BigText(Transform parent, string text, float height, Color fill, Color? outline = null, bool rainbow = false)
        {
            var root = new GameObject("Texte3D").transform;
            root.SetParent(parent, false);
            Color edge = outline ?? new Color(.06f, .05f, .18f);
            float px = height * .045f;
            string body = rainbow ? Rainbow(text) : text;
            // ombre portée
            MakeLine(root, text, height, new Color(0, 0, 0, .55f), new Vector3(px * 1.4f, -px * 2f, px * 2f), false);
            // contour
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                MakeLine(root, text, height, edge, new Vector3(Mathf.Cos(a) * px, Mathf.Sin(a) * px, px * .5f), false);
            }
            // remplissage
            MakeLine(root, body, height, fill, Vector3.zero, true);
            return root;
        }

        static TextMesh MakeLine(Transform root, string text, float height, Color c, Vector3 offset, bool rich)
        {
            var go = new GameObject("l");
            go.transform.SetParent(root, false);
            go.transform.localPosition = offset;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            go.GetComponent<MeshRenderer>().sharedMaterial = TextMat(Font);
            tm.fontSize = 96;
            tm.characterSize = height * .1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.richText = rich;
            tm.text = text;
            tm.color = c;
            return tm;
        }

        static readonly Color[] RainbowColors =
        {
            new Color(1f, .25f, .2f), new Color(1f, .6f, .1f), new Color(1f, .88f, .15f),
            new Color(.35f, .9f, .3f), new Color(.25f, .7f, 1f), new Color(.65f, .45f, 1f), new Color(1f, .45f, .8f)
        };

        public static string Rainbow(string s)
        {
            var sb = new System.Text.StringBuilder();
            int k = 0;
            foreach (char ch in s)
            {
                if (ch == ' ' || ch == '\n') { sb.Append(ch); continue; }
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(RainbowColors[k++ % RainbowColors.Length])).Append('>').Append(ch).Append("</color>");
            }
            return sb.ToString();
        }

        /// <summary>Change l'opacité de tout un texte 3D (contour et ombre compris).</summary>
        public static void SetAlpha(Transform textRoot, float a)
        {
            if (!textRoot) return;
            foreach (var tm in textRoot.GetComponentsInChildren<TextMesh>(true))
            {
                var baseA = tm.GetComponent<BaseAlpha>();
                if (!baseA) { baseA = tm.gameObject.AddComponent<BaseAlpha>(); baseA.value = tm.color.a; }
                var c = tm.color; c.a = baseA.value * Mathf.Clamp01(a); tm.color = c;
                // le texte « riche » (arc-en-ciel) garde ses couleurs : on le masque sous un seuil
                if (tm.richText) tm.GetComponent<MeshRenderer>().enabled = a > .35f;
            }
        }

        // ------------------------------------------------------------------ sons

        static GameObject audioHost;
        public static AudioSource Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (!clip) return null;
            if (!audioHost) { audioHost = new GameObject("DK_Audio2D"); Object.DontDestroyOnLoad(audioHost); }
            var a = audioHost.AddComponent<AudioSource>();
            a.spatialBlend = 0f; a.volume = volume; a.pitch = pitch; a.clip = clip; a.Play();
            Object.Destroy(a, clip.length / Mathf.Max(.1f, pitch) + .2f);
            return a;
        }

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        public static AudioClip Clip(string path)
        {
            if (clips.TryGetValue(path, out var c)) return c;
            c = Resources.Load<AudioClip>(path);
            clips[path] = c;
            return c;
        }

        // ------------------------------------------------------------------ particules

        public static ParticleSystem Confetti(Vector3 pos, float radius = 4f, float duration = 6f)
        {
            var go = new GameObject("Confettis");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = duration; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .14f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = .18f;
            main.maxParticles = 1500;
            main.startColor = new ParticleSystem.MinMaxGradient(MakeGradient(RainbowColors)) { mode = ParticleSystemGradientMode.RandomColor };
            var em = ps.emission; em.rateOverTime = 180f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(radius * 2f, .2f, radius * 2f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var noise = ps.noise; noise.enabled = true; noise.strength = .6f; noise.frequency = .4f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SpriteMat(Color.white);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            Object.Destroy(go, duration + 6f);
            return ps;
        }

        public static void Firework(Vector3 pos, Color color)
        {
            var go = new GameObject("FeuArtifice");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = .2f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(.25f, .45f);
            main.gravityModifier = .35f;
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, .6f));
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 140) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 3f; lim.dampen = .12f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SpriteMat(Color.white);
            ps.Play();
            Object.Destroy(go, 3f);
        }

        static Gradient MakeGradient(Color[] cols)
        {
            var g = new Gradient();
            var keys = new GradientColorKey[Mathf.Min(8, cols.Length)];
            for (int i = 0; i < keys.Length; i++) keys[i] = new GradientColorKey(cols[i], i / (float)(keys.Length - 1));
            g.SetKeys(keys, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return g;
        }

        public static Color RandomBright() => RainbowColors[Random.Range(0, RainbowColors.Length)];

        // ------------------------------------------------------------------ divers

        /// <summary>Hauteur du sol sous un point (on ignore karts et déclencheurs).</summary>
        public static bool Ground(Vector3 p, out Vector3 hitPoint, float up = 4f, float down = 12f)
        {
            hitPoint = p;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * up, Vector3.down, up + down, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.normal.y < .5f || h.distance >= best) continue;
                if (h.collider.GetComponentInParent<KartLab.KartMotor>()) continue;
                best = h.distance; hitPoint = h.point;
            }
            return best < float.MaxValue;
        }

        public static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayerRecursive(c, layer);
        }

        /// <summary>Copie « vitrine » d'un kart : seulement les maillages (plus de scripts, colliders, caméras, sons…).</summary>
        public static GameObject VisualClone(Transform visual, Transform parent)
        {
            var clone = Object.Instantiate(visual.gameObject, parent, false);
            clone.SetActive(true);
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            foreach (var b in clone.GetComponentsInChildren<MonoBehaviour>(true)) Object.Destroy(b);
            foreach (var c in clone.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var c in clone.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(c);
            foreach (var c in clone.GetComponentsInChildren<AudioListener>(true)) Object.Destroy(c);
            foreach (var c in clone.GetComponentsInChildren<AudioSource>(true)) Object.Destroy(c);
            foreach (var c in clone.GetComponentsInChildren<Camera>(true)) Object.Destroy(c.gameObject);
            foreach (var c in clone.GetComponentsInChildren<Light>(true)) Object.Destroy(c);
            foreach (var c in clone.GetComponentsInChildren<ParticleSystem>(true)) Object.Destroy(c.gameObject);
            foreach (var c in clone.GetComponentsInChildren<TrailRenderer>(true)) Object.Destroy(c);
            foreach (var c in clone.GetComponentsInChildren<Canvas>(true)) Object.Destroy(c.gameObject);
            foreach (var c in clone.GetComponentsInChildren<TextMesh>(true)) Object.Destroy(c.gameObject);
            return clone;
        }

        /// <summary>Normalise un modèle à une hauteur donnée, posé sur son point le plus bas.</summary>
        public static void FitHeight(GameObject go, float height)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            if (b.size.y < 1e-4f) return;
            float k = height / b.size.y;
            go.transform.localScale *= k;
            rs = go.GetComponentsInChildren<Renderer>();
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector3 pivot = go.transform.position;
            go.transform.position += new Vector3(pivot.x - b.center.x, pivot.y - b.min.y, pivot.z - b.center.z);
        }
    }

    public class BaseAlpha : MonoBehaviour { public float value = 1f; }

    /// <summary>Fondu au noir accroché devant une caméra : visible dans le casque (contrairement à OnGUI).</summary>
    public class ScreenFade : MonoBehaviour
    {
        public float Alpha { get; set; }
        Material mat; GameObject quad;

        public static ScreenFade On(Camera cam)
        {
            if (!cam) return null;
            var f = cam.GetComponent<ScreenFade>();
            if (!f) f = cam.gameObject.AddComponent<ScreenFade>();
            return f;
        }

        void Awake()
        {
            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Fondu";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            var cam = GetComponent<Camera>();
            float d = Mathf.Max(.06f, (cam ? cam.nearClipPlane : .05f) + .02f);
            quad.transform.localPosition = new Vector3(0, 0, d);
            quad.transform.localScale = Vector3.one * d * 12f;
            mat = DKFx.SpriteMat(new Color(0, 0, 0, 0));
            mat.renderQueue = 4500;
            mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void LateUpdate()
        {
            mat.color = new Color(0, 0, 0, Mathf.Clamp01(Alpha));
            quad.SetActive(Alpha > .001f);
        }

        void OnDestroy() { if (mat) Destroy(mat); if (quad) Destroy(quad); }

        public System.Collections.IEnumerator To(float target, float seconds)
        {
            float from = Alpha;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                Alpha = Mathf.Lerp(from, target, t / seconds);
                yield return null;
            }
            Alpha = target;
        }
    }

    /// <summary>
    /// Caméra de cinématique. Sur écran : placée librement. Dans le casque : plans FIXES uniquement
    /// (le monde ne bouge jamais tout seul), horizon à plat, la tête du joueur reste libre de regarder autour.
    /// C'est ce qui évite la nausée : aucune accélération imposée, seulement des coupes en fondu au noir.
    /// </summary>
    public class CinematicCamera
    {
        public Camera Cam { get; }
        public ScreenFade Fade { get; }
        readonly bool vr;
        bool headSet;
        Vector3 headOrigin;
        Quaternion headYaw = Quaternion.identity;
        Camera disabledMain;

        public CinematicCamera(Transform parent, string name = "Camera_Cinematique")
        {
            vr = DKFx.VR;
            var main = Camera.main;
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            Cam = go.AddComponent<Camera>();
            if (main) Cam.CopyFrom(main);
            Cam.depth = (main ? main.depth : 0) + 20;
            Cam.nearClipPlane = .05f;
            Cam.farClipPlane = Mathf.Max(main ? main.farClipPlane : 1000f, 2500f);
            if (!vr) Cam.fieldOfView = 55f;
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = !vr;
            Fade = ScreenFade.On(Cam);
            if (main) { main.enabled = false; disabledMain = main; }
        }

        /// <summary>Recalibre la tête : le prochain plan est vu « droit devant » depuis là où le joueur regarde.</summary>
        public void ResetHead() => headSet = false;

        /// <summary>Place la caméra. En VR, la rotation vient du casque (seul le cap du plan est imposé).</summary>
        public void Place(Vector3 pos, Vector3 look)
        {
            Vector3 dir = look - pos;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            Quaternion aim = Quaternion.LookRotation(dir, Vector3.up);
            if (!vr) { Cam.transform.SetPositionAndRotation(pos, aim); return; }
            Quaternion yaw = Quaternion.Euler(0f, aim.eulerAngles.y, 0f);
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 hp) ||
                !head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion hr))
            { Cam.transform.SetPositionAndRotation(pos, yaw); return; }
            if (!headSet) { headOrigin = hp; headYaw = Quaternion.Euler(0f, hr.eulerAngles.y, 0f); headSet = true; }
            Quaternion basis = yaw * Quaternion.Inverse(headYaw);
            // La position de la tête est suivie (se pencher marche), mais limitée pour rester au point de vue.
            Vector3 delta = Vector3.ClampMagnitude(hp - headOrigin, .6f);
            Cam.transform.SetPositionAndRotation(pos + basis * delta, basis * hr);
        }

        /// <summary>Direction « devant » du joueur dans le plan courant (pour y poser les textes 3D en VR).</summary>
        public Vector3 Forward => Vector3.ProjectOnPlane(Cam.transform.forward, Vector3.up).normalized;

        public void Dispose()
        {
            if (disabledMain) disabledMain.enabled = true;
            if (Cam) Object.Destroy(Cam.gameObject);
        }
    }

    /// <summary>Petite animation « pop » : grossit vite, rebondit, se pose (titres, positions).</summary>
    public class PopIn : MonoBehaviour
    {
        public float delay, duration = .45f;
        public Vector3 target = Vector3.one;
        public bool bob = true;
        float t0;
        void Start() { t0 = Time.time + delay; transform.localScale = Vector3.zero; if (target == Vector3.one) target = Vector3.one; }
        public static PopIn Add(Transform t, float delay = 0f, bool bob = true)
        {
            var p = t.gameObject.AddComponent<PopIn>();
            p.target = t.localScale; p.delay = delay; p.bob = bob;
            t.localScale = Vector3.zero;
            return p;
        }
        void Update()
        {
            float u = (Time.time - t0) / duration;
            if (u < 0) { transform.localScale = Vector3.zero; return; }
            float s = u < .55f ? Mathf.Lerp(0f, 1.18f, u / .55f) : u < 1f ? Mathf.Lerp(1.18f, 1f, (u - .55f) / .45f) : 1f;
            if (bob && u >= 1f) s *= 1f + Mathf.Sin((Time.time - t0) * 3f) * .025f;
            transform.localScale = target * s;
        }
    }
}
