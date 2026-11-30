using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Les scripts créent des matériaux en jeu avec Shader.Find(...). Dans un export (build), un shader qui n'est utilisé
/// par aucun matériau de scène n'est PAS inclus : l'objet devient rose (écran du menu VR, Lakitu, etc.).
/// On ajoute donc ces shaders aux « Always Included Shaders » (à l'ouverture du projet et avant chaque export).
/// </summary>
[InitializeOnLoad]
class IncludeRuntimeShaders : IPreprocessBuildWithReport
{
    static readonly string[] Names =
    {
        "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit",
        "Universal Render Pipeline/Particles/Unlit", "Sprites/Default", "Unlit/Color", "Unlit/Transparent", "Unlit/Texture",
        "DeVinciKart/Texte3D", "DeVinciKart/Sprite3D",
    };

    static IncludeRuntimeShaders() { EditorApplication.delayCall += Ensure; }

    public int callbackOrder => -100;
    public void OnPreprocessBuild(BuildReport report) => Ensure();

    [MenuItem("DeVinci Kart/Inclure les shaders utilisés en jeu")]
    public static void Ensure()
    {
        var gs = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
        if (!gs) return;
        var so = new SerializedObject(gs);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        bool changed = false;
        foreach (var n in Names)
        {
            var sh = Shader.Find(n);
            if (!sh) continue;
            bool found = false;
            for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { found = true; break; }
            if (found) continue;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            changed = true;
        }
        if (!changed) return;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("[DeVinci Kart] Shaders utilisés en jeu ajoutés aux « Always Included Shaders » (plus d'objets roses dans l'export).");
    }
}
