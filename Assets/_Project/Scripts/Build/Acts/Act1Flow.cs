using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR;
using Yarn.Unity;

namespace CrisisVR
{
    public sealed class Act1Flow : MonoBehaviour
    {
        [SerializeField] DialogueRunner dialogueRunner;
        [SerializeField] GameObject gradeCard;
        [SerializeField] GameObject deliverButton;
        [SerializeField] GameObject correctButton;
        [SerializeField] XRSimpleInteractable deliverInteractable;
        [SerializeField] XRSimpleInteractable correctInteractable;
        // Nodo de Yarn de la retroalimentación. Por defecto el de Act1.unity; Acto1.unity usa uno propio que no sugiere corregir.
        [SerializeField] string retroNode = "Act1_Retro";
        // Opcional (solo Acto1.unity): rutina de Miguel al empezar (sentado en su escritorio hasta que el participante llega; saluda ya delante del aula). Sin asignar, el flujo no cambia.
        [SerializeField] Act1MiguelDeskRoutine introGate;
        // Opcional (solo Acto1.unity): nodo de introducción propio. Por defecto el de Act1.unity.
        [SerializeField] string introNode = "Act1_Intro";
        // Opcional (solo Acto1.unity): devolución de proyectos por orden de carpetas con los alumnos del aula. Sin asignar, el flujo no cambia.
        [SerializeField] Act1ProjectReturn projectReturn;
        // Opcional (solo Acto1.unity): al cerrarse la oportunidad de corregir no se cubre la vista con la tarjeta de salida; el paso al Acto 2 ocurre dentro del aula (Act2Handoff).
        [SerializeField] bool continuousExit;
        // En Acto1 permite avanzar Yarn con A/X de los mandos, incluso si el rayo UI no alcanza el botón.
        [SerializeField] bool controllerButtonsAdvanceDialogue;
        // Opcional (solo Acto1.unity): papel con la nota que Miguel entrega al participante y que este lleva a su asiento al terminar la retroalimentación.
        // Si está asignado reemplaza a la tarjeta grade_card; sin asignar, el flujo no cambia.
        [SerializeField] Act1GradePaper gradePaper;
        Act1ProfessorMotion professorMotion;
        Act1TransitionCard transitionCard;

        public const float DecisionDuration = 45f;
        // Tope de espera (s) a que un alumno que Miguel ya estaba atendiendo termine su recorrido antes de la transición al Acto 2.
        const float MaxStudentCallWait = 30f;
        // Espera de diseño que se congela en pausa (guía v1.0 §6); no mide tiempos de respuesta.
        readonly DecisionTimer decisionTimer = new DecisionTimer(DecisionDuration);
        bool waitingForDecision;
        bool decisionMade;
        bool actStarted;
        bool actCompleted;
        bool leftPrimaryButtonWasPressed;
        bool rightPrimaryButtonWasPressed;
        public bool Reintento { get; private set; }
        public bool DecisionRegistrada { get; private set; }
        public bool AwaitingDelivery => deliverButton != null && deliverButton.activeInHierarchy;
        public bool AwaitingDecision => waitingForDecision && !decisionMade;
        public bool Finished => actCompleted;
        // True desde que el participante envió su proyecto (Acto1.unity lo usa para que Miguel empiece a llamar por lista).
        public bool IsDelivered { get; private set; }
        public event Action ActCompleted;
        // Se dispara cuando la entrega es aceptada (tecla ENTREGAR de la laptop, rayo o llamada directa a Deliver).
        public event Action Delivered;

        void OnEnable()
        {
            if (deliverInteractable != null) deliverInteractable.selectEntered.AddListener(OnDeliver);
            if (correctInteractable != null) correctInteractable.selectEntered.AddListener(OnCorrect);
            GamePause.Changed += decisionTimer.SetPaused;
        }

        void OnDisable()
        {
            if (deliverInteractable != null) deliverInteractable.selectEntered.RemoveListener(OnDeliver);
            if (correctInteractable != null) correctInteractable.selectEntered.RemoveListener(OnCorrect);
            GamePause.Changed -= decisionTimer.SetPaused;
        }

        void Start()
        {
            foreach (var provider in FindObjectsByType<ContinuousMoveProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                provider.moveSpeed = 4f;
            if (dialogueRunner == null) dialogueRunner = FindAnyObjectByType<DialogueRunner>();
            if (gradeCard != null) gradeCard.SetActive(false);
            if (correctButton != null) correctButton.SetActive(false);
            if (deliverButton != null) deliverButton.SetActive(false);
            if (dialogueRunner == null)
            {
                Debug.LogError("Act1Flow necesita un DialogueRunner de Yarn Spinner en la escena.", this);
                return;
            }
            SessionRuntime.EnsureSession();
            professorMotion = FindAnyObjectByType<Act1ProfessorMotion>();
            transitionCard = FindAnyObjectByType<Act1TransitionCard>();
            if (actStarted) return;
            actStarted = true;
            SessionRuntime.LogEvent("ACTO1_INICIO");
            if (transitionCard != null) transitionCard.ShowEntry(1, () => _ = RunAct());
            else _ = RunAct();
        }

        void Update()
        {
            if (controllerButtonsAdvanceDialogue) PollControllerDialogueInput();
            if (!waitingForDecision || decisionMade || !decisionTimer.Tick(Time.deltaTime)) return;
            ExpireDecision();
        }

        void PollControllerDialogueInput()
        {
            InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool leftPressed = left.isValid && left.TryGetFeatureValue(CommonUsages.primaryButton, out bool leftValue) && leftValue;
            bool rightPressed = right.isValid && right.TryGetFeatureValue(CommonUsages.primaryButton, out bool rightValue) && rightValue;

            if (dialogueRunner != null && dialogueRunner.IsDialogueRunning && !GamePause.IsPaused &&
                ((leftPressed && !leftPrimaryButtonWasPressed) || (rightPressed && !rightPrimaryButtonWasPressed)))
                dialogueRunner.RequestNextLine();

            leftPrimaryButtonWasPressed = leftPressed;
            rightPrimaryButtonWasPressed = rightPressed;
        }

        // Ruta «no actúa»: vence la espera de 45 s sin selección.
        void ExpireDecision()
        {
            waitingForDecision = false;
            decisionMade = true;
            if (correctButton != null) correctButton.SetActive(false);
            Reintento = false;
            DecisionRegistrada = true;
            SessionRuntime.RecordAct1(false);
            _ = ResolveRoute("Act1_Reaccion_NoActuo", false);
        }

        async YarnTask RunAct()
        {
            // Opcional (Acto1.unity): espera a que Miguel interrumpa su tarea y levante la mirada antes de empezar la clase.
            while (introGate != null && this != null && !introGate.CanStartClass) await YarnTask.Yield();
            if (this == null) return;
            if (projectReturn != null) SessionRuntime.LogEvent("ACTO1_SALUDO_INICIO");
            await PlayNode(string.IsNullOrEmpty(introNode) ? "Act1_Intro" : introNode);
            if (this == null) return;
            if (projectReturn != null) SessionRuntime.LogEvent("ACTO1_SALUDO_FIN");
            if (projectReturn != null)
            {
                // Acto1.unity: tras la indicación de Miguel todos envían su proyecto desde su laptop. El participante envía sentado y con el
                // movimiento bloqueado; mientras tanto Miguel vuelve a su escritorio a revisar las entregas. La lista empieza al enviar.
                SessionRuntime.LogEvent("ACTO1_ENVIO_INDICADO");
                projectReturn.BeginPrelude();
            }
            if (deliverButton != null) deliverButton.SetActive(true);
        }

        void OnDeliver(SelectEnterEventArgs _) => Deliver();

        public async void Deliver()
        {
            if (GamePause.IsPaused || deliverButton == null || !deliverButton.activeInHierarchy) return;
            deliverButton.SetActive(false);
            SessionRuntime.LogEvent("ACTO1_ENTREGA_ENVIADA");
            IsDelivered = true;
            Delivered?.Invoke();
            await DeliverAndPresentFeedback();
        }

        async YarnTask DeliverAndPresentFeedback()
        {
            if (projectReturn != null)
            {
                // Acto1.unity: el participante ya envió y espera sentado (movimiento bloqueado) hasta que Miguel lo llame por lista.
                SessionRuntime.LogEvent("ACTO1_PARTICIPANTE_ESPERA_TURNO");
                while (this != null && !projectReturn.PreludeDone) await YarnTask.Yield();
                if (this == null) return;
                SessionRuntime.LogEvent("ACTO1_LLAMADA_PARTICIPANTE");
                await PlayNode(projectReturn.PlayerCallNode);
                if (this == null) return;
                // Recién ahora se desbloquea el movimiento: puede levantarse, caminar al escritorio y recibir su calificación de Miguel.
                projectReturn.BeginPlayerTurn();
                while (this != null && !projectReturn.PlayerAtDesk) await YarnTask.Yield();
                if (this == null) return;
            }
            await PlayNode(string.IsNullOrEmpty(retroNode) ? "Act1_Retro" : retroNode);
            if (this == null) return;
            if (gradePaper != null) gradePaper.EnsureReadyToCarry();
            else if (gradeCard != null) gradeCard.SetActive(true);
            if (correctButton != null) correctButton.SetActive(true);
            waitingForDecision = true;
            decisionTimer.Start();
            decisionTimer.SetPaused(GamePause.IsPaused);
        }

        void OnCorrect(SelectEnterEventArgs _) => Correct();

        // Solo para pruebas sin visor: vence la espera de inmediato.
        public void DebugExpire()
        {
            if (!GamePause.IsPaused && AwaitingDecision) ExpireDecision();
        }

        public async void Correct()
        {
            if (GamePause.IsPaused || !waitingForDecision || decisionMade) return;
            decisionTimer.Stop();
            waitingForDecision = false;
            decisionMade = true;
            Reintento = true;
            DecisionRegistrada = true;
            if (correctButton != null) correctButton.SetActive(false);
            SessionRuntime.RecordAct1(true);
            await ResolveRoute("Act1_Reaccion_Corregir", true);
        }

        async YarnTask ResolveRoute(string reactionNode, bool retry)
        {
            if (!retry) Debug.Log("ACT1_DECISION: Reintento=false");
            await PlayNode(reactionNode);
            if (this == null) return;
            if (gradeCard != null) gradeCard.SetActive(false);
            if (gradePaper != null) gradePaper.Retire();
            // Acto1.unity: si Miguel estaba atendiendo a un alumno cuando se cerró la oportunidad (corrigió o no actuó), se espera a que
            // termine para que nadie quede detenido a mitad del aula cuando Miguel desaparezca al empezar el Acto 2. La decisión ya está registrada.
            if (projectReturn != null)
            {
                float waited = 0f;
                while (this != null && projectReturn.IsCallingStudent && waited < MaxStudentCallWait)
                {
                    if (!GamePause.IsPaused) waited += Time.unscaledDeltaTime;
                    await YarnTask.Yield();
                }
                if (this == null) return;
            }
            if (actCompleted) return;
            waitingForDecision = false;
            if (transitionCard != null && !continuousExit) transitionCard.ShowExit(1, FinishAct);
            else FinishAct();
        }

        void FinishAct()
        {
            if (actCompleted) return;
            actCompleted = true;
            SessionRuntime.CompleteAct1();
            ActCompleted?.Invoke();
        }

        async YarnTask PlayNode(string title)
        {
            if (dialogueRunner == null)
            {
                Debug.LogError($"No se puede iniciar el nodo {title}: falta DialogueRunner.", this);
                return;
            }
            if (professorMotion != null) professorMotion.SetSpeaking(true);
            // La continuación de DialogueTask corre dentro del cierre del diálogo anterior: antes de iniciar
            // otro nodo se espera a que el runner quede libre y se cede un frame (BUG-009).
            while (this != null && dialogueRunner.IsDialogueRunning) await YarnTask.Yield();
            await YarnTask.Yield();
            if (this == null) return;
            // En Yarn Spinner 3, StartDialogue vuelve al arrancar; DialogueTask termina al acabar el nodo.
            await dialogueRunner.StartDialogue(title);
            await dialogueRunner.DialogueTask;
            if (this != null && professorMotion != null) professorMotion.SetSpeaking(false);
        }
    }
}
