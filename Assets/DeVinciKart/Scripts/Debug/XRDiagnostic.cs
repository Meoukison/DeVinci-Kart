#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace DeVinciKart
{
    /// <summary>Diagnostic temporaire : affiche l'état de la VR dans la Console pendant le Play (éditeur uniquement).</summary>
    public class XRDiagnostic : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { var go = new GameObject("XR Diagnostic"); go.hideFlags = HideFlags.HideAndDontSave; DontDestroyOnLoad(go); go.AddComponent<XRDiagnostic>(); }
        float next;
        int count;
        void Update()
        {
            if (Time.unscaledTime < next || count >= 6) return;
            next = Time.unscaledTime + 3; count++;
            var manager = XRGeneralSettings.Instance ? XRGeneralSettings.Instance.Manager : null;
            var displays = new List<XRDisplaySubsystem>(); SubsystemManager.GetSubsystems(displays);
            string display = displays.Count == 0 ? "aucun" : displays[0].running ? "running" : "stopped";
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            Debug.Log($"[XR DIAG] isDeviceActive={XRSettings.isDeviceActive} device='{XRSettings.loadedDeviceName}' loader={(manager && manager.activeLoader ? manager.activeLoader.name : "AUCUN")} initDone={(manager ? manager.isInitializationComplete : false)} display={display} " +
                      $"runtime='{UnityEngine.XR.OpenXR.OpenXRRuntime.name}' head={head.isValid} rightHand={right.isValid}");
        }
    }
}
#endif
