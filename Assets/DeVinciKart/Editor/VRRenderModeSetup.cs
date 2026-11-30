using UnityEditor;
using UnityEngine.XR.OpenXR;

/// <summary>
/// PC (Quest Link) : rendu OpenXR en « Multi-pass » : chaque œil est dessiné séparément, donc TOUS les textes,
/// sprites et interfaces s'affichent dans les deux yeux (en « Single Pass Instanced », certains shaders
/// n'apparaissaient que dans un œil). Le build Android (Quest autonome) n'est pas modifié.
/// </summary>
[InitializeOnLoad]
static class VRRenderModeSetup
{
    static VRRenderModeSetup()
    {
        EditorApplication.delayCall += () =>
        {
            var s = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            if (s == null || s.renderMode == OpenXRSettings.RenderMode.MultiPass) return;
            s.renderMode = OpenXRSettings.RenderMode.MultiPass;
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[DeVinci Kart] OpenXR (PC) : rendu Multi-pass, textes visibles dans les deux yeux.");
        };
    }
}
