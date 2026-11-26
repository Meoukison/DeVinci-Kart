using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeVinciKart.EditorTools
{
    /// <summary>Convertit les modèles déposés dans Modeles_Objets/ (STL, OBJ, FBX, GLB) en .glb dans Resources/ItemModels, avec Blender.</summary>
    public static class ObjetsBlender
    {
        [MenuItem("DeVinci Kart/Objets/Convertir les modèles avec Blender")]
        public static void Convert()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            string src = Path.Combine(root, "Modeles_Objets"), dst = Path.Combine(root, "Assets/Resources/ItemModels");
            Directory.CreateDirectory(src);
            string blender = null;
            string baseDir = @"C:\Program Files\Blender Foundation";
            if (Directory.Exists(baseDir))
                foreach (var dir in Directory.GetDirectories(baseDir))
                { var exe = Path.Combine(dir, "blender.exe"); if (File.Exists(exe) && (blender == null || string.CompareOrdinal(dir, Path.GetDirectoryName(blender)) > 0)) blender = exe; }
            if (blender == null) { EditorUtility.DisplayDialog("DeVinci Kart", "Blender introuvable.", "OK"); return; }
            var psi = new ProcessStartInfo(blender, $"-b --factory-startup -P \"{Path.Combine(root, "Backup_Modeles/objets.py")}\" -- \"{src}\" \"{dst}\"")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            EditorUtility.DisplayProgressBar("DeVinci Kart", "Blender convertit les modèles d'objets…", .5f);
            string log;
            try { using var p = Process.Start(psi); log = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(300000); }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.Refresh();
            UnityEngine.Debug.Log("[DeVinci Kart] Blender (objets) :\n" + log);
            int line = log.IndexOf("Objets convertis");
            EditorUtility.DisplayDialog("DeVinci Kart", line >= 0 ? log.Substring(line).Split('\n')[0] : "Voir la console pour le détail.", "OK");
        }

        [MenuItem("DeVinci Kart/Objets/Ouvrir le dossier des modèles")]
        public static void OpenFolder()
        {
            string src = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Modeles_Objets");
            Directory.CreateDirectory(src);
            EditorUtility.RevealInFinder(Path.Combine(src, "LISEZMOI.txt"));
        }
    }
}
