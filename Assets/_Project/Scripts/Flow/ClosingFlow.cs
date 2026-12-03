using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrisisVR
{
    // Cierre con resumen descriptivo, confirmación de guardado y botón de salida visible para el estudiante.
    // En Unity Editor la salida se simula para que probar el flujo no cierre el Editor.
    public sealed class ClosingFlow : MonoBehaviour
    {
        public const float ConductorPanelDelay = 10f;
        public const float FadeSeconds = 1.5f;
        public const float FinalMessageSeconds = 2f;
        const float PanelDistance = 1.6f;
        const float ConductorDrop = .5f;

        [SerializeField] GameObject closingPanel;
        [SerializeField] GameObject conductorPanel;
        [SerializeField] Button newSessionButton;
        [SerializeField] Button exitButton;
        [SerializeField] Button finalizeButton;
        [SerializeField] string firstSceneName = "MainMenu";
        [Tooltip("Coloca los paneles frente a la cabeza del estudiante al empezar el cierre.")]
        [SerializeField] bool placeInFrontOfPlayer = true;
        [Header("Altura del panel")]
        [Tooltip("Pizarra del aula: el panel se coloca a la altura de su centro. Si está vacío se busca un objeto llamado 'Pizarra'.")]
        [SerializeField] Transform boardHeightReference;
        [Tooltip("Ajuste fino de altura en metros respecto a la pizarra.")]
        [SerializeField] float heightOffset = 0f;

        public bool Started { get; private set; }
        public bool ConductorPanelVisible => conductorPanel != null && conductorPanel.activeSelf;
        public string TitleShown { get; private set; }
        public string MessageShown { get; private set; }
        public string SummaryShown { get; private set; }
        public string ConfirmedReportPath { get; private set; }
        public bool ExitRequested { get; private set; }
        public bool FinalizeButtonVisible => finalizeButton != null && finalizeButton.gameObject.activeInHierarchy;
        public string FinalizeButtonText => finalizeButton != null && finalizeButton.GetComponentInChildren<TMP_Text>(true) != null
            ? finalizeButton.GetComponentInChildren<TMP_Text>(true).text
            : string.Empty;

        Coroutine conductorPanelRoutine;

        void Awake()
        {
            if (closingPanel != null) closingPanel.SetActive(false);
            if (conductorPanel != null) conductorPanel.SetActive(false);
            if (newSessionButton != null) newSessionButton.onClick.AddListener(NewSession);
            if (exitButton != null) exitButton.onClick.AddListener(Exit);
        }

        public void Begin()
        {
            if (Started) return;
            Started = true;
            SessionRuntime.LogEvent("CIERRE");
            EnsureFinalizeButton();
            ApplyTexts();
            if (placeInFrontOfPlayer) PlaceInFrontOfPlayer();
            if (closingPanel != null)
            {
                closingPanel.SetActive(true);
                StartCoroutine(FadeIn(closingPanel));
            }
            conductorPanelRoutine = StartCoroutine(ShowConductorPanel());
        }

        // Título y resumen descriptivo: las decisiones salen de los datos ya registrados por los tres actos.
        void ApplyTexts()
        {
            if (closingPanel == null) return;
            var texts = closingPanel.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length >= 2)
            {
                texts[0].text = ClosingTexts.Title;
                SummaryShown = ClosingTexts.BuildSummary(SessionRuntime.Current);
                texts[1].text = SummaryShown;
                texts[0].fontSize = 52f;
                texts[0].horizontalAlignment = HorizontalAlignmentOptions.Center;
                texts[0].verticalAlignment = VerticalAlignmentOptions.Middle;
                texts[0].rectTransform.anchoredPosition = new Vector2(0f, 220f);
                texts[0].rectTransform.sizeDelta = new Vector2(1400f, 100f);
                texts[1].fontSize = 34f;
                texts[1].horizontalAlignment = HorizontalAlignmentOptions.Left;
                texts[1].verticalAlignment = VerticalAlignmentOptions.Top;
                texts[1].margin = new Vector4(45f, 8f, 45f, 8f);
                texts[1].rectTransform.anchoredPosition = new Vector2(0f, 15f);
                texts[1].rectTransform.sizeDelta = new Vector2(1400f, 300f);
            }
            else if (texts.Length == 1)
            {
                SummaryShown = ClosingTexts.BuildSummary(SessionRuntime.Current);
                texts[0].text = ClosingTexts.Title + "\n\n" + SummaryShown;
            }
            TitleShown = ClosingTexts.Title;
            MessageShown = SummaryShown;
        }

        void EnsureFinalizeButton()
        {
            if (closingPanel == null) return;
            if (finalizeButton == null)
            {
                Transform existing = closingPanel.transform.Find("Boton finalizar experiencia");
                if (existing != null) finalizeButton = existing.GetComponent<Button>();
            }

            if (finalizeButton == null)
            {
                var buttonObject = new GameObject("Boton finalizar experiencia", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                buttonObject.transform.SetParent(closingPanel.transform, false);
                var rect = buttonObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(980f, 112f);
                rect.anchoredPosition = new Vector2(0f, -215f);

                var background = buttonObject.GetComponent<Image>();
                background.color = new Color32(16, 111, 128, 255);
                finalizeButton = buttonObject.GetComponent<Button>();
                finalizeButton.targetGraphic = background;
                finalizeButton.navigation = new Navigation { mode = Navigation.Mode.None };

                var labelObject = new GameObject("Texto", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                labelObject.transform.SetParent(buttonObject.transform, false);
                var labelRect = labelObject.GetComponent<RectTransform>();
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = new Vector2(12f, 8f);
                labelRect.offsetMax = new Vector2(-12f, -8f);
                var label = labelObject.GetComponent<TextMeshProUGUI>();
                var existingText = closingPanel.GetComponentInChildren<TMP_Text>(true);
                if (existingText != null) label.font = existingText.font;
                label.text = ClosingTexts.FinalButtonLabel;
                label.fontSize = 40f;
                label.fontStyle = FontStyles.Bold;
                label.color = Color.white;
                label.horizontalAlignment = HorizontalAlignmentOptions.Center;
                label.verticalAlignment = VerticalAlignmentOptions.Middle;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.raycastTarget = false;
            }

            finalizeButton.onClick.RemoveListener(FinalizeExperience);
            finalizeButton.onClick.AddListener(FinalizeExperience);
        }

        void PlaceInFrontOfPlayer()
        {
            var cam = Camera.main;
            if (cam == null || closingPanel == null) return;
            var head = cam.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();
            var rotation = Quaternion.LookRotation(forward, Vector3.up);
            var position = head.position + forward * PanelDistance;
            position.y = ResolvePanelHeight(head.position.y);
            closingPanel.transform.SetPositionAndRotation(position, rotation);
            if (conductorPanel != null)
                conductorPanel.transform.SetPositionAndRotation(position + Vector3.down * ConductorDrop, rotation);
        }
        // Altura del centro de la pizarra; si no existe, usa la altura de la cabeza.
        float ResolvePanelHeight(float fallbackHeight)
        {
            if (boardHeightReference == null)
            {
                var board = GameObject.Find("Pizarra");
                if (board != null) boardHeightReference = board.transform;
            }
            if (boardHeightReference == null) return fallbackHeight + heightOffset;
            var boardRenderer = boardHeightReference.GetComponentInChildren<Renderer>();
            float y = boardRenderer != null ? boardRenderer.bounds.center.y : boardHeightReference.position.y;
            return y + heightOffset;
        }


        static IEnumerator FadeIn(GameObject panel)
        {
            var group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.SmoothStep(0f, 1f, t / FadeSeconds);
                yield return null;
            }
            group.alpha = 1f;
        }

        IEnumerator ShowConductorPanel()
        {
            yield return new WaitForSecondsRealtime(ConductorPanelDelay);
            ShowConductorPanelNow();
        }

        public void ShowConductorPanelNow()
        {
            if (!ExitRequested && conductorPanel != null) conductorPanel.SetActive(true);
        }

        public void NewSession()
        {
            // MainMenu crea la sesión nueva (y su código) al cargarse.
            if (SceneFader.IsLoading) return;
            GamePause.Reset();
            if (Application.CanStreamedLevelBeLoaded(firstSceneName))
                SceneFader.LoadScene(firstSceneName);
            else
                Debug.LogError("No se encontró la escena inicial: " + firstSceneName);
        }

        public void Exit()
        {
            FinalizeExperience();
        }

        public void FinalizeExperience()
        {
            if (ExitRequested) return;

            if (!SessionRuntime.ConfirmAndSaveFinalReport(out string reportPath, out string error))
            {
                Debug.LogError("CrisisVR: no se puede finalizar la experiencia. " + error, this);
                ShowFinalizationError();
                return;
            }

            ConfirmedReportPath = reportPath;
            ExitRequested = true;
            if (conductorPanelRoutine != null) StopCoroutine(conductorPanelRoutine);
            if (conductorPanel != null) conductorPanel.SetActive(false);
            if (finalizeButton != null)
            {
                finalizeButton.onClick.RemoveListener(FinalizeExperience);
                finalizeButton.interactable = false;
                finalizeButton.gameObject.SetActive(false);
            }

            ShowFinalMessage();
            StartCoroutine(QuitAfterFinalMessage());
        }

        void ShowFinalizationError()
        {
            if (closingPanel == null) return;
            var texts = closingPanel.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length > 0) texts[0].text = "No se pudo confirmar el guardado";
            if (texts.Length > 1) texts[1].text = "La experiencia sigue abierta. Inténtalo de nuevo o avisa al profesional que te acompaña.";
        }

        void ShowFinalMessage()
        {
            if (closingPanel == null) return;
            var texts = closingPanel.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length > 0) texts[0].text = ClosingTexts.Title;
            if (texts.Length > 1)
            {
                texts[1].text = ClosingTexts.FinalMessage;
                texts[1].fontSize = 42f;
                texts[1].horizontalAlignment = HorizontalAlignmentOptions.Center;
                texts[1].verticalAlignment = VerticalAlignmentOptions.Middle;
                texts[1].margin = Vector4.zero;
                texts[1].rectTransform.anchoredPosition = new Vector2(0f, -25f);
                texts[1].rectTransform.sizeDelta = new Vector2(1400f, 180f);
            }
            MessageShown = ClosingTexts.FinalMessage;
        }

        IEnumerator QuitAfterFinalMessage()
        {
            yield return new WaitForSecondsRealtime(FinalMessageSeconds);
#if UNITY_EDITOR
            Debug.Log("CrisisVR: cierre simulado en Unity Editor; la aplicación permanece abierta.", this);
            UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_ANDROID
            // En Quest, cerrar la Activity retira CrisisVR y devuelve el control al entorno del sistema.
            // Application.Quit por sí solo no garantiza que el launcher quite la tarea de primer plano.
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity != null)
                        activity.Call("finishAndRemoveTask");
                    else
                        Debug.LogWarning("CrisisVR: no se encontró la Activity actual; se usará Application.Quit().", this);
                }
            }
            catch (AndroidJavaException exception)
            {
                Debug.LogWarning("CrisisVR: finishAndRemoveTask falló; se intenta finish(). " + exception.Message, this);
                try
                {
                    using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                    {
                        if (activity != null) activity.Call("finish");
                    }
                }
                catch (AndroidJavaException fallbackException)
                {
                    Debug.LogError("CrisisVR: tampoco se pudo cerrar la Activity. " + fallbackException.Message, this);
                }
            }

            Debug.Log("CrisisVR: solicitando Application.Quit() en Android/Quest.", this);
            Application.Quit();
#else
            Application.Quit();
#endif
        }
    }
}
