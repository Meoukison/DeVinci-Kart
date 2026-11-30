using System.Collections.Generic;
using KartLab;
using UnityEngine;

namespace DeVinciKart
{
    /// <summary>
    /// Menu principal en VRAIE 3D dans le casque (plus d'image plate) :
    /// tu es assis dans ton kart, sur la grille d'un stand Mario Kart ; devant toi les 9 pilotes garés en arc de cercle
    /// avec leur kart, le grand logo DEVINCI KART, et des panneaux 3D que tu vises au laser et valides à la gâchette.
    ///  - écran titre : logo + « APPUIE SUR LA GÂCHETTE » ;
    ///  - accueil : GRAND PRIX · CONTRE-LA-MONTRE · MULTIJOUEUR ;
    ///  - circuit : maquette 3D du vrai tracé posée sur un socle (un petit kart y tourne), infos, LANCER, RETOUR.
    /// Créé par MenuVR quand le casque est actif (ou F10 dans l'éditeur pour le tester sur écran).
    /// </summary>
    public class Menu3D : MonoBehaviour
    {
        enum Page { Title, Home, Circuit }

        EsilvMenuSimple menu;
        Transform rig, root;
        Camera cam;
        Page page = Page.Title;
        Transform titleGroup, homeGroup, circuitGroup, logo;
        Vector3 logoTitlePos, logoHomePos;
        float logoMoveAt = -1f;
        TextMesh pressText;
        Transform mapKart;
        List<Vector3> mapPath = new List<Vector3>();
        float mapLength;
        Board3D hovered;
        float eye;                                    // hauteur des yeux (repère du rig)
        readonly List<Transform> rivalKarts = new List<Transform>();
        static AudioClip hoverClip, clickClip;

        const string CampusScene = "Piste_AncienCampus_NouveauCampus";

        public void Init(EsilvMenuSimple m, Transform rigT, Camera c)
        {
            menu = m; rig = rigT; cam = c;
            hoverClip = DKFx.Clip("Audio/Sfx/Plot");
            clickClip = DKFx.Clip("Audio/Sfx/ObjetPret");
            root = new GameObject("Menu3D_Stand").transform;
            root.SetPositionAndRotation(new Vector3(rig.position.x, rig.position.y, rig.position.z), Quaternion.Euler(0, rig.eulerAngles.y, 0));
            eye = 0f;
            BuildWorld();
            BuildTitle();
            BuildHome();
            BuildCircuit();
            Show(Page.Title);
        }

        // ------------------------------------------------------------------ outils

        Vector3 P(float angleDeg, float dist, float height) =>
            Quaternion.Euler(0, angleDeg, 0) * Vector3.forward * dist + Vector3.up * height;

        static GameObject Prim(PrimitiveType t, Transform parent, Vector3 local, Vector3 scale, Material m, bool keepCollider = false)
        {
            var g = GameObject.CreatePrimitive(t);
            if (!keepCollider) Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        /// <summary>Panneau 3D cliquable posé dans le décor, face au joueur.</summary>
        Board3D Board(Transform parent, float angle, float dist, float height, Vector2 size, Color color, string title, string sub, System.Action click, float titleSize = .1f)
        {
            var go = new GameObject("Panneau_" + title.Replace("\n", " "));
            go.transform.SetParent(parent, false);
            Vector3 pos = P(angle, dist, height);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(pos.x, 0, pos.z).normalized, Vector3.up);
            var b = go.AddComponent<Board3D>();
            b.Build(size, color, title, sub, titleSize, click);
            return b;
        }

        // ------------------------------------------------------------------ décor

        void BuildWorld()
        {
            float ground = eye - 1.22f;   // comme en course : les yeux à 1,22 m au-dessus du sol du kart

            // sol en damier violet / rose
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            tex.SetPixels(new[] { new Color(.25f, .08f, .35f), new Color(.42f, .12f, .48f), new Color(.42f, .12f, .48f), new Color(.25f, .08f, .35f) });
            tex.Apply();
            var groundMat = DKFx.LitMat(Color.white, 0f, .35f);
            groundMat.SetTexture("_BaseMap", tex); groundMat.mainTexture = tex;
            groundMat.SetTextureScale("_BaseMap", new Vector2(40, 40)); groundMat.mainTextureScale = new Vector2(40, 40);
            Prim(PrimitiveType.Cylinder, root, new Vector3(0, ground - .02f, 0), new Vector3(80, .02f, 80), groundMat);
            // anneau doré autour de la place du joueur
            Prim(PrimitiveType.Cylinder, root, new Vector3(0, ground - .005f, 0), new Vector3(5.2f, .01f, 5.2f), DKFx.LitMat(new Color(1f, .78f, .2f), .8f, .7f));
            Prim(PrimitiveType.Cylinder, root, new Vector3(0, ground, 0), new Vector3(4.9f, .01f, 4.9f), DKFx.LitMat(new Color(.9f, 0f, .49f), .1f, .5f));

            // lumière douce sur le stand
            var l = new GameObject("Lumiere_Stand").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(0, 4f, 3f);
            l.type = LightType.Point; l.range = 18f; l.intensity = 3f; l.color = new Color(1f, .92f, .85f);

            // ton kart, sous toi (comme en course)
            var kartPrefab = Resources.Load<GameObject>("Menu/KartMenu");
            if (kartPrefab)
            {
                var k = MakeKart(kartPrefab, root, new Color(.85f, .42f, .15f), null);
                var rs = k.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                // le siège est un peu en arrière du centre du kart
                Vector3 target = root.TransformPoint(new Vector3(0, ground, .28f));
                k.transform.position += new Vector3(target.x - b.center.x, target.y - b.min.y, target.z - b.center.z);
            }

            // les 9 pilotes garés en arc de cercle, face au joueur
            var all = RivalRoster.All;
            for (int i = 0; i < all.Length; i++)
            {
                float a = Mathf.Lerp(-62f, 62f, i / (float)(all.Length - 1));
                var holder = new GameObject("Stand_" + all[i].id).transform;
                holder.SetParent(root, false);
                holder.localPosition = P(a, 8.5f, ground);
                holder.localRotation = Quaternion.LookRotation(-new Vector3(holder.localPosition.x, 0, holder.localPosition.z).normalized, Vector3.up);
                if (kartPrefab)
                {
                    var k = MakeKart(kartPrefab, holder, all[i].paint, all[i].id);
                    var rs = k.GetComponentsInChildren<Renderer>();
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    k.transform.position += new Vector3(holder.position.x - b.center.x, holder.position.y - b.min.y, holder.position.z - b.center.z);
                }
                var tag = DKFx.BigText(holder, all[i].display, .32f, Color.Lerp(all[i].paint, Color.white, .3f));
                tag.localPosition = new Vector3(0, 2.1f, 0);
                tag.localRotation = Quaternion.Euler(0, 180f, 0);
                // petit socle
                Prim(PrimitiveType.Cylinder, holder, new Vector3(0, .02f, 0), new Vector3(2.6f, .04f, 2.6f), DKFx.LitMat(Color.Lerp(all[i].paint, Color.black, .35f), .3f, .6f));
                holder.gameObject.AddComponent<Celebrate>().phase = i * .7f;
                rivalKarts.Add(holder);
            }

            // portique de départ avec le logo
            var gate = Group("Portique");
            gate.localPosition = P(0, 13f, ground);
            gate.localRotation = Quaternion.identity;
            var pillar = DKFx.LitMat(new Color(.85f, .87f, .92f), .8f, .6f);
            Prim(PrimitiveType.Cube, gate, new Vector3(-7f, 3.2f, 0), new Vector3(.45f, 6.4f, .45f), pillar);
            Prim(PrimitiveType.Cube, gate, new Vector3(7f, 3.2f, 0), new Vector3(.45f, 6.4f, .45f), pillar);
            var checker = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            checker.SetPixels(new[] { Color.white, Color.black, Color.black, Color.white }); checker.Apply();
            var cm = DKFx.LitMat(Color.white, 0f, .4f); cm.SetTexture("_BaseMap", checker); cm.mainTexture = checker;
            cm.SetTextureScale("_BaseMap", new Vector2(28, 2)); cm.mainTextureScale = new Vector2(28, 2);
            Prim(PrimitiveType.Cube, gate, new Vector3(0, 6.2f, 0), new Vector3(14.4f, .5f, .3f), cm);
            Prim(PrimitiveType.Cube, gate, new Vector3(0, 7.25f, .05f), new Vector3(14.4f, 1.6f, .2f), DKFx.LitMat(new Color(.9f, 0f, .49f), .1f, .5f));
            var sub = DKFx.BigText(gate, "GRAND PRIX ESILV 2026", .75f, new Color(1f, .92f, .45f));
            sub.localPosition = new Vector3(0, 7.25f, -.2f);

            // grand logo (titre : près du joueur ; ensuite : au-dessus du portique)
            logo = Group("Logo_3D");
            var t = DKFx.BigText(logo, "DEVINCI KART", 1f, Color.white, null, true);
            logoHomePos = P(0, 13f, ground + 9.3f);
            logoTitlePos = P(0, 5.5f, eye + .55f);
            logo.localPosition = logoTitlePos;
            logo.localScale = Vector3.one * .62f;
            logo.gameObject.AddComponent<Bob>();

            // ballons-confettis de temps en temps
            InvokeRepeating(nameof(FireworkTick), 2f, 2.6f);
        }

        GameObject MakeKart(GameObject prefab, Transform parent, Color paint, string pilotId)
        {
            var k = Instantiate(prefab, parent, false);
            foreach (var c in k.GetComponentsInChildren<Collider>()) Destroy(c);
            var paintM = DKFx.LitMat(paint, .35f, .65f);
            var dark = DKFx.LitMat(new Color(.05f, .055f, .065f), 0f, .2f);
            var metal = DKFx.LitMat(new Color(.42f, .48f, .53f), .75f, .45f);
            foreach (var r in k.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] ? mats[i].name : "";
                    mats[i] = n.Contains("Blue") ? paintM : (n.Contains("80") || n.Contains("60")) ? metal : dark;
                }
                r.sharedMaterials = mats;
            }
            var rs = k.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float len = Mathf.Max(b.size.x, b.size.z);
                if (len > .01f) k.transform.localScale *= 2.1f / len;
            }
            if (!string.IsNullOrEmpty(pilotId))
            {
                var model = RivalRoster.Model(pilotId);
                if (model)
                {
                    var d = Instantiate(model, k.transform, false);   // modélisé dans le repère du kart
                    d.transform.localPosition = Vector3.zero; d.transform.localRotation = Quaternion.identity; d.transform.localScale = Vector3.one;
                    foreach (var c in d.GetComponentsInChildren<Collider>()) Destroy(c);
                }
            }
            return k;
        }

        void FireworkTick()
        {
            if (!root) return;
            Vector3 p = root.TransformPoint(P(Random.Range(-50f, 50f), Random.Range(14f, 22f), eye + Random.Range(6f, 11f)));
            DKFx.Firework(p, DKFx.RandomBright());
        }

        // ------------------------------------------------------------------ pages

        void BuildTitle()
        {
            titleGroup = Group("Page_Titre");
            var go = new GameObject("Appuie");
            go.transform.SetParent(titleGroup, false);
            go.transform.localPosition = P(0, 5f, eye - .55f);
            var t = DKFx.BigText(go.transform, "APPUIE SUR LA GÂCHETTE", .26f, Color.white);
            pressText = t.GetComponentInChildren<TextMesh>();
            var team = DKFx.BigText(titleGroup, "Clémentine Lahera · Xuanqi Sun · Antoine Harrouet — ESILV", .12f, new Color(1f, .92f, .7f));
            team.localPosition = P(0, 5f, eye - .95f);
        }

        void BuildHome()
        {
            homeGroup = Group("Page_Accueil");
            float h = eye - .12f;
            Board(homeGroup, -36f, 2.1f, h, new Vector2(1.0f, .62f), new Color(.92f, .15f, .2f), "GRAND PRIX", "10 pilotes · podium · coupe",
                () => { GameMode.Current = GameMode.Mode.GrandPrix; Show(Page.Circuit); });
            Board(homeGroup, 0f, 2.0f, h, new Vector2(1.0f, .62f), new Color(.15f, .55f, .95f), "CONTRE-\nLA-MONTRE", "seul · 3 champignons · fantôme",
                () => { GameMode.Current = GameMode.Mode.TimeTrial; Show(Page.Circuit); });
            Board3D multi = null;
            multi = Board(homeGroup, 36f, 2.1f, h, new Vector2(1.0f, .62f), new Color(.2f, .7f, .3f), "MULTIJOUEUR", "campus", () => multi.Flash("BIENTÔT !"));
            var hint = DKFx.BigText(homeGroup, "Vise avec la manette · gâchette pour valider · clic joystick : recentrer", .055f, new Color(1f, 1f, 1f, .85f));
            hint.localPosition = P(0, 2.0f, eye - .62f);
        }

        void BuildCircuit()
        {
            circuitGroup = Group("Page_Circuit");
            // socle + maquette 3D du vrai tracé
            float top = eye - .62f;
            var ped = Prim(PrimitiveType.Cylinder, circuitGroup, P(0, 1.35f, (top + (eye - 1.22f)) * .5f), new Vector3(1.5f, (top - (eye - 1.22f)) * .5f, 1.5f),
                DKFx.LitMat(new Color(.18f, .08f, .3f), .2f, .5f));
            Prim(PrimitiveType.Cylinder, circuitGroup, P(0, 1.35f, top + .01f), new Vector3(1.56f, .02f, 1.56f), DKFx.LitMat(new Color(1f, .78f, .2f), .85f, .7f));
            Prim(PrimitiveType.Cylinder, circuitGroup, P(0, 1.35f, top + .025f), new Vector3(1.48f, .01f, 1.48f), DKFx.LitMat(new Color(.22f, .55f, .25f), 0f, .3f));
            BuildMap(P(0, 1.35f, top + .04f), 1.25f);

            var title = Board(circuitGroup, 0f, 2.7f, eye + .55f, new Vector2(1.6f, .36f), new Color(.9f, 0f, .49f), "COUPE DES CAMPUS", null, null, .13f);
            title.interactable = false;

            var info = Board(circuitGroup, -42f, 1.9f, eye - .1f, new Vector2(.95f, .78f), new Color(.2f, .1f, .38f), "", null, null);
            info.interactable = false;
            infoBoard = info;

            Board(circuitGroup, 42f, 1.9f, eye - .05f, new Vector2(.9f, .5f), new Color(.15f, .75f, .3f), "LANCER  »", "c'est parti !",
                () => { menu.LancerCircuit(menu.nomSceneCircuit); }, .13f);
            Board(circuitGroup, 42f, 1.95f, eye - .5f, new Vector2(.6f, .22f), new Color(.85f, .85f, .9f), "« RETOUR", null, () => Show(Page.Home), .07f);
        }

        Board3D infoBoard;

        void RefreshInfo()
        {
            if (!infoBoard) return;
            bool tt = GameMode.IsTimeTrial;
            float best = TimeTrialManager.ReadBest(CampusScene);
            string txt = (tt ? "CONTRE-LA-MONTRE" : "GRAND PRIX") + "\n\n" +
                         "Sprint Campus → Campus\nPôle Léonard de Vinci, le Pouce,\nl'Ange, la Grande Arche,\nle pont, le Campus du Parc\n\n" +
                         (best > 0 ? "RECORD  " + LapRaceManager.Format(best) : "Pas encore de record");
            infoBoard.SetText(txt, .05f);
        }

        /// <summary>Maquette : le tracé réel (Resources/Menu/Route_Campus) en ruban coloré, relief exagéré, petit kart qui roule.</summary>
        void BuildMap(Vector3 center, float size)
        {
            var asset = Resources.Load<TextAsset>("Menu/Route_Campus");
            if (!asset) return;
            var routes = new List<List<Vector3>>();
            List<Vector3> cur = null;
            foreach (var line in asset.text.Split('\n'))
            {
                var l = line.Trim();
                if (l == "M" || l == "A") { cur = new List<Vector3>(); routes.Add(cur); continue; }
                var p = l.Split(' ');
                if (p.Length == 3 && cur != null &&
                    float.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) &&
                    float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y) &&
                    float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z))
                    cur.Add(new Vector3(x, y, z));
            }
            if (routes.Count == 0 || routes[0].Count < 2) return;
            var b = new Bounds(routes[0][0], Vector3.zero);
            foreach (var r in routes) foreach (var p in r) b.Encapsulate(p);
            float k = size / Mathf.Max(b.size.x, b.size.z);
            var map = new GameObject("Maquette").transform;
            map.SetParent(circuitGroup, false);
            map.localPosition = center;
            // le départ face au joueur
            Vector3 startDir = routes[0][Mathf.Min(8, routes[0].Count - 1)] - routes[0][0];
            float yaw = Mathf.Atan2(startDir.x, startDir.z) * Mathf.Rad2Deg;
            map.localRotation = Quaternion.Euler(0, -yaw + 90f, 0);
            float minY = b.min.y;
            System.Func<Vector3, Vector3> T = p => new Vector3((p.x - b.center.x) * k, (p.y - minY) * k * 3f + .012f, (p.z - b.center.z) * k);

            for (int ri = routes.Count - 1; ri >= 0; ri--)
            {
                var pts = new Vector3[routes[ri].Count];
                for (int i = 0; i < pts.Length; i++) pts[i] = T(routes[ri][i]);
                bool main = ri == 0;
                Ribbon(map, pts, main ? .042f : .024f, new Color(.08f, .05f, .18f), 0f);                       // bord foncé
                var lr = Ribbon(map, pts, main ? .026f : .013f, Color.white, .004f);
                if (main)
                {
                    var g = new Gradient();
                    g.SetKeys(new[] { new GradientColorKey(new Color(1f, .3f, .25f), 0), new GradientColorKey(new Color(1f, .8f, .2f), .25f),
                                      new GradientColorKey(new Color(.35f, .9f, .35f), .5f), new GradientColorKey(new Color(.3f, .7f, 1f), .75f),
                                      new GradientColorKey(new Color(.8f, .45f, 1f), 1f) },
                              new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
                    lr.colorGradient = g;
                    mapPath.AddRange(pts);
                }
                else { lr.startColor = lr.endColor = new Color(.8f, .8f, .9f); }
            }
            for (int i = 1; i < mapPath.Count; i++) mapLength += Vector3.Distance(mapPath[i - 1], mapPath[i]);
            // départ (damier) et arrivée (or)
            var startM = Prim(PrimitiveType.Cylinder, map, mapPath[0] + Vector3.up * .02f, new Vector3(.06f, .02f, .06f), DKFx.LitMat(Color.white, 0, .4f));
            var endM = Prim(PrimitiveType.Sphere, map, mapPath[mapPath.Count - 1] + Vector3.up * .03f, Vector3.one * .055f, DKFx.LitMat(new Color(1f, .8f, .2f), .8f, .7f));
            var dep = DKFx.BigText(startM.transform.parent, "DÉPART", .035f, Color.white);
            dep.localPosition = mapPath[0] + Vector3.up * .1f; dep.gameObject.AddComponent<FaceCameraYaw>();
            var arr = DKFx.BigText(map, "ARRIVÉE", .035f, new Color(1f, .85f, .3f));
            arr.localPosition = mapPath[mapPath.Count - 1] + Vector3.up * .11f; arr.gameObject.AddComponent<FaceCameraYaw>();
            mapKart = Prim(PrimitiveType.Sphere, map, mapPath[0], Vector3.one * .045f, DKFx.LitMat(new Color(.95f, .45f, .15f), .3f, .7f, new Color(.6f, .25f, .05f))).transform;
        }

        LineRenderer Ribbon(Transform parent, Vector3[] pts, float width, Color c, float lift)
        {
            var go = new GameObject("Ruban");
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = pts.Length;
            for (int i = 0; i < pts.Length; i++) pts[i] += Vector3.up * lift;
            lr.SetPositions(pts);
            lr.widthMultiplier = width;
            lr.alignment = LineAlignment.View;
            lr.numCornerVertices = 3; lr.numCapVertices = 3;
            lr.sharedMaterial = DKFx.SpriteMat(Color.white);
            lr.startColor = lr.endColor = c;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return lr;
        }

        void Show(Page p)
        {
            page = p;
            titleGroup.gameObject.SetActive(p == Page.Title);
            homeGroup.gameObject.SetActive(p == Page.Home);
            circuitGroup.gameObject.SetActive(p == Page.Circuit);
            if (p == Page.Circuit) RefreshInfo();
            if (p != Page.Title && logoMoveAt < 0) logoMoveAt = Time.time;
            foreach (var b in (p == Page.Home ? homeGroup : p == Page.Circuit ? circuitGroup : titleGroup).GetComponentsInChildren<Board3D>()) b.PopIn();
            hovered = null;
        }

        // ------------------------------------------------------------------ interaction (appelée par MenuVR)

        public Board3D Pick(Ray ray, out Vector3 hit)
        {
            hit = Vector3.zero;
            if (!Physics.Raycast(ray, out var h, 25f, ~0, QueryTriggerInteraction.Collide)) return null;
            var b = h.collider.GetComponentInParent<Board3D>();
            if (!b || !b.interactable || !b.gameObject.activeInHierarchy) { hit = h.point; return null; }
            hit = h.point;
            return b;
        }

        public void Hover(Board3D b)
        {
            if (b == hovered) return;
            if (hovered) hovered.hovered = false;
            hovered = b;
            if (b) { b.hovered = true; DKFx.Play2D(hoverClip, .25f, 1.7f); }
        }

        /// <summary>Gâchette : valide le panneau visé (ou quitte l'écran titre).</summary>
        public bool Press(Board3D b)
        {
            if (page == Page.Title) { DKFx.Play2D(clickClip, .8f, 1.1f); Show(Page.Home); return true; }
            if (!b) return false;
            DKFx.Play2D(clickClip, .8f, 1.2f);
            b.Click();
            return true;
        }

        public void Back()
        {
            if (page == Page.Circuit) Show(Page.Home);
        }

        public void Recenter(Vector3 headPos, Vector3 headForward)
        {
            Vector3 f = Vector3.ProjectOnPlane(headForward, Vector3.up).normalized;
            if (f.sqrMagnitude < .1f) return;
            root.SetPositionAndRotation(new Vector3(headPos.x, root.position.y, headPos.z), Quaternion.LookRotation(f, Vector3.up));
        }

        void Update()
        {
            if (pressText) pressText.transform.parent.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 4f) * .04f);
            if (pressText) DKFx.SetAlpha(pressText.transform.parent, .55f + .45f * Mathf.Sin(Time.time * 4f));
            if (logoMoveAt >= 0 && logo)
            {
                float u = Mathf.Clamp01((Time.time - logoMoveAt) / 1.1f);
                float e = u * u * (3 - 2 * u);
                logo.localPosition = Vector3.Lerp(logoTitlePos, logoHomePos, e);
                logo.localScale = Vector3.one * Mathf.Lerp(.62f, 1.7f, e);
            }
            if (mapKart && mapPath.Count > 1 && mapLength > 0)
            {
                float d = (Time.time * .12f) % mapLength, acc = 0;
                for (int i = 1; i < mapPath.Count; i++)
                {
                    float seg = Vector3.Distance(mapPath[i - 1], mapPath[i]);
                    if (acc + seg >= d) { mapKart.localPosition = Vector3.Lerp(mapPath[i - 1], mapPath[i], (d - acc) / Mathf.Max(seg, 1e-4f)) + Vector3.up * .025f; break; }
                    acc += seg;
                }
            }
        }

        void OnDestroy() { if (root) Destroy(root.gameObject); }
    }

    /// <summary>Panneau 3D du menu : bloc coloré, texte façon Mario Kart, grossit et s'éclaire quand on le vise.</summary>
    public class Board3D : MonoBehaviour
    {
        public bool interactable = true;
        public bool hovered;
        System.Action onClick;
        Transform body, textRoot;
        Material faceMat;
        Color baseColor;
        Vector2 size;
        float popAt = -10f, clickAt = -10f, flashUntil;
        string flashOld; float flashSize;
        TextMesh[] titleLines;

        public void Build(Vector2 sz, Color color, string title, string sub, float titleSize, System.Action click)
        {
            size = sz; baseColor = color; onClick = click;
            body = new GameObject("Corps").transform;
            body.SetParent(transform, false);
            // cadre blanc + face colorée, avec collider pour le laser
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.transform.SetParent(body, false);
            frame.transform.localScale = new Vector3(sz.x + .05f, sz.y + .05f, .05f);
            frame.GetComponent<Renderer>().sharedMaterial = DKFx.LitMat(Color.white, .2f, .6f);
            var face = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(face.GetComponent<Collider>());
            face.transform.SetParent(body, false);
            face.transform.localPosition = new Vector3(0, 0, -.012f);
            face.transform.localScale = new Vector3(sz.x, sz.y, .04f);
            faceMat = DKFx.LitMat(color, .15f, .55f, color * .25f);
            face.GetComponent<Renderer>().sharedMaterial = faceMat;
            // ombre
            var sh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(sh.GetComponent<Collider>());
            sh.transform.SetParent(body, false);
            sh.transform.localPosition = new Vector3(.03f, -.035f, .03f);
            sh.transform.localScale = new Vector3(sz.x + .05f, sz.y + .05f, .03f);
            sh.GetComponent<Renderer>().sharedMaterial = DKFx.LitMat(new Color(0, 0, 0), 0, 0);

            textRoot = new GameObject("Textes").transform;
            textRoot.SetParent(body, false);
            textRoot.localPosition = new Vector3(0, 0, -.04f);
            if (!string.IsNullOrEmpty(title))
            {
                var t = DKFx.BigText(textRoot, title, titleSize, Color.white);
                t.localPosition = new Vector3(0, string.IsNullOrEmpty(sub) ? 0 : sz.y * .14f, 0);
                titleLines = t.GetComponentsInChildren<TextMesh>();
            }
            if (!string.IsNullOrEmpty(sub))
            {
                var s = DKFx.BigText(textRoot, sub, titleSize * .42f, new Color(1f, .95f, .75f));
                s.localPosition = new Vector3(0, -sz.y * .3f, 0);
            }
        }

        public void SetText(string text, float lineSize)
        {
            for (int i = textRoot.childCount - 1; i >= 0; i--) Destroy(textRoot.GetChild(i).gameObject);
            var t = DKFx.BigText(textRoot, text, lineSize, Color.white);
            t.localPosition = Vector3.zero;
        }

        public void Flash(string text)
        {
            if (titleLines == null) return;
            if (Time.time >= flashUntil) flashOld = titleLines[0].text;
            foreach (var l in titleLines) l.text = text;
            flashUntil = Time.time + 1.4f;
        }

        public void PopIn() => popAt = Time.time + Random.Range(0f, .15f);
        public void Click() { clickAt = Time.time; onClick?.Invoke(); }

        void Update()
        {
            if (titleLines != null && flashUntil > 0 && Time.time >= flashUntil) { foreach (var l in titleLines) l.text = flashOld; flashUntil = 0; }
            float pop = Mathf.Clamp01((Time.time - popAt) / .35f);
            float s = pop < 1f ? (pop < .6f ? Mathf.Lerp(0f, 1.12f, pop / .6f) : Mathf.Lerp(1.12f, 1f, (pop - .6f) / .4f)) : 1f;
            float hover = hovered && interactable ? 1.08f + Mathf.Sin(Time.time * 7f) * .01f : 1f;
            float click = Time.time - clickAt < .18f ? .92f : 1f;
            if (pop < 1f) body.localScale = Vector3.one * s;
            else body.localScale = Vector3.Lerp(body.localScale, Vector3.one * hover * click, 1f - Mathf.Exp(-16f * Time.deltaTime));
            body.localPosition = Vector3.Lerp(body.localPosition, hovered && interactable ? new Vector3(0, 0, -.06f) : Vector3.zero, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (faceMat)
            {
                Color c = hovered && interactable ? Color.Lerp(baseColor, new Color(1f, .9f, .35f), .55f) : baseColor;
                faceMat.SetColor("_BaseColor", Color.Lerp(faceMat.GetColor("_BaseColor"), c, 1f - Mathf.Exp(-12f * Time.deltaTime)));
            }
        }
    }

    /// <summary>Flotte doucement.</summary>
    public class Bob : MonoBehaviour
    {
        void Update() => transform.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * .6f) * 3f, Mathf.Sin(Time.time * .9f) * 1.2f);
    }
}
