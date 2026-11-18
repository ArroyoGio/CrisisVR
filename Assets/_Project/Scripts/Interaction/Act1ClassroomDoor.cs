using Unity.XR.CoreUtils;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): puerta del aula con bisagra. Se abre sola cuando el participante se acerca (no hay que
    /// agarrar nada, apto para Meta Quest) y se cierra detrás de él cuando se aleja. Solo mueve la hoja de la puerta:
    /// este componente va en la bisagra (pivote) y la hoja es su hijo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1ClassroomDoor : MonoBehaviour
    {
        [Tooltip("Centro del vano de la puerta, para medir la cercanía. Si está vacío se usa la bisagra.")]
        [SerializeField] Transform sensor;
        [Tooltip("Giro (grados, eje vertical) de la hoja cerrada respecto de la pose abierta con la que está modelada.")]
        [SerializeField] float closedYaw = -90f;
        [SerializeField, Min(.5f)] float openRadius = 2f;
        [Tooltip("Debe ser mayor que Open Radius para que la puerta no vibre al borde.")]
        [SerializeField, Min(1f)] float closeRadius = 3.4f;
        [SerializeField, Min(.2f)] float openDuration = 1f;
        [SerializeField, Min(.2f)] float closeDuration = .8f;
        [SerializeField] bool startClosed = true;
        [SerializeField] AudioClip openClip;
        [SerializeField] AudioClip closeClip;
        [SerializeField, Range(0f, 1f)] float volume = .5f;

        Quaternion openLocal;
        Transform head;
        AudioSource source;
        float progress;   // 0 = cerrada, 1 = abierta
        bool wantOpen;
        bool scripted;
        float nextHeadSearch;

        public float OpenAmount => progress;
        public bool IsOpen => wantOpen;

        /// <summary>
        /// Control externo (Miguel y Rodrigo cruzando la puerta): la deja abierta o cerrada e ignora la cercanía de la cabeza
        /// del participante hasta <see cref="ReleaseControl"/>. Reutiliza el mismo giro y los mismos sonidos.
        /// </summary>
        public void SetOpen(bool open)
        {
            scripted = true;
            if (wantOpen != open) Toggle(open);
        }

        public void ReleaseControl() => scripted = false;

        void Awake()
        {
            openLocal = transform.localRotation;
            wantOpen = !startClosed;
            progress = wantOpen ? 1f : 0f;
            ApplyPose();

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 14f;
        }

        void Update()
        {
            if (!scripted && head == null) FindHead();
            if (!scripted && head != null)
            {
                Vector3 center = sensor != null ? sensor.position : transform.position;
                Vector3 d = head.position - center;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (!wantOpen && sq <= openRadius * openRadius) Toggle(true);
                else if (wantOpen && sq >= closeRadius * closeRadius) Toggle(false);
            }

            float target = wantOpen ? 1f : 0f;
            if (Mathf.Approximately(progress, target)) return;
            progress = Mathf.MoveTowards(progress, target, Time.deltaTime / (wantOpen ? openDuration : closeDuration));
            ApplyPose();
            // Golpe seco justo al cerrarse.
            if (!wantOpen && progress <= 0f) Play(closeClip, 1f, 1f);
        }

        void Toggle(bool open)
        {
            wantOpen = open;
            // Al cerrar se reutiliza el crujido, más grave y más bajo.
            if (open) Play(openClip, 1f, 1f);
            else Play(openClip, .5f, .88f);
        }

        void ApplyPose()
        {
            float ease = Mathf.SmoothStep(0f, 1f, progress);
            transform.localRotation = openLocal * Quaternion.Euler(0f, Mathf.Lerp(closedYaw, 0f, ease), 0f);
        }

        void Play(AudioClip clip, float gain, float pitch)
        {
            if (clip == null || source == null) return;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * gain);
        }

        void FindHead()
        {
            if (Time.unscaledTime < nextHeadSearch) return;
            nextHeadSearch = Time.unscaledTime + 1f;
            var origin = FindAnyObjectByType<XROrigin>();
            if (origin != null && origin.Camera != null) head = origin.Camera.transform;
            else if (Camera.main != null) head = Camera.main.transform;
        }
    }
}
