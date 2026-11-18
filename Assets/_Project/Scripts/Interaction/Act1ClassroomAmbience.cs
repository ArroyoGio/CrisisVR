using UnityEngine;
using Unity.XR.CoreUtils;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): sonido ambiente suave del aula. Un murmullo continuo (2D, un solo AudioSource en bucle)
    /// que se oye fuerte dentro del aula, se apaga con la distancia en el pasillo y queda amortiguado mientras la puerta
    /// está cerrada; más pequeños sonidos puntuales (lápiz, silla, papel) en posiciones fijas del aula.
    /// Coste mínimo: sin animator, sin asignaciones por fotograma; un AudioSource por emisor.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1ClassroomAmbience : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Emitter
        {
            public string label;
            public Transform at;
            public AudioClip clip;
            [Min(1f)] public float minInterval = 8f;
            [Min(1f)] public float maxInterval = 20f;
            [Range(0f, 1f)] public float volume = .3f;
            [HideInInspector] public AudioSource source;
            [HideInInspector] public float timer;
        }

        [SerializeField] AudioClip roomLoop;
        [SerializeField, Range(0f, 1f)] float roomVolume = .14f;
        [Tooltip("Mitad del largo y ancho del aula (X, Z), centrada en este objeto.")]
        [SerializeField] Vector2 roomHalfSize = new Vector2(6.6f, 5.3f);
        [Tooltip("Distancia fuera del aula a la que el murmullo se apaga por completo.")]
        [SerializeField, Min(1f)] float fadeDistance = 18f;
        [Tooltip("Para amortiguar el murmullo mientras la puerta está cerrada (opcional).")]
        [SerializeField] Act1ClassroomDoor door;
        [SerializeField] Emitter[] emitters;

        AudioSource tone;
        Transform head;
        float nextHeadSearch;

        void Awake()
        {
            tone = gameObject.AddComponent<AudioSource>();
            tone.clip = roomLoop;
            tone.loop = true;
            tone.spatialBlend = 0f;
            tone.playOnAwake = false;
            tone.volume = 0f;
            if (roomLoop != null) tone.Play();

            if (emitters == null) return;
            foreach (var e in emitters)
            {
                if (e == null || e.clip == null) continue;
                var host = e.at != null ? e.at.gameObject : gameObject;
                e.source = host.AddComponent<AudioSource>();
                e.source.playOnAwake = false;
                e.source.spatialBlend = 1f;
                e.source.rolloffMode = AudioRolloffMode.Linear;
                e.source.minDistance = 1f;
                e.source.maxDistance = 10f;
                e.timer = Random.Range(e.minInterval * .3f, e.maxInterval);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateRoomTone(dt);
            if (GamePause.IsPaused || emitters == null) return;
            foreach (var e in emitters)
            {
                if (e == null || e.source == null) continue;
                e.timer -= dt;
                if (e.timer > 0f) continue;
                e.timer = Random.Range(e.minInterval, Mathf.Max(e.minInterval, e.maxInterval));
                e.source.pitch = Random.Range(.94f, 1.06f);
                e.source.PlayOneShot(e.clip, e.volume);
            }
        }

        void UpdateRoomTone(float dt)
        {
            if (head == null) FindHead();
            float target = roomVolume;
            if (head != null)
            {
                Vector3 p = head.position - transform.position;
                float dx = Mathf.Max(0f, Mathf.Abs(p.x) - roomHalfSize.x);
                float dz = Mathf.Max(0f, Mathf.Abs(p.z) - roomHalfSize.y);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > 0f)
                {
                    float fall = Mathf.Clamp01(1f - d / fadeDistance);
                    float muffle = door != null ? Mathf.Lerp(.35f, 1f, door.OpenAmount) : 1f;
                    target = roomVolume * fall * fall * muffle;
                }
            }
            tone.volume = Mathf.MoveTowards(tone.volume, target, dt * .25f);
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
