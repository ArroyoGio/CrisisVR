using UnityEngine;

namespace CrisisVR.Audio
{
    /// <summary>
    /// Emisor de audio espacial 3D no intrusivo y optimizado para Meta Quest 3.
    /// Varía intervalos, tono y volumen para evitar repetición y pausa voces fuera de alcance.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SpatialAmbientEmitter : MonoBehaviour
    {
        [Header("Clips")]
        [SerializeField] private AudioClip[] clips;
        [SerializeField] private bool isLoop = false;

        [Header("Espacialización 3D (Quest 3)")]
        [SerializeField] private float minDistance = 1.5f;
        [SerializeField] private float maxDistance = 12f;
        [SerializeField, Range(0f, 180f)] private float spread = 45f;
        [SerializeField, Range(0, 256)] private int priority = 180;

        [Header("Variación y Temporización")]
        [SerializeField] private float minInterval = 4f;
        [SerializeField] private float maxInterval = 11f;
        [SerializeField, Range(0f, 1f)] private float volumeMin = 0.25f;
        [SerializeField, Range(0f, 1f)] private float volumeMax = 0.45f;
        [SerializeField] private float pitchMin = 0.93f;
        [SerializeField] private float pitchMax = 1.07f;

        [Header("Pasos por movimiento (opcional)")]
        [SerializeField] private bool onlyWhenMoving = false;
        [SerializeField] private float moveThreshold = 0.02f;

        private AudioSource _source;
        private Transform _listenerTransform;
        private float _nextPlayTime;
        private float _nextCullCheckTime;
        private int _lastClipIndex = -1;
        private Vector3 _lastPosition;
        private bool _isCulled;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            ConfigureAudioSource();
            _lastPosition = transform.position;
        }

        private void OnValidate()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source != null) ConfigureAudioSource();
        }

        private void OnEnable()
        {
            CacheListener();
            _lastPosition = transform.position;

            if (isLoop)
            {
                StartLoop();
            }
            else
            {
                _nextPlayTime = Time.time + Random.Range(0.5f, Mathf.Max(0.6f, maxInterval * 0.6f));
            }
        }

        private void Update()
        {
            float now = Time.time;

            if (now >= _nextCullCheckTime)
            {
                _nextCullCheckTime = now + 0.5f;
                UpdateDistanceCulling();
            }

            if (_isCulled || clips == null || clips.Length == 0)
            {
                return;
            }

            if (isLoop)
            {
                if (!_source.isPlaying && _source.clip != null)
                {
                    _source.Play();
                }
                return;
            }

            if (onlyWhenMoving)
            {
                Vector3 currentPos = transform.position;
                float sqrMoved = (currentPos - _lastPosition).sqrMagnitude;
                _lastPosition = currentPos;
                if (sqrMoved < moveThreshold * moveThreshold * Time.deltaTime)
                {
                    return;
                }
            }

            if (now >= _nextPlayTime && !_source.isPlaying)
            {
                PlayRandomClip();
                _nextPlayTime = now + Random.Range(minInterval, Mathf.Max(minInterval, maxInterval));
            }
        }

        private void ConfigureAudioSource()
        {
            _source.playOnAwake = false;
            _source.loop = isLoop;
            _source.spatialBlend = 1.0f;
            _source.rolloffMode = AudioRolloffMode.Logarithmic;
            _source.minDistance = Mathf.Max(0.1f, minDistance);
            _source.maxDistance = Mathf.Max(_source.minDistance + 0.5f, maxDistance);
            _source.dopplerLevel = 0.0f;
            _source.spread = spread;
            _source.priority = priority;
        }

        private void StartLoop()
        {
            if (clips == null || clips.Length == 0 || clips[0] == null) return;
            _source.clip = clips[0];
            _source.loop = true;
            _source.volume = (volumeMin + volumeMax) * 0.5f;
            _source.pitch = 1.0f;
            if (_source.clip.length > 0.1f)
            {
                _source.time = Random.Range(0f, _source.clip.length * 0.9f);
            }
            _source.Play();
        }

        private void PlayRandomClip()
        {
            int idx = PickNonRepeatingIndex();
            AudioClip clip = clips[idx];
            if (clip == null) return;

            _source.pitch = Random.Range(pitchMin, pitchMax);
            float vol = Random.Range(volumeMin, volumeMax);
            _source.PlayOneShot(clip, vol);
        }

        private int PickNonRepeatingIndex()
        {
            if (clips.Length == 1) return 0;
            int idx = Random.Range(0, clips.Length);
            if (idx == _lastClipIndex)
            {
                idx = (idx + Random.Range(1, clips.Length)) % clips.Length;
            }
            _lastClipIndex = idx;
            return idx;
        }

        private void CacheListener()
        {
            if (_listenerTransform != null) return;
            if (Camera.main != null)
            {
                _listenerTransform = Camera.main.transform;
            }
        }

        private void UpdateDistanceCulling()
        {
            if (_listenerTransform == null) CacheListener();
            if (_listenerTransform == null) return;

            float cullDist = maxDistance + 2.5f;
            float sqrDist = (_listenerTransform.position - transform.position).sqrMagnitude;
            bool shouldCull = sqrDist > cullDist * cullDist;

            if (shouldCull == _isCulled) return;
            _isCulled = shouldCull;

            if (isLoop)
            {
                if (_isCulled && _source.isPlaying)
                {
                    _source.Pause();
                }
                else if (!_isCulled && !_source.isPlaying && _source.clip != null)
                {
                    _source.UnPause();
                }
            }
        }
    }
}
