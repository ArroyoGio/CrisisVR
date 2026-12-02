using System.Collections;
using TMPro;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): devolución de proyectos por orden de carpetas con los alumnos que ya existen en el aula.
    /// Va en Miguel. Act1Flow lo invoca (si está asignado) en tres momentos:
    ///  1) tras la indicación de enviar los proyectos: <see cref="BeginPrelude"/> hace que Miguel vuelva a su escritorio y se siente frente a su laptop.
    ///     El participante, sentado y con el movimiento bloqueado, envía su proyecto desde su laptop como los demás. Cuando ya envió,
    ///     Miguel llama por lista a los alumnos anteriores (carpetas 1 y 2 de la fila 1): cada uno se levanta, camina hacia Miguel,
    ///     recibe sus observaciones, regresa y se sienta. El participante sigue sentado y espera su turno.
    ///  2) Miguel llama al participante (tercera carpeta de la primera fila, nodo de Yarn) y <see cref="BeginPlayerTurn"/> desbloquea
    ///     recién entonces su movimiento: se levanta, camina al escritorio de Miguel y recibe la calificación (<see cref="PlayerAtDesk"/>).
    ///  3) Con la retroalimentación dada, el participante puede volver a su carpeta (se sienta de nuevo y se bloquea otra vez) y Miguel,
    ///     ya en su escritorio, sigue llamando a los demás alumnos mientras dure la espera (sin diálogos de Yarn, para no estorbar la laptop).
    /// El participante nunca es sustituido ni movido por el sistema antes de ser llamado.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1ProjectReturn : MonoBehaviour
    {
        [SerializeField] Act1Flow flow;
        [Tooltip("Puerta de llegada/asiento del participante (bloqueo y desbloqueo de locomoción). Si falta, se busca en la escena.")]
        [SerializeField] Act1ArrivalGate gate;
        [Tooltip("Alumnos que van antes del participante en el orden de carpetas.")]
        [SerializeField] Act1StudentReturnMotion[] studentsBeforePlayer;
        [Tooltip("Alumnos que se llaman después de atender al participante, en orden de carpetas.")]
        [SerializeField] Act1StudentReturnMotion[] studentsAfterPlayer;
        [SerializeField] string playerCallNode = "Acto1_Llamada_Participante";
        [Tooltip("Material de las hojas que se entregan (el de la hoja del escritorio de Miguel).")]
        [SerializeField] Material sheetMaterial;
        [SerializeField, Min(.3f)] float walkSpeed = 1f;
        [Tooltip("Distancia (m) frente a Miguel donde se paran los alumnos a recibir sus observaciones.")]
        [SerializeField, Min(.6f)] float receiveDistance = 1.1f;
        [SerializeField, Min(2f)] float receiveDuration = 4.2f;
        [SerializeField, Min(0f)] float pauseBetweenCalls = 1.2f;
        [SerializeField, Min(.5f)] float callSeconds = 2.4f;
        [Tooltip("Z (mundo) del pasillo libre delante de la primera fila de carpetas.")]
        [SerializeField] float frontLineZ = 1.35f;
        [Header("Escritorio de Miguel (solo si está sentado)")]
        [Tooltip("Dónde se paran los alumnos delante del escritorio a recibir sus observaciones.")]
        [SerializeField] Transform deskReceivePoint;
        [Tooltip("Referencia (sobre el escritorio, mirando al aula) desde donde Miguel les entrega la hoja y hacia donde lo miran.")]
        [SerializeField] Transform deskHandRef;
        [Header("Turno del participante")]
        [Tooltip("Distancia (m) al punto del escritorio a partir de la cual se considera que el participante llegó con Miguel.")]
        [SerializeField, Min(.3f)] float deskArriveRadius = 1f;
        [Tooltip("Distancia (m) a su carpeta a partir de la cual, ya recibida la retroalimentación, se vuelve a sentar.")]
        [SerializeField, Min(.2f)] float seatReturnRadius = .6f;
        [Tooltip("Miguel no llama al siguiente alumno mientras el participante siga a menos de esta distancia (m) del punto del escritorio.")]
        [SerializeField, Min(.3f)] float deskClearRadius = 1.3f;
        [Tooltip("Opcional (solo Acto1.unity): aura frente al escritorio de Miguel. Si se asigna, aparece al llamar al participante; al entrar en ella se bloquean los mandos y recién entonces Miguel da la retroalimentación. Sin asignar, el comportamiento es el original.")]
        [SerializeField] Act1DeskAura deskAura;


        Act1MiguelDeskRoutine deskRoutine;
        Act1MiguelReturnToDesk returnToDesk;
        Act1ProfessorMotion professorMotion;
        TextMeshPro caption;
        float captionAlpha;
        Camera cam;
        float nextCamSearch;
        bool preludeStarted, preludeDone, playerTurnStarted, playerAtDesk, playerBackAtSeat, continuationStarted;
        int callsInProgress, callVoicesPlayed;

        public string PlayerCallNode => playerCallNode;
        public bool PreludeDone => preludeDone;
        public bool PlayerTurnStarted => playerTurnStarted;
        public bool PlayerAtDesk => playerAtDesk;
        public bool PlayerBackAtSeat => playerBackAtSeat;
        // True mientras Miguel atiende a un alumno (se levanta, camina, recibe y regresa). Act1Flow espera a que termine antes de la transición al Acto 2.
        public bool IsCallingStudent => callsInProgress > 0;
        /// <summary>ID («llamada:fRcC») de la última llamada que sonó con la voz de Miguel; vacío si ninguna tenía audio.</summary>
        public string LastCallVoiceId { get; private set; } = string.Empty;
        /// <summary>Cuántas llamadas por carpeta han sonado con audio.</summary>
        public int CallVoicesPlayed => callVoicesPlayed;

        void Awake()
        {
            if (flow == null) flow = FindAnyObjectByType<Act1Flow>();
            if (gate == null) gate = FindAnyObjectByType<Act1ArrivalGate>();
            deskRoutine = GetComponent<Act1MiguelDeskRoutine>();
            returnToDesk = GetComponent<Act1MiguelReturnToDesk>();
            professorMotion = GetComponent<Act1ProfessorMotion>();
            PushSheetMaterial(studentsBeforePlayer);
            PushSheetMaterial(studentsAfterPlayer);
        }

        void PushSheetMaterial(Act1StudentReturnMotion[] list)
        {
            if (list == null) return;
            foreach (var s in list) if (s != null) s.SetSheetMaterial(sheetMaterial);
        }

        // ---- API para Act1Flow -----------------------------------------------------------------------------------

        public void BeginPrelude()
        {
            if (preludeStarted) return;
            preludeStarted = true;
            StartCoroutine(Prelude());
        }

        // Miguel llamó al participante: recién ahora se desbloquea su movimiento para que vaya al escritorio.
public void BeginPlayerTurn()
        {
            if (playerTurnStarted) return;
            playerTurnStarted = true;
            if (gate != null) gate.ReleaseSeat();
            SessionRuntime.LogEvent("ACTO1_MOVIMIENTO_DESBLOQUEADO");
            if (deskAura == null) deskAura = FindAnyObjectByType<Act1DeskAura>(FindObjectsInactive.Include);
            if (deskAura != null) deskAura.Show();
            StartCoroutine(WatchPlayerAtDesk());
        }

        void Update()
        {
            if (flow == null || !playerTurnStarted) return;

            // Con la retroalimentación dada, si el participante vuelve a su carpeta se sienta de nuevo y se bloquea otra vez.
            bool feedbackGiven = flow.AwaitingDecision || flow.DecisionRegistrada;
            if (feedbackGiven && !playerBackAtSeat && gate != null && gate.FreeRoam && gate.TryReseat(seatReturnRadius))
            {
                playerBackAtSeat = true;
                SessionRuntime.LogEvent("ACTO1_PARTICIPANTE_EN_CARPETA");
            }

            // Con la ventana de corrección abierta (Miguel ya atendió al participante) sigue con el resto de la lista.
            if (continuationStarted || !flow.AwaitingDecision) return;
            continuationStarted = true;
            StartCoroutine(Continuation());
        }

        // ---- Secuencias ------------------------------------------------------------------------------------------

        IEnumerator Prelude()
        {
            // Miguel debe haber llegado ya a su lugar de clase (termina de caminar tras levantar la mirada).
            while (deskRoutine != null && !deskRoutine.Finished) yield return null;
            // Terminado el saludo, Miguel vuelve a su escritorio y se sienta frente a su laptop a revisar las entregas.
            if (deskRoutine != null && deskRoutine.HasSeat && !deskRoutine.IsSeated)
            {
                SessionRuntime.LogEvent("ACTO1_MIGUEL_VUELVE_AL_ESCRITORIO");
                yield return StartCoroutine(deskRoutine.EnterAndSit());
                SessionRuntime.LogEvent("ACTO1_MIGUEL_REVISA_ENTREGAS");
            }
            // Los demás ya enviaron desde sus laptops; Miguel empieza a llamar por lista cuando el participante también envió.
            while (flow != null && !flow.IsDelivered) yield return null;
            SessionRuntime.LogEvent("ACTO1_MIGUEL_INICIA_LISTA");
            if (studentsBeforePlayer != null)
            {
                foreach (var s in studentsBeforePlayer)
                {
                    if (s == null) continue;
                    yield return StartCoroutine(CallStudent(s));
                    yield return new WaitForSeconds(pauseBetweenCalls);
                }
            }
            preludeDone = true;
        }

        // Espera a que el participante, ya libre, llegue caminando al escritorio de Miguel.
IEnumerator WatchPlayerAtDesk()
        {
            if (gate == null)
            {
                playerAtDesk = true;
                yield break;
            }
            // Con aura: llegó cuando entra en ella (ahí se bloquean sus mandos). Sin aura: radio original alrededor del escritorio.
            if (deskAura != null)
                while (!deskAura.Arrived) yield return null;
            else
                while (!gate.IsHeadWithin(DeskPoint(), deskArriveRadius)) yield return null;
            playerAtDesk = true;
            SessionRuntime.LogEvent("ACTO1_PARTICIPANTE_EN_ESCRITORIO");
        }

        Vector3 DeskPoint() => deskReceivePoint != null ? deskReceivePoint.position : transform.position + transform.forward * receiveDistance;

        IEnumerator Continuation()
        {
            // Espera a que Miguel termine de volver a su escritorio (Act1MiguelReturnToDesk).
            while (returnToDesk != null && !returnToDesk.Finished && flow.AwaitingDecision) yield return null;
            // El participante termina de recibir su nota delante del escritorio: se espera a que se aparte antes de llamar al siguiente.
            while (gate != null && flow.AwaitingDecision && gate.IsHeadWithin(DeskPoint(), deskClearRadius)) yield return null;
            if (studentsAfterPlayer == null) yield break;
            foreach (var s in studentsAfterPlayer)
            {
                if (flow == null || !flow.AwaitingDecision) yield break;
                if (s == null) continue;
                yield return new WaitForSeconds(pauseBetweenCalls);
                if (!flow.AwaitingDecision) yield break;
                yield return StartCoroutine(CallStudent(s));
            }
        }

        // Llama al alumno, que se levanta, camina hasta Miguel, recibe sus observaciones y regresa a sentarse.
        IEnumerator CallStudent(Act1StudentReturnMotion s)
        {
            callsInProgress++;
            yield return StartCoroutine(AnnounceCall(s.Row, s.Column));

            // Sentado en su escritorio, el alumno se para delante de él; de pie, a receiveDistance de Miguel.
            bool atDesk = deskRoutine != null && deskRoutine.IsSeated && deskReceivePoint != null;
            Transform giver = atDesk && deskHandRef != null ? deskHandRef : transform;
            Vector3 receive = atDesk ? deskReceivePoint.position : transform.position + transform.forward * receiveDistance;
            receive.y = s.SeatPosition.y;
            Vector3[] route = BuildRoute(s, receive);

            yield return StartCoroutine(s.StandUp());
            for (int i = 0; i < route.Length; i++) yield return StartCoroutine(s.WalkTo(route[i]));

            SetSpeaking(true);
            yield return StartCoroutine(s.Receive(giver, receiveDuration));
            SetSpeaking(false);

            // Regresa por el mismo camino y se sienta.
            for (int i = route.Length - 2; i >= 0; i--) yield return StartCoroutine(s.WalkTo(route[i]));
            yield return StartCoroutine(s.WalkTo(s.StandPosition));
            yield return StartCoroutine(s.Halt());
            yield return StartCoroutine(s.SitDown());
            callsInProgress = Mathf.Max(0, callsInProgress - 1);
        }

        void OnDisable() => callsInProgress = 0;

        // Sale de su carpeta por el pasillo más cercano a Miguel, sube por él hasta el frente del aula y se acerca.
        Vector3[] BuildRoute(Act1StudentReturnMotion s, Vector3 receive)
        {
            Vector3 stand = s.StandPosition;
            float left = stand.x - 1f, right = stand.x + 1f;
            float aisle = Mathf.Abs(left - receive.x) < Mathf.Abs(right - receive.x) ? left : right;
            float front = Mathf.Min(frontLineZ, receive.z);
            float y = s.SeatPosition.y;
            return new[]
            {
                new Vector3(aisle, y, stand.z),
                new Vector3(aisle, y, front),
                receive,
            };
        }

        // ---- Llamada de Miguel (rótulo breve sobre su cabeza, sin Yarn) ------------------------------------------

        void SetSpeaking(bool value)
        {
            if (professorMotion != null) professorMotion.SetSpeaking(value);
        }

        /// <summary>Llamada por carpeta: mismo rótulo y misma duración de siempre, más la voz de Miguel si su audio ya está en la VoiceLibrary.</summary>
        public IEnumerator AnnounceCall(int row, int column)
        {
            return Say(StudentCallLines.Text(row, column), row, column);
        }

        IEnumerator Say(string text, int row = 0, int column = 0)
        {
            EnsureCaption();
            caption.text = text;
            SetSpeaking(true);
            if (row > 0 && column > 0) PlayCallVoice(row, column);
            for (float t = 0f; t < callSeconds; t += Time.deltaTime)
            {
                captionAlpha = Mathf.Clamp01(Mathf.Min(t / .25f, (callSeconds - t) / .35f));
                caption.alpha = captionAlpha;
                yield return null;
            }
            captionAlpha = 0f;
            caption.alpha = 0f;
            SetSpeaking(false);
        }

        // Voz de Miguel para la llamada (ID «llamada:fRcC» en la misma VoiceLibrary que usa el DialogueRunner). Sin audio no hace nada
        // y queda el rótulo con el habla procedural de siempre. No cambia ni los tiempos ni el recorrido de la llamada.
        void PlayCallVoice(int row, int column)
        {
            var presenter = FindAnyObjectByType<VoiceLinePresenter>(FindObjectsInactive.Include);
            var voiceLibrary = presenter != null ? presenter.Library : null;
            if (voiceLibrary == null) return;
            string id = StudentCallLines.Id(row, column);
            if (!voiceLibrary.TryGet(id, out AudioClip clip, out float[] envelope)) return;
            var voice = CharacterVoice.Find(StudentCallLines.Speaker);
            if (voice == null) voice = GetComponent<CharacterVoice>();
            if (voice == null) return;
            voice.Play(clip, envelope);
            LastCallVoiceId = id;
            callVoicesPlayed++;
        }

        void EnsureCaption()
        {
            if (caption != null) return;
            var go = new GameObject("Llamada_Texto", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            caption = go.AddComponent<TextMeshPro>();
            caption.rectTransform.sizeDelta = new Vector2(2.8f, .6f);
            caption.fontSize = 2f;
            caption.fontStyle = FontStyles.Bold;
            caption.alignment = TextAlignmentOptions.Center;
            caption.textWrappingMode = TextWrappingModes.Normal;
            caption.overflowMode = TextOverflowModes.Overflow;
            caption.color = new Color(1f, .96f, .82f);
            caption.outlineWidth = .2f;
            caption.outlineColor = new Color32(10, 14, 20, 255);
            caption.alpha = 0f;
            caption.text = string.Empty;
        }

        // El rótulo siempre da la cara a quien mira (la cámara del participante).
        void LateUpdate()
        {
            if (caption == null || captionAlpha <= .001f) return;
            if (cam == null && Time.unscaledTime >= nextCamSearch)
            {
                nextCamSearch = Time.unscaledTime + 1f;
                cam = Camera.main;
            }
            if (cam == null) return;
            Vector3 away = caption.transform.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > .001f) caption.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}
