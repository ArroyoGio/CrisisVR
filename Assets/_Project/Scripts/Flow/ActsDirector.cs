using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace CrisisVR
{
    // Equivale al GameManager de la guía v1.0 para la escena de los actos: encadena Acto 1 → 2 → 3 → cierre,
    // siempre en ese orden y sin que ninguna decisión bloquee el avance.
    public sealed class ActsDirector : MonoBehaviour
    {
        const float WalkSpeed = 4f;
        [SerializeField] Act1Flow act1;
        [SerializeField] Act2Flow act2;
        [SerializeField] Act3Flow act3;
        [SerializeField] ClosingFlow closing;
        [SerializeField] PauseMenu pauseMenu;
        // Respuesta de la tesista (27/10/2026): se mantiene el desplazamiento con joystick y el giro por pasos (T-23).
        // Ningún acto obliga a moverse; esta opción solo existe por si la prueba de confort aconseja desactivarlo.
        // Acto1.unity: el bloqueo del joystick desde el Acto 2 (sentado hasta el cierre) lo aplica Act1ArrivalGate.lockMovementFromAct2;
        // esta opción global sigue sin tocarse para no afectar al Acto 1 ni a la escena antigua.
        [Tooltip("Desactiva desplazamiento y giro en los actos (estudiante sentado).")]
        [SerializeField] bool seated = false;
        // Acto1.unity: la tapa de la laptop del Acto 1 se agarra con el grip (Select de XRI). Con esta opción el gatillo pasa a seleccionar
        // recién al empezar el Acto 2 (carpeta/tablet), sin cambiar cómo se maneja el Acto 1. En la escena antigua queda desactivada.
        [SerializeField] bool triggerSelectsFromAct2 = false;

        void Awake()
        {
            GamePause.Reset();
            StartCoroutine(XRTrackingConfiguration.ConfigureWhenReady(
                FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>()));
            foreach (var provider in FindObjectsByType<ContinuousMoveProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                provider.moveSpeed = WalkSpeed;
            if (act1 == null) act1 = FindAnyObjectByType<Act1Flow>();
            if (act2 == null) act2 = FindAnyObjectByType<Act2Flow>();
            if (act3 == null) act3 = FindAnyObjectByType<Act3Flow>();
            if (closing == null) closing = FindAnyObjectByType<ClosingFlow>();
            if (pauseMenu == null) pauseMenu = FindAnyObjectByType<PauseMenu>();
            if (seated) DisableLocomotion();
            if (!triggerSelectsFromAct2) UseTriggerToSelect();
        }

        // Guía §6: el gatillo selecciona. En el rig de XRI la acción «Select» es el grip y el gatillo es «UI Press»,
        // así que los botones 3D de los actos no respondían al gatillo (BUG-011). Igual que en MainMenuController.
        static void UseTriggerToSelect()
        {
            foreach (var interactor in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (interactor.uiPressInput != null) interactor.selectInput = interactor.uiPressInput;
        }

        void OnEnable()
        {
            if (act1 != null) act1.ActCompleted += StartAct2;
            if (act2 != null) act2.ActCompleted += StartAct3;
            if (act3 != null) act3.ActCompleted += StartClosing;
        }

        void OnDisable()
        {
            if (act1 != null) act1.ActCompleted -= StartAct2;
            if (act2 != null) act2.ActCompleted -= StartAct3;
            if (act3 != null) act3.ActCompleted -= StartClosing;
        }

        void StartAct2()
        {
            if (triggerSelectsFromAct2) UseTriggerToSelect();
            if (act2 != null) act2.Begin();
        }

        void StartAct3()
        {
            if (act3 != null) act3.Begin();
        }

        void StartClosing()
        {
            // En el cierre ya no hay nada que pausar: la sesión quedó completa y el reporte escrito.
            if (pauseMenu != null) pauseMenu.AllowPause = false;
            // Acto1.unity: el participante termina el Acto 3 sentado en su carpeta y sin poder levantarse ni caminar;
            // se hace antes de retirar la tarjeta de salida para que el panel de cierre se coloque ya frente a él, sentado.
            var seat = FindAnyObjectByType<Act1ArrivalGate>();
            if (seat != null) seat.HoldSeatForClosing();
            // La tarjeta de salida del Acto 3 queda en negro: se retira para mostrar el cierre.
            var card = FindAnyObjectByType<Act1TransitionCard>();
            if (card != null) card.Clear();
            if (closing != null) closing.Begin();
        }

        static void DisableLocomotion()
        {
            foreach (var provider in FindObjectsByType<ContinuousMoveProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) provider.enabled = false;
            foreach (var provider in FindObjectsByType<ContinuousTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) provider.enabled = false;
            foreach (var provider in FindObjectsByType<SnapTurnProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) provider.enabled = false;
        }
    }
}
