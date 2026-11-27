using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR;

namespace CrisisVR
{
    /// <summary>Configura el origen de seguimiento de cabeza igual en todas las escenas.</summary>
    internal static class XRTrackingConfiguration
    {
        const float EditorCameraHeight = 1.6f;

        public static IEnumerator ConfigureWhenReady(XROrigin origin)
        {
            Configure(origin);

            // En Play Mode el XR loader puede habilitarse después del Awake de la escena.
            while (Application.isEditor && origin != null && !XRSettings.isDeviceActive)
                yield return new WaitForSecondsRealtime(.1f);

            Configure(origin);
        }

        public static void Configure(XROrigin origin)
        {
            if (origin == null) return;

            bool useFloorTracking = !Application.isEditor || XRSettings.isDeviceActive;
            float cameraHeight = useFloorTracking ? 0f : EditorCameraHeight;

            origin.Origin = origin.gameObject;
            origin.CameraYOffset = cameraHeight;
            origin.RequestedTrackingOriginMode = useFloorTracking
                ? XROrigin.TrackingOriginMode.Floor
                : XROrigin.TrackingOriginMode.Device;

            if (origin.CameraFloorOffsetObject == null) return;

            var offset = origin.CameraFloorOffsetObject.transform;
            var position = offset.localPosition;
            position.y = cameraHeight;
            offset.localPosition = position;

            // Algunas sesiones OpenXR entregan la pose por UnityEngine.XR pero no
            // la publican en la acción de Input System usada por TrackedPoseDriver.
            var bridge = origin.GetComponent<XRTrackedPoseBridge>();
            if (bridge == null) bridge = origin.gameObject.AddComponent<XRTrackedPoseBridge>();
            bridge.Bind(origin);
        }

    }
}
