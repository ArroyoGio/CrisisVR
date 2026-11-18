using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace CrisisVR
{
    // Acto 2 dentro de Acto1.unity (el aula no se duplica ni se cambia de escena). Va en la raíz del escenario del Acto 2
    // (Act2Flow.actRoot): al activarse esa raíz, bajo la tarjeta de transición, coloca la carpeta del plan original, la tablet,
    // el aviso y a Rodrigo delante del participante, en el sitio y con la orientación en que esté. Nunca mueve al participante.
    // Los hijos están construidos en el sistema del participante: él en el origen mirando hacia +Z.
    [DisallowMultipleComponent]
    public sealed class Act2StageAnchor : MonoBehaviour
    {
        [SerializeField] XROrigin origin;

        void OnEnable() => StartCoroutine(PlaceAfterHandoff());

        IEnumerator PlaceAfterHandoff()
        {
            Place();
            // Otros oyentes de Act1Flow.ActCompleted (p. ej. Act1ArrivalGate al soltar la locomoción) pueden recolocar al participante
            // durante esa misma llamada: se vuelve a colocar un frame después, todavía con la vista cubierta.
            yield return null;
            Place();
        }

        public void Place()
        {
            if (origin == null) origin = FindAnyObjectByType<XROrigin>();
            Camera cam = origin != null && origin.Camera != null ? origin.Camera : Camera.main;
            if (cam == null) return;

            Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f && origin != null) forward = Vector3.ProjectOnPlane(origin.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f) forward = Vector3.forward;

            Vector3 head = cam.transform.position;
            float floorY = origin != null ? origin.transform.position.y : 0f;
            transform.SetPositionAndRotation(new Vector3(head.x, floorY, head.z), Quaternion.LookRotation(forward.normalized, Vector3.up));
        }
    }
}
