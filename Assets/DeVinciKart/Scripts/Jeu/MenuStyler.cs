using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeVinciKart
{
    /// <summary>
    /// Habillage du menu principal façon Mario Kart, ajouté au lancement (la scène n'est pas modifiée) :
    ///  - logo « DEVINCI KART » arc-en-ciel qui ondule ;
    ///  - accueil : boutons à gauche, VITRINE 3D à droite (le kart tourne sur un socle, les 9 pilotes défilent) ;
    ///  - écran circuits : grande carte du circuit (tracé vu du ciel, description, record du contre-la-montre) ;
    ///  - boutons animés (survol, sélection, clic) avec sons, navigation clavier / manette / laser VR ;
    ///  - transitions glissées entre les écrans, bandeau du bas (commandes + équipe), musique de menu.
    /// </summary>
    public class MenuStyler : MonoBehaviour
    {
        const string CampusScene = "Piste_AncienCampus_NouveauCampus";

        EsilvMenuSimple menu;
        Canvas canvas;
        RectTransform root;
        TMP_FontAsset font;
        RectTransform logo, turntableView, circuitCard, footer;
        Button launchButton;
        TMP_Text pilotName, cardMode, cardRecord, footerHints;
        GameObject wasAccueil, wasCircuits;
        bool lastAccueil, lastCircuits;
        AudioSource music;
        bool built;
        /// <summary>Écran titre affiché (« Appuie sur A ») : les boutons du menu sont bloqués.</summary>
        public static bool TitleShowing { get; private set; }
        /// <summary>Habillage ajouté (logo, vitrine, carte du circuit, écran titre). Désactivé : on garde le menu d'origine.</summary>
        public static bool Habillage = false;
        static bool titleShownThisSession;
        RectTransform titleScreen;
        RawImage titleBg;
        TMP_Text pressText;
        float titleClosedAt = -1f;
        bool inputHeld = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { TitleShowing = false; titleShownThisSession = false; }

        // vitrine 3D
        Transform stage, kartPivot, pilotSlot;
        Renderer[] paintRenderers;
        Material paintMat;
        int pilotIndex = -1;
        float nextPilotAt, popAt;

        public static void Install(EsilvMenuSimple m)
        {
            if (FindAnyObjectByType<MenuStyler>()) return;
            var go = new GameObject("MenuStyler (habillage)");
            SceneManager.MoveGameObjectToScene(go, m.gameObject.scene);
            go.AddComponent<MenuStyler>().menu = m;
        }

        IEnumerator Start()
        {
            canvas = menu.GetComponentInParent<Canvas>();
            if (!canvas) yield break;
            root = (RectTransform)canvas.transform;
            font = TMP_Settings.defaultFontAsset;
            if (!font && menu.stepTitleText) font = menu.stepTitleText.font;

            // musique
            music = gameObject.AddComponent<AudioSource>();
            music.clip = DKFx.Clip("Audio/Musique/MenuTitre");
            if (!music.clip) music.clip = DKFx.Clip("Audio/Musique/Menu");
            music.loop = true; music.volume = 0f; music.spatialBlend = 0f;
            if (music.clip) { music.Play(); StartCoroutine(FadeMusic(.6f, 1.2f)); }

            // Menu d'origine (celui de l'équipe) : on ne garde que la musique, pas d'habillage ajouté.
            if (!Habillage) yield break;

            yield return null;                      // laisse les LayoutGroup placer les boutons
            Canvas.ForceUpdateCanvases();

            BuildLogo();
            ArrangeAccueil();
            BuildTurntable();
            BuildCircuitCard();
            BuildFooter();
            foreach (var b in canvas.GetComponentsInChildren<Button>(true))
                if (!b.GetComponent<MenuButtonFx>()) b.gameObject.AddComponent<MenuButtonFx>();
            if (menu.panelAccueil && !menu.panelAccueil.GetComponent<PanelSlide>()) menu.panelAccueil.AddComponent<PanelSlide>();
            if (menu.panelCircuits && !menu.panelCircuits.GetComponent<PanelSlide>()) menu.panelCircuits.AddComponent<PanelSlide>();
            BuildTitleScreen();
            built = true;
            lastAccueil = lastCircuits = false;
            turntableView.gameObject.SetActive(false);
            circuitCard.gameObject.SetActive(false);
            SelectFirst();
        }

        IEnumerator FadeMusic(float to, float seconds)
        {
            float from = music.volume;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) { music.volume = Mathf.Lerp(from, to, t / seconds); yield return null; }
            music.volume = to;
        }

        // ------------------------------------------------------------------ éléments UI

        RectTransform NewRect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        TMP_Text NewText(string name, Transform parent, Vector2 pos, Vector2 size, string text, float fontSize, Color color,
                         TextAlignmentOptions align = TextAlignmentOptions.Center, float outline = .2f)
        {
            var rt = NewRect(name, parent, pos, size);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) t.font = font;
            t.text = text; t.fontSize = fontSize; t.color = color; t.alignment = align;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            if (outline > 0)
            {
                t.outlineWidth = outline;
                t.outlineColor = new Color32(25, 18, 55, 255);
            }
            return t;
        }

        Image NewPanel(string name, Transform parent, Vector2 pos, Vector2 size, Color color, Color? border = null)
        {
            var rt = NewRect(name, parent, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (border.HasValue)
            {
                // bordure et ombre = deux rectangles derrière (Outline/Shadow recolorent tout un panneau translucide)
                var sh = NewRect(name + "_Ombre", parent, pos + new Vector2(12, -14), size + new Vector2(12, 12));
                var shi = sh.gameObject.AddComponent<Image>(); shi.color = new Color(0, 0, 0, .45f); shi.raycastTarget = false;
                var bd = NewRect(name + "_Bord", parent, pos, size + new Vector2(12, 12));
                var bdi = bd.gameObject.AddComponent<Image>(); bdi.color = border.Value; bdi.raycastTarget = false;
                sh.SetAsFirstSibling(); bd.SetSiblingIndex(1); rt.SetSiblingIndex(2);
            }
            return img;
        }

        Vector2 CanvasPos(RectTransform rt)
        {
            Vector3 w = rt.TransformPoint(rt.rect.center);
            return root.InverseTransformPoint(w);
        }

        void BuildLogo()
        {
            logo = NewRect("Logo_DeVinciKart", root, new Vector2(0, 318), new Vector2(1400, 170));
            var shadow = NewText("Ombre", logo, new Vector2(8, -10), new Vector2(1400, 170), "DEVINCI KART", 138, new Color(0, 0, 0, .45f), TextAlignmentOptions.Center, 0);
            shadow.fontStyle = FontStyles.Bold | FontStyles.Italic;
            shadow.gameObject.AddComponent<LogoWave>().colorize = false;
            var t = NewText("Titre", logo, Vector2.zero, new Vector2(1400, 170), "DEVINCI KART", 138, Color.white, TextAlignmentOptions.Center, .32f);
            t.fontStyle = FontStyles.Bold | FontStyles.Italic;
            t.gameObject.AddComponent<LogoWave>();
            var sub = NewText("Sous-titre", logo, new Vector2(0, -92), new Vector2(1200, 50), "GRAND PRIX ESILV 2026  ·  RÉALITÉ VIRTUELLE", 32, new Color(1f, .92f, .5f), TextAlignmentOptions.Center, .25f);
            sub.characterSpacing = 6;
        }

        /// <summary>Accueil : on décale la colonne de boutons vers la gauche pour laisser la place à la vitrine 3D.</summary>
        void ArrangeAccueil()
        {
            if (!menu.panelAccueil) return;
            var buttons = menu.panelAccueil.GetComponentsInChildren<Button>(true);
            if (buttons.Length == 0) return;
            float x = 0; foreach (var b in buttons) x += CanvasPos((RectTransform)b.transform).x;
            x /= buttons.Length;
            var prt = (RectTransform)menu.panelAccueil.transform;
            prt.anchoredPosition += new Vector2(-400f - x, -30f);

        }

        // ------------------------------------------------------------------ vitrine 3D (kart + pilotes)

        void BuildTurntable()
        {
            // la vitrine est rendue loin sous le monde, dans une texture affichée par l'interface
            stage = new GameObject("Vitrine_3D").transform;
            stage.position = new Vector3(0, -2000, 0);
            var camGo = new GameObject("Camera_Vitrine");
            camGo.transform.SetParent(stage, false);
            camGo.transform.localPosition = new Vector3(0, 1.95f, -5.4f);
            camGo.transform.localRotation = Quaternion.Euler(14f, 0, 0);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.fieldOfView = 32f; cam.nearClipPlane = .1f; cam.farClipPlane = 30f;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            var rtex = new RenderTexture(900, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Vitrine" };
            cam.targetTexture = rtex;
            var data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = true;

            // lumières de studio
            var key = new GameObject("Lumiere_Cle").AddComponent<Light>();
            key.transform.SetParent(stage, false);
            key.transform.localPosition = new Vector3(-2.2f, 3.2f, -2.5f);
            key.type = LightType.Point; key.range = 12f; key.intensity = 6f; key.color = new Color(1f, .95f, .85f);
            var rim = new GameObject("Lumiere_Contre").AddComponent<Light>();
            rim.transform.SetParent(stage, false);
            rim.transform.localPosition = new Vector3(2.4f, 2.4f, 2.2f);
            rim.type = LightType.Point; rim.range = 10f; rim.intensity = 5f; rim.color = new Color(1f, .45f, .85f);

            // socle
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(stage, false);
            disc.transform.localPosition = new Vector3(0, -.06f, 0);
            disc.transform.localScale = new Vector3(2.9f, .06f, 2.9f);
            disc.GetComponent<Renderer>().sharedMaterial = DKFx.LitMat(new Color(.95f, .72f, .18f), .85f, .75f);
            var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(top.GetComponent<Collider>());
            top.transform.SetParent(stage, false);
            top.transform.localPosition = new Vector3(0, -.0f, 0);
            top.transform.localScale = new Vector3(2.6f, .02f, 2.6f);
            top.GetComponent<Renderer>().sharedMaterial = DKFx.LitMat(new Color(.35f, .08f, .45f), .2f, .6f);

            kartPivot = new GameObject("Kart_Tournant").transform;
            kartPivot.SetParent(stage, false);
            var kartPrefab = Resources.Load<GameObject>("Menu/KartMenu");
            if (kartPrefab)
            {
                var kart = Instantiate(kartPrefab, kartPivot, false);
                kart.name = "Kart";
                foreach (var c in kart.GetComponentsInChildren<Collider>()) Destroy(c);
                // couleurs du kart (comme le kart joueur), la carrosserie prend la couleur du pilote
                paintMat = DKFx.LitMat(Color.red, .35f, .65f);
                var dark = DKFx.LitMat(new Color(.05f, .055f, .065f), 0f, .2f);
                var metal = DKFx.LitMat(new Color(.42f, .48f, .53f), .75f, .45f);
                var painted = new List<Renderer>();
                foreach (var r in kart.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string n = mats[i] ? mats[i].name : "";
                        if (n.Contains("Blue")) { mats[i] = paintMat; painted.Add(r); }
                        else if (n.Contains("80") || n.Contains("60")) mats[i] = metal;
                        else mats[i] = dark;
                    }
                    r.sharedMaterials = mats;
                }
                paintRenderers = painted.ToArray();
                pilotSlot = kart.transform;   // les pilotes sont modélisés dans le repère de ce kart
                // taille et centre : le kart fait ~2 m de long sur le socle (les pilotes suivent, ils sont enfants du kart)
                var rs = kart.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    float len = Mathf.Max(b.size.x, b.size.z);
                    if (len > .01f) kart.transform.localScale *= 2.1f / len;
                    b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    kart.transform.position += new Vector3(kartPivot.position.x - b.center.x, kartPivot.position.y - b.min.y, kartPivot.position.z - b.center.z);
                }
            }
            else pilotSlot = kartPivot;

            // affichage dans le menu
            turntableView = NewRect("Vitrine", root, new Vector2(470, -95), new Vector2(560, 560));
            var raw = turntableView.gameObject.AddComponent<RawImage>();
            raw.texture = rtex; raw.raycastTarget = false;
            var glow = NewPanel("Halo", turntableView, new Vector2(0, -175), new Vector2(520, 60), new Color(1f, .85f, .3f, .0f));
            glow.transform.SetAsFirstSibling();
            pilotName = NewText("Nom_Pilote", turntableView, new Vector2(0, -250), new Vector2(620, 80), "", 58, Color.white, TextAlignmentOptions.Center, .3f);
            pilotName.fontStyle = FontStyles.Bold | FontStyles.Italic;
            var hint = NewText("Vitrine_Titre", turntableView, new Vector2(0, 255), new Vector2(620, 50), "LES PILOTES", 30, new Color(1f, .92f, .5f), TextAlignmentOptions.Center, .25f);
            hint.characterSpacing = 8;
            NextPilot();
        }

        void NextPilot()
        {
            if (!pilotSlot) return;
            var all = RivalRoster.All;
            pilotIndex = (pilotIndex + 1) % all.Length;
            var p = all[pilotIndex];
            for (int i = pilotSlot.childCount - 1; i >= 0; i--)
            {
                var c = pilotSlot.GetChild(i);
                if (c.name.StartsWith("Pilote_")) Destroy(c.gameObject);
            }
            var model = RivalRoster.Model(p.id);
            if (model)
            {
                var d = Instantiate(model, pilotSlot, false);
                d.name = "Pilote_" + p.id;
                d.transform.localPosition = Vector3.zero; d.transform.localRotation = Quaternion.identity; d.transform.localScale = Vector3.one;
                foreach (var c in d.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            if (paintMat) { paintMat.SetColor("_BaseColor", p.paint); paintMat.color = p.paint; }
            if (pilotName)
            {
                pilotName.text = p.display.ToUpperInvariant();
                pilotName.color = Color.Lerp(p.paint, Color.white, .25f);
            }
            popAt = Time.unscaledTime;
            nextPilotAt = Time.unscaledTime + 3.2f;
        }

        // ------------------------------------------------------------------ carte du circuit

        void BuildCircuitCard()
        {
            circuitCard = NewRect("Carte_Circuit", root, new Vector2(0, -105), new Vector2(1240, 620));
            NewPanel("Fond", circuitCard, Vector2.zero, new Vector2(1240, 620), new Color(.16f, .07f, .3f, 1f), new Color(1f, .82f, .25f, 1f));
            NewPanel("Bandeau", circuitCard, new Vector2(0, 265), new Vector2(1240, 90), new Color(.9f, 0f, .49f, 1f));
            var title = NewText("Titre", circuitCard, new Vector2(0, 267), new Vector2(1100, 86), "COUPE DES CAMPUS", 64, Color.white, TextAlignmentOptions.Center, .3f);
            title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            var trace = Resources.Load<Texture2D>("Menu/Trace_Campus");
            if (trace)
            {
                var tr = NewRect("Trace", circuitCard, new Vector2(0, 92), new Vector2(880, 240));
                var raw = tr.gameObject.AddComponent<RawImage>();
                raw.texture = trace; raw.raycastTarget = false;
                var fit = tr.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
                fit.aspectRatio = trace.width / (float)trace.height;
                tr.gameObject.AddComponent<TraceBob>();
            }
            NewText("Legende", circuitCard, new Vector2(0, -58), new Vector2(1100, 40),
                "<color=#ffffff>damier</color> : départ   ·   <color=#ffc828>rond doré</color> : arrivée   ·   <color=#c8c8e0>gris</color> : raccourcis", 24, new Color(.85f, .85f, .95f), TextAlignmentOptions.Center, .15f);
            NewText("Description", circuitCard, new Vector2(0, -118), new Vector2(1160, 80),
                "Sprint Campus → Campus : départ au Pôle Léonard de Vinci, passage par le Pouce, la statue de l'Ange et sous la Grande Arche, puis le pont jusqu'au Campus du Parc.",
                27, Color.white, TextAlignmentOptions.Center, .15f);
            cardMode = NewText("Mode", circuitCard, new Vector2(-400, -232), new Vector2(400, 120), "", 30, new Color(1f, .92f, .5f), TextAlignmentOptions.Center, .2f);
            cardRecord = NewText("Record", circuitCard, new Vector2(0, -232), new Vector2(360, 120), "", 30, new Color(.7f, .9f, 1f), TextAlignmentOptions.Center, .2f);

            // bouton retour (souris) dans le bandeau de la carte
            var back = NewRect("Btn_Retour", circuitCard, new Vector2(-515, 265), new Vector2(170, 64));
            var bimg = back.gameObject.AddComponent<Image>(); bimg.color = new Color(1f, 1f, 1f, .95f);
            var bbtn = back.gameObject.AddComponent<Button>(); bbtn.targetGraphic = bimg;
            bbtn.onClick.AddListener(menu.AfficherAccueil);
            var bt = NewText("Texte", back, Vector2.zero, new Vector2(170, 64), "«  RETOUR", 28, new Color(.2f, .1f, .35f), TextAlignmentOptions.Center, 0f);
            bt.fontStyle = FontStyles.Bold | FontStyles.Italic;

            // le bouton « Coupe des Campus » de la scène devient le gros bouton LANCER de la carte
            if (menu.panelCircuits)
                foreach (var b in menu.panelCircuits.GetComponentsInChildren<Button>(true))
                {
                    var tmp = b.GetComponentInChildren<TMP_Text>(true);
                    if (!tmp || !tmp.text.ToLowerInvariant().Contains("campus")) continue;
                    var brt = (RectTransform)b.transform;
                    brt.SetParent(circuitCard, false);
                    brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(.5f, .5f);
                    brt.anchoredPosition = new Vector2(405, -232);
                    brt.sizeDelta = new Vector2(360, 130);
                    brt.localRotation = Quaternion.identity;
                    tmp.text = "LANCER  »";
                    tmp.fontSize = Mathf.Max(tmp.fontSize, 44);
                    launchButton = b;
                    break;
                }
        }

        void RefreshCard()
        {
            if (!cardMode) return;
            bool tt = GameMode.IsTimeTrial;
            cardMode.text = tt ? "CONTRE-LA-MONTRE\n<size=75%><color=#ffffff>seul en piste · 3 champignons · fantôme</color></size>"
                               : "GRAND PRIX\n<size=75%><color=#ffffff>10 pilotes · podium · coupe</color></size>";
            float best = TimeTrialManager.ReadBest(CampusScene);
            cardRecord.text = best > 0 ? $"RECORD\n<size=110%><color=#ffffff>{LapRaceManager.Format(best)}</color></size>"
                                       : "RECORD\n<size=75%><color=#ffffff>aucun temps : à toi de jouer !</color></size>";
        }

        // ------------------------------------------------------------------ bandeau du bas

        void BuildFooter()
        {
            footer = NewRect("Bandeau_Bas", root, new Vector2(0, -510), new Vector2(1920, 60));
            NewPanel("Fond", footer, Vector2.zero, new Vector2(1920, 60), new Color(.06f, .03f, .12f, .85f));
            NewText("Equipe", footer, new Vector2(-470, 0), new Vector2(940, 56),
                "Clémentine Lahera · Xuanqi Sun · Antoine Harrouet  —  ESILV", 24, new Color(1f, .92f, .6f), TextAlignmentOptions.MidlineLeft, .15f)
                .margin = new Vector4(30, 0, 0, 0);
            footerHints = NewText("Commandes", footer, new Vector2(470, 0), new Vector2(940, 56), "", 24, Color.white, TextAlignmentOptions.MidlineRight, .15f);
            footerHints.margin = new Vector4(0, 0, 30, 0);
        }

        // ------------------------------------------------------------------ écran titre

        /// <summary>Écran titre au lancement du jeu (une seule fois) : gros logo, musique, « Appuie sur A ».</summary>
        void BuildTitleScreen()
        {
            if (titleShownThisSession) return;
            titleShownThisSession = true;
            TitleShowing = true;
            titleScreen = NewRect("Ecran_Titre", root, Vector2.zero, new Vector2(1920, 1080));
            titleScreen.anchorMin = Vector2.zero; titleScreen.anchorMax = Vector2.one; titleScreen.sizeDelta = Vector2.zero;
            titleBg = titleScreen.gameObject.AddComponent<RawImage>();
            if (menu.scrollingBackground) { titleBg.texture = menu.scrollingBackground.texture; titleBg.uvRect = menu.scrollingBackground.uvRect; }
            titleBg.color = new Color(.55f, .45f, .65f, 1f);
            titleBg.raycastTarget = true;   // bloque la souris sur le menu derrière
            var tint = NewPanel("Voile", titleScreen, Vector2.zero, new Vector2(1920, 1080), new Color(.08f, .02f, .16f, .55f));
            var big = NewRect("Logo", titleScreen, new Vector2(0, 120), new Vector2(1800, 280));
            var sh = NewText("Ombre", big, new Vector2(12, -16), new Vector2(1800, 280), "DEVINCI KART", 230, new Color(0, 0, 0, .45f), TextAlignmentOptions.Center, 0);
            sh.fontStyle = FontStyles.Bold | FontStyles.Italic;
            sh.gameObject.AddComponent<LogoWave>().colorize = false;
            var lt = NewText("Titre", big, Vector2.zero, new Vector2(1800, 280), "DEVINCI KART", 230, Color.white, TextAlignmentOptions.Center, .3f);
            lt.fontStyle = FontStyles.Bold | FontStyles.Italic;
            var w = lt.gameObject.AddComponent<LogoWave>(); w.amplitude = 14f;
            var sub = NewText("Sous-titre", titleScreen, new Vector2(0, -40), new Vector2(1600, 70), "GRAND PRIX ESILV 2026", 58, new Color(1f, .9f, .4f), TextAlignmentOptions.Center, .3f);
            sub.characterSpacing = 12;
            pressText = NewText("Appuie", titleScreen, new Vector2(0, -250), new Vector2(1600, 90), "", 54, Color.white, TextAlignmentOptions.Center, .3f);
            pressText.fontStyle = FontStyles.Bold | FontStyles.Italic;
            NewText("Equipe", titleScreen, new Vector2(0, -470), new Vector2(1800, 50),
                "Clémentine Lahera · Xuanqi Sun · Antoine Harrouet   —   ESILV · Cours de Réalité Virtuelle", 28, new Color(1f, .92f, .7f), TextAlignmentOptions.Center, .2f);
            PopIn.Add(big, .2f, false);
        }

        static bool AnyStartPressed()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var gp = UnityEngine.InputSystem.Gamepad.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (kb != null && (kb.enterKey.isPressed || kb.spaceKey.isPressed || kb.numpadEnterKey.isPressed)) return true;
            if (gp != null && (gp.buttonSouth.isPressed || gp.startButton.isPressed)) return true;
            if (mouse != null && mouse.leftButton.isPressed) return true;
            foreach (var node in new[] { UnityEngine.XR.XRNode.LeftHand, UnityEngine.XR.XRNode.RightHand })
            {
                var d = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
                if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool a) && a) return true;
                if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float t) && t > .6f) return true;
            }
            return false;
        }

        void UpdateTitle()
        {
            if (!titleScreen) return;
            if (TitleShowing)
            {
                if (menu.scrollingBackground) titleBg.uvRect = menu.scrollingBackground.uvRect;
                float blink = .55f + .45f * Mathf.Sin(Time.unscaledTime * 4f);
                pressText.text = DKFx.VR ? "APPUIE SUR LA GÂCHETTE OU A" : "APPUIE SUR ENTRÉE OU A POUR COMMENCER";
                pressText.alpha = blink;
                pressText.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4f) * .03f);
                bool pressed = AnyStartPressed();
                if (pressed && !inputHeld)
                {
                    TitleShowing = false;
                    titleClosedAt = Time.unscaledTime;
                    DKFx.Play2D(DKFx.Clip("Audio/Sfx/ObjetPret"), .8f, 1.1f);
                    var g = titleScreen.gameObject.AddComponent<CanvasGroup>();
                    g.blocksRaycasts = false;
                }
                inputHeld = pressed;
                return;
            }
            // fondu + zoom de sortie
            float u = Mathf.Clamp01((Time.unscaledTime - titleClosedAt) / .45f);
            var cg = titleScreen.GetComponent<CanvasGroup>();
            if (cg) cg.alpha = 1f - u;
            titleScreen.localScale = Vector3.one * (1f + u * .15f);
            if (u >= 1f) { Destroy(titleScreen.gameObject); titleScreen = null; SelectFirst(); }
        }

        // ------------------------------------------------------------------

        void SelectFirst()
        {
            var es = EventSystem.current;
            if (!es) return;
            if (menu.panelCircuits && menu.panelCircuits.activeInHierarchy && launchButton) { es.SetSelectedGameObject(launchButton.gameObject); return; }
            GameObject panel = menu.panelAccueil;
            if (!panel) return;
            var b = panel.GetComponentInChildren<Button>();
            if (b) es.SetSelectedGameObject(b.gameObject);
        }

        void Update()
        {
            if (!built) return;
            UpdateTitle();
            bool acc = menu.panelAccueil && menu.panelAccueil.activeInHierarchy;
            bool cir = menu.panelCircuits && menu.panelCircuits.activeInHierarchy;
            if (acc != lastAccueil || cir != lastCircuits || turntableView.gameObject.activeSelf != acc)
            {
                lastAccueil = acc; lastCircuits = cir;
                if (turntableView) turntableView.gameObject.SetActive(acc);
                if (circuitCard) { circuitCard.gameObject.SetActive(cir); if (cir) { RefreshCard(); circuitCard.localScale = Vector3.one * .9f; } }
                SelectFirst();
            }
            if (circuitCard && circuitCard.gameObject.activeSelf)
                circuitCard.localScale = Vector3.Lerp(circuitCard.localScale, Vector3.one, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));

            if (footerHints)
                footerHints.text = DKFx.VR ? "Viser : laser   ·   Gâchette / A : valider   ·   B : retour"
                                           : "Souris ou ↑ ↓  ·  Entrée : valider  ·  Échap : retour";

            // vitrine : rotation + changement de pilote
            if (kartPivot)
            {
                kartPivot.Rotate(0, 38f * Time.unscaledDeltaTime, 0, Space.World);
                float age = Time.unscaledTime - popAt;
                float s = age < .18f ? Mathf.Lerp(.75f, 1.08f, age / .18f) : age < .4f ? Mathf.Lerp(1.08f, 1f, (age - .18f) / .22f) : 1f;
                kartPivot.localScale = Vector3.one * s;
                kartPivot.localPosition = Vector3.up * (age < .4f ? Mathf.Sin(age / .4f * Mathf.PI) * .25f : 0f);
                if (Time.unscaledTime > nextPilotAt) NextPilot();
            }
            if (logo) logo.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 1.6f) * .012f);
        }

        void OnDestroy()
        {
            if (stage) Destroy(stage.gameObject);
        }
    }

    /// <summary>Logo dont chaque lettre ondule et prend une couleur de l'arc-en-ciel.</summary>
    public class LogoWave : MonoBehaviour
    {
        public bool colorize = true;
        public float amplitude = 9f, speed = 4f;
        TMP_Text text;
        static readonly Color32[] Colors =
        {
            new Color32(255, 70, 60, 255), new Color32(255, 160, 30, 255), new Color32(255, 225, 40, 255),
            new Color32(90, 230, 80, 255), new Color32(70, 180, 255, 255), new Color32(170, 110, 255, 255), new Color32(255, 110, 200, 255)
        };

        void Awake() => text = GetComponent<TMP_Text>();

        void LateUpdate()
        {
            if (!text) return;
            text.ForceMeshUpdate();
            var info = text.textInfo;
            int k = 0;
            for (int i = 0; i < info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;
                int mi = ch.materialReferenceIndex, vi = ch.vertexIndex;
                var verts = info.meshInfo[mi].vertices;
                var cols = info.meshInfo[mi].colors32;
                float y = Mathf.Sin(Time.unscaledTime * speed + i * .55f) * amplitude;
                for (int v = 0; v < 4; v++)
                {
                    verts[vi + v].y += y;
                    if (colorize)
                    {
                        var c = Colors[k % Colors.Length];
                        cols[vi + v] = v == 1 || v == 2 ? c : Color32.Lerp(c, new Color32(255, 255, 255, 255), .35f);
                    }
                }
                k++;
            }
            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                info.meshInfo[m].mesh.vertices = info.meshInfo[m].vertices;
                info.meshInfo[m].mesh.colors32 = info.meshInfo[m].colors32;
                text.UpdateGeometry(info.meshInfo[m].mesh, m);
            }
        }
    }

    /// <summary>Bouton du menu : grossit et penche au survol / à la sélection, petit « clic » qui rebondit, sons.</summary>
    public class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerClickHandler, ISubmitHandler
    {
        Vector3 baseScale;
        bool hover, selected;
        float clickAt = -10f;
        Graphic graphic;
        Color baseColor;
        static AudioClip hoverClip, clickClip;

        void Awake()
        {
            baseScale = transform.localScale;
            graphic = GetComponent<Graphic>();
            if (graphic) baseColor = graphic.color;
            if (!hoverClip) hoverClip = DKFx.Clip("Audio/Sfx/Plot");
            if (!clickClip) clickClip = DKFx.Clip("Audio/Sfx/ObjetPret");
        }

        void OnDisable() { hover = selected = false; transform.localScale = baseScale; transform.localRotation = Quaternion.identity; if (graphic) graphic.color = baseColor; }

        public void OnPointerEnter(PointerEventData e) { if (!hover && !selected) DKFx.Play2D(hoverClip, .2f, 1.7f); hover = true; }
        public void OnPointerExit(PointerEventData e) => hover = false;
        public void OnSelect(BaseEventData e) { if (!hover && !selected) DKFx.Play2D(hoverClip, .2f, 1.7f); selected = true; }
        public void OnDeselect(BaseEventData e) => selected = false;
        public void OnPointerClick(PointerEventData e) => Clicked();
        public void OnSubmit(BaseEventData e) => Clicked();
        void Clicked() { clickAt = Time.unscaledTime; if (!DKFx.VR) DKFx.Play2D(clickClip, .6f, 1.2f); }

        void Update()
        {
            bool on = hover || selected;
            float t = Time.unscaledTime;
            float target = on ? 1.1f + Mathf.Sin(t * 7f) * .015f : 1f;
            float click = t - clickAt < .2f ? 1f - Mathf.Sin((t - clickAt) / .2f * Mathf.PI) * .12f : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale * target * click, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(0, 0, on ? Mathf.Sin(t * 5f) * 1.2f : 0f), 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            if (graphic) graphic.color = Color.Lerp(graphic.color, on ? new Color(1f, .93f, .45f) : baseColor, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }
    }

    /// <summary>Écran qui arrive en glissant (et en fondu) quand il s'affiche.</summary>
    public class PanelSlide : MonoBehaviour
    {
        CanvasGroup group;
        RectTransform rt;
        Vector2 home;
        float t0;
        bool init;

        void Awake() { rt = (RectTransform)transform; group = GetComponent<CanvasGroup>(); if (!group) group = gameObject.AddComponent<CanvasGroup>(); }
        void OnEnable() { if (!init) { home = rt.anchoredPosition; init = true; } t0 = Time.unscaledTime; Apply(0f); }
        void Update() => Apply(Mathf.Clamp01((Time.unscaledTime - t0) / .32f));
        void Apply(float u)
        {
            float e = 1f - Mathf.Pow(1f - u, 3f);
            rt.anchoredPosition = home + new Vector2((1f - e) * 140f, 0);
            group.alpha = e;
        }
    }

    /// <summary>Le tracé du circuit flotte doucement.</summary>
    public class TraceBob : MonoBehaviour
    {
        Vector2 home; RectTransform rt;
        void Start() { rt = (RectTransform)transform; home = rt.anchoredPosition; }
        void Update() { rt.anchoredPosition = home + Vector2.up * Mathf.Sin(Time.unscaledTime * 1.4f) * 6f; rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * .9f) * .8f); }
    }
}
