using System.Collections.Generic;
using KartLab;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeVinciKart
{
    /// <summary>
    /// Course contre 9 pilotes IA (Mario, Luigi, Peach, Daisy, Harmonie, Bébé Peach, Yoshi, Wario, Waluigi).
    /// S'installe tout seul dans chaque circuit (scène avec un kart joueur et une TrackRoute) :
    ///  - le joueur part DERNIER, les IA occupent la grille devant lui ;
    ///  - les IA restent groupées autour du joueur quelle que soit sa vitesse (certaines devant, d'autres derrière),
    ///    leurs écarts visés oscillent pour provoquer dépassements et redépassements ;
    ///  - chocs renforcés entre karts (KartBumper), classement affiché à l'écran et dans le cockpit.
    /// Désactivable : menu DeVinci Kart > Rivaux IA > Activer, ou RivalRaceDirector.Enabled = false.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RivalRaceDirector : MonoBehaviour
    {
        public static bool Enabled = true;
        public const string PrefKey = "DeVinciKart.RivauxIA";
        public static RivalRaceDirector Instance { get; private set; }

        [Tooltip("Écart (m) entre deux places de la grille, dans le sens de la course.")]
        public float gridSpacing = 2.4f;
        [Tooltip("Décalage latéral (m) de la deuxième colonne de la grille (vers la droite du joueur).")]
        public float gridColumnOffset = 5f;
        [Tooltip("Amplitude (m) des oscillations d'écart : plus c'est grand, plus il y a de dépassements.")]
        public float gapSwing = 14f;

        public KartMotor Player { get; private set; }
        public RaceRoute Route { get; private set; }
        public RouteProgress PlayerProgress { get; } = new RouteProgress();
        public readonly List<RivalDriver> Rivals = new List<RivalDriver>();
        public int PlayerRank { get; private set; } = 10;
        public int RacerCount => Rivals.Count + 1;
        public float PlayerSpeedSmoothed { get; private set; }
        /// <summary>Vrai après le GO.</summary>
        public bool RaceStarted { get; private set; }
        public float RaceStartTime { get; private set; }
        public bool PlayerFinished { get; private set; }
        public int FinalRank { get; private set; }

        KartRaceSkills playerSkills;
        TextMesh dashRank;
        GUIStyle bigStyle, smallStyle;
        float rankChangedAt; int shownRank;

        // ------------------------------------------------------------------ installation automatique

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsEnabled() || Instance) return;
            if (TrackRoute.All.Count == 0 && !Object.FindAnyObjectByType<TrackRoute>()) return;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(TrackAutopilotTest.SessionKey, false)) return;   // test de piste automatique : pas d'adversaires
#endif
            var player = FindPlayer();
            if (!player) return;
            var go = new GameObject("Rivaux_IA");
            go.AddComponent<RivalRaceDirector>().Setup(player);
        }

        public static bool IsEnabled()
        {
#if UNITY_EDITOR
            if (!UnityEditor.EditorPrefs.GetBool(PrefKey, true)) return false;
#endif
            return Enabled;
        }

        /// <summary>Le kart du joueur : celui qui a une caméra / vue pilote et n'est pas piloté par une IA.</summary>
        public static KartMotor FindPlayer()
        {
            KartMotor fallback = null;
            foreach (var m in FindObjectsByType<KartMotor>(FindObjectsSortMode.None))
            {
                if (!m || m.GetComponent<RivalDriver>()) continue;
                if (m.GetComponent<KartView>() || m.GetComponent<KartRaceSkills>()) return m;
                if (!fallback && m.input && !m.input.useExternalInput) fallback = m;
            }
            return fallback;
        }

        // ------------------------------------------------------------------ mise en place

        void Setup(KartMotor player)
        {
            Instance = this;
            Player = player;
            playerSkills = player.GetComponent<KartRaceSkills>();
            TrackRoute main = null;
            foreach (var r in TrackRoute.All) if (r && !r.alternative && r.points != null && r.points.Length > 2) { main = r; break; }
            if (!main) main = FindAnyObjectByType<TrackRoute>();
            if (!main || main.points == null || main.points.Length < 3) { Destroy(gameObject); return; }
            Route = new RaceRoute(main);

            var slots = BuildGrid(player, RivalRoster.All.Length + 1);
            // le joueur prend la dernière place
            if (slots.Count >= 2)
            {
                var last = slots[slots.Count - 1];
                MovePlayer(last);
                slots.RemoveAt(slots.Count - 1);
            }
            var builder = new RivalKartBuilder(player);
            for (int i = 0; i < RivalRoster.All.Length && i < slots.Count; i++)
            {
                var rival = builder.Build(RivalRoster.All[i], slots[i], i);
                if (rival) Rivals.Add(rival);
            }
            if (!player.GetComponent<KartBumper>()) player.gameObject.AddComponent<KartBumper>();
            CreateDashRank();
            Debug.Log($"[DeVinci Kart] {Rivals.Count} pilotes IA sur la grille, le joueur part {Rivals.Count + 1}e.");
        }

        /// <summary>Grille en quinconce derrière la position d'origine du joueur (pole position).</summary>
        List<Pose> BuildGrid(KartMotor player, int count)
        {
            var list = new List<Pose>();
            Vector3 origin = player.transform.position;
            Vector3 f = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            Vector3 r = Vector3.Cross(Vector3.up, f);
            Quaternion rot = Quaternion.LookRotation(f, Vector3.up);
            float[] laterals = { 0f, gridColumnOffset, gridColumnOffset * .5f, -gridColumnOffset * .5f, gridColumnOffset * 1.5f, -gridColumnOffset };
            int row = 0;
            for (int guard = 0; list.Count < count && guard < count * 4; guard++, row++)
            {
                float back = row * gridSpacing;
                int preferred = row % 2;   // colonne gauche puis droite, comme la grille peinte
                for (int k = 0; k < laterals.Length; k++)
                {
                    float lat = k == 0 ? (preferred == 0 ? 0f : gridColumnOffset) : k == 1 ? (preferred == 0 ? gridColumnOffset : 0f) : laterals[k];
                    Vector3 p = origin - f * back + r * lat;
                    if (SlotFree(p, rot, player, out Vector3 ground, list)) { list.Add(new Pose(ground, rot)); break; }
                }
            }
            return list;
        }

        static bool SlotFree(Vector3 p, Quaternion rot, KartMotor player, out Vector3 ground, List<Pose> taken)
        {
            ground = p;
            if (!Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var hit, 6f, player.groundMask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < .8f) return false;
            ground = hit.point + Vector3.up * .03f;
            foreach (var t in taken) if ((t.position - ground).sqrMagnitude < 1.8f * 1.8f) return false;
            var hits = Physics.OverlapBox(ground + Vector3.up * .55f, new Vector3(.75f, .4f, 1.1f), rot, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.GetComponentInParent<KartMotor>() == player) continue;
                return false;
            }
            return true;
        }

        void MovePlayer(Pose pose)
        {
            var body = Player.Body ? Player.Body : Player.GetComponent<Rigidbody>();
            Player.transform.SetPositionAndRotation(pose.position, pose.rotation);
            if (body) { body.position = pose.position; body.rotation = pose.rotation; body.linearVelocity = Vector3.zero; }
            Player.SetCheckpoint(pose.position, pose.rotation);
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ course

        void Start()
        {
            // autopilote de test : on retire les adversaires
            if (FindAnyObjectByType<TrackAutopilotTest>()) { foreach (var r in Rivals) if (r) Destroy(r.gameObject); Rivals.Clear(); }
            UpdateProgress(true);
        }

        void UpdateProgress(bool align)
        {
            if (!Player || Route == null) return;
            PlayerProgress.Update(Route, Player.Body ? Player.Body.position : Player.transform.position);
            foreach (var r in Rivals)
            {
                if (!r) continue;
                r.Progress.Update(Route, r.Motor.Body.position);
                if (align) r.Progress.AlignTo(Route, PlayerProgress.total);
            }
        }

        void Update()
        {
            if (!Player) return;
            if (!RaceStarted && Started()) { RaceStarted = true; RaceStartTime = Time.time; }
            PlayerSpeedSmoothed = Mathf.Lerp(PlayerSpeedSmoothed, Player.Speed, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
            UpdateProgress(false);

            // classement
            int rank = 1;
            foreach (var r in Rivals) if (r && (r.Finished || r.Progress.total > PlayerProgress.total)) rank++;
            if (!PlayerFinished)
            {
                if (rank != PlayerRank) rankChangedAt = Time.time;
                PlayerRank = rank;
                if (IsPlayerFinished()) { PlayerFinished = true; FinalRank = PlayerRank; Player.Notify("FINISH " + Ordinal(FinalRank)); }
            }
            var inv = Player.GetComponent<KartInventory>();
            if (inv) inv.SetRacePosition(PlayerRank, RacerCount);
            if (dashRank)
            {
                int show = PlayerFinished ? FinalRank : PlayerRank;
                dashRank.text = $"{Ordinal(show)} / {RacerCount}";
                dashRank.color = show == 1 ? new Color(1f, .85f, .2f) : show <= 3 ? Color.white : new Color(.75f, .9f, 1f);
            }
        }

        bool Started()
        {
            // compte à rebours de Lakitu : départ au GO (même raté)
            if (playerSkills) return !playerSkills.CountingDown && playerSkills.LastStartTime > 0f;
            var lap = LapRaceManager.Instance;
            if (lap) return lap.Racing || lap.Finished;
            // pas de compte à rebours : départ dès que le joueur bouge
            return !Player.driveLocked && Player.Speed > .8f;
        }

        bool IsPlayerFinished()
        {
            var lap = LapRaceManager.Instance;
            if (lap) return lap.Finished;
            return !Route.closed && PlayerProgress.s >= Route.length - 2f;
        }

        /// <summary>Écart (m) d'une IA avec le joueur le long de la piste (positif = devant le joueur).</summary>
        public float GapToPlayer(RivalDriver r) => r.Progress.total - PlayerProgress.total;

        public static string Ordinal(int n) => n == 1 ? "1er" : n + "e";

        // ------------------------------------------------------------------ affichage

        void CreateDashRank()
        {
            var go = new GameObject("Affichage_Position");
            go.transform.SetParent(Player.transform, false);
            go.transform.localPosition = new Vector3(-.42f, 1.24f, 1.15f);
            go.transform.localRotation = Quaternion.Euler(8f, -12f, 0f);
            dashRank = go.AddComponent<TextMesh>();
            dashRank.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            dashRank.GetComponent<MeshRenderer>().sharedMaterial = dashRank.font.material;
            dashRank.fontSize = 72;
            dashRank.characterSize = .0065f;
            dashRank.anchor = TextAnchor.MiddleCenter;
            dashRank.fontStyle = FontStyle.Bold;
        }

        void OnGUI()
        {
            if (!Player || KartRaceSkills.CinematicActive || (Player.input && Player.input.XRActive)) return;
            if (bigStyle == null)
            {
                bigStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
                smallStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
            }
            int show = PlayerFinished ? FinalRank : PlayerRank;
            float pulse = Mathf.Clamp01(1f - (Time.time - rankChangedAt) / .5f);
            bigStyle.fontSize = Mathf.RoundToInt(Screen.height * (.085f + .02f * pulse));
            smallStyle.fontSize = Mathf.RoundToInt(Screen.height * .03f);
            float x = Screen.width * .5f - Screen.height * .09f, y = Screen.height * .02f;
            Color c = show == 1 ? new Color(1f, .84f, .2f) : show <= 3 ? Color.white : new Color(.7f, .88f, 1f);
            Shadow(new Rect(x, y, Screen.width * .3f, Screen.height * .12f), Ordinal(show), bigStyle, c);
            Shadow(new Rect(x + Screen.height * .13f, y + Screen.height * .055f, Screen.width * .2f, Screen.height * .05f), "/ " + RacerCount, smallStyle, Color.white);
            if (PlayerFinished)
            {
                var s = new GUIStyle(bigStyle) { alignment = TextAnchor.MiddleCenter };
                Shadow(new Rect(0, Screen.height * .62f, Screen.width, Screen.height * .12f), $"Tu termines {Ordinal(FinalRank)} sur {RacerCount}", s, c);
            }
        }

        static void Shadow(Rect r, string text, GUIStyle s, Color c)
        {
            s.normal.textColor = new Color(0, 0, 0, .75f);
            GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
