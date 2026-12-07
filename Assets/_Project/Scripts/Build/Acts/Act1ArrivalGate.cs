using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace CrisisVR
{
    // Recorrido de llegada del Acto 1: el participante empieza fuera del instituto y camina (joystick) hasta su carpeta.
    // Act1Flow se retiene (no ejecuta Start) hasta que la cabeza del participante entra en la zona junto a su carpeta;
    // entonces se activa el Acto 1 con su tarjeta de transicion y el participante queda en la pose original (Spawn_Participante).
    public sealed class Act1ArrivalGate : MonoBehaviour
    {
        [SerializeField] Act1Flow flow;
        [SerializeField] XROrigin origin;
        [SerializeField] Transform seatSpawn;
        [SerializeField] Transform arrivalZone;
        [SerializeField, Min(.2f)] float arrivalRadius = .5f;
        [SerializeField] GameObject guideRoot;
        [SerializeField] Transform guideBob;
        [SerializeField] Transform guideText;
        [SerializeField] Transform zoneRing;
        [Tooltip("Solo Acto1.unity: si se asigna, al terminar el Acto 1 el participante sigue sentado y con el movimiento bloqueado; se libera al terminar este acto.")]
        [SerializeField] Act2Flow holdSeatUntilAct2;
        [Header("Acto 3 (solo Acto1.unity)")]
        [Tooltip("Si se asigna: el Acto 3 empieza con el participante sentado en su carpeta. Con lockMovementFromAct2 (por defecto) el joystick sigue desactivado y no se levanta; sin esa opción puede moverse y, si se aleja, se le muestra «TU CARPETA» y se le vuelve a sentar al regresar. Al terminar el Acto 3 queda sentado y bloqueado hasta el cierre.")]
        [SerializeField] Act3Flow act3;
        [Tooltip("Distancia (m) a la carpeta a partir de la cual se considera que el participante se levantó y se alejó.")]
        [SerializeField, Min(.3f)] float act3LeaveDistance = .6f;
        [Tooltip("Distancia (m) a la carpeta a la que, al regresar, se le vuelve a sentar en su posición de observación.")]
        [SerializeField, Min(.2f)] float act3ReturnRadius = .45f;
        [Tooltip("Solo Acto1.unity: desde el Acto 2 el desplazamiento con el joystick queda desactivado y el participante permanece sentado en su carpeta durante el Acto 2, el Acto 3 y el cierre. El Acto 1 no cambia (solo se libera cuando Miguel lo llama). Si se desactiva, vuelve el comportamiento anterior del Acto 3 (joystick libre con «TU CARPETA»).")]
        [SerializeField] bool lockMovementFromAct2 = true;

        // Locomoción bloqueada desde el Acto 2 hasta el cierre (requiere Acto 2 y Acto 3 asignados, como en Acto1.unity).
        bool KeepSeatedThroughAct3 => lockMovementFromAct2 && holdSeatUntilAct2 != null && act3 != null;


        bool arrived;
        float bobBaseY;

        public bool Arrived => arrived;
        bool returnGuideVisible;

        /// <summary>Vuelve a mostrar «TU CARPETA» cuando el participante debe regresar a su asiento (antes de pasar al Acto 2).</summary>
        public void ShowReturnGuide(bool visible)
        {
            returnGuideVisible = visible;
            if (guideRoot != null) guideRoot.SetActive(visible);
        }

        void Awake()
        {
            // Se desactiva antes de que Act1Flow.Start arranque el acto; se reactiva al llegar a la carpeta.
            if (flow != null) flow.enabled = false;
            if (guideBob != null) bobBaseY = guideBob.localPosition.y;
        }

void OnEnable()
        {
            if (flow != null) flow.ActCompleted += OnActOneCompleted;
            if (holdSeatUntilAct2 != null && act3 != null) holdSeatUntilAct2.ActCompleted += OnActTwoCompleted;
        }

void OnDisable()
        {
            if (flow != null) flow.ActCompleted -= OnActOneCompleted;
            if (holdSeatUntilAct2 != null) holdSeatUntilAct2.ActCompleted -= OnActTwoCompleted;
        }

        // Con el asiento retenido tras el Acto 1, si estaba acercado a la laptop vuelve despacio a su asiento (sin saltos).
        void OnActOneCompleted()
        {
            if (holdSeatUntilAct2 != null && seatedLock) StartCoroutine(EaseBackToSeat(.9f));
        }

        IEnumerator EaseBackToSeat(float seconds)
        {
            if (seatOffset.sqrMagnitude < .0004f) yield break;
            Vector3 start = seatOffset;
            for (float t = 0f; t < seconds && seatedLock; t += Time.unscaledDeltaTime)
            {
                Vector3 want = Vector3.Lerp(start, Vector3.zero, Mathf.SmoothStep(0f, 1f, t / seconds));
                ShiftSeat(want - seatOffset);
                yield return null;
            }
        }

        void Update()
        {
            Transform head = origin != null && origin.Camera != null ? origin.Camera.transform : null;
            if (act3Mode) UpdateAct3Seat(head);

            if (arrived)
            {
                // Con la guía de vuelta visible sigue animándose y girando hacia el participante.
                if (returnGuideVisible) AnimateGuide(head);
                return;
            }
            AnimateGuide(head);
            if (head == null || arrivalZone == null) return;
            Vector3 d = head.position - arrivalZone.position;
            d.y = 0f;
            if (d.sqrMagnitude <= arrivalRadius * arrivalRadius) Arrive();
        }

        void AnimateGuide(Transform head)
        {
            float t = Time.time;
            if (guideBob != null)
            {
                Vector3 p = guideBob.localPosition;
                p.y = bobBaseY + Mathf.Sin(t * 2.2f) * .07f;
                guideBob.localPosition = p;
            }
            if (zoneRing != null) zoneRing.localScale = Vector3.one * (1f + Mathf.Sin(t * 3f) * .06f);
            if (guideText != null && head != null)
            {
                Vector3 away = guideText.position - head.position;
                away.y = 0f;
                if (away.sqrMagnitude > .001f) guideText.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
            }
        }

        [ContextMenu("Llegar a la carpeta (debug)")]
        public void Arrive()
        {
            if (arrived) return;
            arrived = true;
            if (guideRoot != null) guideRoot.SetActive(false);
            StartCoroutine(SitAndStartAct());
        }

        IEnumerator SitAndStartAct()
        {
            if (flow != null) flow.enabled = true;
            // La tarjeta de transicion del Acto 1 cubre la vista; se acomoda al participante mientras esta en negro.
            var card = FindAnyObjectByType<Act1TransitionCard>();
            CanvasGroup cg = card != null ? card.GetComponent<CanvasGroup>() : null;
            float waited = 0f;
            yield return null;
            while (cg != null && cg.alpha < .98f && waited < .75f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            SnapToSeat();
        }

        void SnapToSeat()
        {
            if (PlaceAtSeat()) LockLocomotion();
            IgnoreSeatFurniture();
        }

        // Sentado durante todo el Acto 1: la locomocion se bloquea al sentarse y se libera cuando el acto termina.
        readonly System.Collections.Generic.List<Behaviour> lockedProviders = new System.Collections.Generic.List<Behaviour>();
        bool seatedLock;
        Vector3 seatOffset;

        [SerializeField, Min(0f), Tooltip("Cuanto puede moverse/inclinarse la cabeza (m) sin salir del asiento. 0 = sin limite.")]
        float seatLeashRadius = .35f;

        // Para otros componentes del Acto 1 (p. ej. Act1LaptopZoom): participante sentado y desplazamiento actual respecto al asiento.
        public bool IsSeated => seatedLock || act3Seated;
        public Vector3 SeatBase => seatSpawn != null ? seatSpawn.position : (origin != null ? origin.transform.position : Vector3.zero);
        public Vector3 SeatOffset => seatOffset;
        public event System.Action SeatReleased;

        // Libre de su asiento (p. ej. cuando Miguel lo llama a su escritorio): sin bloqueo de locomocion ni limite de cabeza.
        bool freeRoam;
        public bool FreeRoam => freeRoam;

        // True si la cabeza del participante esta a menos de radius (en planta) del punto.
        public bool IsHeadWithin(Vector3 point, float radius)
        {
            if (origin == null || origin.Camera == null) return false;
            Vector3 d = origin.Camera.transform.position - point;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        // Suelta al participante de su asiento: puede caminar por el aula con el joystick. Vuelve a sentarse con TryReseat.
        public void ReleaseSeat()
        {
            if (!seatedLock) return;
            freeRoam = true;
            IgnoreSeatFurniture();   // que la silla no atrape al participante al levantarse
            UnlockLocomotion();
        }

        // Si el participante esta cerca de su carpeta, lo sienta de nuevo (pose original) y vuelve a bloquear la locomocion.
        public bool TryReseat(float radius)
        {
            if (!freeRoam || seatSpawn == null || !IsHeadWithin(seatSpawn.position, radius)) return false;
            freeRoam = false;
            SnapToSeat();
            return true;
        }

        // Desplaza horizontalmente al participante y el centro del limite de cabeza a la vez, para que el limite no lo regrese al asiento.
        public void ShiftSeat(Vector3 delta)
        {
            if (!seatedLock || origin == null) return;
            delta.y = 0f;
            if (delta.sqrMagnitude <= 0f) return;
            MoveOrigin(delta);
            seatOffset += delta;
        }

        void MoveOrigin(Vector3 delta)
        {
            var cc = origin.GetComponent<CharacterController>();
            bool hadCc = cc != null && cc.enabled;
            if (hadCc) cc.enabled = false;
            origin.transform.position += delta;
            RestoreCharacterController(cc, hadCc);
        }

        static void RestoreCharacterController(CharacterController controller, bool wasEnabled)
        {
            if (controller == null || !wasEnabled) return;

            // Unity rejects re-enabling a CharacterController when Step Offset exceeds
            // its scaled height plus twice its scaled radius. Keep rig overrides valid.
            Vector3 scale = controller.transform.lossyScale;
            float verticalScale = Mathf.Abs(scale.y);
            float radialScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float maxStepOffset = verticalScale > .0001f
                ? controller.height + 2f * controller.radius * radialScale / verticalScale
                : 0f;
            controller.stepOffset = Mathf.Clamp(controller.stepOffset, 0f, Mathf.Max(0f, maxStepOffset - .001f));
            controller.enabled = true;
        }

        // La silla del participante tiene un collider solido (convexo) que contiene su capsula: al soltarlo del asiento el
        // CharacterController queda encajado y, segun hacia donde intente salir y donde este su cabeza dentro de la silla, avanza
        // solo ~0.2 m o nada (a veces se puede levantar y caminar, a veces no). Se ignora la colision entre el jugador y el
        // mobiliario que solapa su asiento (solo esa silla; el escritorio y el resto del aula siguen colisionando normalmente).
        readonly System.Collections.Generic.List<Collider> seatFurnitureIgnored = new System.Collections.Generic.List<Collider>();

        void IgnoreSeatFurniture()
        {
            if (origin == null || seatSpawn == null) return;
            var cc = origin.GetComponent<CharacterController>();
            if (cc == null) return;

            float r = cc.radius + .03f;
            Vector3 p0 = seatSpawn.position + Vector3.up * (r + .1f);
            Vector3 p1 = seatSpawn.position + Vector3.up * Mathf.Max(r + .2f, cc.height - r);
            foreach (var hit in Physics.OverlapCapsule(p0, p1, r, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit == null || hit.isTrigger || hit.transform.IsChildOf(origin.transform)) continue;
                if (seatFurnitureIgnored.Contains(hit)) continue;
                seatFurnitureIgnored.Add(hit);
                Debug.Log("Act1ArrivalGate: se ignora la colision del jugador con '" + hit.name + "' (solapa su asiento).", hit);
            }

            // Se reaplica siempre: es idempotente y cubre que el CharacterController se haya reactivado desde la ultima vez.
            for (int i = seatFurnitureIgnored.Count - 1; i >= 0; i--)
            {
                if (seatFurnitureIgnored[i] == null) { seatFurnitureIgnored.RemoveAt(i); continue; }
                Physics.IgnoreCollision(cc, seatFurnitureIgnored[i], true);
            }
        }

        void LockLocomotion()
        {
            if (origin == null || seatedLock) return;
            seatedLock = true;
            seatOffset = Vector3.zero;
            foreach (var provider in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>(true))
            {
                // La gravedad se deja activa para que no flote.
                if (provider.GetType().Name == "GravityProvider" || !provider.enabled) continue;
                provider.enabled = false;
                lockedProviders.Add(provider);
            }
            if (permanentSeat || KeepSeatedThroughAct3) { }   // cierre / desde el Acto 2: se queda sentado hasta el final, no se libera
            else if (holdSeatUntilAct2 != null) holdSeatUntilAct2.ActCompleted += UnlockLocomotion;
            else if (flow != null) flow.ActCompleted += UnlockLocomotion;
        }

        void UnlockLocomotion()
        {
            if (flow != null) flow.ActCompleted -= UnlockLocomotion;
            if (holdSeatUntilAct2 != null) holdSeatUntilAct2.ActCompleted -= UnlockLocomotion;
            // Si el participante estaba acercado a la laptop vuelve al asiento (la tarjeta de salida del acto cubre la vista).
            if (origin != null && seatOffset.sqrMagnitude > 0f) MoveOrigin(-seatOffset);
            seatOffset = Vector3.zero;
            seatedLock = false;
            foreach (var provider in lockedProviders)
                if (provider != null) provider.enabled = true;
            lockedProviders.Clear();
            SeatReleased?.Invoke();
        }

        void OnDestroy()
        {
            if (flow != null) flow.ActCompleted -= UnlockLocomotion;
            if (holdSeatUntilAct2 != null) holdSeatUntilAct2.ActCompleted -= UnlockLocomotion;
        }

        // Mantiene al participante en el asiento aunque se desplace fisicamente (o con el simulador XR):
        // si la cabeza se aleja mas de seatLeashRadius del asiento, se reubica el XR Origin para compensar.
        void LateUpdate()
        {
            if (!seatedLock || seatLeashRadius <= 0f || origin == null || origin.Camera == null || seatSpawn == null) return;
            Vector3 off = origin.Camera.transform.position - (seatSpawn.position + seatOffset);
            off.y = 0f;
            float excess = off.magnitude - seatLeashRadius;
            if (excess <= 0f) return;
            MoveOrigin(-off.normalized * excess);
        }
    

// ---- Acto 3 ---------------------------------------------------------------------------------------------
        // Al terminar el Acto 2 se libera la locomoción (UnlockLocomotion). En el Acto 3 el participante empieza sentado en su carpeta
        // (IsSeated = true, el cuerpo queda sentado) y puede moverse con el joystick: si se aleja se levanta y se muestra «TU CARPETA»;
        // al volver se le sienta de nuevo, mirando hacia la videollamada. Al cerrar el acto, HoldSeatForClosing lo deja sentado y bloqueado.
        bool act3Mode, act3Seated, act3Away, permanentSeat;
        Coroutine settleRoutine;

        void OnActTwoCompleted()
        {
            if (act3 == null || act3Mode || permanentSeat) return;
            if (KeepSeatedThroughAct3) { BeginLockedAct3(); return; }
            act3Mode = true;
            act3Seated = true;   // sin parpadeo de «de pie» mientras se libera la locomoción
            act3Away = false;
            freeRoam = false;
            if (settleRoutine != null) StopCoroutine(settleRoutine);
            settleRoutine = StartCoroutine(SettleAtSeat(.5f, true));
        }

        // Acto 2 → Acto 3 con el movimiento bloqueado: no se libera la locomoción (sigue sentado y bloqueado, igual que en el Acto 1/2);
        // solo se asegura el asiento y se orienta hacia la videollamada. Ninguna entrada del joystick puede levantarlo ni desplazarlo.
        void BeginLockedAct3()
        {
            act3Mode = true;
            act3Away = false;
            freeRoam = false;
            ShowReturnGuide(false);
            if (!seatedLock)   // por si se llega aquí sin haberse sentado (p. ej. salto de depuración)
            {
                PlaceAtSeat();
                LockLocomotion();
            }
            if (settleRoutine != null) StopCoroutine(settleRoutine);
            settleRoutine = StartCoroutine(SettleAtSeat(.5f, false));
        }

        void UpdateAct3Seat(Transform head)
        {
            if (KeepSeatedThroughAct3) return;   // bloqueado: no hay levantarse ni «TU CARPETA»
            if (head == null || seatSpawn == null || settleRoutine != null) return;
            Vector3 d = head.position - seatSpawn.position;
            d.y = 0f;
            float distance = d.magnitude;
            if (!act3Away)
            {
                if (distance <= act3LeaveDistance) return;
                act3Away = true;
                act3Seated = false;
                ShowReturnGuide(true);
            }
            else if (distance <= act3ReturnRadius)
            {
                act3Away = false;
                ShowReturnGuide(false);
                settleRoutine = StartCoroutine(SettleAtSeat(.35f, false));
            }
        }

        // Lleva suavemente la cabeza al punto del asiento y la orienta como el asiento (hacia la laptop / videollamada).
        IEnumerator SettleAtSeat(float seconds, bool waitFrame)
        {
            act3Seated = true;
            if (waitFrame) yield return null;   // deja que termine UnlockLocomotion
            if (origin != null && origin.Camera != null && seatSpawn != null)
            {
                Vector3 seatForward = Vector3.ProjectOnPlane(seatSpawn.forward, Vector3.up);
                if (seatForward.sqrMagnitude < .0001f) seatForward = Vector3.forward;
                Vector3 headForward = Vector3.ProjectOnPlane(origin.Camera.transform.forward, Vector3.up);
                float totalYaw = headForward.sqrMagnitude > .0001f ? Vector3.SignedAngle(headForward, seatForward, Vector3.up) : 0f;
                Vector3 totalMove = seatSpawn.position - origin.Camera.transform.position;
                totalMove.y = 0f;
                float done = 0f;
                for (float t = 0f; t < seconds && act3Mode; t += Time.unscaledDeltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                    float step = k - done;
                    done = k;
                    origin.RotateAroundCameraUsingOriginUp(totalYaw * step);
                    MoveOrigin(totalMove * step);
                    yield return null;
                }
                if (act3Mode) PlaceAtSeat();   // posición y orientación exactas
            }
            act3Seated = act3Mode;
            settleRoutine = null;
        }

        /// <summary>
        /// Fin del Acto 3 (lo llama ActsDirector antes de abrir el cierre): el participante queda sentado en su carpeta, sin poder levantarse
        /// ni caminar, y el panel final se coloca delante de él ya sentado. Solo actúa si el Acto 3 está asignado (Acto1.unity).
        /// </summary>
        public void HoldSeatForClosing()
        {
            if (act3 == null || permanentSeat) return;
            act3Mode = false;
            act3Seated = false;
            act3Away = false;
            if (settleRoutine != null) { StopCoroutine(settleRoutine); settleRoutine = null; }
            ShowReturnGuide(false);
            freeRoam = false;
            permanentSeat = true;
            PlaceAtSeat();
            LockLocomotion();
        }

        bool PlaceAtSeat()
        {
            if (origin == null || origin.Camera == null || seatSpawn == null) return false;
            var cc = origin.GetComponent<CharacterController>();
            bool hadCc = cc != null && cc.enabled;
            if (hadCc) cc.enabled = false;
            Vector3 fwd = seatSpawn.forward;
            fwd.y = 0f;
            origin.MatchOriginUpCameraForward(Vector3.up, fwd.normalized);
            Vector3 delta = seatSpawn.position - origin.Camera.transform.position;
            delta.y = 0f;
            origin.transform.position += delta;
            RestoreCharacterController(cc, hadCc);
            return true;
        }
}
}
