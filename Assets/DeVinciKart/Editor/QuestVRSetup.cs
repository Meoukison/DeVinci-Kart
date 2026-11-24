using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace DeVinciKart.EditorTools
{
    /// <summary>
    /// Configure XR Plug-in Management pour le Meta Quest :
    /// OpenXR sur PC (Quest Link / Air Link, pour tester avec Play) et sur Android (build autonome),
    /// profils des manettes Touch et prise en charge du Quest.
    /// S'exécute tout seul au premier chargement, ou via le menu DeVinci Kart → VR.
    /// </summary>
    [InitializeOnLoad]
    static class QuestVRSetup
    {
        const string SettingsKey = "com.unity.xr.management.loader_settings";
        const string AssetFolder = "Assets/XR";
        const string AssetPath = AssetFolder + "/XRGeneralSettingsPerBuildTarget.asset";
        static readonly BuildTargetGroup[] Groups = { BuildTargetGroup.Standalone, BuildTargetGroup.Android };

        static QuestVRSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || IsConfigured()) return;
                Configure(false);
            };
        }

        [MenuItem("DeVinci Kart/VR/Configurer le Meta Quest")]
        static void ConfigureFromMenu() => Configure(true);

        [MenuItem("DeVinci Kart/VR/Ouvrir les réglages XR")]
        static void OpenSettings() => SettingsService.OpenProjectSettings("Project/XR Plug-in Management");

        static bool IsConfigured()
        {
            foreach (var group in Groups)
            {
                var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
                if (!general || !general.Manager || !general.Manager.activeLoaders.Any(l => l is OpenXRLoader)) return false;
            }
            return true;
        }

        static void Configure(bool verbose)
        {
            var perTarget = GetOrCreatePerTarget();
            string report = "";
            foreach (var group in Groups)
            {
                EnsureTarget(perTarget, group);
                var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
                if (!general || !general.Manager)
                {
                    report += $"\n• {group} : réglages XR introuvables, ouvre Project Settings → XR Plug-in Management puis relance le menu.";
                    continue;
                }
                var serialized = new SerializedObject(general);
                var initOnStart = serialized.FindProperty("m_InitManagerOnStart");
                if (initOnStart != null) { initOnStart.boolValue = true; serialized.ApplyModifiedPropertiesWithoutUndo(); }
                if (!general.Manager.activeLoaders.Any(l => l is OpenXRLoader))
                    XRPackageMetadataStore.AssignLoader(general.Manager, typeof(OpenXRLoader).FullName, group);
                EditorUtility.SetDirty(general);
                EditorUtility.SetDirty(general.Manager);

                FeatureHelpers.RefreshFeatures(group);
                var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (openxr)
                {
                    Enable<OculusTouchControllerProfile>(openxr);
                    Enable<MetaQuestTouchPlusControllerProfile>(openxr);
                    if (group == BuildTargetGroup.Android) Enable<MetaQuestFeature>(openxr);
                    EditorUtility.SetDirty(openxr);
                }
                report += $"\n• {group} : OpenXR activé, manettes Touch / Touch Plus.";
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[DeVinci Kart VR] Configuration Meta Quest :" + report +
                      "\nPour tester : branche le Quest (Link ou Air Link), puis Play. Voir VR-QUEST.md.");
            if (verbose)
                EditorUtility.DisplayDialog("DeVinci Kart – VR", "Configuration Meta Quest terminée :" + report +
                    "\n\nBranche le casque avec Quest Link (ou Air Link), ouvre Piste_CitySlicker et clique sur Play.", "OK");
        }

        static void Enable<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            if (feature) feature.enabled = true;
        }

        static XRGeneralSettingsPerBuildTarget GetOrCreatePerTarget()
        {
            if (EditorBuildSettings.TryGetConfigObject(SettingsKey, out XRGeneralSettingsPerBuildTarget existing) && existing)
                return existing;
            existing = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(AssetPath);
            if (!existing)
            {
                if (!AssetDatabase.IsValidFolder(AssetFolder)) AssetDatabase.CreateFolder("Assets", "XR");
                existing = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(existing, AssetPath);
            }
            EditorBuildSettings.AddConfigObject(SettingsKey, existing, true);
            return existing;
        }

        // Ces méthodes existent dans XR Management 4.x ; la réflexion évite une erreur de compilation si leur visibilité change.
        static void EnsureTarget(XRGeneralSettingsPerBuildTarget perTarget, BuildTargetGroup group)
        {
            if (!perTarget) return;
            Call(perTarget, "HasSettingsForBuildTarget", "CreateDefaultSettingsForBuildTarget", group);
            Call(perTarget, "HasManagerSettingsForBuildTarget", "CreateDefaultManagerSettingsForBuildTarget", group);
        }

        static void Call(object target, string has, string create, BuildTargetGroup group)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var type = target.GetType();
            var hasMethod = type.GetMethod(has, flags, null, new[] { typeof(BuildTargetGroup) }, null);
            var createMethod = type.GetMethod(create, flags, null, new[] { typeof(BuildTargetGroup) }, null);
            if (hasMethod == null || createMethod == null) return;
            if (!(bool)hasMethod.Invoke(target, new object[] { group })) createMethod.Invoke(target, new object[] { group });
        }
    }
}
