using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace CrisisVR
{
    /// <summary>Muestra el logo durante la reproducción inicial y abre MainMenu.</summary>
    public sealed class StartupPresentationController : MonoBehaviour
    {
        const float FadeDuration = 0.45f;

        [SerializeField] StartupSoundPlayer startupSound;
        [SerializeField] string mainMenuSceneName = "MainMenu";
        [SerializeField] Canvas transitionCanvas;
        [SerializeField] CanvasGroup transitionGroup;

        static bool hasPresentedThisRun;
        bool skipPresentation;
        Camera followCamera;
        Canvas logoCanvas;
        Coroutine fadeRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForNewRun()
        {
            hasPresentedThisRun = false;
        }

        void Awake()
        {
            if (hasPresentedThisRun)
            {
                skipPresentation = true;
                SceneManager.LoadScene(mainMenuSceneName);
                return;
            }

            hasPresentedThisRun = true;
            if (startupSound == null)
                startupSound = FindFirstObjectByType<StartupSoundPlayer>(FindObjectsInactive.Include);

            if (transitionGroup == null)
                transitionGroup = GetComponentInChildren<CanvasGroup>(true);
            if (transitionCanvas == null && transitionGroup != null)
                transitionCanvas = transitionGroup.GetComponent<Canvas>();

            var logoObject = GameObject.Find("Startup Logo Canvas");
            if (logoObject != null)
                logoCanvas = logoObject.GetComponent<Canvas>();

            if (transitionGroup != null)
            {
                DontDestroyOnLoad(gameObject);
                transitionGroup.alpha = 1f;
                followCamera = FindFirstObjectByType<Camera>();
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void LateUpdate()
        {
            if (transitionCanvas == null) return;
            if (followCamera == null || !followCamera.isActiveAndEnabled)
                followCamera = FindFirstObjectByType<Camera>();
            if (followCamera == null) return;

            Transform canvasTransform = transitionCanvas.transform;
            canvasTransform.SetPositionAndRotation(
                followCamera.transform.position + followCamera.transform.forward * 2f,
                followCamera.transform.rotation);
            canvasTransform.localScale = Vector3.one * 0.001f;
            transitionCanvas.worldCamera = followCamera;

            if (logoCanvas != null)
            {
                Transform logoTransform = logoCanvas.transform;
                logoTransform.SetPositionAndRotation(
                    followCamera.transform.position + followCamera.transform.forward * 2f,
                    followCamera.transform.rotation);
                logoTransform.localScale = Vector3.one * 0.001f;
                logoCanvas.worldCamera = followCamera;
            }
        }

        void Start()
        {
            if (skipPresentation) return;

            if (transitionGroup != null)
                fadeRoutine = StartCoroutine(FadeOverlayTo(0f, FadeDuration));

            if (!hasPresentedThisRun || startupSound == null)
            {
                if (startupSound == null)
                    Debug.LogError("[StartupPresentation] No se encontró el audio de inicio reutilizable.");
                StartCoroutine(LoadMainMenuAfter(3f));
                return;
            }

            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
            StartCoroutine(XRTrackingConfiguration.ConfigureWhenReady(origin));

            // El rig solo se usa para fijar el logo al visor durante la presentación.
            foreach (var provider in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement.ContinuousMoveProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) provider.enabled = false;
            foreach (var provider in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) provider.enabled = false;
            foreach (var provider in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.ContinuousTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) provider.enabled = false;
            foreach (var interactor in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) interactor.enabled = false;
            foreach (var eventSystem in FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) eventSystem.enabled = false;
            foreach (var interactionManager in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.XRInteractionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None)) interactionManager.enabled = false;

            float duration = startupSound.ClipDuration + StartupSoundPlayer.CleanupGraceSeconds;
            StartCoroutine(LoadMainMenuAfter(duration));
        }

        IEnumerator LoadMainMenuAfter(float seconds)
        {
            float fadeOutDuration = transitionGroup != null ? FadeDuration : 0f;
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, seconds - fadeOutDuration));
            if (transitionGroup != null)
                yield return FadeOverlayTo(1f, fadeOutDuration);

            if (Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
                SceneManager.LoadScene(mainMenuSceneName);
            else
            {
                Debug.LogError("[StartupPresentation] No se encontró MainMenu en el build.");
                if (transitionGroup != null)
                    fadeRoutine = StartCoroutine(FadeOverlayTo(0f, FadeDuration));
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != mainMenuSceneName) return;

            followCamera = FindCameraInScene(scene);
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeMenuInThenDestroyOverlay());
        }

        IEnumerator FadeMenuInThenDestroyOverlay()
        {
            yield return FadeOverlayTo(0f, FadeDuration);
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Destroy(gameObject);
        }

        IEnumerator FadeOverlayTo(float targetAlpha, float duration)
        {
            if (transitionGroup == null) yield break;
            float startAlpha = transitionGroup.alpha;
            if (duration <= 0f)
            {
                transitionGroup.alpha = targetAlpha;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                transitionGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
                yield return null;
            }
            transitionGroup.alpha = targetAlpha;
        }

        static Camera FindCameraInScene(Scene scene)
        {
            Camera fallback = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                {
                    if (!camera.isActiveAndEnabled) continue;
                    if (camera.CompareTag("MainCamera")) return camera;
                    if (fallback == null) fallback = camera;
                }
            }
            return fallback;
        }
    }
}
