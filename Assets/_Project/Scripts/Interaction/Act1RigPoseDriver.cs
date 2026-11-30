using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Puente entre un personaje que se mueve por código (la raíz camina o baja para sentarse) y su modelo con rig.
    /// No decide nada: solo LEE la posición de la raíz y reproduce AN_Idle_Stand / AN_Walk / AN_Idle_Sit del controller del modelo.
    /// Sentado: el script de movimiento baja la raíz 'seatDrop'; el modelo se desplaza 'seatedLocalPosition' en proporción
    /// a esa bajada para que la pelvis quede sobre el asiento. Con seatDrop = 0 no hay pose sentada (p. ej. personas del pasillo).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1RigPoseDriver : MonoBehaviour
    {
        enum Pose { Sit, Stand, Walk }

        [Tooltip("Animator del modelo (hijo del prefab CVR_*).")]
        [SerializeField] Animator animator;
        [Tooltip("Raíz del prefab del modelo; solo se desplaza si seatDrop > 0.")]
        [SerializeField] Transform visual;
        [Tooltip("Cuánto baja la raíz al sentarse (el mismo valor del script de movimiento). 0 = nunca se sienta.")]
        [SerializeField, Min(0f)] float seatDrop;
        [Tooltip("Altura mundial de la raíz estando de pie.")]
        [SerializeField] float standingWorldY;
        [Tooltip("Desplazamiento local del modelo con el personaje sentado (pelvis sobre el asiento).")]
        [SerializeField] Vector3 seatedLocalPosition;
        [SerializeField, Min(.05f)] float walkSpeedThreshold = .3f;
        [SerializeField, Min(0f)] float crossFade = .25f;

        static readonly int SitHash = Animator.StringToHash("AN_Idle_Sit");
        static readonly int StandHash = Animator.StringToHash("AN_Idle_Stand");
        static readonly int WalkHash = Animator.StringToHash("AN_Walk");
        const float MaxPlausibleSpeed = 6f;

        Pose pose = Pose.Stand;
        Vector3 lastPos;
        float speed;
        bool applied;

        public bool IsSittingPose => pose == Pose.Sit;

        void Awake()
        {
            lastPos = transform.position;
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (visual == null && animator != null) visual = animator.transform.parent;
            // Ahorra CPU en el casco: sin pantalla no se evalúan los huesos.
            if (animator != null) animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 p = transform.position;
            Vector3 vel = (p - lastPos) / dt;
            vel.y = 0f;
            lastPos = p;
            float inst = vel.magnitude;
            if (inst > MaxPlausibleSpeed) inst = 0f; // salto de posición (aparición), no es marcha
            speed = Mathf.Lerp(speed, inst, 1f - Mathf.Exp(-12f * dt));

            float sit = seatDrop > 0f ? Mathf.Clamp01((standingWorldY - p.y) / seatDrop) : 0f;
            Pose target = sit > .5f ? Pose.Sit : (speed > walkSpeedThreshold ? Pose.Walk : Pose.Stand);

            if (seatDrop > 0f && visual != null) visual.localPosition = seatedLocalPosition * sit;

            if (animator == null) return;
            // Modelo oculto (p. ej. persona del pasillo antes de aparecer): al volver a verse se aplica la pose actual.
            if (!animator.isActiveAndEnabled) { applied = false; pose = target; return; }

            int hash = target == Pose.Sit ? SitHash : (target == Pose.Walk ? WalkHash : StandHash);
            if (!applied)
            {
                pose = target;
                animator.Play(hash, 0, Random.value);
                applied = true;
            }
            else if (target != pose)
            {
                pose = target;
                animator.CrossFadeInFixedTime(hash, crossFade);
            }
        }
    }
}
