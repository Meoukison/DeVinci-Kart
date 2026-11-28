# Pilotes IA (9 rivaux)

Mario, Luigi, Peach, Daisy, Harmonie (Rosalina), Bébé Peach, Yoshi, Wario et Waluigi courent contre le joueur
sur tous les circuits (scènes avec une `TrackRoute` et le kart joueur). Rien à placer dans les scènes :
`RivalRaceDirector` s'installe tout seul au chargement.

## Ce qui se passe en course
- **Départ** : le joueur part **dernier** (10e). Les IA prennent les places de la grille devant lui
  (quinconce, 2,4 m entre deux places) et attendent le GO de Lakitu.
- **Toujours au contact** : chaque IA vise un écart avec le joueur le long de la piste (positif = devant).
  Mario, Luigi, Peach, Daisy et Harmonie visent devant, Bébé Peach, Yoshi, Wario et Waluigi derrière.
  Ces écarts oscillent (±14 m, périodes de 24 à 42 s) : les IA doublent le joueur et se font doubler en boucle,
  **quel que soit son niveau** (elles accélèrent jusqu'à 1,4× sa vitesse max pour revenir, ralentissent pour l'attendre).
  Une IA perdue à plus de 260 m est replacée hors de vue près du joueur.
- **Chocs** : près du joueur, les IA viennent le tamponner ou lui couper la route (Wario et Waluigi sont les plus
  agressifs, Harmonie la plus sage). `KartBumper` rend les chocs francs : poussée latérale, léger écart de cap,
  secousse de la carrosserie, son `Choc.wav`. En VR, le kart du joueur n'est jamais tourné et la poussée est adoucie.
- **Dépassements** : une IA bloquée derrière un kart plus lent déboîte à gauche ou à droite.
- **Objets** : carapace verte si le joueur est juste devant, banane si le joueur est juste derrière, champignon pour
  revenir. Les IA ne prennent pas les boîtes à objets (elles restent pour le joueur).
- **Classement** : grosse position en haut de l'écran, et dans le cockpit (lisible dans le casque).
  Pastilles de couleur des IA sur la mini-carte. « Tu termines Xe sur 10 » à l'arrivée.

## Réglages
- Menu **DeVinci Kart → Rivaux IA → Activer les 9 pilotes IA** : coche / décoche (pris en compte au prochain Play).
- Écarts visés et agressivité de chaque pilote : `Assets/DeVinciKart/Scripts/Rivaux/RivalRoster.cs`.
- Amplitude des dépassements (`gapSwing`), espacement de la grille : composant `RivalRaceDirector`
  sur l'objet `Rivaux_IA` créé en Play.

## Modèles des pilotes
Les `.glb` de `Assets/Resources/Pilotes/` sont déjà **assis dans le kart** (jambes / robe vers l'avant,
mains vers le volant), à l'échelle et placés dans le repère du kart Keith : le kart IA est une copie de la
carrosserie extérieure du kart joueur, repeinte à la couleur du pilote, et le pilote est posé dessous sans réglage.

Ils ont été fabriqués avec Blender à partir des fichiers d'origine rangés dans `Modeles_Pilotes/`.
Pour les refaire (après avoir retouché un réglage de pose dans `Backup_Modeles/pilotes.py`, table `P`) :
**DeVinci Kart → Rivaux IA → Reconvertir les pilotes avec Blender** (Blender installé dans
`C:\Program Files\Blender Foundation`).

## Fichiers
- `Assets/DeVinciKart/Scripts/Rivaux/` : `RivalRaceDirector` (grille, départ, classement, affichage),
  `RivalDriver` (pilotage IA), `RivalKartBuilder` (construction des karts IA), `KartBumper` (chocs),
  `RaceRoute` (abscisse le long de la piste), `RivalRoster` (les 9 pilotes).
- Modifiés : `KartInput.Haptic` (les karts IA ne font plus vibrer les manettes du joueur),
  `TrackMinimap` (repère le kart du joueur, affiche les IA).
