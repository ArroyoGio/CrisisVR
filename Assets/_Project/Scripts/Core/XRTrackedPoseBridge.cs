using UnityEngine;
using UnityEngine.XR;
using Unity.XR.CoreUtils;

namespace CrisisVR
{
    /// <summary>Respalda las poses del rig con tracking XR cuando no llega la acción de Input System.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class XRTrackedPoseBridge : MonoBehaviour
    {
        XROrigin origin;
        Transform leftController;
        Transform rightController;

        public void Bind(XROrigin target)
        {
            origin = target;
            leftController = FindChild(target.transform, "Left Controller");
            rightController = FindChild(target.transform, "Right Controller");
        }

        void LateUpdate() => ApplyTrackedPoses();

        void OnEnable() => Application.onBeforeRender += ApplyTrackedPoses;

        void OnDisable() => Application.onBeforeRender -= ApplyTrackedPoses;

        void ApplyTrackedPoses()
        {
            if (origin == null || !XRSettings.isDeviceActive) return;

            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (origin.Camera != null && TryGetPose(head, out var headPosition, out var headRotation))
            {
                origin.Camera.transform.localPosition = headPosition;
                origin.Camera.transform.localRotation = headRotation;
            }

            ApplyControllerPose(XRNode.LeftHand, leftController);
            ApplyControllerPose(XRNode.RightHand, rightController);
        }

        static void ApplyControllerPose(XRNode node, Transform target)
        {
            if (target == null) return;
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (TryGetPose(device, out var position, out var rotation))
            {
                target.localPosition = position;
                target.localRotation = rotation;
            }
        }

        static bool TryGetPose(InputDevice device, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            return device.isValid
                && device.TryGetFeatureValue(CommonUsages.devicePosition, out position)
                && device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
        }

        static Transform FindChild(Transform parent, string childName)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
                if (child.name == childName) return child;
            return null;
        }
    }
}
