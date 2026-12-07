using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrisisVR
{
    /// <summary>Background music that starts in MainMenu and keeps playing through Tutorial.</summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuMusic : MonoBehaviour
    {
        [SerializeField] AudioClip music;
        [SerializeField, Range(0f, 1f)] float volume = 0.12f;

        static MainMenuMusic instance;
        AudioSource source;

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);

            source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.clip = music;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            if (music != null) source.Play();
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "MainMenu" || scene.name == "Tutorial") return;
            if (instance == this) instance = null;
            Destroy(gameObject);
        }
    }
}
