using System.Collections;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): Miguel empieza SENTADO en su escritorio, revisando documentos y tecleando en su laptop
    /// (alterna entre ambas cosas). Cuando el participante llega a su carpeta y se sienta (<see cref="Act1ArrivalGate.Arrived"/>)
    /// interrumpe lo que hacía, levanta la mirada, se levanta de la silla, rodea el escritorio y camina al frente del aula.
    /// Act1Flow espera a <see cref="CanStartClass"/> para iniciar el saludo, de modo que Miguel saluda ya delante de la clase.
    ///
    /// Más tarde, Act1ProjectReturn y Act1MiguelReturnToDesk reutilizan <see cref="EnterAndSit"/> para que Miguel vuelva a
    /// su escritorio y se siente frente a su laptop, y <see cref="StandAndExit"/> para que se levante cuando va a la carpeta
    /// del participante. Solo mueve a Miguel y sus hojas; no toca el flujo, la laptop del participante ni el aula.
    /// Si falta la ruta del escritorio (<c>seatRoute</c>), Miguel se comporta como antes (de pie).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1MiguelDeskRoutine : MonoBehaviour
    {
        enum Phase { Working, Noticing, Transit, Done, SeatedWork, Gather }

        [SerializeField] Act1ArrivalGate gate;
        [Tooltip("Punto (y orientación) tras su escritorio, de cara al aula, donde está sentado.")]
        [SerializeField] Transform workPoint;
        [Tooltip("Hoja del escritorio que se desliza un poco mientras revisa (opcional).")]
        [SerializeField] Transform sheet;
        [SerializeField] AudioClip pageClip;
        [SerializeField, Range(0f, 1f)] float sfxVolume = .35f;
        [Tooltip("Tiempo desde que el participante se sienta hasta que Miguel interrumpe lo que hace. La tarjeta de transición cubre la vista al principio.")]
        [SerializeField, Min(0f)] float noticeDelay = 1.6f;
        [SerializeField, Min(.1f)] float lookUpDuration = .7f;
        [SerializeField, Min(0f)] float pauseBeforeClass = .5f;
        [SerializeField, Min(.2f)] float walkSpeed = 1f;
        [Tooltip("Seguro: tiempo máximo (s) que se retiene el inicio de la clase aunque algo falle (debe cubrir levantarse y caminar al frente).")]
        [SerializeField, Min(1f)] float maxHold = 15f;
        [SerializeField] float deskLean = 14f;
        [SerializeField] float deskHeadDip = 20f;
        [Tooltip("Inclinación (grados) al agacharse sobre el escritorio a recoger sus documentos.")]
        [SerializeField] float gatherLean = 30f;

        [Header("Sentado en el escritorio")]
        [Tooltip("Ruta para entrar/salir de la silla, ordenada desde el suelo libre delante del escritorio: [0] delante, [1] junto al escritorio (Posicion_Escritorio_Miguel), [2] detrás, a un lado de la silla.")]
        [SerializeField] Transform[] seatRoute;
        [Tooltip("Laptop del escritorio de Miguel: hacia donde mira cuando teclea (opcional).")]
        [SerializeField] Transform laptop;
        [Tooltip("Cuánto baja (m) su figura al sentarse.")]
        [SerializeField, Range(0f, .8f)] float seatDrop = .4f;
        [SerializeField, Min(.3f)] float standDuration = 1.1f;
        [SerializeField] AudioClip chairClip;
        [SerializeField] AudioClip[] typeClips;

        // Pivotes en el espacio local de Miguel (cadera y cuello).
        static readonly Vector3 HipPivot = new Vector3(0f, .9f, 0f);
        static readonly Vector3 NeckPivot = new Vector3(0f, 1.52f, 0f);

        Phase phase;
        Transform body, head;
        Vector3 bodyPos, headPos, sheetPos;
        Quaternion bodyRot, headRot, sheetRot;
        Vector3 classPos, seatPos;
        Quaternion classRot, seatRot;
        float baseY;
        AudioSource source;

        float clock, noticeT, holdStart = -1f, walkPhase;
        float flipTimer = 2.5f, flipT = -1f;
        bool interrupted, released, reachedClass, poseActive = true, hasSeat, onLaptop;
        float sit;                        // 0 = de pie, 1 = sentado
        float modeTimer = 5f, typeTimer, burstLeft, restLeft = .5f;
        float lean, dip, roll, yaw;
        float tLean, tDip, tRoll, tYaw;

        public bool Released => released;

        /// <summary>True cuando Miguel ya llegó a su posición de clase y quedó orientado (primer recorrido terminado).</summary>
        public bool Finished => reachedClass;

        /// <summary>True si el escritorio tiene ruta configurada (Miguel empieza sentado).</summary>
        public bool HasSeat => hasSeat;

        /// <summary>True mientras Miguel está sentado en su silla del escritorio.</summary>
        public bool IsSeated => hasSeat && sit >= .999f;

        /// <summary>
        /// True cuando Act1Flow puede empezar el saludo. Retiene mientras el participante acaba de llegar y Miguel todavía
        /// no está delante del aula; si el flujo arranca sin el recorrido (pruebas) o algo falla, no retiene.
        /// </summary>
        public bool CanStartClass
        {
            get
            {
                if (reachedClass || gate == null || !gate.Arrived) return true;
                if (holdStart < 0f) holdStart = Time.unscaledTime;
                return Time.unscaledTime - holdStart >= maxHold;
            }
        }

        void Awake()
        {
            body = transform.Find("Cuerpo");
            head = transform.Find("Cabeza");
            if (body != null) { bodyPos = body.localPosition; bodyRot = body.localRotation; }
            if (head != null) { headPos = head.localPosition; headRot = head.localRotation; }
            classPos = transform.position;
            classRot = transform.rotation;
            baseY = classPos.y;
            if (gate == null) gate = FindAnyObjectByType<Act1ArrivalGate>();
            if (sheet != null) { sheetPos = sheet.localPosition; sheetRot = sheet.localRotation; }

            if (gate == null || workPoint == null || body == null || head == null)
            {
                // Sin lo necesario no se cambia nada: Miguel se queda donde lo dejó la escena.
                phase = Phase.Done;
                poseActive = false;
                reachedClass = true;
                return;
            }

            hasSeat = HasValidRoute();
            phase = Phase.Working;
            seatRot = workPoint.rotation;
            seatPos = new Vector3(workPoint.position.x, baseY, workPoint.position.z);
            sit = hasSeat ? 1f : 0f;
            transform.SetPositionAndRotation(new Vector3(seatPos.x, baseY - seatDrop * sit, seatPos.z), seatRot);
            lean = tLean = deskLean;
            dip = tDip = deskHeadDip;

            var host = sheet != null ? sheet.gameObject : gameObject;
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 9f;
        }

        bool HasValidRoute()
        {
            if (seatRoute == null || seatRoute.Length < 3) return false;
            foreach (var p in seatRoute) if (p == null) return false;
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            clock += dt;

            switch (phase)
            {
                case Phase.Working:
                    if (gate.Arrived) { phase = Phase.Noticing; noticeT = 0f; goto case Phase.Noticing; }
                    Work(dt, true);
                    break;
                case Phase.Noticing:
                    Notice(dt);
                    break;
                case Phase.SeatedWork:
                    Work(dt, true);
                    break;
                case Phase.Gather:
                    tLean = gatherLean; tDip = deskHeadDip * .8f; tRoll = 0f; tYaw = 0f;
                    UpdateSheet(dt, false);
                    break;
                default:
                    // En tránsito (de pie, caminando) o ya en su sitio: la figura vuelve a estar erguida.
                    tLean = 0f; tDip = 0f; tRoll = 0f; tYaw = 0f;
                    UpdateSheet(dt, false);
                    break;
            }

            bool working = phase == Phase.Working || phase == Phase.SeatedWork;
            float k = 1f - Mathf.Exp(-(working ? 3f : 6f) * dt);
            lean = Mathf.Lerp(lean, tLean, k);
            dip = Mathf.Lerp(dip, tDip, k);
            roll = Mathf.Lerp(roll, tRoll, k);
            yaw = Mathf.Lerp(yaw, tYaw, k);
        }

        // Pose en LateUpdate para imponerse a Act1ProfessorMotion (que reescribe la cabeza/torso al hablar).
        void LateUpdate()
        {
            if (!poseActive) return;
            bool upright = (phase == Phase.Transit || phase == Phase.Done) && sit <= .001f
                && Mathf.Abs(lean) < .25f && Mathf.Abs(dip) < .25f && Mathf.Abs(roll) < .25f && Mathf.Abs(yaw) < .25f;
            if (upright)
            {
                // Ya está erguido: se devuelve la pose original exacta y se cede el control a Act1ProfessorMotion.
                body.localPosition = bodyPos; body.localRotation = bodyRot;
                head.localPosition = headPos; head.localRotation = headRot;
                poseActive = false;
                return;
            }
            Quaternion bodyQ = Quaternion.Euler(lean, yaw, roll);
            Act1PivotPose.Apply(body, bodyPos, bodyRot, HipPivot, bodyQ);
            Quaternion neck = Quaternion.Euler(dip, 0f, 0f);
            Vector3 p = NeckPivot + neck * (headPos - NeckPivot);
            head.localPosition = HipPivot + bodyQ * (p - HipPivot);
            head.localRotation = bodyQ * (neck * headRot);
        }

        // ---- Fases -----------------------------------------------------------------------------------------------

        // Trabaja sentado: alterna entre revisar documentos (inclinado sobre ellos) y teclear en su laptop.
        void Work(float dt, bool allowFlip)
        {
            modeTimer -= dt;
            if (modeTimer <= 0f)
            {
                onLaptop = laptop != null && !onLaptop;
                modeTimer = onLaptop ? Random.Range(6f, 10f) : Random.Range(4.5f, 8f);
            }

            if (onLaptop)
            {
                tLean = deskLean * .7f + 3f * (.5f + .5f * Mathf.Sin(clock * .4f));
                tDip = deskHeadDip * .7f + 3f * Mathf.Sin(clock * .9f);
                tRoll = 0f;
                tYaw = YawTo(laptop, 30f);
                Type(dt);
            }
            else
            {
                tLean = deskLean + 5f * (.5f + .5f * Mathf.Sin(clock * .45f));
                tDip = deskHeadDip + 4f * Mathf.Sin(clock * 1.1f);
                tRoll = 2.5f * Mathf.Sin(clock * (2f * Mathf.PI / 6f));
                tYaw = YawTo(sheet, 20f) * .5f;
            }
            UpdateSheet(dt, allowFlip && !onLaptop);
        }

        float YawTo(Transform target, float max)
        {
            if (target == null) return 0f;
            Vector3 local = transform.InverseTransformPoint(target.position);
            return Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -max, max);
        }

        // Teclea a ráfagas: cabeceo corto y, si hay clips, clics de teclas suaves.
        void Type(float dt)
        {
            if (burstLeft > 0f)
            {
                burstLeft -= dt;
                tDip += 1.1f * Mathf.Sin(clock * 17f);
                typeTimer -= dt;
                if (typeTimer <= 0f)
                {
                    typeTimer = Random.Range(.08f, .2f);
                    if (typeClips != null && typeClips.Length > 0) PlayClip(typeClips[Random.Range(0, typeClips.Length)], .5f);
                }
                if (burstLeft <= 0f) restLeft = Random.Range(1f, 2.6f);
            }
            else
            {
                restLeft -= dt;
                if (restLeft <= 0f) burstLeft = Random.Range(1.4f, 3.2f);
            }
        }

        void Notice(float dt)
        {
            noticeT += dt;
            // Primero sigue enfrascado: la tarjeta de transición todavía cubre/aclara la vista.
            if (noticeT < noticeDelay) { Work(dt, true); return; }

            if (!interrupted) { interrupted = true; PlayClip(pageClip, .8f); }
            UpdateSheet(dt, false);      // termina el movimiento de la hoja, sin empezar otro
            tLean = 0f; tDip = -3f; tRoll = 0f; tYaw = 0f;   // se endereza y levanta la cabeza hacia el participante

            if (noticeT - noticeDelay >= lookUpDuration + pauseBeforeClass)
            {
                released = true;
                phase = Phase.Transit;
                StartCoroutine(StandAndGoToClass());
            }
        }

        // ---- Movimientos (corrutinas) ----------------------------------------------------------------------------

        // Se levanta, rodea el escritorio y camina a su posición de clase (donde la escena lo había dejado).
        IEnumerator StandAndGoToClass()
        {
            SessionRuntime.LogEvent("ACTO1_MIGUEL_SE_LEVANTA");
            yield return StartCoroutine(StandAndExit(walkSpeed));
            yield return StartCoroutine(WalkTo(new Vector3(classPos.x, baseY, classPos.z), walkSpeed));
            yield return StartCoroutine(TurnTo(classRot));
            reachedClass = true;
            phase = Phase.Done;
            SessionRuntime.LogEvent("ACTO1_MIGUEL_FRENTE_AULA");
        }

        /// <summary>Estando sentado: se levanta y sale por la ruta hasta el suelo libre delante del escritorio. Si no está sentado, no hace nada.</summary>
        public IEnumerator StandAndExit(float speed = 0f)
        {
            if (!IsSeated) yield break;
            if (speed <= 0f) speed = walkSpeed;
            phase = Phase.Transit;
            yield return StartCoroutine(StandUp());
            for (int i = seatRoute.Length - 1; i >= 0; i--)
            {
                Vector3 p = seatRoute[i].position;
                yield return StartCoroutine(WalkTo(new Vector3(p.x, baseY, p.z), speed));
            }
        }

        /// <summary>
        /// Desde el suelo libre delante del escritorio: camina por la ruta hasta la silla, se gira hacia el aula y se sienta.
        /// <paramref name="onWaypoint"/> se invoca con el índice de cada punto de la ruta al llegar a él (el [1] es el lado del escritorio).
        /// </summary>
        public IEnumerator EnterAndSit(float speed = 0f, System.Action<int> onWaypoint = null)
        {
            if (!hasSeat || IsSeated) yield break;
            if (speed <= 0f) speed = walkSpeed;
            phase = Phase.Transit;
            for (int i = 0; i < seatRoute.Length; i++)
            {
                Vector3 p = seatRoute[i].position;
                yield return StartCoroutine(WalkTo(new Vector3(p.x, baseY, p.z), speed));
                if (onWaypoint != null)
                {
                    onWaypoint(i);
                    yield return new WaitForSeconds(.1f);
                }
            }
            yield return StartCoroutine(WalkTo(seatPos, speed));
            yield return StartCoroutine(TurnTo(seatRot));
            yield return StartCoroutine(SitDown());
        }

        // ---- Salida del aula (Act2Handoff) -----------------------------------------------------------------------

        /// <summary>Camina (en planta) hasta el punto, con el mismo paso y balanceo que el resto de sus recorridos.</summary>
        public IEnumerator Walk(Vector3 target, float speed = 0f)
        {
            if (speed <= 0f) speed = walkSpeed;
            phase = Phase.Transit;
            yield return StartCoroutine(WalkTo(new Vector3(target.x, baseY, target.z), speed));
        }

        /// <summary>Se gira hacia un punto del mundo.</summary>
        public IEnumerator Face(Vector3 worldPoint)
        {
            Vector3 d = worldPoint - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < .0001f) yield break;
            yield return StartCoroutine(TurnTo(Quaternion.LookRotation(d.normalized, Vector3.up)));
        }

        /// <summary>Se inclina sobre el escritorio a recoger algo y se mantiene así hasta <see cref="StraightenUp"/>.</summary>
        public void LeanOver()
        {
            poseActive = true;
            phase = Phase.Gather;
        }

        public void StraightenUp()
        {
            if (phase == Phase.Gather) phase = Phase.Transit;
        }

        /// <summary>Suelta la hoja del escritorio para que Miguel pueda llevársela; deja de animarla sobre la mesa.</summary>
        public Transform DetachSheet()
        {
            var s = sheet;
            sheet = null;
            flipT = -1f;
            return s;
        }

        public void PlayPickupSound() => PlayClip(pageClip, 1f);

        IEnumerator StandUp()
        {
            poseActive = true;
            PlayClip(chairClip, .9f);
            float from = sit;
            for (float t = 0f; t < standDuration; t += Time.deltaTime)
            {
                sit = Mathf.Lerp(from, 0f, Smooth(t / standDuration));
                ApplyHeight(0f);
                yield return null;
            }
            sit = 0f;
            ApplyHeight(0f);
        }

        IEnumerator SitDown()
        {
            poseActive = true;
            PlayClip(chairClip, .9f);
            float from = sit;
            for (float t = 0f; t < standDuration; t += Time.deltaTime)
            {
                sit = Mathf.Lerp(from, 1f, Smooth(t / standDuration));
                ApplyHeight(0f);
                yield return null;
            }
            sit = 1f;
            ApplyHeight(0f);
            onLaptop = laptop != null;
            modeTimer = Random.Range(6f, 9f);
            burstLeft = 0f;
            restLeft = .4f;
            phase = Phase.SeatedWork;
        }

        IEnumerator WalkTo(Vector3 target, float speed)
        {
            bool arrived = false;
            while (!arrived)
            {
                Vector3 flat = target - transform.position;
                flat.y = 0f;
                float dist = flat.magnitude;
                float dt = Time.deltaTime;
                float step = speed * dt;
                if (dist <= Mathf.Max(step, .001f))
                {
                    transform.position = new Vector3(target.x, baseY, target.z);
                    arrived = true;
                }
                else
                {
                    Vector3 dir = flat / dist;
                    walkPhase += dt * speed * 7f;
                    Vector3 next = transform.position + dir * step;
                    next.y = baseY + Mathf.Abs(Mathf.Sin(walkPhase)) * .012f;
                    transform.position = next;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 220f * dt);
                    yield return null;
                }
            }
        }

        IEnumerator TurnTo(Quaternion goal)
        {
            while (Quaternion.Angle(transform.rotation, goal) > .5f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 220f * Time.deltaTime);
                yield return null;
            }
            transform.rotation = goal;
        }

        void ApplyHeight(float bob)
        {
            Vector3 p = transform.position;
            p.y = baseY - seatDrop * sit + bob;
            transform.position = p;
        }

        static float Smooth(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        // ---- Hoja y sonido ---------------------------------------------------------------------------------------

        void UpdateSheet(float dt, bool allowStart)
        {
            if (flipT < 0f)
            {
                if (!allowStart || sheet == null) return;
                flipTimer -= dt;
                if (flipTimer > 0f) return;
                flipT = 0f;
                PlayClip(pageClip, 1f);
            }
            flipT += dt / 1.3f;
            float s = Mathf.Sin(Mathf.PI * Mathf.Clamp01(flipT));
            if (sheet != null)
            {
                sheet.localPosition = sheetPos + new Vector3(.09f * s, .012f * s, 0f);
                sheet.localRotation = sheetRot * Quaternion.Euler(0f, 8f * s, 0f);
            }
            tDip += 5f * s;   // se agacha un poco más al pasar la hoja
            if (flipT >= 1f)
            {
                flipT = -1f;
                flipTimer = Random.Range(5.5f, 9f);
                if (sheet != null) { sheet.localPosition = sheetPos; sheet.localRotation = sheetRot; }
            }
        }

        void PlayClip(AudioClip clip, float gain)
        {
            if (clip == null || source == null) return;
            source.pitch = Random.Range(.95f, 1.05f);
            source.PlayOneShot(clip, sfxVolume * gain);
        }
    }
}
