using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): puente entre un adulto del aula (Miguel) y su modelo definitivo con rig (prefab CVR_Miguel).
    /// No decide nada: solo LEE el estado de <see cref="Act1MiguelDeskRoutine"/> (IsSeated) y el movimiento de la raíz, y reproduce el
    /// clip que corresponde (AN_Idle_Sit / AN_Idle_Stand / AN_Walk). La raíz de Miguel (nombre, transform, componentes y referencias)
    /// no cambia; el modelo vive como hijo.
    /// Act1MiguelDeskRoutine baja la raíz <see cref="rootDrop"/> metros al sentarlo (para sus cápsulas); aquí esa bajada se compensa en
    /// el hijo visual, porque el clip AN_Idle_Sit ya baja la cadera. Sentado, el modelo se desplaza <see cref="seatedLocalPosition"/>
    /// para que la pelvis quede sobre el asiento.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1ProfessorRigDriver : MonoBehaviour
    {
        enum Pose { Sit, Stand, Walk }

        [Tooltip("Animator del modelo (el hijo 'Model' del prefab).")]
        [SerializeField] Animator animator;
        [Tooltip("Raíz del prefab del modelo (hijo de este objeto).")]
        [SerializeField] Transform visual;
        [Tooltip("Posición local de 'visual' con el personaje sentado (pelvis sobre el asiento).")]
        [SerializeField] Vector3 seatedLocalPosition;
        [Tooltip("Metros que Act1MiguelDeskRoutine baja la raíz al sentarlo (seatDrop). 0 si no hay rutina de escritorio.")]
        [SerializeField, Min(0f)] float rootDrop = .4f;
        [SerializeField, Min(.05f)] float walkSpeedThreshold = .25f;
        [SerializeField, Min(0f)] float crossFade = .4f;
        [SerializeField, Min(.1f)] float offsetBlendSeconds = .6f;

        static readonly int SitHash = Animator.StringToHash("AN_Idle_Sit");
        static readonly int StandHash = Animator.StringToHash("AN_Idle_Stand");
        static readonly int WalkHash = Animator.StringToHash("AN_Walk");

        Act1MiguelDeskRoutine desk;
        Pose pose = Pose.Stand;
        Vector3 lastPos, seatXZ;
        float speed, vy, baseY;
        bool started;

        public bool IsSittingPose => pose == Pose.Sit;

        void Awake()
        {
            desk = GetComponent<Act1MiguelDeskRoutine>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (visual == null && animator != null) visual = animator.transform.parent;
            if (animator != null) animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        void Begin()
        {
            started = true;
            Vector3 p = transform.position;
            lastPos = p;
            bool seated = desk != null && desk.IsSeated;
            baseY = p.y + (seated ? rootDrop : 0f);
            pose = seated ? Pose.Sit : Pose.Stand;
            seatXZ = seated ? seatedLocalPosition : Vector3.zero;
            if (visual != null) visual.localPosition = new Vector3(seatXZ.x, Mathf.Max(0f, baseY - p.y), seatXZ.z);
            if (animator != null) animator.Play(pose == Pose.Sit ? SitHash : StandHash, 0, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (!started) { Begin(); return; }

            Vector3 p = transform.position;
            Vector3 vel = (p - lastPos) / dt;
            lastPos = p;
            float vyNow = vel.y;
            vel.y = 0f;
            speed = Mathf.Lerp(speed, vel.magnitude, 1f - Mathf.Exp(-12f * dt));
            vy = Mathf.Lerp(vy, vyNow, 1f - Mathf.Exp(-12f * dt));

            float drop = baseY - p.y;
            Pose target;
            if (desk != null && desk.IsSeated) target = Pose.Sit;
            else if (drop > .03f && vy < -.02f) target = Pose.Sit;           // sentándose
            else target = speed > walkSpeedThreshold ? Pose.Walk : Pose.Stand;

            if (target != pose)
            {
                pose = target;
                if (animator != null)
                {
                    int hash = pose == Pose.Sit ? SitHash : (pose == Pose.Walk ? WalkHash : StandHash);
                    animator.CrossFadeInFixedTime(hash, crossFade);
                }
            }

            if (visual != null)
            {
                Vector3 goal = pose == Pose.Sit ? seatedLocalPosition : Vector3.zero;
                float maxStep = Mathf.Max(.01f, seatedLocalPosition.magnitude) / offsetBlendSeconds * dt;
                seatXZ = Vector3.MoveTowards(seatXZ, goal, maxStep);
                visual.localPosition = new Vector3(seatXZ.x, Mathf.Max(0f, drop), seatXZ.z);
            }
        }
    }
}
