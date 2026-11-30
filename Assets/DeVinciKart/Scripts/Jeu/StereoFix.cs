using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeVinciKart
{
    /// <summary>
    /// Sur Quest (rendu stéréo « single pass instanced »), les textes 3D et sprites utilisant les anciens shaders
    /// (GUI/Text Shader, Sprites/Default) ne s'affichaient que dans un œil. Ce composant, installé tout seul dans
    /// chaque scène, les passe régulièrement sur des shaders compatibles (Resources/Shaders/DK_*).
    /// </summary>
    public class StereoFix : MonoBehaviour
    {
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var go = new GameObject("DeVinciKart_StereoFix") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<StereoFix>();
            SceneManager.sceneLoaded += (s, m) => DKFx.FixStereo();
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + .5f;
            DKFx.FixStereo();
        }
    }
}
