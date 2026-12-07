using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrisisVR.Audio
{
    /// <summary>Plays the institute hallway ambience only while Acto1 is active.</summary>
    public sealed class Act1HallwayAmbience : MonoBehaviour
    {
        const string Act1SceneName = "Acto1";
        const string ClipResourcePath = "Audio/Act1_Hallway_Ambience";
        const float BackgroundVolume = 0.14f;

        static Act1HallwayAmbience instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SyncToScene(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SyncToScene(scene);

        static void SyncToScene(Scene scene)
        {
            if (scene.name == Act1SceneName)
            {
                if (instance != null) return;

                AudioClip clip = Resources.Load<AudioClip>(ClipResourcePath);
                if (clip == null)
                {
                    Debug.LogError($"No se encontró el ambiente de pasillo en Resources/{ClipResourcePath}.");
                    return;
                }

                var host = new GameObject("Act1 Hallway Ambience");
                instance = host.AddComponent<Act1HallwayAmbience>();
                DontDestroyOnLoad(host);

                var source = host.AddComponent<AudioSource>();
                source.clip = clip;
                source.volume = BackgroundVolume;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.priority = 180;
                source.Play();
                return;
            }

            if (instance != null)
            {
                var old = instance;
                instance = null;
                Destroy(old.gameObject);
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
