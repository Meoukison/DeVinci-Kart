# Nouveautés (menu, contre-la-montre, podium, crédits, VR)

## Lancer
Ouvrir `Assets/Scenes/Menu_Principal.unity` et **Play** (c'est la 1re scène du build).
- **Grand Prix ESILV 2026** → choisir le circuit (Coupe des Campus ou DeVinci City) : course contre les 9 pilotes IA.
- **Contre-La-Montre** → même choix de circuit : seul en piste, 3 champignons, chrono, fantôme du record.
- **Multijoueur Campus** : affiche « Bientôt ! ».
- **Habillage** (`MenuStyler`, ajouté au lancement, la scène n'est pas modifiée) : logo arc-en-ciel animé, vitrine 3D
  (kart qui tourne, les 9 pilotes défilent), carte du circuit avec son tracé vu du ciel et le record du
  contre-la-montre, bouton LANCER, bouton RETOUR, boutons animés avec sons, transitions, bandeau du bas, musique.
- Le circuit DeVinci City n'est plus proposé (retiré du menu et du build). Le dossier `Assets/CitySlicker` reste :
  c'est le modèle du quartier du rond-point de l'Ange utilisé par le circuit Campus → Campus.
- **Dans le casque** : le menu devient un grand panneau 3D, on vise avec le laser des manettes et on clique avec la
  gâchette (ou A). B revient à l'accueil.

## En course
- **Intro VR** : plans fixes reliés par des fondus au noir (la caméra ne bouge jamais toute seule), grand titre 3D,
  plan final sur la grille « PRÊTS ? », puis décompte 3-2-1-GO en gros chiffres devant le kart. A : passer.
- **Position façon Mario Kart** (1st, 2nd… 10th) : en bas à droite sur écran, sur le tableau de bord dans le casque.
- **Objets devant / derrière** : clavier **E** = devant (banane lancée en cloche, carapace devant), **Q** = derrière.
  VR : **X** + stick gauche vers le haut = devant, vers le bas = derrière (le lancer à la main marche toujours).
  Manette : RB/X + stick.
- **Manette Xbox/PS** reconnue sur écran : stick gauche, RT/LT, A dérapage, Y retour piste, Start pause.
- **IA** : beaucoup moins de coups (jamais dans les 10 premières secondes, laissent de la place), ne vous rentrent
  plus dedans par derrière, collées à la piste (plus de vol sur les bosses), carrosserie qui suit la pente.
- **Chocs selon la vitesse** (`KartBumper`) : frottement léger / choc moyen / gros choc. Une IA percutée fort,
  touchée par une carapace ou une banane fait un **tour complet** et ralentit fort, avec un cri.
- **Voix** des 9 pilotes (touchés, chocs, moqueries en doublant, lancers, joie à l'arrivée).

## Fin de Grand Prix
« ARRIVÉE ! » → **podium** (karts des 3 premiers, coupes or/argent/bronze, grande coupe qui tourne au-dessus
du joueur s'il est dans le top 3, confettis, feux d'artifice) → **cinématique de fin** : défilé des 10 karts sur le
circuit avec les crédits (Clémentine Lahera, Xuanqi Sun, Antoine Harrouet — ESILV, cours de VR) → menu.
A / Entrée : passer le podium · B / Échap : passer les crédits.

**Test rapide (éditeur)** : en course, **F9** téléporte juste avant l'arrivée → accélérer pour voir le podium.

## Fichiers
`Assets/DeVinciKart/Scripts/Jeu/` : `GameMode`, `MenuVR`, `RaceFinale` (podium + crédits), `TimeTrialManager`, `DKFx` (outils).
`Assets/DeVinciKart/Scripts/Rivaux/KartBodyFx.cs` : `KartGroundStick`, `KartSpinOut`, `KartVoice`.

## Correctifs VR (29/11)
- **Menu dans les deux yeux et plus grand** : dans le casque, le menu est rendu dans une texture puis affiché sur un
  grand écran incurvé (3,6 m de large à 2,4 m, ≈ 75° de champ). Réglages : composant `MenuVR`
  (`screenDistance`, `screenWidth`, `screenHeight`). Test sans casque dans l'éditeur : **F10** pendant le menu.
- **Textes visibles dans les deux yeux** : les textes 3D (TextMesh) et sprites passent automatiquement sur des shaders
  compatibles stéréo (`Assets/DeVinciKart/Resources/Shaders/DK_Texte3D` et `DK_Sprite3D`, composant `StereoFix`).
- **IA** : plus jamais de téléportation devant le joueur. Une IA très loin derrière est replacée derrière lui, et
  seulement hors de sa vue. Rattrapage plafonné à +12 % de la vitesse du joueur (+20 % si très loin).

## Retours du 29/11 (soir)
- **Menu VR** : écran incurvé beaucoup plus grand (5,3 m à 2,2 m, ≈ 138° autour de toi), recentré automatiquement
  face au regard au démarrage ; **clic d'un joystick** pour le recentrer. Le laser part maintenant du bout de la
  manette (pose de visée OpenXR « pointer ») : on vise et on valide avec la **gâchette arrière** (index).
- **Voix des pilotes supprimées**. Chocs : bruit de collision classique (`Audio/Sfx/ChocVoiture.ogg`, CC0),
  bien audible quand le joueur est concerné ; une IA qui part en toupie fait le bruit « Touche ».
- **Sons Mario Kart** : « Start Race » quand on appuie sur LANCER (le circuit se charge juste après),
  musique « Super Star » pendant l'étoile.

## Menu VR en vraie 3D (29/11, 19 h)
Dans le casque, le menu n'est plus une image : c'est une scène 3D (`Menu3D`).
- Tu es assis dans ton kart (orange DeVinci) au centre d'un stand en damier violet/rose, comme en course.
- Devant toi : les 9 pilotes garés en arc de cercle sur leurs socles (ils sautillent), un portique de départ
  « GRAND PRIX ESILV 2026 » avec le grand logo DEVINCI KART, des feux d'artifice.
- Écran titre : le logo est proche de toi, « APPUIE SUR LA GÂCHETTE » → il s'envole au-dessus du portique.
- Accueil : 3 grands panneaux 3D (GRAND PRIX rouge, CONTRE-LA-MONTRE bleu, MULTIJOUEUR vert). Ils grossissent,
  s'avancent et s'éclairent quand le laser les vise ; gâchette arrière pour valider.
- Circuit : **maquette 3D du vrai tracé** (relief exagéré, raccourcis, départ, arrivée, un petit kart qui roule)
  posée sur un socle devant toi ; panneau d'infos (mode, parcours, record), LANCER (vert), « RETOUR ».
- B : retour · clic d'un joystick : tout recentrer devant toi.
- Test sans casque : menu ouvert en Play, **F10**, puis la souris vise / clic gauche valide / clic droit retour.
- Pour revenir à l'ancien écran incurvé : décocher `Use 3D Menu` sur le composant `MenuVR`.
