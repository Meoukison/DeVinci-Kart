using System.Collections;
using System.Collections.Generic;
using KartLab;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevices = UnityEngine.XR.InputDevices;

namespace DeVinciKart
{
    /// <summary>
    /// Fin de Grand Prix façon Mario Kart, confortable en VR :
    ///  1. « ARRIVÉE ! » + position, le kart ralentit tout seul ;
    ///  2. PODIUM : les 3 premiers sur les marches avec leur coupe (or / argent / bronze), confettis, feux d'artifice,
    ///     et la coupe adaptée à la place du joueur ;
    ///  3. CINÉMATIQUE DE FIN : défilé des 10 karts sur le circuit avec les crédits
    ///     (Clémentine Lahera, Xuanqi Sun, Antoine Harrouet — ESILV, cours de réalité virtuelle) ;
    ///  4. retour au menu principal.
    /// En VR, la caméra ne bouge JAMAIS toute seule : plans fixes reliés par des fondus au noir, horizon à plat,
    /// on peut regarder autour de soi. Sur écran, la caméra fait de lents mouvements de grue.
    /// A / Entrée : passer le podium · B / Échap : passer les crédits.
    /// </summary>
    public class RaceFinale : MonoBehaviour
    {
        public static bool Running { get; private set; }

        public float podiumSeconds = 11f;
        public float creditCardSeconds = 4.6f;
        public float paradeSpeed = 12f;

        RivalRaceDirector dir;
        CinematicCamera cine;
        AudioSource music;
        bool skipPodium, skipCredits;
        readonly List<Object> spawned = new List<Object>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Running = false;

        void Start()
        {
            dir = GetComponent<RivalRaceDirector>();
            if (dir) dir.OnPlayerFinished += () => StartCoroutine(Run());
        }

        // ------------------------------------------------------------------ entrées

        static bool XRButton(XRNode node, InputFeatureUsage<bool> f)
        {
            var d = InputDevices.GetDeviceAtXRNode(node);
            return d.TryGetFeatureValue(f, out bool v) && v;
        }

        bool confirmHeld, backHeld;
        bool ConfirmPressed()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            bool now = (kb != null && (kb.enterKey.isPressed || kb.spaceKey.isPressed)) || (gp != null && gp.buttonSouth.isPressed)
                       || XRButton(XRNode.RightHand, CommonUsages.primaryButton) || XRButton(XRNode.LeftHand, CommonUsages.primaryButton);
            bool edge = now && !confirmHeld; confirmHeld = now; return edge;
        }
        bool BackPressed()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            bool now = (kb != null && kb.escapeKey.isPressed) || (gp != null && gp.buttonEast.isPressed)
                       || XRButton(XRNode.RightHand, CommonUsages.secondaryButton);
            bool edge = now && !backHeld; backHeld = now; return edge;
        }

        // ------------------------------------------------------------------ déroulé

        IEnumerator Run()
        {
            var player = dir.Player;
            int rank = dir.FinalRank;
            KartView.PauseLocked = true; Time.timeScale = 1f;

            // 1. ARRIVÉE !
            var goal = new GameObject("Arrivee_Banniere").transform;
            goal.SetParent(player.transform, false);
            goal.localPosition = new Vector3(0, 2.1f, 7.5f);
            var title = DKFx.BigText(goal, "ARRIVÉE !", .9f, Color.white, null, true);
            PopIn.Add(title);
            var pos = new GameObject("Position").AddComponent<SpriteRenderer>();
            pos.transform.SetParent(goal, false);
            pos.transform.localPosition = new Vector3(0, -1.25f, 0);
            pos.transform.localScale = Vector3.one * 6f;
            pos.sprite = RivalRaceDirector.PositionSprite(rank);
            PopIn.Add(pos.transform, .35f);
            DKFx.Play2D(DKFx.Clip("Audio/Sfx/Arrivee"), .9f);
            if (rank <= 3) DKFx.Play2D(DKFx.Clip("Audio/Musique/Fanfare"), .7f);
            if (player.input) player.input.Haptic(.6f, .3f);

            float t0 = Time.time;
            while (Time.time - t0 < 3.8f) { AutoDrive(player, Time.time - t0); yield return null; }

            // fondu au noir dans la vue du joueur
            var mainCam = Camera.main;
            var mainFade = ScreenFade.On(mainCam);
            float f0 = Time.time;
            while (Time.time - f0 < .7f) { AutoDrive(player, 4f); if (mainFade) mainFade.Alpha = (Time.time - f0) / .7f; yield return null; }
            if (mainFade) mainFade.Alpha = 1f;
            Destroy(goal.gameObject);

            Running = true;
            FreezeRace(player);

            // 2. PODIUM
            var standings = dir.Standings();
            var podium = BuildPodium(player, standings, rank, out Vector3 podiumCenter, out Vector3 podiumFwd);
            cine = new CinematicCamera(null, "Camera_Fin");
            if (mainFade) mainFade.Alpha = 0f;
            cine.Fade.Alpha = 1f;
            music = gameObject.AddComponent<AudioSource>();
            music.spatialBlend = 0; music.loop = true; music.volume = .55f;
            music.clip = DKFx.Clip("Audio/Musique/Credits");

            yield return PodiumShot(podiumCenter, podiumFwd, rank, standings);

            // 3. CRÉDITS
            yield return cine.Fade.To(1f, .6f);
            Destroy(podium);
            yield return Credits(standings);

            // 4. retour au menu
            yield return cine.Fade.To(1f, 1f);
            Running = false;
            GameMode.LoadMenu();
        }

        void AutoDrive(KartMotor player, float t)
        {
            if (!player || !player.input) return;
            player.input.useExternalInput = true;
            var route = dir.Route;
            float s = dir.PlayerProgress.total + 9f;
            Vector3 aim = route.PointAt(s);
            Vector3 to = Vector3.ProjectOnPlane(aim - player.transform.position, Vector3.up);
            float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(player.transform.forward, Vector3.up), to, Vector3.up);
            var inp = new DriveInput { steering = Mathf.Clamp(angle / 30f, -1f, 1f) };
            if (t < 2.2f) inp.throttle = player.Speed > 9f ? 0f : .4f;
            else inp.brake = .5f;
            player.input.externalInput = inp;
        }

        void FreezeRace(KartMotor player)
        {
            player.driveLocked = true;
            KartRaceSkills.CinematicActive = true;   // masque le HUD écran pendant le podium et les crédits
            if (player.Body) player.Body.linearVelocity = Vector3.zero;
            foreach (var a in player.GetComponentsInChildren<AudioSource>()) a.enabled = false;
            foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;   // il est sur le podium (copie)
            foreach (var r in dir.Rivals)
            {
                if (!r) continue;
                r.enabled = false;
                r.Motor.driveLocked = true;
                r.gameObject.SetActive(false);
            }
            foreach (var p in FindObjectsByType<KartProjectile>(FindObjectsSortMode.None)) Destroy(p.gameObject);
        }

        // ------------------------------------------------------------------ podium

        static readonly Color Gold = new Color(1f, .78f, .18f), Silver = new Color(.82f, .85f, .9f), Bronze = new Color(.8f, .5f, .25f);

        GameObject BuildPodium(KartMotor player, List<RivalDriver> standings, int playerRank, out Vector3 center, out Vector3 fwd)
        {
            var route = dir.Route;
            float d = dir.PlayerProgress.total + 14f;
            if (!route.closed) d = Mathf.Clamp(d, 10f, Mathf.Max(10f, route.length - 6f));
            Vector3 p = route.PointAt(d);
            fwd = route.DirAt(d); fwd.y = 0; fwd.Normalize();
            DKFx.Ground(p, out p);
            center = p;

            var root = new GameObject("Podium");
            root.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-fwd, Vector3.up));   // la face avant regarde la caméra

            // tapis rouge + socle
            Box(root.transform, "Tapis", new Vector3(0, .03f, 2.2f), new Vector3(9f, .06f, 9f), DKFx.LitMat(new Color(.7f, .05f, .08f), 0, .2f));
            // marches : 2e à gauche, 1er au centre, 3e à droite (vues de la caméra)
            float[] heights = { 1.25f, .9f, .6f };
            float[] xs = { 0f, 2.55f, -2.55f };   // repère tourné vers la caméra : +x local = gauche de l'écran
            Color[] cols = { Gold, Silver, Bronze };
            for (int i = 0; i < 3; i++)
            {
                var step = Box(root.transform, "Marche_" + (i + 1), new Vector3(xs[i], heights[i] * .5f, 0), new Vector3(2.5f, heights[i], 2.4f),
                    DKFx.LitMat(Color.Lerp(cols[i], Color.white, .15f), .6f, .7f));
                var num = DKFx.BigText(root.transform, (i + 1).ToString(), .75f, cols[i]);
                num.localPosition = new Vector3(xs[i], heights[i] * .5f, 1.22f);
                num.localRotation = Quaternion.Euler(0, 180f, 0);   // lisible depuis la caméra
                // le kart et sa coupe
                if (i >= standings.Count) continue;
                var who = standings[i];
                var holder = new GameObject(who ? "Podium_" + who.Pilot.id : "Podium_Joueur").transform;
                holder.SetParent(root.transform, false);
                holder.localPosition = new Vector3(xs[i], heights[i] + .02f, -.1f);
                holder.localRotation = Quaternion.Euler(0, i == 1 ? 12f : i == 2 ? -12f : 0f, 0);
                Transform visual = who ? who.Motor.visual : player.visual;
                if (visual)
                {
                    var clone = DKFx.VisualClone(visual, holder);
                    clone.transform.localRotation = Quaternion.identity;
                    // la carrosserie du joueur n'a pas été repeinte : on la laisse telle quelle (cuivre DeVinci)
                }
                var hop = holder.gameObject.AddComponent<Celebrate>();
                hop.phase = i * .9f;
                string name = who ? who.Pilot.display : "TOI";
                var tag = DKFx.BigText(holder, name, .32f, who ? Color.Lerp(who.Pilot.paint, Color.white, .3f) : new Color(1f, .6f, .2f), null, !who);
                tag.localPosition = new Vector3(0, 2.05f, 0);
                tag.localRotation = Quaternion.Euler(0, 180f, 0);
                // coupe sur la marche, devant le kart
                var cup = LoadCup(i + 1, holder, new Vector3(i == 0 ? 0f : (i == 1 ? -.75f : .75f), 0, .95f), .8f);
                if (!who && cup) { cup.AddComponent<Spin>(); }
            }

            // coupe du joueur : grande, au-dessus de lui, qui tourne (ou rien s'il n'est pas sur le podium)
            if (playerRank <= 3)
            {
                float x = xs[playerRank - 1];
                var big = LoadCup(playerRank, root.transform, new Vector3(x, heights[playerRank - 1] + 2.25f, -.1f), 1.1f);
                if (big)
                {
                    big.AddComponent<Spin>().speed = 60f;
                    var l = new GameObject("Eclat").AddComponent<Light>();
                    l.transform.SetParent(big.transform, false);
                    l.transform.localPosition = Vector3.up * .5f;
                    l.type = LightType.Point; l.range = 6f; l.intensity = 3f; l.color = cols[playerRank - 1];
                }
            }

            // banderole « GRAND PRIX DEVINCI KART » derrière le podium
            var banner = DKFx.BigText(root.transform, "GRAND PRIX DEVINCI KART", .6f, Color.white, null, true);
            banner.localPosition = new Vector3(0, 4.95f, -1.6f);
            banner.localRotation = Quaternion.Euler(0, 180f, 0);
            Box(root.transform, "Panneau", new Vector3(0, 4.95f, -1.75f), new Vector3(10.5f, 1.1f, .1f), DKFx.LitMat(new Color(.08f, .12f, .35f), 0, .4f));
            Box(root.transform, "Poteau_G", new Vector3(-5.1f, 2.5f, -1.75f), new Vector3(.18f, 5f, .18f), DKFx.LitMat(Silver, .8f, .6f));
            Box(root.transform, "Poteau_D", new Vector3(5.1f, 2.5f, -1.75f), new Vector3(.18f, 5f, .18f), DKFx.LitMat(Silver, .8f, .6f));
            return root;
        }

        static GameObject Box(Transform parent, string name, Vector3 local, Vector3 size, Material m)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.localPosition = local;
            b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = m;
            return b;
        }

        static GameObject LoadCup(int place, Transform parent, Vector3 local, float height)
        {
            var prefab = Resources.Load<GameObject>("Trophees/Coupe_" + Mathf.Clamp(place, 1, 3));
            GameObject cup = null;
            if (prefab)
            {
                cup = Instantiate(prefab, parent, false);
                foreach (var c in cup.GetComponentsInChildren<Collider>()) Destroy(c);
                // On garde la texture du modèle (rubans roses / bleus, or, argent, bronze) mais sur un matériau URP Lit opaque
                // et légèrement métallisé : le matériau glTF d'origine n'apparaissait pas en jeu.
                var rs = cup.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rs)
                {
                    var src = r.sharedMaterials;
                    var mats = new Material[Mathf.Max(1, src.Length)];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var o = i < src.Length ? src[i] : null;
                        Texture tex = null;
                        if (o)
                            foreach (var prop in new[] { "baseColorTexture", "_BaseMap", "_MainTex", "_BaseColorMap" })
                                if (o.HasProperty(prop) && o.GetTexture(prop)) { tex = o.GetTexture(prop); break; }
                        var m = DKFx.LitMat(Color.white, .45f, .62f);
                        if (tex) { m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
                        else m = DKFx.LitMat(place == 1 ? Gold : place == 2 ? Silver : Bronze, .85f, .78f);
                        mats[i] = m;
                    }
                    r.sharedMaterials = mats;
                    r.enabled = true;
                }
                if (rs.Length == 0) { Destroy(cup); prefab = null; }
            }
            if (!prefab)
            {
                // coupe de secours si le modèle n'est pas trouvé
                cup = new GameObject("Coupe");
                cup.transform.SetParent(parent, false);
                var col = place == 1 ? Gold : place == 2 ? Silver : Bronze;
                var bowl = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(bowl.GetComponent<Collider>());
                bowl.transform.SetParent(cup.transform, false); bowl.transform.localPosition = Vector3.up * .7f; bowl.transform.localScale = new Vector3(.6f, .5f, .6f);
                var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(stem.GetComponent<Collider>());
                stem.transform.SetParent(cup.transform, false); stem.transform.localPosition = Vector3.up * .3f; stem.transform.localScale = new Vector3(.12f, .25f, .12f);
                var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(foot.GetComponent<Collider>());
                foot.transform.SetParent(cup.transform, false); foot.transform.localPosition = Vector3.up * .05f; foot.transform.localScale = new Vector3(.4f, .05f, .4f);
                var m = DKFx.LitMat(col, .9f, .8f);
                foreach (var r in cup.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
            }
            cup.name = "Coupe_" + place;
            cup.transform.localPosition = local;
            cup.transform.localRotation = Quaternion.identity;
            DKFx.FitHeight(cup, height);
            return cup;
        }

        IEnumerator PodiumShot(Vector3 center, Vector3 fwd, int rank, List<RivalDriver> standings)
        {
            bool vr = DKFx.VR;
            // caméra devant le podium, à hauteur d'yeux (VR) ou légèrement en hauteur (écran)
            Vector3 camBase = center - fwd * 8.5f;
            DKFx.Ground(camBase, out camBase);
            Vector3 look = center + Vector3.up * 3.6f;
            cine.ResetHead();
            cine.Place(camBase + Vector3.up * (vr ? 1.5f : 2.2f), look);
            if (music.clip) music.Play();

            // titre au-dessus du podium
            var titleRoot = new GameObject("Titre_Podium").transform;
            titleRoot.position = center + Vector3.up * 8.0f;
            titleRoot.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            spawned.Add(titleRoot.gameObject);
            string headline = rank == 1 ? "VICTOIRE !" : rank <= 3 ? "SUR LE PODIUM !" : "BIEN JOUÉ !";
            var t1 = DKFx.BigText(titleRoot, headline, .95f, Color.white, null, true);
            PopIn.Add(t1, .4f);
            var place = new GameObject("Place").AddComponent<SpriteRenderer>();
            place.transform.SetParent(titleRoot, false);
            place.transform.localPosition = new Vector3(0f, -1.15f, 0);
            place.transform.localScale = Vector3.one * 5f;
            place.sprite = RivalRaceDirector.PositionSprite(rank);
            PopIn.Add(place.transform, .8f);
            string sub = rank <= 3 ? $"Coupe {(rank == 1 ? "d'or" : rank == 2 ? "d'argent" : "de bronze")}  ·  {LapRaceManager.Format(dir.PlayerFinishTime)}"
                                   : $"Tu termines {rank}e sur {dir.RacerCount}  ·  {LapRaceManager.Format(dir.PlayerFinishTime)}";
            var t2 = DKFx.BigText(titleRoot, sub, .36f, new Color(1f, .95f, .7f));
            t2.localPosition = new Vector3(0, -2.0f, 0);
            PopIn.Add(t2, 1.1f);

            DKFx.Confetti(center + Vector3.up * 7f, 5f, podiumSeconds);
            // voix du vainqueur
            var winner = standings.Count > 0 ? standings[0] : null;

            yield return cine.Fade.To(0f, .8f);
            if (winner) DKFx.Play2D(KartVoice.Random(winner.Pilot.id, KartVoice.Kind.Happy), .9f);

            float t0 = Time.time, nextFw = 0f;
            bool voiceDone = false;
            while (Time.time - t0 < podiumSeconds && !skipPodium)
            {
                float u = (Time.time - t0) / podiumSeconds;
                if (!vr)
                {
                    // lent mouvement de grue autour du podium
                    float a = Mathf.Lerp(-22f, 18f, u * u * (3 - 2 * u)) * Mathf.Deg2Rad;
                    Vector3 off = Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up) * (-fwd) * Mathf.Lerp(10f, 7.5f, u);
                    cine.Place(center + off + Vector3.up * Mathf.Lerp(2.6f, 1.9f, u), look);
                }
                else cine.Place(camBase + Vector3.up * 1.5f, look);
                if (Time.time > nextFw)
                {
                    nextFw = Time.time + Random.Range(.5f, 1.1f);
                    Vector3 fw = center + Vector3.up * Random.Range(8f, 13f) + Quaternion.LookRotation(fwd) * new Vector3(Random.Range(-9f, 9f), 0, Random.Range(2f, 8f));
                    DKFx.Firework(fw, DKFx.RandomBright());
                    DKFx.Play2D(DKFx.Clip("Audio/Sfx/Etincelle"), .25f, Random.Range(.6f, .9f));
                }
                if (!voiceDone && Time.time - t0 > 3f && standings.Count > 1 && standings[1]) { voiceDone = true; DKFx.Play2D(KartVoice.Random(standings[1].Pilot.id, KartVoice.Kind.Happy), .7f); }
                if (ConfirmPressed()) skipPodium = true;
                yield return null;
            }
            foreach (var o in spawned) if (o) Destroy(o);
            spawned.Clear();
        }

        // ------------------------------------------------------------------ crédits

        struct Card { public string small, big; public bool rainbow; }

        static readonly Card[] Cards =
        {
            new Card { small = "Merci d'avoir joué à", big = "DEVINCI KART", rainbow = true },
            new Card { small = "Un jeu créé par", big = "Clémentine Lahera" },
            new Card { small = "Un jeu créé par", big = "Xuanqi Sun" },
            new Card { small = "Un jeu créé par", big = "Antoine Harrouet" },
            new Card { small = "Projet du cours de Réalité Virtuelle", big = "ESILV  ·  2026", rainbow = true },
            new Card { small = "Circuit Campus → Campus · Pôle Léonard de Vinci", big = "La Défense" },
            new Card { small = "À bientôt sur la piste !", big = "FIN", rainbow = true },
        };

        IEnumerator Credits(List<RivalDriver> standings)
        {
            var route = dir.Route;
            bool vr = DKFx.VR;
            float L = route.length;
            float totalTime = Cards.Length * creditCardSeconds;
            // le défilé part d'un endroit où il a assez de piste devant lui
            float s0 = route.closed ? dir.PlayerProgress.total + 40f : Mathf.Clamp(L * .12f, 10f, Mathf.Max(10f, L - paradeSpeed * totalTime - 60f));

            // défilé : copies des 10 karts (le joueur en tête, puis le classement)
            var parade = new List<(Transform t, float offset, float lane)>();
            var paradeRoot = new GameObject("Defile_Credits");
            int k = 0;
            foreach (var who in standings)
            {
                Transform visual = who ? who.Motor.visual : dir.Player.visual;
                if (!visual) continue;
                var holder = new GameObject(who ? who.Pilot.id : "Joueur").transform;
                holder.SetParent(paradeRoot.transform, false);
                var clone = DKFx.VisualClone(visual, holder);
                if (!who) foreach (var r in clone.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                parade.Add((holder, -k * 5.5f, (k % 2 == 0 ? -1f : 1f) * 1.4f));
                k++;
            }

            for (int c = 0; c < Cards.Length && !skipCredits; c++)
            {
                float tCard = c * creditCardSeconds;
                // tête du défilé au début de la carte, et position de la caméra un peu devant
                float lead = s0 + paradeSpeed * tCard;
                float camS = lead + paradeSpeed * creditCardSeconds * .55f + 6f;
                if (!route.closed) camS = Mathf.Min(camS, L - 3f);
                bool right = (c % 2) == 0;
                Vector3 roadP = route.PointAt(camS);
                Vector3 rdir = route.DirAt(camS); rdir.y = 0; rdir.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, rdir) * (right ? 1f : -1f);
                Vector3 camP = FindCamSpot(roadP, side, route.halfWidth, route.PointAt(camS - 14f));
                Vector3 look = route.PointAt(camS - 14f) + Vector3.up * .8f;   // on regarde arriver le défilé

                cine.ResetHead();
                cine.Place(camP, look);

                // carte de crédits, au-dessus de la route, face à la caméra
                var card = new GameObject("Credit_" + c).transform;
                Vector3 toCam = Vector3.ProjectOnPlane(camP - (roadP + Vector3.up * 3f), Vector3.up).normalized;
                Vector3 viewDir = Vector3.ProjectOnPlane(look - camP, Vector3.up).normalized;
                card.position = camP + viewDir * 6.5f + Vector3.up * (vr ? .9f : .8f);
                card.rotation = Quaternion.LookRotation(viewDir, Vector3.up);
                float dist = Vector3.Distance(card.position, camP);
                float scale = Mathf.Clamp(dist / 7f, .6f, 2f);
                // le texte doit tenir dans le champ de vision : on réduit les lignes trop longues
                float fitSmall = Mathf.Min(1f, 34f / Mathf.Max(1, LongestLine(Cards[c].small)));
                float fitBig = Mathf.Min(1f, 15f / Mathf.Max(1, LongestLine(Cards[c].big)));
                var small = DKFx.BigText(card, Cards[c].small, .28f * scale * fitSmall, new Color(1f, .9f, .55f));
                small.localPosition = new Vector3(0, (.55f + .14f * Cards[c].small.Split('\n').Length) * scale, 0);
                var big = DKFx.BigText(card, Cards[c].big, .68f * scale * fitBig, Color.white, null, Cards[c].rainbow);
                PopIn.Add(small, .25f);
                PopIn.Add(big, .45f);

                if (c == 0 && music && !music.isPlaying && music.clip) music.Play();
                yield return cine.Fade.To(0f, .45f);

                float t0 = Time.time;
                while (Time.time - t0 < creditCardSeconds - .9f && !skipCredits)
                {
                    float tt = tCard + (Time.time - t0);
                    MoveParade(parade, s0 + paradeSpeed * tt);
                    if (!vr && parade.Count > 0)
                    {
                        // sur écran : la caméra suit doucement le défilé
                        Vector3 target = Vector3.Lerp(look, parade[Mathf.Min(2, parade.Count - 1)].t.position + Vector3.up, .6f);
                        cine.Place(camP, target);
                    }
                    else cine.Place(camP, look);
                    if (c == Cards.Length - 1 && Random.value < Time.deltaTime * 2f)
                        DKFx.Firework(card.position + new Vector3(Random.Range(-6f, 6f), Random.Range(3f, 7f), Random.Range(-3f, 3f)), DKFx.RandomBright());
                    if (BackPressed()) skipCredits = true;
                    yield return null;
                }
                // fondu enchaîné vers le plan suivant
                float f0 = Time.time;
                while (Time.time - f0 < .45f)
                {
                    cine.Fade.Alpha = (Time.time - f0) / .45f;
                    MoveParade(parade, s0 + paradeSpeed * (tCard + creditCardSeconds - .45f + (Time.time - f0)));
                    cine.Place(camP, vr ? look : cine.Cam.transform.position + cine.Cam.transform.forward);
                    yield return null;
                }
                cine.Fade.Alpha = 1f;
                Destroy(card.gameObject);
            }
            if (music) { float v = music.volume; for (float t = 0; t < 1f; t += Time.deltaTime) { music.volume = Mathf.Lerp(v, 0, t); yield return null; } }
            Destroy(paradeRoot);
        }

        static int LongestLine(string s) { int m = 0; foreach (var l in s.Split('\n')) m = Mathf.Max(m, l.Length); return m; }

        Vector3 FindCamSpot(Vector3 roadP, Vector3 side, float halfWidth, Vector3 upstream)
        {
            // au bord de la route, sans mur collé à la caméra, avec vue dégagée sur le défilé qui arrive
            float h = DKFx.VR ? 1.7f : 2.6f;
            float[] dists = { halfWidth + 2.5f, halfWidth + 1f, halfWidth * .6f, 0f };
            Vector3 fallback = roadP + side * halfWidth * .6f + Vector3.up * h;
            foreach (float dd in dists)
            {
                for (int s = 0; s < 2; s++)
                {
                    Vector3 sd = s == 0 ? side : -side;
                    Vector3 p = roadP + sd * dd;
                    if (!DKFx.Ground(p, out Vector3 g)) continue;
                    Vector3 eye = g + Vector3.up * h;
                    if (Physics.CheckSphere(eye, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(eye, roadP + Vector3.up * 1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(eye, upstream + Vector3.up * 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 view = Vector3.ProjectOnPlane(upstream - eye, Vector3.up).normalized;
                    if (Physics.CheckSphere(eye + view * 6.5f + Vector3.up * .8f, .8f, ~0, QueryTriggerInteraction.Ignore)) continue;   // place du texte
                    return eye;
                }
            }
            return fallback;
        }

        void MoveParade(List<(Transform t, float offset, float lane)> parade, float leadS)
        {
            var route = dir.Route;
            foreach (var (t, offset, lane) in parade)
            {
                if (!t) continue;
                float s = leadS + offset;
                if (!route.closed && (s < 0 || s > route.length)) { t.gameObject.SetActive(false); continue; }
                t.gameObject.SetActive(true);
                Vector3 d = route.DirAt(s); d.y = 0;
                if (d.sqrMagnitude < 1e-4f) d = t.forward;
                d.Normalize();
                Vector3 p = route.PointAt(s) + Vector3.Cross(Vector3.up, d) * lane * Mathf.Min(1f, route.halfWidth * .4f);
                p.y = t.position.y;
                if (DKFx.Ground(p + Vector3.up * (route.PointAt(s).y - p.y), out Vector3 g, 3f, 6f)) p = g;
                else p.y = route.PointAt(s).y;
                // petite bosse de suspension pour que ça vive
                p.y += Mathf.Abs(Mathf.Sin(Time.time * 7f + offset)) * .03f;
                t.SetPositionAndRotation(p, Quaternion.Slerp(t.rotation, Quaternion.LookRotation(d, Vector3.up), 1f - Mathf.Exp(-8f * Time.deltaTime)));
            }
        }

        void OnDestroy()
        {
            Running = false;
            cine?.Dispose();
        }
    }

    /// <summary>Kart qui saute de joie sur le podium.</summary>
    public class Celebrate : MonoBehaviour
    {
        public float phase;
        Vector3 basePos;
        void Start() => basePos = transform.localPosition;
        void Update()
        {
            float t = Time.time * 2.2f + phase;
            float hop = Mathf.Max(0f, Mathf.Sin(t)) * .28f;
            transform.localPosition = basePos + Vector3.up * hop;
        }
    }

    public class Spin : MonoBehaviour
    {
        public float speed = 45f;
        void Update() => transform.Rotate(0f, speed * Time.deltaTime, 0f, Space.World);
    }
}
