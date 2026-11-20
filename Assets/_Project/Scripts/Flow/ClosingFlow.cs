using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrisisVR
{
    // Cierre: pantalla final «CRISIS VR — Experiencia completada» sin puntajes, calificaciones ni diagnósticos.
    // Los textos salen de ClosingTexts (única fuente). El panel aparece frente al estudiante con una entrada suave.
    // A los 10 s aparece el panel de quien conduce la sesión con NUEVA SESIÓN o SALIR (propuesta V-14).
    public sealed class ClosingFlow : MonoBehaviour
    {
        public const float ConductorPanelDelay = 10f;
        public const float FadeSeconds = 1.5f;
        const float PanelDistance = 1.6f;
        const float ConductorDrop = .5f;

        [SerializeField] GameObject closingPanel;
        [SerializeField] GameObject conductorPanel;
        [SerializeField] Button newSessionButton;
        [SerializeField] Button exitButton;
        [SerializeField] string firstSceneName = "MainMenu";
        [Tooltip("Coloca los paneles frente a la cabeza del estudiante al empezar el cierre.")]
        [SerializeField] bool placeInFrontOfPlayer = true;

        public bool Started { get; private set; }
        public bool ConductorPanelVisible => conductorPanel != null && conductorPanel.activeSelf;
        public string TitleShown { get; private set; }
        public string MessageShown { get; private set; }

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
            ApplyTexts();
            if (placeInFrontOfPlayer) PlaceInFrontOfPlayer();
            if (closingPanel != null)
            {
                closingPanel.SetActive(true);
                StartCoroutine(FadeIn(closingPanel));
            }
            StartCoroutine(ShowConductorPanel());
        }

        // El título y el mensaje salen siempre de ClosingTexts, aunque la escena traiga otro texto de una versión anterior.
        void ApplyTexts()
        {
            if (closingPanel == null) return;
            var texts = closingPanel.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length >= 2)
            {
                texts[0].text = ClosingTexts.Title;
                texts[1].text = ClosingTexts.Message;
            }
            else if (texts.Length == 1)
            {
                texts[0].text = ClosingTexts.Title + "\n" + ClosingTexts.Message;
            }
            TitleShown = ClosingTexts.Title;
            MessageShown = ClosingTexts.Message;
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
            closingPanel.transform.SetPositionAndRotation(position, rotation);
            if (conductorPanel != null)
                conductorPanel.transform.SetPositionAndRotation(position + Vector3.down * ConductorDrop, rotation);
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
            if (conductorPanel != null) conductorPanel.SetActive(true);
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
            Debug.Log("CrisisVR: salida solicitada desde el panel de cierre.");
            Application.Quit();
        }
    }
}
