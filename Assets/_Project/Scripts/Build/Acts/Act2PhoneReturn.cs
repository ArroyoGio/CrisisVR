using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CrisisVR
{
    // Celular agarrable (con la mano o con el rayo): al soltarlo vuelve suavemente a su sitio sobre la mesa.
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class Act2PhoneReturn : MonoBehaviour
    {
        [SerializeField] float returnDelay = 0.6f;
        [SerializeField] float returnDuration = 0.45f;

        XRGrabInteractable grab;
        Vector3 restPosition;
        Quaternion restRotation;
        Coroutine routine;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
        }

        public void SetRestPose(Vector3 localPos, Quaternion localRot)
        {
            restPosition = localPos;
            restRotation = localRot;
        }

        void OnEnable()
        {
            grab.selectEntered.AddListener(OnGrab);
            grab.selectExited.AddListener(OnRelease);
        }

        void OnDisable()
        {
            grab.selectEntered.RemoveListener(OnGrab);
            grab.selectExited.RemoveListener(OnRelease);
            if (routine != null) StopCoroutine(routine);
            routine = null;
        }

        void OnGrab(SelectEnterEventArgs _)
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
        }

        void OnRelease(SelectExitEventArgs _)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(ReturnHome());
        }

        IEnumerator ReturnHome()
        {
            yield return new WaitForSecondsRealtime(returnDelay);
            Vector3 fromPos = transform.localPosition;
            Quaternion fromRot = transform.localRotation;
            float t = 0f;
            while (t < returnDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / returnDuration), 3f);
                transform.localPosition = Vector3.Lerp(fromPos, restPosition, k);
                transform.localRotation = Quaternion.Slerp(fromRot, restRotation, k);
                yield return null;
            }
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            routine = null;
        }
    }
}
