using System;
using System.Collections;
using TMPro;
using UnityEngine;
using Yarn.Unity;

namespace CrisisVR
{
    /// <summary>
    /// Transición Acto 1 → Acto 2 dentro de Acto1.unity (mismo aula, mismo asiento, sin tarjeta que cubra la vista).
    /// Act2Flow la invoca (si está asignada y <see cref="IsReady"/>) en lugar de la tarjeta de transición:
    ///  1) El participante sigue sentado en su carpeta con el movimiento bloqueado (Act1ArrivalGate.holdSeatUntilAct2).
    ///  2) Miguel se despide sentado en su escritorio (nodo Acto1_Despedida, dos líneas).
    ///  3) Recoge sus documentos, se levanta y camina por el aula hasta la puerta; la puerta se abre, sale y se cierra.
    ///  4) Con Miguel fuera suena la notificación institucional y aparece el aviso (nodo Acto1_Aviso_Institucional).
    ///  5) Rodrigo, uno de los alumnos que ya estaba sentado, se levanta y se acerca por el aula con los materiales.
    ///  6) Habla con el participante y regresa a su asiento. Al volver Play, Act2Flow abre la elección de material.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act2Handoff : MonoBehaviour
    {
        public enum Stage { Idle, WaitingParticipant, Farewell, MiguelGathers, MiguelLeaving, MiguelGone, Notice, RodrigoPresenting, RodrigoSpeaking, RodrigoWaiting, RodrigoReturning, Done }

        [Header("Personajes y puerta")]
        [SerializeField] Act1MiguelDeskRoutine miguel;
        [SerializeField] Transform rodrigo;
        [SerializeField] Act1ClassroomDoor door;
        [SerializeField] Act1ArrivalGate gate;

        [Header("Material del Acto 2")]
        [SerializeField] Transform folder;
        [SerializeField] Transform tablet;
        [SerializeField] GameObject tabletScreen;
        [SerializeField] GameObject noticePanel;
        [Tooltip("Pupitre del participante: la carpeta y la tablet se dejan sobre su cara superior.")]
        [SerializeField] Transform participantDesk;
        [Tooltip("Asiento del participante (orientación en la que queda sentado).")]
        [SerializeField] Transform seatSpawn;
        [SerializeField] float itemOffsetX = .30f;
        [Tooltip("Desplazamiento de los materiales hacia el participante (negativo) para que queden al alcance de la mano.")]
        [SerializeField] float itemOffsetZ = -.12f;
        [Tooltip("Celular del estudiante: se deja sobre el pupitre entre la tablet y la carpeta, más cerca del participante.")]
        [SerializeField] Act2PhoneBuzz phone;

        [Header("Ruta de Miguel (puntos en el mundo, en planta)")]
        [Tooltip("0 y 1: tramo por el aula; 2: aquí empieza a abrirse la puerta; 3: ya fuera, en el pasillo; 4: se aleja por el pasillo hasta quedar tras el muro.")]
        [SerializeField] Transform[] miguelRoute;

        [Header("Diálogo")]
        [SerializeField] string farewellNode = "Acto1_Despedida";
        [SerializeField] string noticeNode = "Acto1_Aviso_Institucional";
        [SerializeField] string arrivalNode = "Acto1_Rodrigo_Llegada";
        [Tooltip("Despedida de Rodrigo tras su reacción a la decisión; vacío = sin despedida.")]
        [SerializeField] string rodrigoFarewellNode = "Acto2_Rodrigo_Despedida";
        [SerializeField] string noticeTitle = "AVISO INSTITUCIONAL";
        [SerializeField, TextArea] string noticeBody = "Debido a una reorganización académica, la práctica programada para hoy cambia de modalidad presencial a virtual. Se han reorganizado los grupos de trabajo.";

        [Header("Audio")]
        [SerializeField] AudioClip noticeClip;
        [SerializeField] AudioClip folderClip;
        [SerializeField] AudioClip tabletClip;
        [SerializeField, Range(0f, 1f)] float noticeVolume = .8f;

        [Header("Ritmo")]
        [SerializeField, Min(.3f)] float walkSpeed = 1.15f;
        [SerializeField, Min(0f)] float silenceBeforeNotice = 1f;
        [SerializeField, Min(0f)] float noticeDelay = .9f;
        [SerializeField, Min(5f)] float seatWaitMax = 60f;
        [SerializeField, Min(.2f)] float seatReturnRadius = .6f;
        [Tooltip("Z (mundo) del pasillo libre delante de la primera fila de carpetas (igual que Act1ProjectReturn).  Rodrigo sube por el pasillo hasta aquí.")]
        [SerializeField] float frontLineZ = 1.35f;
        [Tooltip("Distancia (m) entre el borde lejano del pupitre del participante y los pies de Rodrigo cuando se detiene a hablar.")]
        [SerializeField, Min(.2f)] float talkStandoff = .4f;

        Stage stage;
        bool prepared, playing;
        Transform stageRoot;
        Act1ProfessorMotion miguelMotion;
        Act1StudentReturnMotion rodrigoMotion;
        Vector3[] rodrigoRoute;
        GameObject folderTag, tabletTag;
        Act2HandoffCarry miguelCarry;      // Miguel lleva la pila de hojas en las manos (IK) al salir
        Transform miguelPile;              // pila de hojas que está sobre su escritorio desde el inicio
        float pileHeight;
        [Tooltip("Cantidad de hojas de la pila del escritorio de Miguel.")]
        [SerializeField, Range(6, 40)] int sheetPileCount = 18;
        [Tooltip("Grosor (m) de cada hoja dentro de la pila.")]
        [SerializeField, Min(.001f)] float sheetPileStep = .0045f;
        [Tooltip("Posición de la pila respecto a la hoja del escritorio (mundo, m). Se ajusta para quedar dentro del escritorio.")]
        [SerializeField] Vector3 pileOffset = new Vector3(-.27f, 0f, .04f);
        Act2HandoffCarry carry;   // Rodrigo lleva la carpeta y la tablet en las manos (IK); sin rig se usa Carry()
        TMP_Text noticeText;
        AudioSource noticeSource, deskSource;

        public Stage CurrentStage => stage;
        public bool Finished => stage == Stage.Done;
        public bool MiguelOutside { get; private set; }

        /// <summary>True si están todas las referencias y rutas: si no, Act2Flow usa el flujo anterior (tarjeta de transición).</summary>
        public bool IsReady
        {
            get
            {
                if (miguel == null || rodrigo == null || rodrigo.GetComponent<Act1StudentReturnMotion>() == null
                    || door == null || folder == null || tablet == null || participantDesk == null) return false;
                return ValidRoute(miguelRoute);
            }
        }

        static bool ValidRoute(Transform[] route)
        {
            if (route == null || route.Length < 5) return false;
            foreach (var p in route) if (p == null) return false;
            return true;
        }

        /// <summary>Se llama antes de activar el escenario del Acto 2: oculta los materiales hasta que Rodrigo los presenta.</summary>
        public void Prepare()
        {
            if (prepared) return;
            prepared = true;
            stageRoot = folder.parent;
            miguelMotion = miguel.GetComponent<Act1ProfessorMotion>();
            rodrigoMotion = rodrigo.GetComponent<Act1StudentReturnMotion>();
            carry = rodrigo.GetComponent<Act2HandoffCarry>();
            if (carry == null) carry = rodrigo.gameObject.AddComponent<Act2HandoffCarry>();
            carry.Setup(rodrigo);
            folderTag = FindDeep(folder, "Cartel");
            tabletTag = FindDeep(tablet, "Cartel");
            folder.gameObject.SetActive(false);
            tablet.gameObject.SetActive(false);
            if (noticePanel != null) noticePanel.SetActive(false);
            PrepareNotice();
            noticeSource = MakeSource("Aviso_Altavoz", participantDesk.position + new Vector3(0f, 2.4f, 2f), .5f, 25f);
            deskSource = MakeSource("Material_Sonido", participantDesk.position + Vector3.up * .8f, 1f, 8f);
        }

        AudioSource MakeSource(string name, Vector3 position, float spatial, float maxDistance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = maxDistance;
            return s;
        }

        void PrepareNotice()
        {
            if (noticePanel == null) return;
            noticeText = noticePanel.GetComponentInChildren<TMP_Text>(true);
            var bg = noticePanel.transform.Find("Fondo");
            if (bg != null) bg.localScale = new Vector3(1.6f, .82f, .03f);
            if (noticeText != null)
            {
                noticeText.rectTransform.sizeDelta = new Vector2(1.5f, .74f);
                noticeText.enableAutoSizing = true;
                noticeText.fontSizeMin = .25f;
                noticeText.fontSizeMax = .5f;
                noticeText.text = "<b>" + noticeTitle + "</b>\n" + noticeBody;
            }
        }

        static GameObject FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t.gameObject;
            return null;
        }

        // ---- Secuencia -------------------------------------------------------------------------------------------

        public async YarnTask Play(Act2Flow flow)
        {
            if (flow == null || playing) return;
            playing = true;
            Prepare();
            SessionRuntime.LogEvent("ACTO2_INICIO");
            // Act2StageAnchor coloca el escenario ahora y un fotograma después: el material sigue oculto mientras tanto.
            await YarnTask.Yield();
            await YarnTask.Yield();
            if (this == null) return;
            PlacePhoneOnDesk();

            // 1-2. El participante sigue sentado en su carpeta, con el movimiento bloqueado.
            stage = Stage.WaitingParticipant;
            await WaitParticipantSeated();
            if (this == null) return;
            await WaitMiguelAtDesk();
            if (this == null) return;

            // 3-4. Miguel se despide.
            stage = Stage.Farewell;
            SessionRuntime.LogEvent("ACTO2_DESPEDIDA_MIGUEL");
            if (miguelMotion != null) miguelMotion.SetSpeaking(true);
            await flow.PlayDialogue(farewellNode);
            if (this == null) return;
            if (miguelMotion != null) miguelMotion.SetSpeaking(false);

            // 5. Recoge sus documentos y sale físicamente por la puerta.
            await Run(MiguelLeaves());
            if (this == null) return;

            // 6-7. Miguel ya salió: notificación institucional y aviso.
            // Miguel ya está fuera: se mantiene un instante la etapa MiguelGone para que sea observable antes de pasar al aviso.
            await Run(Wait(.15f));
            if (this == null) return;
            stage = Stage.Notice;
            await Run(Wait(silenceBeforeNotice));
            if (this == null) return;
            SessionRuntime.LogEvent("ACTO2_AVISO");
            if (noticeClip != null && noticeSource != null) noticeSource.PlayOneShot(noticeClip, noticeVolume);
            await Run(Wait(noticeDelay));
            if (this == null) return;
            if (noticePanel != null) noticePanel.SetActive(true);
            await flow.PlayDialogue(noticeNode);
            if (this == null) return;
            if (noticePanel != null) noticePanel.SetActive(false);

            // Rodrigo ya estaba sentado en el aula: se levanta y se acerca por dentro del salón.
            stage = Stage.RodrigoPresenting;
            SessionRuntime.LogEvent("ACTO2_RODRIGO_CONTINUA_EN_AULA");
            await Run(RodrigoApproaches());
            if (this == null) return;
            await Run(ShowMaterialsOnDesk());
            if (this == null) return;

            // 10-11. Rodrigo habla.
            stage = Stage.RodrigoSpeaking;
            SessionRuntime.LogEvent("ACTO2_RODRIGO_HABLA");
            rodrigoMotion.SetSpeaking(true);
            await flow.PlayDialogue(arrivalNode);
            if (this == null) return;
            rodrigoMotion.SetSpeaking(false);
            // Rodrigo se queda cerca del participante, esperando su decisión. Vuelve a su asiento cuando Act2Flow llama a ReturnRodrigoToSeat().
            stage = Stage.RodrigoWaiting;
        }

        /// <summary>Tras su reacción, Rodrigo se despide y da por terminada la conversación (sigue junto al participante hasta que ReturnRodrigoToSeat lo manda de vuelta).</summary>
        public async YarnTask RodrigoFarewell(Act2Flow flow)
        {
            if (flow == null || stage != Stage.RodrigoWaiting || rodrigoMotion == null || string.IsNullOrEmpty(rodrigoFarewellNode)) return;
            SessionRuntime.LogEvent("ACTO2_RODRIGO_DESPEDIDA");
            rodrigoMotion.SetSpeaking(true);
            await flow.PlayDialogue(rodrigoFarewellNode);
            if (this == null) return;
            rodrigoMotion.SetSpeaking(false);
        }

        /// <summary>Tras la decisión y la reacción de Rodrigo: regresa a su asiento y se sienta.</summary>
        public async YarnTask ReturnRodrigoToSeat()
        {
            if (stage != Stage.RodrigoWaiting || rodrigoMotion == null) return;
            stage = Stage.RodrigoReturning;
            await Run(RodrigoReturnsToSeat());
            if (this == null) return;
            stage = Stage.Done;
        }

        void PlacePhoneOnDesk()
        {
            if (phone == null || participantDesk == null) return;
            ComputeDeskTargets(out Vector3 f, out Vector3 t, out Quaternion rot);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            // A la derecha del pupitre, libre de la laptop y cómodo para agarrar con la mano derecha.
            Vector3 pos = (f + t) * .5f + right * .28f - fwd * .08f + Vector3.up * .005f;
            phone.PlaceAt(pos, rot * Quaternion.Euler(0f, -16f, 0f));
        }

        async YarnTask WaitParticipantSeated()
        {
            if (gate == null || !gate.FreeRoam) return;
            // Si el participante seguía de pie (p. ej. junto al escritorio de Miguel) se le indica su carpeta y se espera a que se siente.
            gate.ShowReturnGuide(true);
            float waited = 0f;
            while (this != null && gate.FreeRoam && waited < seatWaitMax)
            {
                if (gate.TryReseat(seatReturnRadius)) break;
                waited += Time.deltaTime;
                await YarnTask.Yield();
            }
            if (this == null) return;
            gate.ShowReturnGuide(false);
            if (gate.FreeRoam) SessionRuntime.LogEvent("ACTO2_PARTICIPANTE_FUERA_DE_CARPETA");
        }

        async YarnTask WaitMiguelAtDesk()
        {
            // Miguel puede seguir volviendo a su escritorio si la decisión se cerró enseguida: se espera a que se siente.
            var back = miguel.GetComponent<Act1MiguelReturnToDesk>();
            float waited = 0f;
            while (this != null && waited < 25f && back != null && back.Started && !back.Finished)
            {
                waited += Time.deltaTime;
                await YarnTask.Yield();
            }
            if (this == null) return;
            if (miguel.HasSeat && !miguel.IsSeated) await Run(miguel.EnterAndSit(walkSpeed));
        }

IEnumerator MiguelLeaves()
        {
            stage = Stage.MiguelGathers;
            SessionRuntime.LogEvent("ACTO2_MIGUEL_RECOGE_DOCUMENTOS");
            bool carrying = PrepareMiguelCarry();
            if (miguel.IsSeated) miguel.LeanOver();
            var loose = miguel.DetachSheet();
            if (carrying)
            {
                // Se inclina y estira los dos brazos hacia la pila del escritorio.
                miguelCarry.BeginCarry(null, null);
                miguelCarry.ReachToward(miguelPile.position + Vector3.up * (pileHeight * .5f), true, .08f);
            }
            yield return new WaitForSeconds(.8f);
            if (carrying && loose != null) yield return StartCoroutine(SlideSheetOntoPile(loose));
            miguel.PlayPickupSound();
            if (carrying)
            {
                // Agarra la pila y la levanta hasta el pecho.
                SessionRuntime.LogEvent("ACTO2_MIGUEL_LLEVA_COSAS");
                miguelCarry.BeginCarry(miguelPile, null, true);
            }
            else if (loose != null) CarrySheets(loose);
            yield return new WaitForSeconds(.6f);
            miguel.StraightenUp();
            yield return new WaitForSeconds(.45f);

            stage = Stage.MiguelLeaving;
            SessionRuntime.LogEvent("ACTO2_MIGUEL_SALE");
            if (miguel.IsSeated) yield return StartCoroutine(miguel.StandAndExit(walkSpeed));
            for (int i = 0; i < 3; i++) yield return StartCoroutine(miguel.Walk(miguelRoute[i].position, walkSpeed));
            // Se abre la puerta mientras camina el último tramo; la cruza, sale al pasillo y se cierra tras él.
            door.SetOpen(true);
            yield return StartCoroutine(miguel.Walk(miguelRoute[3].position, walkSpeed));
            door.SetOpen(false);
            yield return StartCoroutine(miguel.Walk(miguelRoute[4].position, walkSpeed));
            while (door.OpenAmount > .01f) yield return null;
            HideMiguelBelongings();
            miguel.gameObject.SetActive(false);
            MiguelOutside = true;
            stage = Stage.MiguelGone;
            SessionRuntime.LogEvent("ACTO2_MIGUEL_FUERA");
        }

        // Lleva los documentos en las manos (la hoja de su escritorio más dos copias para que se vea un fajo).
        void CarrySheets(Transform sheet)
        {
            sheet.SetParent(miguel.transform, false);
            sheet.localPosition = new Vector3(.16f, 1.02f, .34f);
            sheet.localRotation = Quaternion.Euler(72f, 0f, 0f);
            for (int i = 1; i <= 2; i++)
            {
                var extra = Instantiate(sheet.gameObject, miguel.transform, false).transform;
                extra.localPosition = sheet.localPosition + new Vector3(.004f * i, .0f, -.006f * i);
                extra.localRotation = sheet.localRotation * Quaternion.Euler(0f, 4f * i, 0f);
            }
        }

// Miguel se lleva la laptop (abajo) y sus hojas (encima) sostenidas con las dos manos, usando el mismo IK de brazos que
        // Rodrigo. La laptop del escritorio es static: se oculta y se lleva una copia no estática. Sin rig o sin laptop, se usa
        // el comportamiento anterior (hojas pegadas al cuerpo).


void HideMiguelBelongings()
        {
            bool held = miguelCarry != null && miguelCarry.Holding;
            if (miguelCarry != null) miguelCarry.EndCarry();
            if (held && miguelPile != null) miguelPile.gameObject.SetActive(false);
        }

        void Awake()
        {
            BuildDeskPile();
        }

        // La pila de hojas está sobre el escritorio de Miguel desde que empieza la escena (junto a la hoja que revisa).
        void BuildDeskPile()
        {
            if (miguelPile != null) return;
            var sheet = FindSceneTransform("Hoja_Escritorio_Miguel");
            if (sheet == null) return;
            var rend = sheet.GetComponent<Renderer>();
            Material template = rend != null ? rend.sharedMaterial : null;
            // La hoja suelta también se ve impresa.
            if (rend != null) rend.sharedMaterial = Act2SheetPile.MakePaperMaterial(template, Act2SheetPile.TextTexture());

            Vector3 scale = sheet.lossyScale;
            var size = new Vector2(scale.x, scale.z);
            pileHeight = Act2SheetPile.Height(sheetPileCount, sheetPileStep);
            float surfaceY = sheet.position.y - scale.y * .5f;
            Vector3 center = sheet.position + pileOffset;

            var desk = FindSceneTransform("Escritorio_Profesor");
            var deskRenderer = desk != null ? desk.GetComponent<Renderer>() : null;
            if (deskRenderer != null)
            {
                Bounds b = deskRenderer.bounds;
                center.x = Mathf.Clamp(center.x, b.min.x + size.x * .5f + .05f, b.max.x - size.x * .5f - .05f);
                center.z = Mathf.Clamp(center.z, b.min.z + size.y * .5f + .05f, b.max.z - size.y * .5f - .05f);
            }

            var at = new Vector3(center.x, surfaceY + pileHeight * .5f + .0005f, center.z);
            miguelPile = Act2SheetPile.Build(at, sheet.eulerAngles.y - 8f, size, sheetPileCount, sheetPileStep, template);
        }

        bool PrepareMiguelCarry()
        {
            if (miguelPile == null) return false;
            miguelCarry = miguel.GetComponent<Act2HandoffCarry>();
            if (miguelCarry == null) miguelCarry = miguel.gameObject.AddComponent<Act2HandoffCarry>();
            return miguelCarry.Setup(miguel.transform);
        }

        // La hoja que estaba revisando se desliza y se posa sobre la pila antes de levantarla.
        IEnumerator SlideSheetOntoPile(Transform sheet)
        {
            sheet.SetParent(miguelPile, true);
            Vector3 p0 = sheet.localPosition;
            Quaternion r0 = sheet.localRotation;
            Vector3 p1 = new Vector3(-.003f, pileHeight * .5f + .003f + sheet.lossyScale.y * .5f, .004f);
            Quaternion r1 = Quaternion.Euler(0f, -4f, 0f);
            const float duration = .3f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                Vector3 p = Vector3.Lerp(p0, p1, k);
                p.y += Mathf.Sin(Mathf.PI * k) * .05f;
                sheet.localPosition = p;
                sheet.localRotation = Quaternion.Slerp(r0, r1, k);
                yield return null;
            }
            sheet.localPosition = p1;
            sheet.localRotation = r1;
        }

        // Pila gruesa de hojas (copias de la hoja del escritorio, con pequeñas desviaciones) para que cargarla con las dos
        // manos resulte creíble. El origen de la pila queda en su centro; sobre la laptop se eleva media altura.


        static Transform FindSceneTransform(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }


        IEnumerator RodrigoApproaches()
        {
            yield return StartCoroutine(rodrigoMotion.StandUp(1.1f));
            if (carry != null && carry.Valid) CarryInHands();
            else
            {
                Carry(folder, new Vector3(.16f, 1.05f, .34f), folderTag);
                Carry(tablet, new Vector3(-.16f, 1.09f, .34f), tabletTag);
            }
            if (tabletScreen != null) tabletScreen.SetActive(true);

            Vector3 forward = seatSpawn != null ? Vector3.ProjectOnPlane(seatSpawn.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < .0001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 talkPoint = TalkPoint(forward);
            talkPoint.y = rodrigoMotion.SeatPosition.y;

            // Sale por el pasillo entre carpetas y sube hasta el frente del aula (misma ruta que Act1ProjectReturn): en línea
            // recta atravesaba su propio pupitre y el del participante.
            rodrigoRoute = rodrigoMotion.BuildAisleRoute(talkPoint, frontLineZ);
            for (int i = 0; i < rodrigoRoute.Length; i++) yield return StartCoroutine(rodrigoMotion.WalkTo(rodrigoRoute[i]));
            yield return StartCoroutine(rodrigoMotion.Halt());
            // Se detiene mirando al participante (antes quedaba orientado hacia donde caminaba).
            yield return StartCoroutine(rodrigoMotion.FaceToward(ParticipantLookPoint()));
        }

        // Al otro lado del pupitre del participante, a talkStandoff de su borde lejano (antes quedaba pegado al mueble).
        Vector3 TalkPoint(Vector3 forward)
        {
            if (seatSpawn == null) return participantDesk.position + forward * (.5f + talkStandoff);
            float distance = 1.25f;
            bool has = false;
            Bounds b = default;
            foreach (var r in participantDesk.GetComponentsInChildren<Renderer>())
            {
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            if (has)
            {
                float far = Vector3.Dot(b.center - seatSpawn.position, forward)
                    + Mathf.Abs(b.extents.x * forward.x) + Mathf.Abs(b.extents.z * forward.z);
                distance = Mathf.Max(distance, far + talkStandoff);
            }
            return seatSpawn.position + forward * distance;
        }

        Vector3 ParticipantLookPoint()
        {
            var cam = Camera.main;
            if (cam != null) return cam.transform.position;
            return seatSpawn != null ? seatSpawn.position : participantDesk.position;
        }

        // Los objetos son hijos de un prefab (Unity no permite reparentarlos): se activan y Act2HandoffCarry los coloca cada
        // fotograma en las manos de Rodrigo, sin cambiar su jerarquía.
        void CarryInHands()
        {
            folder.gameObject.SetActive(true);
            tablet.gameObject.SetActive(true);
            if (folderTag != null) folderTag.SetActive(false);
            if (tabletTag != null) tabletTag.SetActive(false);
            carry.BeginCarry(folder, tablet);
        }

        void Carry(Transform item, Vector3 localPosition, GameObject tag)
        {
            item.gameObject.SetActive(true);
            item.SetParent(rodrigo, false);
            item.localPosition = localPosition;
            item.localRotation = Quaternion.identity;
            item.localScale = Vector3.one;
            if (tag != null) tag.SetActive(false);
        }

        IEnumerator ShowMaterialsOnDesk()
        {
            SessionRuntime.LogEvent("ACTO2_RODRIGO_COLOCA_MATERIAL");
            ComputeDeskTargets(out Vector3 folderPos, out Vector3 tabletPos, out Quaternion rot);
            bool inHands = carry != null && carry.Valid && carry.Holding;
            if (inHands)
            {
                // Estira los brazos hacia el pupitre antes de soltar el material.
                carry.ReachToward((folderPos + tabletPos) * .5f);
                yield return new WaitForSeconds(.45f);
                carry.Release(folder);
            }
            yield return StartCoroutine(MoveItem(folder, folderPos, rot, .65f));
            PlaySfx(deskSource, folderClip, .9f);
            if (folderTag != null) folderTag.SetActive(true);
            yield return new WaitForSeconds(.3f);
            if (inHands) carry.Release(tablet);
            yield return StartCoroutine(MoveItem(tablet, tabletPos, rot, .65f));
            PlaySfx(deskSource, tabletClip, .9f);
            if (tabletTag != null) tabletTag.SetActive(true);
            if (carry != null) carry.EndCarry();   // los brazos vuelven a la animación
            yield return new WaitForSeconds(.4f);
        }

        IEnumerator RodrigoReturnsToSeat()
        {
            // Regresa por el mismo camino de ida (pasillo), no en línea recta a través de los pupitres.
            if (rodrigoRoute != null)
                for (int i = rodrigoRoute.Length - 2; i >= 0; i--) yield return StartCoroutine(rodrigoMotion.WalkTo(rodrigoRoute[i]));
            yield return StartCoroutine(rodrigoMotion.WalkTo(rodrigoMotion.StandPosition));
            yield return StartCoroutine(rodrigoMotion.Halt());
            yield return StartCoroutine(rodrigoMotion.SitDown(1.1f));
        }

        void ComputeDeskTargets(out Vector3 folderPos, out Vector3 tabletPos, out Quaternion rot)
        {
            Bounds b = default;
            bool has = false;
            foreach (var r in participantDesk.GetComponentsInChildren<Renderer>())
            {
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            if (!has) b = new Bounds(participantDesk.position, Vector3.zero);
            Vector3 fwd = seatSpawn != null ? seatSpawn.forward : Vector3.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude < .0001f ? Vector3.forward : fwd.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 top = new Vector3(b.center.x, b.max.y + .001f, b.center.z);
            folderPos = top + right * itemOffsetX + fwd * itemOffsetZ;
            tabletPos = top - right * itemOffsetX + fwd * itemOffsetZ;
            rot = Quaternion.LookRotation(fwd, Vector3.up);
        }

        IEnumerator MoveItem(Transform item, Vector3 target, Quaternion targetRot, float duration)
        {
            item.SetParent(stageRoot, true);
            Vector3 p0 = item.position;
            Quaternion r0 = item.rotation;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                Vector3 p = Vector3.Lerp(p0, target, k);
                p.y += Mathf.Sin(Mathf.PI * k) * .08f;
                item.SetPositionAndRotation(p, Quaternion.Slerp(r0, targetRot, k));
                yield return null;
            }
            item.SetPositionAndRotation(target, targetRot);
        }

        static void PlaySfx(AudioSource source, AudioClip clip, float gain)
        {
            if (source != null && clip != null) source.PlayOneShot(clip, gain);
        }

        // Rodrigo vuelve a sentarse después de terminar el diálogo.

        // ---- Utilidades ------------------------------------------------------------------------------------------

        IEnumerator Wait(float seconds)
        {
            yield return new WaitForSeconds(seconds);
        }

        async YarnTask Run(IEnumerator routine)
        {
            bool done = false;
            StartCoroutine(Wrap(routine, () => done = true));
            while (!done && this != null) await YarnTask.Yield();
        }

        IEnumerator Wrap(IEnumerator routine, Action onDone)
        {
            yield return StartCoroutine(routine);
            onDone();
        }
    }
}
