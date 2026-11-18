using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): puerta de otro salón del pasillo. No es interactiva para el participante: solo la mueve una
    /// persona del pasillo (<see cref="Act1HallwayWalker"/>), que la abre al llegar y la deja cerrar al entrar. Va en la bisagra
    /// (pivote) y la hoja es su hijo. Mientras no está cerrada se apagan sus colliders, así no empuja a quien pasa por el pasillo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1HallwayDoor : MonoBehaviour
    {
        [Tooltip("Giro (grados, eje vertical) de la hoja abierta respecto de la cerrada. El signo depende del lado de la bisagra.")]
        [SerializeField] float openYaw = 80f;
        [SerializeField, Min(.2f)] float openDuration = .9f;
        [SerializeField, Min(.2f)] float closeDuration = .8f;
        [SerializeField] AudioClip openClip;
        [SerializeField] AudioClip closeClip;
        [SerializeField, Range(0f, 1f)] float volume = .35f;

        Quaternion closedLocal;
        Collider[] colliders;
        AudioSource source;
        float progress;   // 0 = cerrada, 1 = abierta
        bool wantOpen;
        bool collidersOn = true;

        public float OpenAmount => progress;
        public bool IsOpen => wantOpen;

        void Awake()
        {
            closedLocal = transform.localRotation;
            colliders = GetComponentsInChildren<Collider>(true);

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 12f;
        }

        public void SetOpen(bool open)
        {
            if (wantOpen == open) return;
            wantOpen = open;
            // Al cerrar se reutiliza el crujido, más grave y más bajo; el golpe seco suena al terminar de cerrarse.
            if (open) Play(openClip, 1f, 1f);
            else Play(openClip, .5f, .88f);
        }

        void Update()
        {
            float target = wantOpen ? 1f : 0f;
            if (Mathf.Approximately(progress, target)) return;
            progress = Mathf.MoveTowards(progress, target, Time.deltaTime / (wantOpen ? openDuration : closeDuration));
            transform.localRotation = closedLocal * Quaternion.Euler(0f, Mathf.Lerp(0f, openYaw, Mathf.SmoothStep(0f, 1f, progress)), 0f);

            if (!wantOpen && progress <= 0f)
            {
                SetColliders(true);
                Play(closeClip, 1f, 1f);
            }
            else if (collidersOn) SetColliders(false);
        }

        void SetColliders(bool on)
        {
            if (collidersOn == on) return;
            collidersOn = on;
            if (colliders == null) return;
            foreach (var c in colliders) if (c != null) c.enabled = on;
        }

        void Play(AudioClip clip, float gain, float pitch)
        {
            if (clip == null || source == null) return;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * gain);
        }
    }
}
