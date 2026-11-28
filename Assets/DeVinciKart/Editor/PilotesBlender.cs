using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeVinciKart.EditorTools
{
    /// <summary>
    /// Menu des pilotes IA : activer / désactiver les adversaires, et reconvertir les personnages
    /// de Modeles_Pilotes/ (OBJ, FBX, glTF) en .glb assis dans le kart, avec Blender (Backup_Modeles/pilotes.py).
    /// </summary>
    public static class PilotesBlender
    {
        const string ToggleMenu = "DeVinci Kart/Rivaux IA/Activer les 9 pilotes IA";

        [MenuItem(ToggleMenu, priority = 1)]
        static void Toggle()
        {
            bool on = !EditorPrefs.GetBool(RivalRaceDirector.PrefKey, true);
            EditorPrefs.SetBool(RivalRaceDirector.PrefKey, on);
            UnityEngine.Debug.Log("[DeVinci Kart] Pilotes IA " + (on ? "activés" : "désactivés") + " (prochain Play).");
        }

        [MenuItem(ToggleMenu, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(ToggleMenu, EditorPrefs.GetBool(RivalRaceDirector.PrefKey, true));
            return true;
        }

        [MenuItem("DeVinci Kart/Rivaux IA/Reconvertir les pilotes avec Blender", priority = 20)]
        public static void Convert()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            string src = Path.Combine(root, "Modeles_Pilotes"), dst = Path.Combine(root, "Assets/Resources/Pilotes");
            string script = Path.Combine(root, "Backup_Modeles/pilotes.py");
            if (!Directory.Exists(src)) { EditorUtility.DisplayDialog("DeVinci Kart", "Dossier Modeles_Pilotes introuvable.", "OK"); return; }
            string blender = FindBlender();
            if (blender == null) { EditorUtility.DisplayDialog("DeVinci Kart", "Blender introuvable (C:\\Program Files\\Blender Foundation).", "OK"); return; }
            var psi = new ProcessStartInfo(blender, $"-b --factory-startup -P \"{script}\" -- \"{src}\" \"{dst}\"")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            EditorUtility.DisplayProgressBar("DeVinci Kart", "Blender assoit les 9 pilotes dans leur kart…", .5f);
            string log;
            try { using var p = Process.Start(psi); log = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(600000); }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.Refresh();
            UnityEngine.Debug.Log("[DeVinci Kart] Blender (pilotes) :\n" + log);
            int line = log.IndexOf("Pilotes convertis");
            EditorUtility.DisplayDialog("DeVinci Kart", line >= 0 ? log.Substring(line).Split('\n')[0] : "Voir la console pour le détail.", "OK");
        }

        static string FindBlender()
        {
            string blender = null;
            foreach (var baseDir in new[] { @"C:\Program Files\Blender Foundation", @"C:\Program Files (x86)\Steam\steamapps\common\Blender" })
            {
                if (!Directory.Exists(baseDir)) continue;
                var direct = Path.Combine(baseDir, "blender.exe");
                if (File.Exists(direct)) return direct;
                foreach (var dir in Directory.GetDirectories(baseDir))
                {
                    var exe = Path.Combine(dir, "blender.exe");
                    if (File.Exists(exe) && (blender == null || string.CompareOrdinal(dir, Path.GetDirectoryName(blender)) > 0)) blender = exe;
                }
            }
            return blender;
        }
    }
}
