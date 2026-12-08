using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SpatialTracking;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

// Makes the VR version of the forest level, ported from the TreadmillVR
// project's VRProjectSetup:
//   1. Configures XR: OpenXR with Oculus Touch controllers (Quest over Link /
//      Air Link on PC, plus Quest standalone). "Initialize XR on Startup" is
//      turned OFF, so the monitor scene stays a plain desktop game; the VR
//      scene switches the headset on itself (VRSession).
//   2. Copies ForestLakeTest to ForestLakeVR and swaps the third-person
//      player for a VR rig at the same spot: headset camera, one-controller
//      movement (VRPlayerMovement), button pickup (VRPickupInput) and a 3D
//      prompt + counter (VRPickupHud). The pickups, sparkles, terrain and
//      TreadmillClient all come across unchanged.
//
// Runnable from Tools > Treadmill > VR or from the command line:
//   Unity.exe -batchmode -projectPath <project> -executeMethod VRSceneSetup.SetupEverything -quit
public static class VRSceneSetup
{
    const string SourceScene = "Assets/Scenes/ForestLakeTest.unity";
    const string VRScene = "Assets/Scenes/ForestLakeVR.unity";

    [MenuItem("Tools/Treadmill/VR/Set Up Everything (XR + VR Scene)")]
    public static void SetupEverything()
    {
        ConfigureXR();
        BuildVRScene();
    }

    [MenuItem("Tools/Treadmill/VR/1. Configure XR (OpenXR, Touch controllers)")]
    public static void ConfigureXR()
    {
        // XR Management exposes GetOrCreate() only internally; there is no
        // public way to create the per-platform settings asset from code.
        MethodInfo getOrCreate = typeof(XRGeneralSettingsPerBuildTarget)
            .GetMethod("GetOrCreate", BindingFlags.NonPublic | BindingFlags.Static);
        var perTarget = (XRGeneralSettingsPerBuildTarget)getOrCreate.Invoke(null, null);

        // Standalone = Windows (Quest Link / Air Link in the Editor and in PC
        // builds); Android = the Quest's own standalone builds.
        foreach (BuildTargetGroup group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
        {
            if (!perTarget.HasManagerSettingsForBuildTarget(group))
            {
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            }

            XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(group);
            bool assigned = XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, group);
            Debug.Log($"[VRSceneSetup] OpenXR loader for {group}: {(assigned ? "assigned" : "already assigned (or failed -- check XR Plug-in Management)")}");

            // The VR scene starts XR itself, so the desktop scene doesn't.
            XRGeneralSettings general = perTarget.SettingsForBuildTarget(group);
            general.InitManagerOnStart = false;
            EditorUtility.SetDirty(general);

            FeatureHelpers.RefreshFeatures(group);
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);

            EnableFeature<OculusTouchControllerProfile>(settings, group);
            if (group == BuildTargetGroup.Android)
            {
                EnableFeature<MetaQuestFeature>(settings, group);
            }
        }

        AssetDatabase.SaveAssets();
    }

    static void EnableFeature<T>(OpenXRSettings settings, BuildTargetGroup group) where T : OpenXRFeature
    {
        T feature = settings != null ? settings.GetFeature<T>() : null;
        if (feature == null)
        {
            Debug.LogWarning($"[VRSceneSetup] {typeof(T).Name} not found for {group}; enable it manually in Project Settings > XR Plug-in Management > OpenXR.");
            return;
        }

        feature.enabled = true;
        EditorUtility.SetDirty(feature);
        Debug.Log($"[VRSceneSetup] Enabled {typeof(T).Name} for {group}.");
    }

    [MenuItem("Tools/Treadmill/VR/2. Rebuild ForestLakeVR From ForestLakeTest")]
    static void BuildVRSceneFromMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(VRScene) != null &&
            !EditorUtility.DisplayDialog("Rebuild the VR scene?",
                $"{VRScene} already exists. Rebuilding replaces it with a fresh copy of ForestLakeTest, " +
                "so any changes made only in the VR scene will be lost.", "Rebuild", "Cancel"))
        {
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string problem = BuildVRScene();
        if (problem != null) EditorUtility.DisplayDialog("Couldn't build the VR scene", problem, "OK");
    }

    // Returns null on success, or a plain-English reason it couldn't.
    public static string BuildVRScene()
    {
        AssetDatabase.DeleteAsset(VRScene);
        if (!AssetDatabase.CopyAsset(SourceScene, VRScene)) return $"Couldn't copy {SourceScene}.";

        var scene = EditorSceneManager.OpenScene(VRScene, OpenSceneMode.Single);

        PlayerMovement oldPlayer = Object.FindObjectOfType<PlayerMovement>(true);
        if (oldPlayer == null) return "ForestLakeTest has no player (PlayerMovement) to replace.";

        // Stand the rig where the desktop player's feet were, facing the same way.
        CharacterController oldController = oldPlayer.GetComponent<CharacterController>();
        Vector3 feet = oldPlayer.transform.TransformPoint(oldController.center) - Vector3.up * (oldController.height / 2f);
        float yaw = oldPlayer.transform.eulerAngles.y;

        // Keep the look of the desktop camera (post-processing, anti-aliasing, draw distance).
        Camera oldCamera = null;
        SimpleFollowCamera follow = Object.FindObjectOfType<SimpleFollowCamera>(true);
        if (follow != null) oldCamera = follow.GetComponent<Camera>();

        GameObject rig = new GameObject("VRPlayer");
        rig.transform.SetPositionAndRotation(feet + Vector3.up * 0.05f, Quaternion.Euler(0f, yaw, 0f));

        CharacterController controller = rig.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.3f;
        controller.center = new Vector3(0f, 0.9f, 0f);
        controller.slopeLimit = oldController.slopeLimit;
        controller.stepOffset = oldController.stepOffset;

        VRPlayerMovement movement = rig.AddComponent<VRPlayerMovement>();
        movement.controllerHand = VRPlayerMovement.Hand.Right;
        movement.useTreadmillInput = oldPlayer.useTreadmillInput;
        movement.treadmillSpeedMultiplier = oldPlayer.treadmillSpeedMultiplier;
        movement.fallbackMoveSpeed = oldPlayer.moveSpeed;

        // Same pickup settings as the desktop player (range, prompt height,
        // counter items), but the screen overlay is off: the headset can't show it.
        PlayerPickupInteractor oldInteractor = oldPlayer.GetComponent<PlayerPickupInteractor>();
        PlayerPickupInteractor interactor = rig.AddComponent<PlayerPickupInteractor>();
        if (oldInteractor != null) EditorUtility.CopySerialized(oldInteractor, interactor);
        interactor.showDebugGui = false;

        rig.AddComponent<VRPickupInput>();
        rig.AddComponent<VRPickupHud>();

        VRRigSetup rigSetup = rig.AddComponent<VRRigSetup>();
        GameObject cameraOffset = new GameObject("Camera Offset");
        cameraOffset.transform.SetParent(rig.transform, false);
        rigSetup.cameraOffset = cameraOffset.transform;

        GameObject camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        camGO.transform.SetParent(cameraOffset.transform, false);
        Camera cam = camGO.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = oldCamera != null ? oldCamera.farClipPlane : 1000f;
        camGO.AddComponent<AudioListener>();

        UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
        if (oldCamera != null)
        {
            UniversalAdditionalCameraData oldData = oldCamera.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = oldData.renderPostProcessing;
            camData.antialiasing = oldData.antialiasing;
        }

        TrackedPoseDriver head = camGO.AddComponent<TrackedPoseDriver>();
        head.SetPoseSource(TrackedPoseDriver.DeviceType.GenericXRDevice, TrackedPoseDriver.TrackedPose.Center);
        head.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
        head.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;

        new GameObject("VRSession").AddComponent<VRSession>();

        // Remove the desktop player (capsule + character model) and its follow camera.
        // TreadmillClient stays: it's a sibling under the old rig root, not part of the player.
        if (oldCamera != null) Object.DestroyImmediate(oldCamera.gameObject);
        Object.DestroyImmediate(oldPlayer.gameObject);

        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[VRSceneSetup] {VRScene} built: VRPlayer at {rig.transform.position}, facing {yaw:0} deg.");
        return null;
    }
}
