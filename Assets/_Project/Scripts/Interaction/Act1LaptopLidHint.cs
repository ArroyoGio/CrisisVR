using System.Globalization;
using TMPro;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): indicador discreto sobre la laptop cerrada cuando el participante se acerca.
    /// Desaparece al levantar la tapa (con GRIP o con el rayo). No bloquea nada ni es obligatorio.
    /// También anota en el registro de eventos cuándo la tapa pasa a abierta o cerrada.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1LaptopLidHint : MonoBehaviour
    {
        // PROPUESTA – VALIDAR CON CLIENTA: texto del indicador.
        const string Message = "Mantén presionado GRIP para levantar la tapa";

        [SerializeField] Act1LaptopHingeGrabTransformer hinge;
        [SerializeField] Act1LaptopLidGripControl grip;
        [SerializeField] Act1Flow flow;
        [Tooltip("Punto de la laptop sobre el que flota el indicador (centro de la tapa).")]
        [SerializeField] Transform anchor;
        [SerializeField, Min(.5f)] float showDistance = 1.6f;
        [SerializeField, Min(0f)] float height = .13f;
        [SerializeField, Min(.05f)] float fadeSeconds = .3f;

        TextMeshPro label;
        CanvasGroup cardGroup;
        float alpha;
        bool lidWasOpen;
        bool lidKnown;

        public bool Visible => alpha > .05f;
        public float Alpha => alpha;
        public string Text => Message;

        void Awake()
        {
            if (flow == null) flow = FindAnyObjectByType<Act1Flow>();
            var card = FindAnyObjectByType<Act1TransitionCard>();
            if (card != null) cardGroup = card.GetComponent<CanvasGroup>();
            Build();
        }

        void Build()
        {
            var go = new GameObject("Indicador_Tapa", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            label = go.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(.40f, .03f);
            label.fontSize = .085f;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.margin = Vector4.zero;
            label.text = Message;
            label.color = new Color(.92f, .95f, .98f, 0f);
            // Contorno oscuro: legible sobre la mesa clara sin necesitar un fondo.
            label.outlineWidth = .22f;
            label.outlineColor = new Color32(8, 16, 30, 255);
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            go.SetActive(false);
        }

        float LidAngle() => hinge != null ? Quaternion.Angle(hinge.transform.localRotation, Quaternion.identity) : 0f;

        void Update()
        {
            if (hinge == null || label == null) return;

            bool open = LidAngle() > 5f;
            if (!lidKnown || open != lidWasOpen)
            {
                if (lidKnown)
                    SessionRuntime.LogEvent("ACTO1_LAPTOP_TAPA estado=" + (open ? "abierta" : "cerrada") +
                        " t=" + Time.timeSinceLevelLoad.ToString("0.0", CultureInfo.InvariantCulture) + "s");
                lidKnown = true;
                lidWasOpen = open;
            }

            var cam = Camera.main;
            Transform center = anchor != null ? anchor : hinge.transform;
            bool near = false;
            if (cam != null)
            {
                Vector3 d = cam.transform.position - center.position;
                d.y = 0f;
                near = d.magnitude <= showDistance;
            }

            bool cardClear = cardGroup == null || cardGroup.alpha < .02f;
            bool finished = flow != null && flow.Finished;
            bool gripping = grip != null && grip.Gripping;
            bool want = !open && near && cardClear && !finished && !gripping && !GamePause.IsPaused;

            alpha = Mathf.MoveTowards(alpha, want ? 1f : 0f, Time.unscaledDeltaTime / fadeSeconds);
            bool show = alpha > .001f;
            if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
            if (!show) return;

            var c = label.color;
            c.a = alpha * .92f;
            label.color = c;
            // Flota sobre el centro de la tapa y se orienta hacia la cabeza (el texto se lee desde -Z).
            Vector3 position = center.position + Vector3.up * height;
            label.transform.position = position;
            if (cam != null)
            {
                Vector3 away = position - cam.transform.position;
                if (away.sqrMagnitude > .0001f) label.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
        }
    }
}
