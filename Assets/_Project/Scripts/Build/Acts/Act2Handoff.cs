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
    ///  5) Rodrigo entra por la MISMA puerta con la carpeta (PLAN ORIGINAL) y la tablet (PLAN NUEVO), camina hasta el participante
    ///     y las deja sobre su pupitre.
    ///  6) Rodrigo habla (nodo Acto1_Rodrigo_Llegada). Al volver Play, Act2Flow abre la elección de material.
    /// Solo mueve a Miguel, a Rodrigo, la puerta y el material del Acto 2; no toca el flujo del Acto 1 ni el resto del aula.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act2Handoff : MonoBehaviour
    {
        public enum Stage { Idle, WaitingParticipant, Farewell, MiguelGathers, MiguelLeaving, MiguelGone, Notice, RodrigoEntering, RodrigoPlacing, RodrigoSpeaking, Done }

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
        [SerializeField] float itemOffsetX = .34f;

        [Header("Rutas (puntos en el mundo, en planta)")]
        [Tooltip("0 y 1: tramo por el aula; 2: aquí empieza a abrirse la puerta; 3: ya fuera, en el pasillo; 4: se aleja por el pasillo hasta quedar tras el muro.")]
        [SerializeField] Transform[] miguelRoute;
        [Tooltip("0: tras el muro del pasillo (oculto); 1: fuera, ante la puerta; 2: dentro del aula, pasada la puerta; 3: pasillo frente a la primera fila; 4: ante el participante.")]
        [SerializeField] Transform[] rodrigoRoute;

        [Header("Diálogo")]
        [SerializeField] string farewellNode = "Acto1_Despedida";
        [SerializeField] string noticeNode = "Acto1_Aviso_Institucional";
        [SerializeField] string arrivalNode = "Acto1_Rodrigo_Llegada";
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

        // Pivotes del personaje en su espacio local (igual que Act1MiguelDeskRoutine).
        static readonly Vector3 HipPivot = new Vector3(0f, .9f, 0f);
        static readonly Vector3 NeckPivot = new Vector3(0f, 1.52f, 0f);

        Stage stage;
        bool prepared, playing;
        Transform stageRoot;
        Transform rodrigoBody, rodrigoHead;
        Vector3 rodrigoBodyPos, rodrigoHeadPos;
        Quaternion rodrigoBodyRot, rodrigoHeadRot;
        Act1ProfessorMotion miguelMotion, rodrigoMotion;
        GameObject folderTag, tabletTag;
        TMP_Text noticeText;
        AudioSource noticeSource, deskSource;
        float lean, leanTarget, walkPhase;
        const float RodrigoBaseY = 0f;

        public Stage CurrentStage => stage;
        public bool Finished => stage == Stage.Done;
        public bool MiguelOutside { get; private set; }

        /// <summary>True si están todas las referencias y rutas: si no, Act2Flow usa el flujo anterior (tarjeta de transición).</summary>
        public bool IsReady
        {
            get
            {
                if (miguel == null || rodrigo == null || door == null || folder == null || tablet == null || participantDesk == null) return false;
                return ValidRoute(miguelRoute) && ValidRoute(rodrigoRoute);
            }
        }

        static bool ValidRoute(Transform[] route)
        {
            if (route == null || route.Length < 5) return false;
            foreach (var p in route) if (p == null) return false;
            return true;
        }

        /// <summary>Se llama antes de activar el escenario del Acto 2: el material y Rodrigo quedan ocultos hasta que entra por la puerta.</summary>
        public void Prepare()
        {
            if (prepared) return;
            prepared = true;
            stageRoot = folder.parent;
            miguelMotion = miguel.GetComponent<Act1ProfessorMotion>();
            rodrigoMotion = rodrigo.GetComponent<Act1ProfessorMotion>();
            rodrigoBody = rodrigo.Find("Cuerpo");
            rodrigoHead = rodrigo.Find("Cabeza");
            if (rodrigoBody != null) { rodrigoBodyPos = rodrigoBody.localPosition; rodrigoBodyRot = rodrigoBody.localRotation; }
            if (rodrigoHead != null) { rodrigoHeadPos = rodrigoHead.localPosition; rodrigoHeadRot = rodrigoHead.localRotation; }
            folderTag = FindDeep(folder, "Cartel");
            tabletTag = FindDeep(tablet, "Cartel");
            folder.gameObject.SetActive(false);
            tablet.gameObject.SetActive(false);
            rodrigo.gameObject.SetActive(false);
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

            // 8. Rodrigo entra por la misma puerta.
            stage = Stage.RodrigoEntering;
            SessionRuntime.LogEvent("ACTO2_RODRIGO_ENTRA");
            await Run(RodrigoEnters());
            if (this == null) return;

            // 9. Se acerca al participante y deja la carpeta y la tablet sobre su pupitre.
            stage = Stage.RodrigoPlacing;
            await Run(RodrigoPlacesMaterial());
            if (this == null) return;

            // 10-11. Rodrigo habla.
            stage = Stage.RodrigoSpeaking;
            SessionRuntime.LogEvent("ACTO2_RODRIGO_HABLA");
            if (rodrigoMotion != null) rodrigoMotion.SetSpeaking(true);
            await flow.PlayDialogue(arrivalNode);
            if (this == null) return;
            if (rodrigoMotion != null) rodrigoMotion.SetSpeaking(false);
            stage = Stage.Done;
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
            if (miguel.IsSeated) miguel.LeanOver();
            yield return new WaitForSeconds(.9f);
            miguel.PlayPickupSound();
            var sheet = miguel.DetachSheet();
            if (sheet != null) CarrySheets(sheet);
            yield return new WaitForSeconds(.5f);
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

        IEnumerator RodrigoEnters()
        {
            var start = rodrigoRoute[0];
            rodrigo.SetPositionAndRotation(new Vector3(start.position.x, RodrigoBaseY, start.position.z), start.rotation);
            rodrigo.gameObject.SetActive(true);
            // Trae la carpeta (PLAN ORIGINAL) y la tablet (PLAN NUEVO) en las manos.
            Carry(folder, new Vector3(.17f, 1.05f, .42f), folderTag);
            Carry(tablet, new Vector3(-.17f, 1.1f, .42f), tabletTag);
            if (tabletScreen != null) tabletScreen.SetActive(true);
            if (tabletTag != null) tabletTag.SetActive(false);

            yield return StartCoroutine(WalkRodrigo(rodrigoRoute[1].position));
            door.SetOpen(true);
            while (door.OpenAmount < .9f) yield return null;
            yield return new WaitForSeconds(.2f);
            yield return StartCoroutine(WalkRodrigo(rodrigoRoute[2].position));
            door.SetOpen(false);
            yield return StartCoroutine(WalkRodrigo(rodrigoRoute[3].position));
            yield return StartCoroutine(WalkRodrigo(rodrigoRoute[4].position));
            yield return StartCoroutine(FaceRodrigo(HeadPosition()));
            door.ReleaseControl();
        }

        void Carry(Transform item, Vector3 localPos, GameObject tag)
        {
            item.gameObject.SetActive(true);
            item.SetParent(rodrigo, false);
            item.localPosition = localPos;
            item.localRotation = Quaternion.identity;
            item.localScale = Vector3.one;
            if (tag != null) tag.SetActive(false);
        }

        IEnumerator RodrigoPlacesMaterial()
        {
            SessionRuntime.LogEvent("ACTO2_RODRIGO_COLOCA_MATERIAL");
            ComputeDeskTargets(out Vector3 folderPos, out Vector3 tabletPos, out Quaternion rot);
            leanTarget = 26f;
            while (lean < leanTarget - 1.5f) yield return null;
            yield return StartCoroutine(MoveItem(folder, folderPos, rot, .75f));
            PlaySfx(deskSource, folderClip, .9f);
            if (folderTag != null) folderTag.SetActive(true);
            yield return new WaitForSeconds(.3f);
            yield return StartCoroutine(MoveItem(tablet, tabletPos, rot, .75f));
            PlaySfx(deskSource, tabletClip, .9f);
            if (tabletTag != null) tabletTag.SetActive(true);
            yield return new WaitForSeconds(.4f);
            leanTarget = 0f;
            while (lean > 1f) yield return null;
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
            folderPos = top + right * itemOffsetX;
            tabletPos = top - right * itemOffsetX;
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
                p.y += Mathf.Sin(Mathf.PI * k) * .1f;
                item.SetPositionAndRotation(p, Quaternion.Slerp(r0, targetRot, k));
                yield return null;
            }
            item.SetPositionAndRotation(target, targetRot);
        }

        static void PlaySfx(AudioSource source, AudioClip clip, float gain)
        {
            if (source != null && clip != null) source.PlayOneShot(clip, gain);
        }

        // ---- Movimiento de Rodrigo (Miguel usa sus propias rutinas) ----------------------------------------------

        IEnumerator WalkRodrigo(Vector3 target)
        {
            bool arrived = false;
            while (!arrived)
            {
                Vector3 flat = target - rodrigo.position;
                flat.y = 0f;
                float dist = flat.magnitude;
                float dt = Time.deltaTime;
                float step = walkSpeed * dt;
                if (dist <= Mathf.Max(step, .001f))
                {
                    rodrigo.position = new Vector3(target.x, RodrigoBaseY, target.z);
                    arrived = true;
                }
                else
                {
                    Vector3 dir = flat / dist;
                    walkPhase += dt * walkSpeed * 7f;
                    Vector3 next = rodrigo.position + dir * step;
                    next.y = RodrigoBaseY + Mathf.Abs(Mathf.Sin(walkPhase)) * .012f;
                    rodrigo.position = next;
                    rodrigo.rotation = Quaternion.RotateTowards(rodrigo.rotation, Quaternion.LookRotation(dir, Vector3.up), 220f * dt);
                    yield return null;
                }
            }
        }

        IEnumerator FaceRodrigo(Vector3 worldPoint)
        {
            Vector3 d = worldPoint - rodrigo.position;
            d.y = 0f;
            if (d.sqrMagnitude < .0001f) yield break;
            Quaternion goal = Quaternion.LookRotation(d.normalized, Vector3.up);
            while (Quaternion.Angle(rodrigo.rotation, goal) > .5f)
            {
                rodrigo.rotation = Quaternion.RotateTowards(rodrigo.rotation, goal, 220f * Time.deltaTime);
                yield return null;
            }
            rodrigo.rotation = goal;
            rodrigo.position = new Vector3(rodrigo.position.x, RodrigoBaseY, rodrigo.position.z);
        }

        Vector3 HeadPosition()
        {
            var cam = Camera.main;
            if (cam != null) return cam.transform.position;
            return seatSpawn != null ? seatSpawn.position : participantDesk.position;
        }

        // Inclinación de Rodrigo al dejar el material: se impone en LateUpdate (Act1ProfessorMotion reescribe cabeza y torso al hablar).
        void LateUpdate()
        {
            if (rodrigoBody == null || rodrigoHead == null) return;
            if (Mathf.Abs(leanTarget - lean) > .01f)
                lean = Mathf.MoveTowards(lean, leanTarget, 55f * Time.deltaTime);
            if (lean <= .01f && leanTarget <= .01f)
            {
                if (lean != 0f)
                {
                    lean = 0f;
                    rodrigoBody.localPosition = rodrigoBodyPos; rodrigoBody.localRotation = rodrigoBodyRot;
                    rodrigoHead.localPosition = rodrigoHeadPos; rodrigoHead.localRotation = rodrigoHeadRot;
                }
                return;
            }
            Quaternion bodyQ = Quaternion.Euler(lean, 0f, 0f);
            Act1PivotPose.Apply(rodrigoBody, rodrigoBodyPos, rodrigoBodyRot, HipPivot, bodyQ);
            Quaternion neck = Quaternion.Euler(lean * .6f, 0f, 0f);
            Vector3 p = NeckPivot + neck * (rodrigoHeadPos - NeckPivot);
            rodrigoHead.localPosition = HipPivot + bodyQ * (p - HipPivot);
            rodrigoHead.localRotation = bodyQ * (neck * rodrigoHeadRot);
        }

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
