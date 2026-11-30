using System.Collections.Generic;
using System.IO;
using KartLab;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevices = UnityEngine.XR.InputDevices;

namespace DeVinciKart
{
    /// <summary>
    /// Mode CONTRE-LA-MONTRE (choisi dans le menu principal) :
    ///  - seul en piste, sans boîtes à objets, avec 3 champignons (champignon doré à 3 charges) donnés au GO ;
    ///  - chrono en direct (écran + tableau de bord dans le casque), temps intermédiaires comparés au record ;
    ///  - FANTÔME du meilleur temps : un kart translucide refait ta meilleure course ;
    ///  - à l'arrivée : temps, record, « NOUVEAU RECORD ! », A / Entrée pour rejouer, Y / M pour le menu.
    /// Le record et le fantôme sont enregistrés par circuit (dossier persistentDataPath).
    /// </summary>
    public class TimeTrialManager : MonoBehaviour
    {
        [System.Serializable] class Sample { public float t, s, x, y, z, yaw; }
        [System.Serializable] class Ghost { public float time; public List<Sample> samples = new List<Sample>(); }

        RivalRaceDirector dir;
        KartMotor player;
        Ghost best, current = new Ghost();
        float nextSample;
        bool gaveItems, finished;
        Transform ghostKart;
        int ghostIndex;
        TextMesh dash;
        string splitText; float splitUntil; Color splitColor;
        readonly float[] splitAt = { .25f, .5f, .75f };
        int nextSplit;
        Transform results;
        bool newRecord;
        float finishTime;
        GUIStyle big, small;

        string FilePath => Path.Combine(Application.persistentDataPath, $"DeVinciKart_fantome_{SceneManager.GetActiveScene().name}.json");
        public float BestTime => best != null ? best.time : 0f;

        /// <summary>Record du contre-la-montre d'un circuit (secondes), ou -1 s'il n'y en a pas encore.</summary>
        public static float ReadBest(string sceneName)
        {
            try
            {
                string f = Path.Combine(Application.persistentDataPath, $"DeVinciKart_fantome_{sceneName}.json");
                if (!File.Exists(f)) return -1f;
                var g = JsonUtility.FromJson<Ghost>(File.ReadAllText(f));
                return g != null && g.time > 0 ? g.time : -1f;
            }
            catch { return -1f; }
        }

        public void Init(RivalRaceDirector director)
        {
            dir = director;
            player = director.Player;
            // pas de boîtes à objets en contre-la-montre
            foreach (var b in FindObjectsByType<ItemBox>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
            foreach (var b in FindObjectsByType<ItemBoxMK8>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
            LoadGhost();
            CreateDash();
            dir.OnPlayerFinished += OnFinish;
        }

        void LoadGhost()
        {
            try
            {
                if (File.Exists(FilePath)) best = JsonUtility.FromJson<Ghost>(File.ReadAllText(FilePath));
                if (best != null && (best.samples == null || best.samples.Count < 2)) best = null;
            }
            catch (System.Exception e) { Debug.LogWarning("[Contre-la-montre] Fantôme illisible : " + e.Message); best = null; }
            if (best == null || !player.visual) return;
            var root = new GameObject("Fantome_Record").transform;
            var clone = DKFx.VisualClone(player.visual, root);
            var mat = DKFx.SpriteMat(new Color(.55f, .85f, 1f, .38f));
            foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.enabled = true;
            }
            var tag = DKFx.BigText(root, "RECORD " + LapRaceManager.Format(best.time), .22f, new Color(.7f, .9f, 1f));
            tag.localPosition = Vector3.up * 1.7f;
            tag.gameObject.AddComponent<FaceCameraYaw>();
            ghostKart = root;
            ghostKart.gameObject.SetActive(false);
        }

        void CreateDash()
        {
            var go = new GameObject("Chrono_Cockpit");
            go.transform.SetParent(player.transform, false);
            go.transform.localPosition = new Vector3(.36f, 1.28f, 1.12f);
            go.transform.localRotation = Quaternion.Euler(10f, 14f, 0f);
            dash = go.AddComponent<TextMesh>();
            dash.font = DKFx.Font;
            dash.GetComponent<MeshRenderer>().sharedMaterial = DKFx.Font.material;
            dash.fontSize = 72; dash.characterSize = .0055f;
            dash.anchor = TextAnchor.MiddleCenter; dash.alignment = TextAlignment.Center;
            dash.fontStyle = FontStyle.Bold; dash.richText = true;
        }

        float Elapsed => finished ? finishTime : dir.RaceStarted ? Time.time - dir.RaceStartTime : 0f;

        void Update()
        {
            if (!player) return;
            if (dir.RaceStarted && !gaveItems)
            {
                gaveItems = true;
                var inv = player.GetComponent<KartInventory>();
                if (inv) inv.Pickup(ItemKind.GoldenMushroom);   // 3 turbos, comme les 3 champignons de Mario Kart
            }

            if (dir.RaceStarted && !finished)
            {
                float t = Elapsed;
                if (t >= nextSample)
                {
                    nextSample = t + .05f;
                    var p = player.Body ? player.Body.position : player.transform.position;
                    current.samples.Add(new Sample { t = t, s = dir.PlayerProgress.total, x = p.x, y = p.y, z = p.z, yaw = player.transform.eulerAngles.y });
                }
                CheckSplits(t);
            }
            MoveGhost();

            if (dash)
            {
                string line = LapRaceManager.Format(Elapsed);
                if (best != null) line += $"\n<size=48><color=#9fd6ff>REC {LapRaceManager.Format(best.time)}</color></size>";
                if (Time.time < splitUntil) line += $"\n<color=#{ColorUtility.ToHtmlStringRGB(splitColor)}>{splitText}</color>";
                dash.text = line;
                dash.gameObject.SetActive(!KartRaceSkills.CinematicActive);
            }

            if (finished)
            {
                // le kart freine tout seul
                if (player.input)
                {
                    player.input.useExternalInput = true;
                    player.input.externalInput = new DriveInput { brake = .6f };
                }
                if (Pressed(Keyboard.current?.enterKey, CommonUsages.primaryButton, XRNode.RightHand) || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame))
                    GameMode.Restart();
                else if (Pressed(Keyboard.current?.mKey, CommonUsages.secondaryButton, XRNode.LeftHand) || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame))
                    GameMode.LoadMenu();
            }
        }

        bool xrWas;
        bool Pressed(UnityEngine.InputSystem.Controls.KeyControl key, InputFeatureUsage<bool> usage, XRNode node)
        {
            if (key != null && key.wasPressedThisFrame) return true;
            var d = InputDevices.GetDeviceAtXRNode(node);
            bool now = d.TryGetFeatureValue(usage, out bool v) && v;
            // évite qu'un bouton déjà enfoncé à l'arrivée valide tout de suite
            if (Time.time - finishedAt < 1.2f) return false;
            return now;
        }
        float finishedAt;

        void CheckSplits(float t)
        {
            if (best == null || nextSplit >= splitAt.Length || dir.Route == null) return;
            float target = dir.Route.length * splitAt[nextSplit];
            if (dir.Route.closed) return;
            if (dir.PlayerProgress.s < target) return;
            nextSplit++;
            // temps du record au même endroit de la piste
            float bt = -1;
            for (int i = 1; i < best.samples.Count; i++)
                if (best.samples[i].s >= target) { var a = best.samples[i - 1]; var b = best.samples[i]; bt = Mathf.Lerp(a.t, b.t, Mathf.InverseLerp(a.s, b.s, target)); break; }
            if (bt < 0) return;
            float diff = t - bt;
            splitText = (diff <= 0 ? "-" : "+") + Mathf.Abs(diff).ToString("0.00");
            splitColor = diff <= 0 ? new Color(.35f, .75f, 1f) : new Color(1f, .35f, .3f);
            splitUntil = Time.time + 3f;
            DKFx.Play2D(DKFx.Clip(diff <= 0 ? "Audio/Sfx/Etincelle" : "Audio/Sfx/Plot"), .4f);
        }

        void MoveGhost()
        {
            if (!ghostKart || best == null) return;
            if (!dir.RaceStarted) { ghostKart.gameObject.SetActive(false); return; }
            float t = Elapsed;
            var list = best.samples;
            if (t > list[list.Count - 1].t + 2f) { ghostKart.gameObject.SetActive(false); return; }
            ghostKart.gameObject.SetActive(true);
            while (ghostIndex < list.Count - 2 && list[ghostIndex + 1].t < t) ghostIndex++;
            var a = list[ghostIndex]; var b = list[Mathf.Min(ghostIndex + 1, list.Count - 1)];
            float u = b.t > a.t ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 0f;
            ghostKart.SetPositionAndRotation(Vector3.Lerp(new Vector3(a.x, a.y, a.z), new Vector3(b.x, b.y, b.z), u),
                Quaternion.Euler(0, Mathf.LerpAngle(a.yaw, b.yaw, u), 0));
        }

        void OnFinish()
        {
            finished = true;
            finishedAt = Time.time;
            KartView.PauseLocked = true; Time.timeScale = 1f;
            finishTime = dir.PlayerFinishTime;
            current.time = finishTime;
            newRecord = best == null || finishTime < best.time;
            if (newRecord)
            {
                try { File.WriteAllText(FilePath, JsonUtility.ToJson(current)); }
                catch (System.Exception e) { Debug.LogWarning("[Contre-la-montre] Fantôme non enregistré : " + e.Message); }
            }
            DKFx.Play2D(DKFx.Clip("Audio/Sfx/Arrivee"), .9f);
            if (newRecord) DKFx.Play2D(DKFx.Clip("Audio/Musique/Fanfare"), .7f);

            // panneau de résultats devant le kart (lisible dans le casque)
            results = new GameObject("Resultats_CLM").transform;
            results.SetParent(player.transform, false);
            results.localPosition = new Vector3(0, 2.2f, 7f);
            var t1 = DKFx.BigText(results, newRecord ? "NOUVEAU RECORD !" : "ARRIVÉE !", .7f, Color.white, null, true);
            PopIn.Add(t1);
            var t2 = DKFx.BigText(results, LapRaceManager.Format(finishTime), .9f, new Color(1f, .9f, .3f));
            t2.localPosition = new Vector3(0, -1f, 0);
            PopIn.Add(t2, .3f);
            string sub = best != null && !newRecord ? $"Record : {LapRaceManager.Format(best.time)}  (+{finishTime - best.time:0.00})" :
                         best != null ? $"Ancien record : {LapRaceManager.Format(best.time)}  (-{best.time - finishTime:0.00})" : "Premier temps enregistré : bats ton fantôme !";
            var t3 = DKFx.BigText(results, sub, .26f, new Color(.75f, .9f, 1f));
            t3.localPosition = new Vector3(0, -1.8f, 0);
            var t4 = DKFx.BigText(results, "A / Entrée : rejouer      Y / M : menu", .22f, Color.white);
            t4.localPosition = new Vector3(0, -2.3f, 0);
            PopIn.Add(t3, .6f); PopIn.Add(t4, .9f);
            if (newRecord) DKFx.Confetti(player.transform.position + player.transform.forward * 6f + Vector3.up * 5f, 4f, 5f);
        }

        void OnGUI()
        {
            if (!player || (player.input && player.input.XRActive) || KartRaceSkills.CinematicActive || finished) return;
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, richText = true };   // en haut au centre (l'objet est en haut à droite)
                small = new GUIStyle(big) { fontStyle = FontStyle.Bold };
            }
            big.fontSize = Mathf.RoundToInt(Screen.height * .06f);
            small.fontSize = Mathf.RoundToInt(Screen.height * .03f);
            var r = new Rect(0, Screen.height * .015f, Screen.width, Screen.height * .1f);
            Shadow(r, LapRaceManager.Format(Elapsed), big, Color.white);
            r.y += Screen.height * .07f;
            Shadow(r, "CONTRE-LA-MONTRE" + (best != null ? "   ·   RECORD " + LapRaceManager.Format(best.time) : ""), small, new Color(.7f, .9f, 1f));
            if (Time.time < splitUntil) { r.y += Screen.height * .045f; Shadow(r, splitText, big, splitColor); }
        }

        static void Shadow(Rect r, string text, GUIStyle s, Color c)
        {
            s.normal.textColor = new Color(0, 0, 0, .75f);
            GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
        }
    }

    /// <summary>Étiquette qui se tourne vers la caméra (rotation horizontale seulement).</summary>
    public class FaceCameraYaw : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return;
            Vector3 d = Vector3.ProjectOnPlane(transform.position - cam.transform.position, Vector3.up);
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }
    }
}
