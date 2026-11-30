using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;
using DeVinciKart;

public class EsilvMenuSimple : MonoBehaviour
{
    [Header("Les 2 Écrans du Menu")]
    public GameObject panelAccueil;      // Ton Panel_0_Acceuil
    public GameObject panelCircuits;     // Ton Panel_2_PolesEtCircuits

    [Header("Habillage Visuel")]
    public TMP_Text stepTitleText;       // Ton StepTitleText en haut
    public RawImage scrollingBackground; // Ton Background_Scrolling

    [Header("Nom de la scène de ton circuit")]
    public string nomSceneCircuit = "Piste_AncienCampus_NouveauCampus";

    void Start()
    {
        Time.timeScale = 1f;
        // Au lancement du jeu, on affiche uniquement l'accueil
        AfficherAccueil();
    }

    void Update()
    {
        // Fait défiler le fond en diagonale comme dans Mario Kart
        if (scrollingBackground != null)
        {
            Rect uv = scrollingBackground.uvRect;
            uv.x += Time.unscaledDeltaTime * 0.05f;
            uv.y += Time.unscaledDeltaTime * 0.05f;
            scrollingBackground.uvRect = uv;
        }

        // Si on appuie sur Échap (ou B sur la manette), on revient à l'accueil
        var kb = Keyboard.current;
        var gp = Gamepad.current;
        if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame))
        {
            AfficherAccueil();
        }
    }

    // 1. Affiche l'écran d'accueil (Mode de jeu)
    public void AfficherAccueil()
    {
        panelAccueil.SetActive(true);
        panelCircuits.SetActive(false);

        if (stepTitleText != null)
            stepTitleText.text = "SÉLECTION DU MODE";
    }

    // 2. Appelé quand on clique sur "Grand Prix ESILV 2026"
    public void OuvrirEcranCircuits()
    {
        // Un seul circuit : le bouton lance directement la course (plus d'écran de choix du circuit).
        GameMode.Current = GameMode.Mode.GrandPrix;
        LancerLaCourse();
        return;
        panelAccueil.SetActive(false);
        panelCircuits.SetActive(true);

        if (stepTitleText != null)
            stepTitleText.text = "GRAND PRIX : CHOISIS TON CIRCUIT";
    }

    // 2 bis. Appelé quand on clique sur "Contre-La-Montre" (branché automatiquement par MenuVR)
    public void OuvrirContreLaMontre()
    {
        GameMode.Current = GameMode.Mode.TimeTrial;
        LancerLaCourse();
        return;
        panelAccueil.SetActive(false);
        panelCircuits.SetActive(true);

        if (stepTitleText != null)
            stepTitleText.text = "CONTRE-LA-MONTRE : CHOISIS TON CIRCUIT";
    }

    // 3. Appelé quand on clique sur "Coupe des Campus" pour lancer la course
    public void LancerLaCourse() => LancerCircuit(nomSceneCircuit);

    public void LancerCircuit(string scene)
    {
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogWarning("Le circuit « " + scene + " » n'est pas dans le Build Profile : menu DeVinci Kart → Configurer le menu principal.");
            return;
        }
        if (chargement) return;
        chargement = true;
        Debug.Log($"Chargement du circuit : {scene} ({(GameMode.IsTimeTrial ? "contre-la-montre" : "Grand Prix")})");
        Time.timeScale = 1f;
        StartCoroutine(LancerApresSon(scene));
    }

    bool chargement;

    // Son « Start Race » de Mario Kart, la musique du menu se coupe, puis le circuit se charge.
    System.Collections.IEnumerator LancerApresSon(string scene)
    {
        var clip = DKFx.Clip("Audio/Sfx/StartRace");
        DKFx.Play2D(clip, 1f);
        var musiques = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
        float duree = clip ? Mathf.Min(clip.length, 1.6f) : .2f;
        for (float t = 0; t < duree; t += Time.unscaledDeltaTime)
        {
            foreach (var a in musiques) if (a && a.loop) a.volume = Mathf.MoveTowards(a.volume, 0f, Time.unscaledDeltaTime * 1.5f);
            yield return null;
        }
        SceneManager.LoadScene(scene);
    }
}
