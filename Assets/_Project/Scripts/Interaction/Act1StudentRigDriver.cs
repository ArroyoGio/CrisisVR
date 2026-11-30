using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): puente entre un alumno de aula y su modelo definitivo con rig (prefab CVR_Est_NN).
    /// No decide nada: solo LEE el estado de <see cref="Act1StudentReturnMotion"/> (IsAway y la posición de la raíz) y
    /// reproduce el clip que corresponde del controller del personaje (AN_Idle_Sit / AN_Idle_Stand / AN_Walk).
    /// La raíz del alumno (nombre, transform, componentes y referencias) no cambia; el modelo vive como hijo.
    /// Sentado, el modelo se desplaza <see cref="seatedLocalPosition"/> para que la pelvis quede sobre el asiento;
    /// de pie o caminando, ese desplazamiento vuelve a cero para que los pies queden en la raíz, como antes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1StudentRigDriver : MonoBehaviour
    {
        enum Pose { Sit, Stand, Walk }

        [Tooltip("Animator del modelo (el hijo 'Model' del prefab del estudiante).")]
        [SerializeField] Animator animator;
        [Tooltip("Raíz del prefab del estudiante (hijo de este alumno).")]
        [SerializeField] Transform visual;
        [Tooltip("Posición local de 'visual' con el alumno sentado (pelvis sobre el asiento).")]
        [SerializeField] Vector3 seatedLocalPosition;
        [SerializeField, Min(.05f)] float walkSpeedThreshold = .3f;
        [SerializeField, Min(0f)] float crossFade = .25f;
        [SerializeField, Min(.1f)] float offsetBlendSeconds = .6f;
        [Tooltip("Añade Act1StudentBlink (parpadeo automático con Exp_Blink) al arrancar.")]
        [SerializeField] bool autoBlink = true;

        static readonly int SitHash = Animator.StringToHash("AN_Idle_Sit");
        static readonly int StandHash = Animator.StringToHash("AN_Idle_Stand");
        static readonly int WalkHash = Animator.StringToHash("AN_Walk");

        Act1StudentReturnMotion motion;
        Pose pose = Pose.Sit;
        Vector3 seatPos, lastPos;
        float speed;
        bool seatingLatched;

        public bool IsSittingPose => pose == Pose.Sit;

        void Awake()
        {
            motion = GetComponent<Act1StudentReturnMotion>();
            seatPos = transform.position;
            lastPos = seatPos;
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (visual == null && animator != null) visual = animator.transform.parent;
            if (visual != null) visual.localPosition = seatedLocalPosition;
            if (animator != null)
            {
                // Ahorra CPU en el casco: sin pantalla no se evalúan los huesos.
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                // Cada alumno arranca en un punto distinto del ciclo para que no se muevan al unísono.
                animator.Play(SitHash, 0, Random.value);
            }
            if (autoBlink && GetComponent<Act1StudentBlink>() == null)
                gameObject.AddComponent<Act1StudentBlink>();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 p = transform.position;
            Vector3 vel = (p - lastPos) / dt;
            vel.y = 0f;
            lastPos = p;
            speed = Mathf.Lerp(speed, vel.magnitude, 1f - Mathf.Exp(-12f * dt));

            Pose target = Pose.Sit;
            if (motion != null && motion.IsAway)
            {
                Vector3 toSeat = seatPos - p;
                toSeat.y = 0f;
                // Volviendo a la silla: cerca de ella, avanzando despacio hacia ella (la marcha normal no cuenta).
                bool returning = toSeat.magnitude < .25f && speed > .02f && speed < walkSpeedThreshold && Vector3.Dot(vel, toSeat) > 0f;
                if (returning) seatingLatched = true;
                // Histéresis: al asentarse la velocidad cae a ~0 y el producto punto deja de cumplirse un cuadro antes de que
                // IsAway pase a falso; sin esto la pose parpadeaba Sit -> Stand -> Sit. Se mantiene Sit mientras siga junto a la silla.
                bool holdSit = seatingLatched && pose == Pose.Sit && toSeat.magnitude < .25f && speed < walkSpeedThreshold;
                target = (returning || holdSit) ? Pose.Sit : (speed > walkSpeedThreshold ? Pose.Walk : Pose.Stand);
            }
            else seatingLatched = false;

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
                float maxStep = seatedLocalPosition.magnitude / offsetBlendSeconds * dt;
                visual.localPosition = Vector3.MoveTowards(visual.localPosition, goal, maxStep);
            }
        }
    }
}
