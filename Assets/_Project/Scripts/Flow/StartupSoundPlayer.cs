using UnityEngine;

namespace CrisisVR
{
    /// <summary>Reproduce la identidad sonora una vez por inicio de la aplicación.</summary>
    [DisallowMultipleComponent]
    public sealed class StartupSoundPlayer : MonoBehaviour
    {
        [SerializeField] AudioClip startupClip;
        [SerializeField, Range(0f, 1f)] float volume = 0.42f;

        static bool hasPlayedThisRun;
        AudioSource source;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForNewRun()
        {
            hasPlayedThisRun = false;
        }

        void Awake()
        {
            if (hasPlayedThisRun)
            {
                Destroy(gameObject);
                return;
            }

            hasPlayedThisRun = true;
            source = GetComponent<AudioSource>();
            if (startupClip == null || source == null)
            {
                Debug.LogWarning("[StartupSoundPlayer] Falta el clip o AudioSource del sonido de inicio.");
                Destroy(gameObject);
                return;
            }

            // El emisor vive solo durante la cola del sonido, incluso al cambiar de escena.
            transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);

            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.clip = startupClip;
            source.Play();

            Debug.Log("[StartupSoundPlayer] Reproduciendo CrisisVR_Startup una vez al iniciar.");
            Destroy(gameObject, startupClip.length + 0.1f);
        }
    }
}
