using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeVinciKart.EditorTools
{
    /// <summary>
    /// Modélise le cadeau (remplaçant des boîtes à objets) avec Blender en arrière-plan :
    /// lance Backup_Modeles/cadeau.py, qui exporte Assets/Resources/Cadeaux/Cadeau.glb.
    /// </summary>
    public static class CadeauBlender
    {
        const string Script = "Backup_Modeles/cadeau.py";
        const string Output = "Assets/Resources/Cadeaux/Cadeau.glb";

        [MenuItem("DeVinci Kart/Cadeau/Modéliser le cadeau dans Blender")]
        public static void Build()
        {
            string blender = FindBlender();
            if (blender == null) { EditorUtility.DisplayDialog("DeVinci Kart", "Blender introuvable dans C:\\Program Files\\Blender Foundation.", "OK"); return; }
            string root = Path.GetDirectoryName(Application.dataPath);
            Directory.CreateDirectory(Path.Combine(root, "Assets/Resources/Cadeaux"));
            var psi = new ProcessStartInfo(blender, $"-b --factory-startup -P \"{Path.Combine(root, Script)}\"")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            EditorUtility.DisplayProgressBar("DeVinci Kart", "Blender modélise le cadeau…", .5f);
            try
            {
                using var p = Process.Start(psi);
                string log = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(120000);
                UnityEngine.Debug.Log("[DeVinci Kart] Blender :\n" + log);
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.Refresh();
            bool ok = File.Exists(Path.Combine(root, Output));
            UnityEngine.Debug.Log(ok ? "[DeVinci Kart] Cadeau exporté : " + Output : "[DeVinci Kart] Échec de l'export du cadeau (voir le journal Blender ci-dessus).");
        }

        static string FindBlender()
        {
            string baseDir = @"C:\Program Files\Blender Foundation";
            if (!Directory.Exists(baseDir)) return null;
            string best = null;
            foreach (var dir in Directory.GetDirectories(baseDir))
            {
                string exe = Path.Combine(dir, "blender.exe");
                if (File.Exists(exe) && (best == null || string.CompareOrdinal(dir, Path.GetDirectoryName(best)) > 0)) best = exe;
            }
            return best;
        }
    }
}
