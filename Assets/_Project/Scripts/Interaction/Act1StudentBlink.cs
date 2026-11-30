using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Parpadeo automático de un estudiante con la Shape Key Exp_Blink de ROSTRO_Cara.
    ///
    /// - Cada estudiante tiene su propio temporizador aleatorio (intervalo, duración y ritmo propios), de modo
    ///   que no cierran los ojos a la vez. Hay un pequeño porcentaje de parpadeos dobles.
    /// - Se escribe en LateUpdate: los clips AN_* fijan Exp_Blink = 0 en cada fotograma, así que escribir antes
    ///   del Animator lo anularía (mismo criterio que CVRFaceExpressions).
    /// - Coste mínimo para Quest: sin asignaciones, sin corrutinas, índice de la Shape Key en caché, y solo
    ///   se llama a SetBlendShapeWeight mientras dura el parpadeo (~5 % del tiempo). No inicia parpadeos si la
    ///   cara no está en pantalla.
    /// - Reutiliza CVRFaceExpressions (renderer de la cara y su nombre). No toca mallas, rig ni animaciones.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(110)] // después de CVRFaceExpressions (100) y del Animator
    public sealed class Act1StudentBlink : MonoBehaviour
    {
        public const string BlinkKey = "Exp_Blink";

        [Header("Cadencia")]
        [Tooltip("Segundos entre parpadeos (mín, máx). Cada estudiante lo escala por un factor propio 0.85-1.25.")]
        [SerializeField] Vector2 interval = new Vector2(2.4f, 6f);
        [SerializeField, Range(0f, .5f)] float doubleBlinkChance = .12f;

        [Header("Duración (s)")]
        [SerializeField] Vector2 closeTime = new Vector2(.07f, .10f);
        [SerializeField] Vector2 holdTime = new Vector2(.02f, .05f);
        [SerializeField] Vector2 openTime = new Vector2(.14f, .20f);
        [Tooltip("Peso máximo de Exp_Blink (0-100).")]
        [SerializeField, Range(0f, 100f)] float peakWeight = 100f;

        [Header("Rendimiento")]
        [Tooltip("Solo inicia un parpadeo si la cara está en pantalla.")]
        [SerializeField] bool onlyWhenVisible = true;

        enum Phase { Idle, Closing, Holding, Opening }

        SkinnedMeshRenderer face;
        int blinkIndex = -1;
        Phase phase = Phase.Idle;
        float timer, t, dClose, dHold, dOpen, personality = 1f, wrote;
        bool doubleNext, skipVisibility, started;

        /// <summary>true mientras dura un parpadeo.</summary>
        public bool IsBlinking => phase != Phase.Idle;
        /// <summary>Peso 0-100 escrito en el último fotograma de parpadeo.</summary>
        public float CurrentWeight => wrote;

        void Start()
        {
            started = true;
            personality = Random.Range(.85f, 1.25f);
            if (!Resolve())
            {
                Debug.LogWarning("[Act1StudentBlink] No se encontró ROSTRO_Cara/" + BlinkKey + " en " + name, this);
                enabled = false;
                return;
            }
            Schedule(true);
        }

        void OnEnable()
        {
            if (started && blinkIndex >= 0) Schedule(false);
        }

        void OnDisable()
        {
            // Si se desactiva a mitad de un parpadeo, no dejar los ojos cerrados.
            if (face != null && blinkIndex >= 0 && wrote > 0f) face.SetBlendShapeWeight(blinkIndex, 0f);
            wrote = 0f;
            phase = Phase.Idle;
        }

        bool Resolve()
        {
            var fx = GetComponentInChildren<CVRFaceExpressions>(true);
            if (fx != null) face = fx.Face;
            if (face == null)
            {
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.name == CVRFaceExpressions.FaceRendererName) { face = r; break; }
            }
            blinkIndex = (face != null && face.sharedMesh != null) ? face.sharedMesh.GetBlendShapeIndex(BlinkKey) : -1;
            return blinkIndex >= 0;
        }

        void Schedule(bool first)
        {
            float hi = interval.y * personality;
            timer = first ? Random.Range(.2f, hi) : Random.Range(interval.x * personality, hi);
            phase = Phase.Idle;
            t = 0f;
        }

        /// <summary>Inicia un parpadeo ahora (útil para diálogos o pruebas).</summary>
        public void BlinkNow()
        {
            if (blinkIndex >= 0 && phase == Phase.Idle) timer = 0f;
            skipVisibility = true;
        }

        void Begin()
        {
            dClose = Random.Range(closeTime.x, closeTime.y);
            dHold = Random.Range(holdTime.x, holdTime.y);
            dOpen = Random.Range(openTime.x, openTime.y);
            doubleNext = Random.value < doubleBlinkChance;
            skipVisibility = false;
            phase = Phase.Closing;
            t = 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (phase == Phase.Idle)
            {
                timer -= dt;
                if (timer > 0f) return;
                if (onlyWhenVisible && !skipVisibility && !face.isVisible)
                {
                    timer = Random.Range(.2f, 1.5f); // reprograma escalonado: evita parpadeos simultáneos al volver a verse
                    return;
                }
                Begin();
            }

            float w;
            t += dt;
            switch (phase)
            {
                case Phase.Closing:
                    w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dClose));
                    if (t >= dClose) { phase = Phase.Holding; t = 0f; }
                    break;
                case Phase.Holding:
                    w = 1f;
                    if (t >= dHold) { phase = Phase.Opening; t = 0f; }
                    break;
                default: // Opening
                    w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dOpen));
                    if (t >= dOpen)
                    {
                        w = 0f;
                        if (doubleNext) { doubleNext = false; phase = Phase.Idle; timer = Random.Range(.12f, .22f); skipVisibility = true; }
                        else Schedule(false);
                    }
                    break;
            }
            wrote = w * peakWeight;
            face.SetBlendShapeWeight(blinkIndex, wrote);
        }
    }
}
