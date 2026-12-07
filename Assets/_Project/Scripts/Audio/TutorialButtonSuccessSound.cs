using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrisisVR
{
    /// <summary>Plays a short positive chime for selectable UI buttons in MainMenu and Tutorial.</summary>
    [DisallowMultipleComponent]
    public sealed class TutorialButtonSuccessSound : MonoBehaviour
    {
        [SerializeField] AudioClip successClip;
        [SerializeField, Range(0f, 1f)] float volume = 0.65f;

        const string MainMenuSceneName = "MainMenu";
        const string TutorialSceneName = "Tutorial";
        readonly List<Button> hookedButtons = new List<Button>();
        static TutorialButtonSuccessSound instance;
        static AudioClip sharedSuccessClip;
        AudioSource source;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InstallForMenuAndTutorial()
        {
            SceneManager.sceneLoaded -= OnSceneLoadedStatic;
            SceneManager.sceneLoaded += OnSceneLoadedStatic;
            OnSceneLoadedStatic(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoadedStatic(Scene scene, LoadSceneMode mode)
        {
            if (!IsTargetScene(scene)) return;
            if (sharedSuccessClip == null)
            {
                sharedSuccessClip = Resources.Load<AudioClip>("Audio/Tutorial_Correct_Chime");
                if (sharedSuccessClip != null) sharedSuccessClip.LoadAudioData();
            }
            if (sharedSuccessClip == null)
            {
                Debug.LogWarning("No se encontró Resources/Audio/Tutorial_Correct_Chime para el feedback de los botones.");
                return;
            }

            if (instance != null)
            {
                instance.HookButtons(scene);
                return;
            }

            var soundObject = new GameObject("TutorialButtonSuccessSound");
            SceneManager.MoveGameObjectToScene(soundObject, scene);
            soundObject.AddComponent<TutorialButtonSuccessSound>();
        }

        static bool IsTargetScene(Scene scene) =>
            scene.name == MainMenuSceneName || scene.name == TutorialSceneName;

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            if (successClip != null) sharedSuccessClip = successClip;
            if (sharedSuccessClip == null)
            {
                sharedSuccessClip = Resources.Load<AudioClip>("Audio/Tutorial_Correct_Chime");
                if (sharedSuccessClip != null) sharedSuccessClip.LoadAudioData();
            }
            Initialize(gameObject.scene);
        }

        void Initialize(Scene tutorialScene)
        {
            DontDestroyOnLoad(gameObject);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = volume;

            HookButtons(tutorialScene);
        }

        void HookButtons(Scene scene)
        {
            if (!scene.IsValid()) return;
            foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (button.gameObject.scene != scene || hookedButtons.Contains(button)) continue;
                button.onClick.AddListener(PlaySuccess);
                hookedButtons.Add(button);
            }
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnDestroy()
        {
            if (instance == this) instance = null;
            foreach (var button in hookedButtons)
                if (button != null) button.onClick.RemoveListener(PlaySuccess);
            hookedButtons.Clear();
        }

        void PlaySuccess()
        {
            if (sharedSuccessClip != null && source != null) source.PlayOneShot(sharedSuccessClip);
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsTargetScene(scene)) HookButtons(scene);
            for (int i = hookedButtons.Count - 1; i >= 0; i--)
            {
                if (hookedButtons[i] != null) continue;
                hookedButtons.RemoveAt(i);
            }
        }
    }
}
