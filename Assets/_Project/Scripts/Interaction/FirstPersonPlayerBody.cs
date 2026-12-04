using UnityEngine;
using Unity.XR.CoreUtils;

namespace CrisisVR
{
    /// <summary>
    /// Controla el cuerpo en primera persona del jugador reutilizando el prefab CVR_PersonajeBase
    /// bajo el XR Origin:
    /// - Oculta cabeza/rostro/cabello/cuello (y opcionalmente brazos/manos) para no obstruir la cámara ni los mandos.
    /// - Sincroniza posición horizontal, orientación y altura con la cámara VR.
    /// - Reproduce las animaciones existentes del rig (AN_Idle_Stand, AN_Walk, AN_Idle_Sit) al caminar, sentarse y levantarse.
    /// Optimizado para Meta Quest 3 sin asignaciones por frame.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(90)]
    public sealed class FirstPersonPlayerBody : MonoBehaviour
    {
        static readonly int StandStateHash = Animator.StringToHash("AN_Idle_Stand");
        static readonly int WalkStateHash = Animator.StringToHash("AN_Walk");
        static readonly int SitStateHash = Animator.StringToHash("AN_Idle_Sit");

        static readonly string[] HeadPartNames =
        {
            "BASE_Cabeza",
            "ROSTRO_Cara",
            "CABELLO_Casquete",
            "BASE_Cuello"
        };

        static readonly string[] ArmPartNames =
        {
            "BASE_Brazo_Derecho",
            "BASE_Brazo_Izquierdo",
            "BASE_Mano_Derecho",
            "BASE_Mano_Izquierdo"
        };

        [Header("Referencias XR")]
        [SerializeField] XROrigin xrOrigin;
        [SerializeField] Transform head;
        [SerializeField] Act1ArrivalGate arrivalGate;

        [Header("Animación")]
        [SerializeField] Animator animator;
        [SerializeField, Min(0.01f)] float walkSpeedThreshold = 0.15f;
        [SerializeField, Min(0.05f)] float crossFadeDuration = 0.25f;
        [SerializeField, Min(0.1f)] float walkAnimSpeedScale = 0.75f;

        [Header("Calibración de altura y encuadre VR")]
        [Tooltip("Altura aproximada de ojos del modelo base de pie a escala 1.0 (m).")]
        [SerializeField, Min(1.0f)] float modelEyeHeight = 1.46f;
        [Tooltip("Altura aproximada de ojos del modelo base sentado a escala 1.0 (m).")]
        [SerializeField, Min(0.7f)] float modelSeatedEyeHeight = 1.09f;
        [SerializeField] float minHeightScale = 0.95f;
        [SerializeField] float maxHeightScale = 1.02f;
        [Tooltip("Desplazamiento hacia atrás (m) respecto al visor para ver el torso y piernas al mirar abajo.")]
        [SerializeField, Range(0f, 0.25f)] float backOffset = 0.08f;
        [Tooltip("Compensación hacia adelante (m, a escala 1.0) al sentarse, ya que AN_Idle_Sit desplaza la pelvis hacia atrás.")]
        [SerializeField, Range(0f, 0.6f)] float seatedForwardOffset = 0.42f;
        [SerializeField, Min(1f)] float scaleSmoothSpeed = 6f;

        [Header("Visibilidad en primera persona")]
        [SerializeField] bool hideHeadParts = true;
        [SerializeField] bool hideArmParts = true;

        int currentStateHash;
        float currentScale = 1f;
        Vector3 prevOriginPos;
        bool hasPrevPos;

        void Awake()
        {
            ResolveReferences();
            ApplyFirstPersonVisibility();
            ConfigureAnimator();
            CalibrateScaleImmediate();
        }

        void ResolveReferences()
        {
            if (xrOrigin == null)
                xrOrigin = GetComponentInParent<XROrigin>();

            if (head == null && xrOrigin != null && xrOrigin.Camera != null)
                head = xrOrigin.Camera.transform;

            if (arrivalGate == null)
                arrivalGate = FindAnyObjectByType<Act1ArrivalGate>();

            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);
        }

        void ApplyFirstPersonVisibility()
        {
            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;

                bool hide = (hideHeadParts && MatchesAny(r.name, HeadPartNames)) ||
                            (hideArmParts && MatchesAny(r.name, ArmPartNames));

                if (hide)
                {
                    r.enabled = false;
                }
                else
                {
                    // Amplía ligeramente los bounds para que no desaparezcan al mirar hacia los pies.
                    var b = r.localBounds;
                    b.Expand(0.35f);
                    r.localBounds = b;
                }
            }
        }

        static bool MatchesAny(string value, string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (value == candidates[i]) return true;
            }
            return false;
        }

        void ConfigureAnimator()
        {
            if (animator == null) return;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Play(StandStateHash, 0, 0f);
            currentStateHash = StandStateHash;
        }

        void CalibrateScaleImmediate()
        {
            if (xrOrigin == null || head == null) return;
            float headLocalY = xrOrigin.transform.InverseTransformPoint(head.position).y;
            if (headLocalY > 0.5f)
            {
                currentScale = Mathf.Clamp(headLocalY / modelEyeHeight, minHeightScale, maxHeightScale);
                transform.localScale = Vector3.one * currentScale;
            }
            prevOriginPos = xrOrigin.transform.position;
            hasPrevPos = true;
        }

        void LateUpdate()
        {
            if (xrOrigin == null || head == null) return;

            Transform originTf = xrOrigin.transform;
            bool isSeated = arrivalGate != null && arrivalGate.IsSeated;
            Vector3 headLocalPos = originTf.InverseTransformPoint(head.position);

            // Sincroniza la escala con la altura real del usuario:
            // - De pie: ajusta a modelEyeHeight.
            // - Sentado: si la cabeza también bajó a altura de asiento, ajusta a modelSeatedEyeHeight;
            //   si el usuario sigue de pie en la vida real, mantiene la escala de pie para no agrandar el cuerpo.
            if (headLocalPos.y > 0.5f)
            {
                float referenceEyeHeight = isSeated && headLocalPos.y <= modelSeatedEyeHeight * maxHeightScale
                    ? modelSeatedEyeHeight
                    : modelEyeHeight;
                float targetScale = Mathf.Clamp(headLocalPos.y / referenceEyeHeight, minHeightScale, maxHeightScale);
                currentScale = Mathf.Lerp(currentScale, targetScale, Time.deltaTime * scaleSmoothSpeed);
                transform.localScale = Vector3.one * currentScale;
            }

            // Orientación horizontal siguiendo la mirada.
            Vector3 localForward = originTf.InverseTransformDirection(head.forward);
            localForward = Vector3.ProjectOnPlane(localForward, Vector3.up);
            Vector3 forwardDir = localForward.sqrMagnitude > 0.0001f
                ? localForward.normalized
                : transform.localRotation * Vector3.forward;

            transform.localRotation = Quaternion.LookRotation(forwardDir, Vector3.up);

            // Posición horizontal bajo la cámara con un ligero retroceso para encuadrar torso y piernas (pies siempre en el suelo).
            float forwardCompensation = isSeated ? seatedForwardOffset * currentScale : 0f;
            Vector3 targetLocalPos = new Vector3(headLocalPos.x, 0f, headLocalPos.z) + forwardDir * (forwardCompensation - backOffset);
            transform.localPosition = targetLocalPos;

            UpdateAnimationState(originTf.position, isSeated);
        }

        void UpdateAnimationState(Vector3 originPos, bool isSeated)
        {
            if (animator == null) return;

            float speed = 0f;
            if (hasPrevPos && Time.deltaTime > 0.0001f)
            {
                Vector3 delta = originPos - prevOriginPos;
                delta.y = 0f;
                speed = delta.magnitude / Time.deltaTime;
            }
            prevOriginPos = originPos;
            hasPrevPos = true;

            int desiredHash;
            if (isSeated)
            {
                desiredHash = SitStateHash;
                animator.speed = 1f;
            }
            else if (speed >= walkSpeedThreshold)
            {
                desiredHash = WalkStateHash;
                animator.speed = Mathf.Clamp(speed * walkAnimSpeedScale, 0.7f, 1.4f);
            }
            else
            {
                desiredHash = StandStateHash;
                animator.speed = 1f;
            }

            if (desiredHash != currentStateHash)
            {
                currentStateHash = desiredHash;
                animator.CrossFadeInFixedTime(desiredHash, crossFadeDuration, 0);
            }
        }
    }
}
