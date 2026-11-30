using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Fabrique un kart IA à partir du kart joueur : même physique (KartMotor), même carrosserie extérieure
    /// repeinte à la couleur du pilote, et le personnage assis au volant.
    /// </summary>
    public class RivalKartBuilder
    {
        readonly KartMotor player;
        readonly string motorJson;
        readonly KartInventory playerInventory;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");

        public RivalKartBuilder(KartMotor player)
        {
            this.player = player;
            motorJson = JsonUtility.ToJson(player);
            playerInventory = player.GetComponent<KartInventory>();
        }

        public RivalDriver Build(RivalRoster.Pilot pilot, Pose pose, int index)
        {
            var go = new GameObject("IA_" + pilot.id);
            go.layer = player.gameObject.layer;
            go.transform.SetPositionAndRotation(pose.position, pose.rotation);

            // physique : collider identique au kart joueur, puis Rigidbody + moteur
            var src = player.GetComponent<BoxCollider>();
            var box = go.AddComponent<BoxCollider>();
            if (src) { box.center = src.center; box.size = src.size; }
            else { box.center = new Vector3(0, .35f, 0); box.size = new Vector3(1.15f, .65f, 1.65f); }
            var body = go.AddComponent<Rigidbody>();
            var input = go.AddComponent<KartInput>();
            input.useExternalInput = true;
            input.externalInput = default;
            var motor = go.AddComponent<KartMotor>();
            JsonUtility.FromJsonOverwrite(motorJson, motor);
            motor.input = input;
            motor.visual = null;
            motor.driveLocked = false;
            motor.assistedDriving = true;
            body.position = pose.position; body.rotation = pose.rotation;

            // carrosserie, posée sur un pivot qui épouse la pente et sert à la toupie
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(go.transform, false);
            Transform visual = BuildVisual(pivot, pilot);
            motor.visual = visual;

            var recovery = go.AddComponent<KartRecovery>();
            recovery.offTrackDelay = 2.5f;
            go.AddComponent<KartBumper>();
            go.AddComponent<KartSpinOut>();
            go.AddComponent<KartGroundStick>().pivot = pivot;
            go.AddComponent<KartVoice>().pilotId = pilot.id;

            var driver = go.AddComponent<RivalDriver>();
            driver.Init(pilot, motor, index, playerInventory);
            motor.SetCheckpoint(pose.position, pose.rotation);
            return driver;
        }

        Transform BuildVisual(Transform root, RivalRoster.Pilot pilot)
        {
            Transform visual;
            if (player.visual)
            {
                var clone = Object.Instantiate(player.visual.gameObject, root, false);
                clone.name = "Carrosserie_" + pilot.id;
                clone.SetActive(true);
                visual = clone.transform;
                visual.localPosition = player.visual.localPosition;
                visual.localRotation = Quaternion.identity;
                visual.localScale = player.visual.localScale;
                Strip(clone);
                Repaint(clone, pilot.paint);
            }
            else
            {
                visual = new GameObject("Carrosserie_" + pilot.id).transform;
                visual.SetParent(root, false);
            }

            // le pilote, assis dans le repère du kart Keith
            var model = RivalRoster.Model(pilot.id);
            if (model)
            {
                Transform seatFrame = FindDeep(visual, "Complete racing kart") ?? visual;
                var driver = Object.Instantiate(model, seatFrame, false);
                driver.name = "Pilote_" + pilot.id;
                driver.transform.localPosition = Vector3.zero;
                driver.transform.localRotation = Quaternion.identity;
                driver.transform.localScale = Vector3.one;
                foreach (var c in driver.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                foreach (var r in driver.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                SetLayer(driver.transform, root.root.gameObject.layer);
            }
            else Debug.LogWarning($"[DeVinci Kart] Modèle du pilote introuvable : Resources/Pilotes/{pilot.id}.glb");

            // plaque nominative au-dessus du kart (lisible de loin)
            var tag = new GameObject("Nom_" + pilot.id);
            tag.transform.SetParent(root, false);
            tag.transform.localPosition = new Vector3(0, 2.05f, 0);
            var tm = tag.AddComponent<TextMesh>();
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.text = pilot.display; tm.fontSize = 64; tm.characterSize = .012f;
            tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold;
            tm.color = Color.Lerp(pilot.paint, Color.white, .35f);
            tag.AddComponent<FaceCamera>();
            return visual;
        }

        /// <summary>Ne garde que le visuel : plus de scripts, colliders, caméras, sons ni lumières.</summary>
        static void Strip(GameObject go)
        {
            foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(b);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
            foreach (var c in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(c.gameObject);
            foreach (var c in go.GetComponentsInChildren<TrailRenderer>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Canvas>(true)) Object.DestroyImmediate(c.gameObject);
        }

        /// <summary>La peinture du kart (bleu Keith ou cuivre DeVinci) prend la couleur du pilote.</summary>
        static void Repaint(GameObject go, Color paint)
        {
            Material painted = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (!m) continue;
                    string n = m.name.ToLowerInvariant();
                    if (!(n.Contains("blue") || n.Contains("cuivre") || n.Contains("paint") || n.Contains("carrosserie"))) continue;
                    if (!painted)
                    {
                        painted = new Material(m) { name = "Peinture IA" };
                        if (painted.HasProperty(BaseColor)) painted.SetColor(BaseColor, paint);
                        if (painted.HasProperty(LegacyColor)) painted.SetColor(LegacyColor, paint);
                    }
                    mats[i] = painted; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static Transform FindDeep(Transform t, string prefix)
        {
            if (t.name.StartsWith(prefix)) return t;
            foreach (Transform c in t) { var f = FindDeep(c, prefix); if (f) return f; }
            return null;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }
    }

    /// <summary>Oriente une étiquette vers la caméra active.</summary>
    public class FaceCamera : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (!cam) return;
            Vector3 d = transform.position - cam.transform.position;
            if (d.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            // invisible de trop près (dans le cockpit) ou trop loin
            float m = d.magnitude;
            var r = GetComponent<Renderer>();
            if (r) r.enabled = m > 4f && m < 70f;
        }
    }
}
