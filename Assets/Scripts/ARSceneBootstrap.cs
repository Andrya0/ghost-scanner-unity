using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.ARFoundation;

public class ARSceneBootstrap : MonoBehaviour
{
    private void Awake()
    {
        Configure();
    }

    public void Configure()
    {
        EnsureSession();
        XROrigin origin = EnsureOrigin();
        Camera arCamera = EnsureCamera(origin);

        origin.Camera = arCamera;
        origin.CameraYOffset = 0f;

        if (origin.GetComponent<ARPlaneManager>() == null)
        {
            origin.gameObject.AddComponent<ARPlaneManager>();
        }

        if (origin.GetComponent<ARRaycastManager>() == null)
        {
            origin.gameObject.AddComponent<ARRaycastManager>();
        }
    }

    private static void EnsureSession()
    {
        ARSession session = FindFirstObjectByType<ARSession>();
        if (session == null)
        {
            GameObject sessionObject = new GameObject("AR Session");
            session = sessionObject.AddComponent<ARSession>();
        }

        if (session.GetComponent<ARInputManager>() == null)
        {
            session.gameObject.AddComponent<ARInputManager>();
        }
    }

    private XROrigin EnsureOrigin()
    {
        XROrigin origin = GetComponent<XROrigin>();
        return origin != null ? origin : gameObject.AddComponent<XROrigin>();
    }

    private static Camera EnsureCamera(XROrigin origin)
    {
        Camera arCamera = Camera.main;
        if (arCamera == null)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            arCamera = cameraObject.AddComponent<Camera>();
        }

        if (origin.CameraFloorOffsetObject == null || origin.CameraFloorOffsetObject == origin.gameObject)
        {
            GameObject offset = new GameObject("Camera Offset");
            offset.transform.SetParent(origin.transform, false);
            origin.CameraFloorOffsetObject = offset;
        }

        arCamera.transform.SetParent(origin.CameraFloorOffsetObject.transform, false);
        arCamera.transform.localPosition = Vector3.zero;
        arCamera.transform.localRotation = Quaternion.identity;
        arCamera.nearClipPlane = 0.1f;
        arCamera.farClipPlane = 20f;
        arCamera.fieldOfView = 60f;
        arCamera.orthographic = false;
        arCamera.cullingMask = -1;

        if (arCamera.GetComponent<AudioListener>() == null)
        {
            arCamera.gameObject.AddComponent<AudioListener>();
        }

        if (arCamera.GetComponent<ARCameraManager>() == null)
        {
            arCamera.gameObject.AddComponent<ARCameraManager>();
        }

        if (arCamera.GetComponent<ARCameraBackground>() == null)
        {
            arCamera.gameObject.AddComponent<ARCameraBackground>();
        }

        TrackedPoseDriver poseDriver = arCamera.GetComponent<TrackedPoseDriver>();
        if (poseDriver == null)
        {
            poseDriver = arCamera.gameObject.AddComponent<TrackedPoseDriver>();
            ConfigurePoseDriver(poseDriver);
        }

        if (arCamera.GetComponent<DesktopCameraController>() == null)
        {
            arCamera.gameObject.AddComponent<DesktopCameraController>();
        }

        return arCamera;
    }

    private static void ConfigurePoseDriver(TrackedPoseDriver poseDriver)
    {
        InputAction position = new InputAction("Position", expectedControlType: "Vector3");
        position.AddBinding("<XRHMD>/centerEyePosition");
        position.AddBinding("<HandheldARInputDevice>/devicePosition");

        InputAction rotation = new InputAction("Rotation", expectedControlType: "Quaternion");
        rotation.AddBinding("<XRHMD>/centerEyeRotation");
        rotation.AddBinding("<HandheldARInputDevice>/deviceRotation");

        poseDriver.positionInput = new InputActionProperty(position);
        poseDriver.rotationInput = new InputActionProperty(rotation);
        poseDriver.ignoreTrackingState = true;
    }
}
