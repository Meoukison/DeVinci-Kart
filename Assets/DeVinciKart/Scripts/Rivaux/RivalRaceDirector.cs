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
    ///  - chocs selon la vitesse (KartBumper), classement affiché façon Mario Kart (1st, 2nd…) à l'écran et dans le cockpit ;
    ///  - à l'arrivée : podium avec la coupe, puis cinématique de fin et crédits (RaceFinale).
    /// En contre-la-montre (GameMode.TimeTrial) : pas d'adversaires, chrono et fantôme (TimeTrialManager).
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
        public float PlayerFinishTime { get; private set; }
        /// <summary>Abscisse (m) de la ligne d'arrivée sur la route : sous la bannière FINISH (et non au bout du tracé).</summary>
        public float FinishS { get; private set; }
        public bool TimeTrial { get; private set; }
        /// <summary>Ordre d'arrivée des IA (les premières arrivées d'abord).</summary>
        public readonly List<RivalDriver> FinishOrder = new List<RivalDriver>();
        public event System.Action OnPlayerFinished;

        KartRaceSkills playerSkills;
        GUIStyle smallStyle;
        float rankChangedAt; int shownRank;
        SpriteRenderer dashRank;
        Vector3 dashRankScale;
        static Texture2D[] positionTex;
        static Sprite[] positionSprites;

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
            if (Instance) return;
            if (TrackRoute.All.Count == 0 && !Object.FindAnyObjectByType<TrackRoute>()) return;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(TrackAutopilotTest.SessionKey, false)) return;   // test de piste automatique : pas d'adversaires
#endif
            var player = FindPlayer();
            if (!player) return;
            bool tt = GameMode.IsTimeTrial;
            if (!tt && !IsEnabled()) return;
            var go = new GameObject(tt ? "Contre_La_Montre" : "Rivaux_IA");
            go.AddComponent<RivalRaceDirector>().Setup(player, tt);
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

        void Setup(KartMotor player, bool timeTrial)
        {
            Instance = this;
            Player = player;
            TrackZone.OtherPickup = m => { var r = m ? m.GetComponent<RivalDriver>() : null; return r && r.GiveItem(); };
            TimeTrial = timeTrial;
            playerSkills = player.GetComponent<KartRaceSkills>();
            TrackRoute main = null;
            foreach (var r in TrackRoute.All) if (r && !r.alternative && r.points != null && r.points.Length > 2) { main = r; break; }
            if (!main) main = FindAnyObjectByType<TrackRoute>();
            if (!main || main.points == null || main.points.Length < 3) { Destroy(gameObject); return; }
            Route = new RaceRoute(main);
            FinishS = FindFinish();

            if (!player.GetComponent<KartBumper>()) player.gameObject.AddComponent<KartBumper>();
            if (!player.GetComponent<KartSpinOut>()) player.gameObject.AddComponent<KartSpinOut>();
            if (!player.GetComponent<StarMusic>()) player.gameObject.AddComponent<StarMusic>();

            if (timeTrial)
            {
                gameObject.AddComponent<TimeTrialManager>().Init(this);
                Debug.Log("[DeVinci Kart] Contre-la-montre : seul en piste.");
                return;
            }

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
            CreateDashRank();
            gameObject.AddComponent<RaceFinale>();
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
#if UNITY_EDITOR
            // Test (éditeur seulement) : F9 téléporte le joueur juste avant l'arrivée pour voir le podium / les crédits.
            var kbd = UnityEngine.InputSystem.Keyboard.current;
            if (RaceStarted && !PlayerFinished && kbd != null && kbd.f9Key.wasPressedThisFrame && !Route.closed)
            {
                Vector3 p = Route.PointAt(FinishS - 6f);
                if (DKFx.Ground(p, out Vector3 g)) p = g + Vector3.up * .05f;
                var rot = Quaternion.LookRotation(Route.DirAt(FinishS - 6f), Vector3.up);
                Player.ClearForRescue();
                Player.Body.position = p; Player.Body.rotation = rot; Player.transform.SetPositionAndRotation(p, rot);
                PlayerProgress.hint = -1;
                // quelques IA arrivées avant lui, pour remplir le podium
                for (int i = 0; i < Rivals.Count; i++)
                {
                    if (!Rivals[i]) continue;
                    float d = FinishS - 22f - i * 5f;
                    Vector3 rp = Route.PointAt(d) + Route.RightAt(d) * (i % 2 == 0 ? 2f : -2f);
                    if (DKFx.Ground(rp, out Vector3 rg)) rp = rg + Vector3.up * .05f;
                    var rv = Rivals[i].Motor;
                    rv.ClearForRescue(); rv.Body.position = rp; rv.Body.rotation = rot; rv.transform.SetPositionAndRotation(rp, rot);
                    Rivals[i].Progress.hint = -1;
                }
            }
#endif
            PlayerSpeedSmoothed = Mathf.Lerp(PlayerSpeedSmoothed, Player.Speed, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
            UpdateProgress(false);

            foreach (var r in Rivals) if (r && r.Finished && !FinishOrder.Contains(r)) FinishOrder.Add(r);

            // classement
            int rank = 1;
            foreach (var r in Rivals) if (r && (r.Finished || r.Progress.total > PlayerProgress.total)) rank++;
            if (!PlayerFinished)
            {
                if (rank != PlayerRank) { rankChangedAt = Time.time; if (RaceStarted) PlayRankSound(rank < PlayerRank); }
                PlayerRank = rank;
                if (RaceStarted && IsPlayerFinished())
                {
                    PlayerFinished = true; FinalRank = PlayerRank; PlayerFinishTime = Time.time - RaceStartTime;
                    Player.Notify(TimeTrial ? "FINISH" : "FINISH " + Ordinal(FinalRank));
                    OnPlayerFinished?.Invoke();
                }
            }
            var inv = Player.GetComponent<KartInventory>();
            if (inv && !TimeTrial) inv.SetRacePosition(PlayerRank, RacerCount);
            UpdateDashRank();
        }

        void PlayRankSound(bool gained)
        {
            var c = DKFx.Clip(gained ? "Audio/Sfx/Etincelle" : "Audio/Sfx/Plot");
            DKFx.Play2D(c, gained ? .35f : .2f, gained ? 1.25f : .8f);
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
            return !Route.closed && PlayerProgress.s >= FinishS;
        }

        /// <summary>La ligne d'arrivée = arche + bannière FINISH du circuit (« Arche_Arrivee », « Banniere_Finish », « Ligne_Arrivee »).</summary>
        float FindFinish()
        {
            float end = Route.length - 2f;
            if (Route.closed) return end;
            Vector3? pos = null;
            foreach (var name in new[] { "Arche_Arrivee", "Banniere_Finish", "Ligne_Arrivee", "Portique_Arrivee" })
            {
                var go = GameObject.Find(name);
                if (!go) continue;
                var r = go.GetComponentInChildren<Renderer>();
                pos = name == "Ligne_Arrivee" && r ? r.bounds.center : go.transform.position;
                break;
            }
            if (!pos.HasValue) return end;
            int hint = -1;
            float s = Route.Project(pos.Value, ref hint, out _, out float dist);
            if (dist > 25f || s < Route.length * .5f) return end;
            Debug.Log($"[DeVinci Kart] Ligne d'arrivée sous la bannière FINISH : {s:0} m (tracé : {Route.length:0} m).");
            return Mathf.Min(s + .5f, end);
        }

        /// <summary>Écart (m) d'une IA avec le joueur le long de la piste (positif = devant le joueur).</summary>
        public float GapToPlayer(RivalDriver r) => r.Progress.total - PlayerProgress.total;

        public static string Ordinal(int n) => n == 1 ? "1er" : n + "e";

        /// <summary>
        /// Classement final : null représente le joueur. IA arrivées dans l'ordre d'arrivée,
        /// les autres selon leur avance sur la piste ; le joueur à sa place d'arrivée.
        /// </summary>
        public List<RivalDriver> Standings()
        {
            var list = new List<RivalDriver>(FinishOrder);
            var rest = new List<RivalDriver>();
            foreach (var r in Rivals) if (r && !list.Contains(r)) rest.Add(r);
            rest.Sort((a, b) => b.Progress.total.CompareTo(a.Progress.total));
            list.AddRange(rest);
            int at = Mathf.Clamp((PlayerFinished ? FinalRank : PlayerRank) - 1, 0, list.Count);
            list.Insert(at, null);
            return list;
        }

        // ------------------------------------------------------------------ affichage façon Mario Kart (1st, 2nd…)

        public static Texture2D PositionTexture(int rank)
        {
            if (positionTex == null)
            {
                positionTex = new Texture2D[13];
                positionSprites = new Sprite[13];
                for (int i = 1; i <= 12; i++)
                {
                    var t = Resources.Load<Texture2D>($"HUD/Positions/Position_{i:00}");
                    if (!t) continue;
                    t.wrapMode = TextureWrapMode.Clamp;
                    positionTex[i] = t;
                    positionSprites[i] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), t.width / .2f);
                }
            }
            rank = Mathf.Clamp(rank, 1, 12);
            return positionTex[rank];
        }

        public static Sprite PositionSprite(int rank) { PositionTexture(rank); return positionSprites[Mathf.Clamp(rank, 1, 12)]; }

        void CreateDashRank()
        {
            var go = new GameObject("Affichage_Position");
            go.transform.SetParent(Player.transform, false);
            go.transform.localPosition = new Vector3(-.40f, 1.27f, 1.12f);
            go.transform.localRotation = Quaternion.Euler(10f, -14f, 0f);
            dashRank = go.AddComponent<SpriteRenderer>();
            dashRank.sprite = PositionSprite(PlayerRank);
            dashRank.sortingOrder = 50;
            dashRankScale = Vector3.one * .9f;   // ~18 cm : lisible d'un coup d'œil dans le casque
            go.transform.localScale = dashRankScale;
        }

        void UpdateDashRank()
        {
            if (!dashRank) return;
            int show = PlayerFinished ? FinalRank : PlayerRank;
            if (show != shownRank) { shownRank = show; dashRank.sprite = PositionSprite(show); }
            float age = Time.time - rankChangedAt;
            float pop = age < .12f ? Mathf.Lerp(1f, 1.35f, age / .12f) : age < .35f ? Mathf.Lerp(1.35f, 1f, (age - .12f) / .23f) : 1f;
            dashRank.transform.localScale = dashRankScale * pop;
            dashRank.enabled = !KartRaceSkills.CinematicActive && !RaceFinale.Running && Player.input && Player.input.XRActive;   // sur écran : affichage en bas à droite
        }

        void OnGUI()
        {
            if (TimeTrial || !Player || KartRaceSkills.CinematicActive || RaceFinale.Running || (Player.input && Player.input.XRActive)) return;
            int show = PlayerFinished ? FinalRank : PlayerRank;
            var tex = PositionTexture(show);
            float age = Time.time - rankChangedAt;
            float pop = age < .12f ? Mathf.Lerp(1f, 1.3f, age / .12f) : age < .35f ? Mathf.Lerp(1.3f, 1f, (age - .12f) / .23f) : 1f;
            float size = Screen.height * .24f * pop;
            // en bas à droite, comme dans Mario Kart 8
            var r = new Rect(Screen.width - size - Screen.height * .03f, Screen.height - size - Screen.height * .02f, size, size);
            if (tex) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            else
            {
                if (smallStyle == null) smallStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                smallStyle.fontSize = Mathf.RoundToInt(Screen.height * .08f);
                GUI.Label(r, Ordinal(show), smallStyle);
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
