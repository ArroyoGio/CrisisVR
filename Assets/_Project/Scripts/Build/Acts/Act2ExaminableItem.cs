using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CrisisVR
{
    /// <summary>
    /// Material del Acto 2 (tablet con el PLAN NUEVO, carpeta con el PLAN ORIGINAL) que se puede examinar mientras la elección está abierta.
    /// Al apuntarlo con el rayo (hover) o al mirarlo de cerca aparece una ficha legible con la información del plan, orientada hacia el participante.
    /// No cambia la selección: elegir el material sigue siendo seleccionar su XRSimpleInteractable (Act2Flow.Choose registra la decisión).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act2ExaminableItem : MonoBehaviour
    {
        [SerializeField] XRSimpleInteractable interactable;
        [Tooltip("Ficha con la información del plan. Está oculta salvo mientras se examina el material.")]
        [SerializeField] Transform card;
        [Tooltip("Ángulo máximo entre la mirada y el objeto para considerarlo examinado sin rayo.")]
        [SerializeField, Range(4f, 40f)] float gazeAngle = 14f;
        [SerializeField, Min(.3f)] float gazeMaxDistance = 2.4f;

        Camera cam;
        bool examinable, hovered;

        public bool Examinable => examinable;
        public bool CardVisible => card != null && card.gameObject.activeSelf;

        void Awake()
        {
            if (interactable == null) interactable = GetComponent<XRSimpleInteractable>();
            if (interactable != null)
            {
                interactable.hoverEntered.AddListener(_ => hovered = true);
                interactable.hoverExited.AddListener(_ => hovered = false);
            }
            ShowCard(false);
        }

        void OnDisable()
        {
            hovered = false;
            ShowCard(false);
        }

        /// <summary>Act2Flow lo llama al abrir (true) y al cerrar (false) la elección.</summary>
        public void SetExaminable(bool value)
        {
            examinable = value;
            if (!value) { hovered = false; ShowCard(false); }
        }

        void LateUpdate()
        {
            if (!examinable || card == null) return;
            bool show = hovered || Gazed();
            if (show != card.gameObject.activeSelf) ShowCard(show);
            if (show) FaceViewer();
        }

        bool Gazed()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return false;
            Vector3 to = transform.position - cam.transform.position;
            float distance = to.magnitude;
            if (distance > gazeMaxDistance || distance < .01f) return false;
            return Vector3.Angle(cam.transform.forward, to) <= gazeAngle;
        }

        void FaceViewer()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector3 away = card.position - cam.transform.position;
            if (away.sqrMagnitude < .0001f) return;
            card.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        void ShowCard(bool value)
        {
            if (card != null && card.gameObject.activeSelf != value) card.gameObject.SetActive(value);
        }
    }
}
