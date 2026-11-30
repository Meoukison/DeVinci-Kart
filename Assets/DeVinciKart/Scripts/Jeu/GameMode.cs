using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeVinciKart
{
    /// <summary>
    /// Mode de jeu choisi dans le menu principal : Grand Prix (9 pilotes IA, podium, crédits)
    /// ou Contre-la-montre (seul en piste, 3 champignons, fantôme du meilleur temps).
    /// Garde aussi le nom de la scène de menu à recharger à la fin d'une course.
    /// </summary>
    public static class GameMode
    {
        public enum Mode { GrandPrix, TimeTrial }

        public static Mode Current = Mode.GrandPrix;
        public static bool IsTimeTrial => Current == Mode.TimeTrial;

        public const string MainMenuScene = "Menu_Principal";
        public const string LegacyMenuScene = "Menu_Choix_Circuit";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = Mode.GrandPrix;
            SceneManager.sceneLoaded -= CleanOnLoad;
            SceneManager.sceneLoaded += CleanOnLoad;
        }

        /// <summary>
        /// À chaque chargement (rejouer, retour menu, relancer après l'arrivée) : on remet à zéro tout ce que la fin
        /// de course avait figé (HUD caché, jeu en pause, son coupé), sinon la nouvelle course démarrait « cassée ».
        /// </summary>
        static void CleanOnLoad(Scene s, LoadSceneMode m)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            KartLab.KartView.PauseLocked = false;
            if (!IsRaceScene(s)) KartLab.KartRaceSkills.CinematicActive = false;
        }

        /// <summary>Retour au menu principal (ou à l'ancien menu s'il n'est pas dans le build).</summary>
        public static void LoadMenu()
        {
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded(MainMenuScene)) SceneManager.LoadScene(MainMenuScene);
            else if (Application.CanStreamedLevelBeLoaded(LegacyMenuScene)) SceneManager.LoadScene(LegacyMenuScene);
            else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public static void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public static bool IsRaceScene(Scene s) => s.name.StartsWith("Piste_");
    }
}
