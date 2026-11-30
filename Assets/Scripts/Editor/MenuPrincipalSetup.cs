using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Met le menu principal en première scène du build, suivi des circuits.</summary>
[InitializeOnLoad]
public static class MenuPrincipalSetup
{
    // À l'ouverture du projet : le menu principal est la 1re scène du build (une fois par session).
    static MenuPrincipalSetup()
    {
        if (SessionState.GetBool("DeVinciKart.MenuSetup", false)) return;
        SessionState.SetBool("DeVinciKart.MenuSetup", true);
        EditorApplication.delayCall += () =>
        {
            var s = EditorBuildSettings.scenes;
            if (s.Length > 0 && s[0].path == Scenes[0] && s.All(x => !x.path.EndsWith("Piste_DeVinciCity.unity") || !x.enabled)) return;
            Configure();
        };
    }

    static readonly string[] Scenes =
    {
        "Assets/Scenes/Menu_Principal.unity",
        "Assets/Scenes/Piste_AncienCampus_NouveauCampus.unity",
        "Assets/Scenes/Menu_Choix_Circuit.unity",
    };

    [MenuItem("DeVinci Kart/Configurer le menu principal")]
    public static void Configure()
    {
        var list = new List<EditorBuildSettingsScene>();
        foreach (var p in Scenes)
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(p) != null)
                list.Add(new EditorBuildSettingsScene(p, true));
            else
                Debug.LogWarning("[Menu principal] Scène introuvable : " + p);

        foreach (var sc in EditorBuildSettings.scenes)
            if (list.All(x => x.path != sc.path))
                list.Add(new EditorBuildSettingsScene(sc.path, false));

        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("[Menu principal] Build : " + string.Join(" → ", list.Where(s => s.enabled).Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path))));
    }
}
