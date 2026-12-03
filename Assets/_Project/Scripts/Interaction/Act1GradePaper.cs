using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): papel con la nota que Miguel entrega al participante durante la retroalimentación.
    ///  1) Cuando Miguel dice la calificación («La calificación es 08 sobre 20») el papel viaja desde su mano hasta el borde de su escritorio,
    ///     delante del participante, con la nota bien visible. Todavía no se puede agarrar.
    ///  2) Cuando Miguel dice «Puedes volver a tu lugar» el papel se puede agarrar (mano cercana o rayo). Mientras se sostiene siempre queda
    ///     orientado hacia los ojos del participante para que la nota se lea.
    ///  3) Si el participante lo suelta sobre su escritorio (o cerca de él) se posa en su sitio; si lo suelta en otro lado cae con la gravedad
    ///     y se puede volver a agarrar. Si por cualquier motivo no cae en el escritorio nunca se pierde: al terminar el Acto 1 desaparece igual que
    ///     la tarjeta grade_card, a la que reemplaza cuando Act1Flow tiene este componente asignado.
    /// No modifica la retroalimentación (Yarn), la corrección ni el desbloqueo del movimiento: solo reacciona a las líneas de Yarn ya existentes.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
    public sealed class Act1GradePaper : MonoBehaviour
    {
        public enum PaperState { Hidden, Offering, Offered, Grabbable, Held, Placed, Retired }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Referencias")]
        [SerializeField] SpeakerPresenter speakers;
        [SerializeField] Renderer[] visuals;
        [Tooltip("Hoja que se tiñe suavemente cuando la mano o el rayo la apuntan.")]
        [SerializeField] Renderer highlightTarget;
        [SerializeField] Collider paperCollider;
        [Header("Recorrido del papel")]
        [Tooltip("De dónde sale el papel: la mano de Miguel sentado en su escritorio.")]
        [SerializeField] Transform handStart;
        [Tooltip("Dónde queda para el participante: el borde del escritorio de Miguel, hacia él.")]
        [SerializeField] Transform offerPoint;
        [Tooltip("Su sitio: el lugar del escritorio del participante donde se posa el papel.")]
        [SerializeField] Transform restPoint;
        [Header("Líneas de Yarn (se comparan con el final del ID, p. ej. «line:0453c58»)")]
        [SerializeField] string gradeLineKey = "0453c58";
        [SerializeField] string returnLineKey = "091d44d";
        [Header("Ajustes")]
        [SerializeField, Min(.2f)] float offerSeconds = 1.1f;
        [SerializeField, Min(0f)] float offerArc = .08f;
        [Tooltip("Distancia (m, en planta) al sitio dentro de la cual, al soltarlo, el papel se posa solo en el escritorio.")]
        [SerializeField, Min(.1f)] float placeRadius = .6f;
        [SerializeField, Min(.1f)] float placeSeconds = .35f;
        [SerializeField, Range(0f, 60f)] float minReadTilt = 15f;
        [SerializeField, Range(30f, 89f)] float maxReadTilt = 75f;
        [SerializeField, Min(1f)] float faceSpeed = 10f;
        [SerializeField] Color hoverTint = new Color(.42f, .76f, .95f);
        [SerializeField, Range(0f, 1f)] float hoverAmount = .45f;

        XRGrabInteractable grab;
        Rigidbody body;
        Camera cam;
        MaterialPropertyBlock block;
        Color baseColor = Color.white;
        PaperState state = PaperState.Hidden;
        Coroutine routine;
        Act1ArrivalGate gate;

        bool carryPending, everGrabbed, everPlaced;

        public PaperState State => state;
        public bool WasOffered => state != PaperState.Hidden;
        public bool CanBeGrabbed => state == PaperState.Grabbable || state == PaperState.Placed;
        public bool IsHeld => state == PaperState.Held;
        public bool EverGrabbed => everGrabbed;
        public bool IsPlacedOnDesk => state == PaperState.Placed;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            block = new MaterialPropertyBlock();
            if (speakers == null) speakers = FindAnyObjectByType<SpeakerPresenter>(FindObjectsInactive.Include);
            if (paperCollider == null) paperCollider = GetComponentInChildren<Collider>(true);
            if (highlightTarget == null && visuals != null && visuals.Length > 0) highlightTarget = visuals[0];
            if (highlightTarget != null && highlightTarget.sharedMaterial != null)
            {
                var m = highlightTarget.sharedMaterial;
                if (m.HasProperty(BaseColorId)) baseColor = m.GetColor(BaseColorId);
                else if (m.HasProperty(ColorId)) baseColor = m.GetColor(ColorId);
            }

            // El papel va en la mano: sigue a la mano en posición, no en giro (el giro lo decide Act1GradePaper para que la nota se lea).
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.trackPosition = true;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            grab.farAttachMode = InteractableFarAttachMode.Near;

            body.useGravity = false;
            body.isKinematic = true;
            SetVisible(false);
            SetGrabbable(false);
        }

        void OnEnable()
        {
            if (speakers != null) speakers.LineStarted += OnLineStarted;
            grab.selectEntered.AddListener(OnSelectEntered);
            grab.selectExited.AddListener(OnSelectExited);
            grab.hoverEntered.AddListener(OnHoverEntered);
            grab.hoverExited.AddListener(OnHoverExited);
        }

        void OnDisable()
        {
            if (speakers != null) speakers.LineStarted -= OnLineStarted;
            if (grab == null) return;
            grab.selectEntered.RemoveListener(OnSelectEntered);
            grab.selectExited.RemoveListener(OnSelectExited);
            grab.hoverEntered.RemoveListener(OnHoverEntered);
            grab.hoverExited.RemoveListener(OnHoverExited);
        }

        // ---- API (Act1Flow y pruebas) ------------------------------------------------------------------------------

        /// <summary>Miguel entrega el papel: viaja de su mano al borde de su escritorio. Aún no se puede agarrar.</summary>
        public void Offer()
        {
            if (state != PaperState.Hidden) return;
            state = PaperState.Offering;
            SetVisible(true);
            SetGrabbable(false);
            SetPaperTint(0f);
            Transform start = handStart != null ? handStart : offerPoint;
            Transform end = offerPoint != null ? offerPoint : transform;
            if (start != null) transform.SetPositionAndRotation(start.position, start.rotation);
            SessionRuntime.LogEvent("ACTO1_PAPEL_ENTREGADO nota=08/20");
            StartRoutine(OfferRoutine(end));
        }

        /// <summary>Miguel dijo que puede volver a su lugar: desde ahora el papel se puede agarrar y llevar.</summary>
        public void EnableCarry()
        {
            if (state == PaperState.Retired || state == PaperState.Held) return;
            if (state == PaperState.Hidden) Offer();
            if (state == PaperState.Offering) { carryPending = true; return; }
            if (state == PaperState.Offered) BecomeGrabbable();
        }

        /// <summary>Respaldo de Act1Flow al acabar la retroalimentación: si las líneas de Yarn no activaron el papel, se activa aquí.</summary>
        public void EnsureReadyToCarry() => EnableCarry();

        /// <summary>Fin del Acto 1: el papel desaparece (igual que la tarjeta grade_card) aunque se esté sosteniendo.</summary>
        public void Retire()
        {
            if (state == PaperState.Retired) return;
            StopRoutine();
            if (state == PaperState.Held && grab.interactionManager != null)
                grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            state = PaperState.Retired;
            SetGrabbable(false);
            body.useGravity = false;
            body.isKinematic = true;
            SetVisible(false);
            SessionRuntime.LogEvent("ACTO1_PAPEL_RETIRADO agarrado=" + everGrabbed + " en_escritorio=" + everPlaced);
        }

        // ---- Líneas de Yarn ----------------------------------------------------------------------------------------

        void OnLineStarted(string textId, string speaker)
        {
            if (string.IsNullOrEmpty(textId)) return;
            if (!string.IsNullOrEmpty(gradeLineKey) && textId.EndsWith(gradeLineKey)) Offer();
            else if (!string.IsNullOrEmpty(returnLineKey) && textId.EndsWith(returnLineKey)) EnableCarry();
        }

        // ---- Entrega ------------------------------------------------------------------------------------------------

        IEnumerator OfferRoutine(Transform end)
        {
            yield return Glide(end.position, end.rotation, offerSeconds, offerArc);
            state = PaperState.Offered;
            if (carryPending) BecomeGrabbable();
            routine = null;
        }

        void BecomeGrabbable()
        {
            carryPending = false;
            state = PaperState.Grabbable;
            SetGrabbable(true);
            SessionRuntime.LogEvent("ACTO1_PAPEL_LISTO_PARA_LLEVAR");
        }

        // ---- Agarrar / soltar ---------------------------------------------------------------------------------------

        void OnSelectEntered(SelectEnterEventArgs _)
        {
            if (state == PaperState.Retired) return;
            StopRoutine();
            state = PaperState.Held;
            body.useGravity = false;
            body.isKinematic = true;
            SetPaperTint(0f);
            if (!everGrabbed)
            {
                everGrabbed = true;
                SessionRuntime.LogEvent("ACTO1_PAPEL_AGARRADO");
            }
        }

        void OnSelectExited(SelectExitEventArgs _)
        {
            if (state != PaperState.Held) return;
            // XRI restaura el Rigidbody al soltar; se decide un cuadro después para no pelear con él.
            StartRoutine(ReleaseRoutine());
        }

IEnumerator ReleaseRoutine()
        {
            yield return null;
            if (state == PaperState.Retired) yield break;
            // Sentado en su pupitre: el papel SIEMPRE se posa en su mesa, sin importar desde dónde, a qué altura ni con qué fuerza se suelte.
            // Fuera del asiento, solo se posa solo si se suelta cerca del escritorio.
            if (PlayerIsSeated() || NearRest())
            {
                yield return PlaceOnDesk();
                yield break;
            }
            // Suelto en otro sitio: cae con la gravedad y se puede volver a agarrar.
            state = PaperState.Grabbable;
            body.isKinematic = false;
            body.useGravity = true;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            routine = null;
        }

        bool NearRest()
        {
            if (restPoint == null) return false;
            Vector3 d = transform.position - restPoint.position;
            float height = d.y;
            d.y = 0f;
            return d.magnitude <= placeRadius && height > -.2f && height < .7f;
        }

bool PlayerIsSeated()
        {
            if (restPoint == null) return false;
            if (gate == null) gate = FindAnyObjectByType<Act1ArrivalGate>(FindObjectsInactive.Include);
            if (gate != null) return gate.IsSeated;
            // Sin la puerta de llegada en la escena: la cabeza sobre su pupitre cuenta como sentado.
            if (cam == null) cam = Camera.main;
            if (cam == null) return false;
            Vector3 d = cam.transform.position - restPoint.position;
            d.y = 0f;
            return d.magnitude <= 1.2f;
        }


IEnumerator PlaceOnDesk()
        {
            body.useGravity = false;
            body.isKinematic = true;
            // Arco proporcional a la distancia: el papel pasa por encima de la laptop en lugar de atravesarla.
            float arc = Mathf.Clamp(Vector3.Distance(transform.position, restPoint.position) * .2f, .04f, .2f);
            yield return Glide(restPoint.position, restPoint.rotation, placeSeconds, arc);
            state = PaperState.Placed;
            if (!everPlaced)
            {
                everPlaced = true;
                SessionRuntime.LogEvent("ACTO1_PAPEL_EN_ESCRITORIO_PARTICIPANTE");
            }
            routine = null;
        }

        void Update()
        {
            // Red de seguridad: un papel que se cae del aula vuelve a su sitio.
            if (state == PaperState.Grabbable && !body.isKinematic && transform.position.y < -.5f && restPoint != null)
            {
                body.linearVelocity = Vector3.zero;
                body.isKinematic = true;
                StartRoutine(PlaceOnDesk());
            }
        }

        void LateUpdate()
        {
            if (state != PaperState.Held) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position - transform.position;
            Vector3 flat = new Vector3(-eye.x, 0f, -eye.z);
            if (flat.sqrMagnitude < .0001f) return;
            float horizontal = new Vector2(eye.x, eye.z).magnitude;
            float elevation = Mathf.Atan2(eye.y, Mathf.Max(horizontal, .01f)) * Mathf.Rad2Deg;
            float tilt = Mathf.Clamp(elevation, minReadTilt, maxReadTilt);
            // La cara con la nota (-Z local) mira a los ojos; la parte de arriba de la hoja queda hacia arriba.
            Quaternion target = Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(tilt, 0f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-faceSpeed * Time.deltaTime));
        }

        // ---- Resaltado suave al apuntarlo ----------------------------------------------------------------------------

        void OnHoverEntered(HoverEnterEventArgs _)
        {
            if (CanBeGrabbed) SetPaperTint(hoverAmount);
        }

        void OnHoverExited(HoverExitEventArgs _)
        {
            SetPaperTint(0f);
        }

        void SetPaperTint(float amount)
        {
            if (highlightTarget == null || block == null) return;
            Color c = Color.Lerp(baseColor, hoverTint, amount);
            highlightTarget.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            highlightTarget.SetPropertyBlock(block);
        }

        // ---- Utilidades -----------------------------------------------------------------------------------------------

        IEnumerator Glide(Vector3 toPos, Quaternion toRot, float seconds, float arc)
        {
            Vector3 fromPos = transform.position;
            Quaternion fromRot = transform.rotation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                Vector3 p = Vector3.Lerp(fromPos, toPos, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc);
                transform.SetPositionAndRotation(p, Quaternion.Slerp(fromRot, toRot, k));
                yield return null;
            }
            transform.SetPositionAndRotation(toPos, toRot);
        }

        void SetVisible(bool value)
        {
            if (visuals == null) return;
            foreach (var r in visuals) if (r != null) r.enabled = value;
        }

        void SetGrabbable(bool value)
        {
            if (paperCollider != null) paperCollider.enabled = value;
            if (grab != null) grab.enabled = value;
        }

        void StartRoutine(IEnumerator r)
        {
            StopRoutine();
            routine = StartCoroutine(r);
        }

        void StopRoutine()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
        }
    }
}
