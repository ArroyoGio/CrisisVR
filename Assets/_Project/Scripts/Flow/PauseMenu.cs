using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Yarn.Unity;
using UnityEngine.XR;

namespace CrisisVR
{
    // Botón Menú del control izquierdo (o Escape en el Editor): pausa los actos.
    // CONTINUAR reanuda en el mismo punto; TERMINAR SESIÓN escribe un reporte «Interrumpida»
    // y vuelve a la pantalla inicial con un código de sesión nuevo.
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Button continueButton;
        [SerializeField] Button endSessionButton;
        [SerializeField] Canvas[] hideWhilePaused;
        [SerializeField, Min(0.5f)] float panelDistance = 1.2f;
        [SerializeField] string firstSceneName = "MainMenu";
        // En el tutorial la pausa es práctica: no escribe PAUSA/REANUDACION en la sesión (nada se guarda).
        [SerializeField] bool logPauseToSession = true;

        InputAction menuAction;
        InputAction menuNavigateAction;
        InputAction menuSubmitAction;
        Button[] menuButtons;
        int selectedMenuButton;
        float nextMenuNavigationTime;
        bool ending;
        bool leftMenuWasPressed;
        int lastMenuToggleFrame = -1;
        public bool AllowPause { get; set; } = true;
        public bool IsOpen => panel != null && panel.activeSelf;

        void Awake()
        {
            GamePause.Reset();
            if (panel != null) panel.SetActive(false);
            if (continueButton != null) continueButton.onClick.AddListener(Resume);
            if (endSessionButton != null) endSessionButton.onClick.AddListener(EndSession);

            menuButtons = new[] { continueButton, endSessionButton };
            foreach (var button in menuButtons)
            {
                if (button == null) continue;
                var colors = button.colors;
                colors.selectedColor = new Color(0.25f, 0.82f, 0.95f, 1f);
                colors.highlightedColor = new Color(0.35f, 0.76f, 0.9f, 1f);
                button.colors = colors;
            }
            AddControllerInstructions();
            menuNavigateAction = new InputAction("CrisisVR Navegar pausa", InputActionType.Value, expectedControlType: "Vector2");
            menuNavigateAction.AddBinding("<XRController>{LeftHand}/primary2DAxis");
            menuNavigateAction.AddBinding("<XRController>{RightHand}/primary2DAxis");
            menuSubmitAction = new InputAction("CrisisVR Seleccionar pausa", InputActionType.Button);
            menuSubmitAction.AddBinding("<XRController>{LeftHand}/primaryButton");
            menuSubmitAction.AddBinding("<XRController>{RightHand}/primaryButton");
            menuSubmitAction.AddBinding("<QuestTouchPlusController>{LeftHand}/primaryButton");
            menuSubmitAction.AddBinding("<QuestTouchPlusController>{RightHand}/primaryButton");
            menuSubmitAction.AddBinding("<XRController>{LeftHand}/triggerPressed");
            menuSubmitAction.AddBinding("<XRController>{RightHand}/triggerPressed");
            menuSubmitAction.AddBinding("<Keyboard>/enter");
            menuSubmitAction.performed += _ => SubmitSelectedButton();

            menuAction = new InputAction("CrisisVR Pausa", InputActionType.Button);
            // OpenXR expone el botón izquierdo como `menu` en estos dos perfiles.
            menuAction.AddBinding("<QuestTouchPlusController>{LeftHand}/menu");
            menuAction.AddBinding("<OculusTouchController>{LeftHand}/menu");
            menuAction.AddBinding("<XRController>{LeftHand}/{MenuButton}");
            menuAction.AddBinding("<XRController>{LeftHand}/menu");
            menuAction.AddBinding("<XRController>{LeftHand}/menuButton");
            menuAction.AddBinding("<Keyboard>/escape");
            menuAction.performed += _ => ToggleFromMenuInput();
        }

        void OnEnable() => menuAction?.Enable();
        void OnApplicationFocus(bool hasFocus)
        {
            // Algunos runtimes de Quest quitan el foco al abrir el menú del sistema
            // antes de entregar el toque del botón Menú a la aplicación.
            if (!hasFocus && AllowPause && !IsOpen) Pause();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && AllowPause && !IsOpen) Pause();
        }

        void OnDisable()
        {
            menuAction?.Disable();
            menuNavigateAction?.Disable();
            menuSubmitAction?.Disable();
        }

        void Update()
        {
            PollLeftControllerMenuButton();
            if (!IsOpen || menuNavigateAction == null || Time.unscaledTime < nextMenuNavigationTime) return;
            var direction = menuNavigateAction.ReadValue<Vector2>();
            if (direction.y > 0.6f) MoveMenuSelection(-1);
            else if (direction.y < -0.6f) MoveMenuSelection(1);
        }

        void LateUpdate()
        {
            if (!IsOpen || panel == null) return;
            PositionPanelInView();
        }

        void PositionPanelInView()
        {
            if (panel == null) return;
            var view = Camera.main;
            if (view == null) return;

            // Mantiene el panel centrado en la vista XR y por delante de la cámara.
            panel.transform.SetPositionAndRotation(
                view.transform.position + view.transform.forward * panelDistance,
                view.transform.rotation);
        }

        void PollLeftControllerMenuButton()
        {
            var device = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            bool pressed = device.isValid &&
                device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out bool value) && value;
            if (pressed && !leftMenuWasPressed) ToggleFromMenuInput();
            leftMenuWasPressed = pressed;
        }

        void ToggleFromMenuInput()
        {
            // OpenXR y el subsistema XR pueden notificar el mismo toque en el mismo frame.
            if (lastMenuToggleFrame == Time.frameCount) return;
            lastMenuToggleFrame = Time.frameCount;
            Toggle();
        }

        void OnDestroy()
        {
            menuAction?.Dispose();
            menuNavigateAction?.Dispose();
            menuSubmitAction?.Dispose();
            GamePause.Reset();
        }

        public void Toggle()
        {
            if (ending) return;
            if (IsOpen) Resume();
            else Pause();
        }

        public void Pause()
        {
            if (!AllowPause || IsOpen) return;
            GamePause.SetPaused(true);
            SetHiddenCanvases(false);
            if (panel != null) panel.SetActive(true);
            PositionPanelInView();
            selectedMenuButton = 0;
            SelectMenuButton();
            menuNavigateAction?.Enable();
            menuSubmitAction?.Enable();
            if (logPauseToSession) SessionRuntime.LogEvent("PAUSA");
        }

        public void Resume()
        {
            if (ending || !IsOpen) return;
            menuNavigateAction?.Disable();
            menuSubmitAction?.Disable();
            if (panel != null) panel.SetActive(false);
            SetHiddenCanvases(true);
            GamePause.SetPaused(false);
            if (logPauseToSession) SessionRuntime.LogEvent("REANUDACION");
        }

        public void EndSession()
        {
            if (ending) return;
            ending = true;
            if (continueButton != null) continueButton.interactable = false;
            if (endSessionButton != null) endSessionButton.interactable = false;
            SessionRuntime.LogEvent("TERMINAR_SESION");
            SessionRuntime.Interrupt();
            // Se detiene el diálogo antes de salir: si no, el fundido interno de Yarn sigue sobre objetos ya destruidos.
            var runner = FindAnyObjectByType<DialogueRunner>();
            if (runner != null && runner.IsDialogueRunning) _ = runner.Stop();
            // El juego sigue en pausa durante el fundido: ningún acto avanza ni registra nada.
            // SceneFader quita la pausa al cargar MainMenu, que crea la sesión nueva con código nuevo.
            GamePause.SetPaused(true);
            if (Application.CanStreamedLevelBeLoaded(firstSceneName))
                SceneFader.LoadScene(firstSceneName);
            else
                Debug.LogError("No se encontró la escena inicial: " + firstSceneName);
        }

        void SetHiddenCanvases(bool visible)
        {
            if (hideWhilePaused == null) return;
            foreach (var canvas in hideWhilePaused)
                if (canvas != null) canvas.enabled = visible;
        }

        void MoveMenuSelection(int direction)
        {
            if (menuButtons == null || menuButtons.Length == 0) return;
            selectedMenuButton = (selectedMenuButton + direction + menuButtons.Length) % menuButtons.Length;
            nextMenuNavigationTime = Time.unscaledTime + 0.3f;
            SelectMenuButton();
        }

        void SelectMenuButton()
        {
            if (menuButtons == null || selectedMenuButton < 0 || selectedMenuButton >= menuButtons.Length) return;
            var button = menuButtons[selectedMenuButton];
            if (button != null && button.isActiveAndEnabled && button.interactable)
                button.Select();
        }

        void SubmitSelectedButton()
        {
            if (!IsOpen || menuButtons == null || selectedMenuButton < 0 || selectedMenuButton >= menuButtons.Length) return;
            var button = menuButtons[selectedMenuButton];
            if (button != null && button.isActiveAndEnabled && button.interactable)
                button.onClick.Invoke();
        }

        void AddControllerInstructions()
        {
            if (panel == null || panel.transform.Find("PauseControlsHint") != null) return;
            var hint = new GameObject("PauseControlsHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            hint.transform.SetParent(panel.transform, false);
            var rect = hint.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, -5f);
            rect.sizeDelta = new Vector2(820f, 82f);
            var text = hint.GetComponent<TextMeshProUGUI>();
            TMP_Text fontSource = continueButton != null ? continueButton.GetComponentInChildren<TMP_Text>(true) : null;
            if (fontSource == null && endSessionButton != null)
                fontSource = endSessionButton.GetComponentInChildren<TMP_Text>(true);
            if (fontSource != null)
            {
                text.font = fontSource.font;
                text.fontSharedMaterial = fontSource.fontSharedMaterial;
            }
            else if (TMP_Settings.defaultFontAsset != null)
            {
                text.font = TMP_Settings.defaultFontAsset;
            }
            text.text = "Joystick ↑ / ↓: marcar una opción\nX / A o gatillo: elegir";
            text.fontSize = 28f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.72f, 0.91f, 0.97f, 1f);
            text.raycastTarget = false;
            text.enableWordWrapping = false;
        }
    }
}
