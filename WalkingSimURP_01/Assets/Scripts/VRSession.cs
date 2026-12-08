using System.Collections;
using UnityEngine;
using UnityEngine.XR.Management;

// Starts VR when the VR scene starts, and stops it again when the scene ends.
//
// The project has "Initialize XR on Startup" turned off, so the monitor scene
// (ForestLakeTest) keeps running as a normal desktop game even with a headset
// plugged in. Only scenes containing this component switch the headset on.
//
// If no headset is found, the scene still runs on the monitor (the camera
// falls back to standing eye height; see VRRigSetup), so it can be tested
// with the keyboard.
public class VRSession : MonoBehaviour
{
    private bool startedHere;

    IEnumerator Start()
    {
        XRManagerSettings manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
        if (manager == null)
        {
            Debug.LogWarning("[VRSession] XR Plug-in Management isn't set up; running on the monitor only.");
            yield break;
        }

        if (manager.activeLoader != null) yield break; // already running (e.g. started by another scene)

        yield return manager.InitializeLoader();
        if (manager.activeLoader == null)
        {
            Debug.LogWarning("[VRSession] No headset found (is Quest Link / Air Link on and the Oculus app the OpenXR runtime?). Running on the monitor only.");
            yield break;
        }

        manager.StartSubsystems();
        startedHere = true;
        Debug.Log("[VRSession] VR started.");
    }

    void OnDestroy()
    {
        if (!startedHere) return;

        XRManagerSettings manager = XRGeneralSettings.Instance.Manager;
        manager.StopSubsystems();
        manager.DeinitializeLoader();
        Debug.Log("[VRSession] VR stopped.");
    }
}
