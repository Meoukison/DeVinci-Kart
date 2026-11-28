# Tester DeVinci Kart en VR avec un Meta Quest

Le test se fait directement depuis Unity avec **Play**, avec le Quest relié au PC
(Quest Link par câble USB‑C, ou Air Link en Wi‑Fi). Pas besoin de faire un build.

## 1. Préparer le PC et le casque (une seule fois)

1. Installer l'application **Meta Horizon Link** (ex‑« Oculus ») sur le PC et s'y connecter.
2. Dans l'application : **Paramètres → Général → Runtime OpenXR → « Définir Meta Horizon Link comme runtime actif »**.
   Sans cette étape, Unity ne voit pas le casque.
3. Brancher le Quest (câble USB 3 ou Air Link), puis dans le casque accepter **Quest Link**.
   Tu dois voir l'environnement Link (bureau gris/blanc) dans le casque.

## 2. Ouvrir le projet dans Unity

1. Ouvrir le projet : Unity télécharge les paquets **OpenXR** et **XR Plug-in Management**
   (ajoutés dans `Packages/manifest.json`). Ça peut prendre une minute.
2. La configuration du Quest se fait toute seule au premier chargement.
   Pour la refaire : menu **DeVinci Kart → VR → Configurer le Meta Quest**.
   Elle active OpenXR pour PC et Android, les profils de manettes **Oculus Touch** et
   **Meta Quest Touch Plus**, et le support Meta Quest pour le build Android.
3. Si Unity propose de redémarrer l'éditeur ou d'activer le nouveau système d'entrée, accepter.
4. Vérification possible : **Edit → Project Settings → XR Plug-in Management**, onglet PC :
   **OpenXR** doit être coché. Dans **OpenXR**, s'il y a des avertissements jaunes, cliquer **Fix All**.

## 3. Lancer

1. Ouvrir directement un circuit : `Assets/Scenes/Piste_AncienCampus_NouveauCampus.unity` (Campus → Campus)
   (le menu de choix de circuit est une interface écran, il n'est pas visible dans le casque).
2. Casque sur la tête, assis comme dans un kart, cliquer **Play**.
3. La cinématique d'intro est sautée en VR (une caméra qui vole donne mal au cœur) :
   on arrive directement dans le kart pour le décompte de Lakitu.
4. Si la vue est décalée (pas au bon siège), mettre en pause avec **B**, appuyer sur **X**
   jusqu'à « RIGHT PRIMARY: RECENTER », puis appuyer sur **A**. **B** pour reprendre.

## 4. Commandes

| Action | Manette |
|---|---|
| Accélérer | **Gâchette droite** (index), progressive |
| Freiner / reculer | **Gâchette gauche** : freine, puis recule dès que le kart est arrêté |
| Tenir le volant | **Bouton de prise** (sur le côté, majeur) avec la main sur le volant, une ou deux mains |
| Tourner | Tourner le volant avec les mains, comme un vrai |
| Attraper l'objet | **Main gauche** : bouton de prise, main hors du volant (l'objet attend dans son support à gauche du volant) |
| Lancer / poser carapace ou banane | Faire le geste et **lâcher le bouton de prise** gauche |
| Utiliser champignon ou étoile | En le tenant dans la main gauche, appuyer sur la **gâchette gauche** (index) |
| Objet de test | **X** sans objet en réserve : donne un objet au hasard (mode test) |
| Utiliser l'objet sans le lancer à la main | **X** quand un objet est en réserve (stick gauche vers le bas + X : vers l'arrière) |
| Dérapage / saut chargé | **A** |
| Revenir sur la piste | Maintenir **Y** une seconde |
| Pause / réglages | **B** |
| Klaxon | Clic du stick droit |

Lancer à la main :

- **Carapace verte** et **fleur de glace** : elles partent dans la direction du geste
  (devant, sur le côté ou derrière).
- **Banane** : elle tombe à l'endroit où on la jette. Si on la lâche sans geste, elle est posée derrière le kart.
- **Champignon**, **champignon doré** et **étoile** : on ne les lance pas. On les tient dans la main gauche et on appuie
  sur la gâchette gauche pour les activer (elle ne freine pas pendant ce temps). Le champignon doré reste en main
  tant qu'il lui reste des turbos : une pression par turbo. Si on lâche le bouton de prise, l'objet retourne dans son support.
- Les objets physiques à portée de main (avec un Rigidbody non cinématique, moins de 25 kg)
  peuvent aussi être attrapés et lancés.

On peut lâcher le volant d'une main pour attraper un objet et continuer à tourner avec l'autre.
Si on lâche les deux mains, le volant revient doucement au centre. La gâchette droite accélère même
sans les mains sur le volant.

## 5. Réglages

Sur le kart joueur en Play (composant **Kart VR Hands**, ajouté automatiquement) :

- `Wheel Grab Margin` / `Wheel Depth Tolerance` : à quelle distance du volant la main l'attrape.
- `Left Hand Item Radius` : distance pour attraper l'objet dans son support (main gauche).
- `Vr Item Holder Position` : position du support d'objet (à gauche du volant).
- `Item Trigger Threshold` : pression de gâchette gauche pour activer un champignon / une étoile.
- `Throw Multiplier` : force des lancers.
- `Test Item On X` : **à décocher pour une vraie course**.

Dans le menu pause VR (**B** puis **X** pour changer de ligne, gâchettes pour régler) :
assistance, plage de braquage du volant, hauteur du siège, distance du volant, vignette de confort.
Sur **KartMotor**, `Vr Reverse Delay` règle le délai avant la marche arrière (0,12 s).

## 6. Si ça ne marche pas

- **Rien dans le casque, le jeu tourne sur l'écran** : le runtime OpenXR actif n'est pas Meta Horizon Link
  (étape 1.2), ou Quest Link n'est pas lancé dans le casque avant Play.
- **Image noire ou figée** : quitter Play, relancer Quest Link, relancer Play.
- **Mains invisibles** : les manettes doivent être allumées et suivies. Le suivi des mains nues (sans manettes)
  n'est pas utilisé, il faut les manettes pour les gâchettes.
- **Erreur de compilation au premier lancement** : attendre la fin de l'import des paquets, puis
  **Assets → Reimport All** si besoin.

## Build autonome sur le Quest (plus tard)

File → Build Profiles → **Android** → Switch Platform, puis **Build And Run** avec le casque branché
en mode développeur. OpenXR et Meta Quest sont déjà configurés pour Android par le menu ci‑dessus.
Corriger les éventuels avertissements dans Project Settings → XR Plug-in Management → OpenXR (Fix All).
