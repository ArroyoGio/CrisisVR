using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Controla las actividades visibles, naturales y colaborativas de cada estudiante sentado en Acto 1:
    /// - Interacciones reales con su laptop (escribir en teclado, usar touchpad, pausas para leer la pantalla, reacomodarse).
    /// - Interacciones sociales con compañeros (girarse a conversar, escuchar y asentir, señalar la pantalla, colaborar alrededor de una laptop).
    /// Se ejecuta en LateUpdate después del Animator (y antes de Act1StudentBlink), mezclando suavemente su peso a 0
    /// cuando el estudiante se levanta (Act1StudentRigDriver.IsSittingPose == false). Optimizado para Meta Quest 3.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(105)]
    public sealed class Act1StudentSeatedPosture : MonoBehaviour
    {
        public enum ActivityState
        {
            TypeOnKeyboard,
            ReadScreen,
            UseTouchpad,
            AdjustPosture,
            ConverseSpeaker,
            ConverseListener,
            PointAtScreen,
            CollaborateWatch
        }

        [Header("Intensidad y Rendimiento")]
        [SerializeField, Range(0f, 1.5f)] float intensity = 1f;
        [SerializeField] bool cullWhenInvisible = true;

        Act1StudentRigDriver rigDriver;
        Act1StudentReturnMotion returnMotion;
        Renderer visibilityProbe;

        Transform spine, chest, neck, head;
        Transform upperArmL, lowerArmL, handL;
        Transform upperArmR, lowerArmR, handR;

        float upperLenL = 0.155f, lowerLenL = 0.155f;
        float upperLenR = 0.155f, lowerLenR = 0.155f;

        // Anclas de la laptop propia (en mundo)
        bool hasLaptop;
        Vector3 laptopKeyboardL, laptopKeyboardR, laptopTouchpad, laptopScreen;

        // Estado actual
        ActivityState state = ActivityState.TypeOnKeyboard;
        float stateTimer;
        float socialCooldown;
        float clock;
        float phaseOffset;
        float personalitySpeed = 1f;
        float activeWeight;

        // Estado social / colaborativo
        Act1StudentSeatedPosture partner;
        Vector3 sharedScreenWorld;
        bool partnerIsHost;
        float nodTimer;

        // Ráfagas de escritura (pausas breves naturales entre ráfagas)
        float typingBurstTimer;
        bool typingBurstActive = true;

        // Objetivos de rotación aditiva (grados locales)
        Vector3 tSpine, tChest, tNeck, tHead;
        Vector3 cSpine, cChest, cNeck, cHead;

        // Pesos y objetivos de IK para ambos brazos
        float tIkL, tIkR, cIkL, cIkR;
        Vector3 tTargetL, tTargetR, cTargetL, cTargetR;

        // Conversación / gestos (sin IK forzada cuando está en AdjustPosture)
        Vector3 deskRestL, deskRestR;

        bool rigResolved;

        public bool HasLaptop => hasLaptop;
        public ActivityState CurrentState => state;
        public Vector3 ScreenFocusWorldPos => laptopScreen;
        public Vector3 HeadWorldPos => head != null ? head.position : transform.position + Vector3.up * 1.15f;

        public bool IsInSocialState =>
            state == ActivityState.ConverseSpeaker ||
            state == ActivityState.ConverseListener ||
            state == ActivityState.PointAtScreen ||
            state == ActivityState.CollaborateWatch;

        public bool IsAvailableForSocial =>
            rigResolved &&
            (rigDriver == null || rigDriver.IsSittingPose) &&
            !IsInSocialState &&
            socialCooldown <= 0f;

        void Awake()
        {
            rigDriver = GetComponent<Act1StudentRigDriver>();
            returnMotion = GetComponent<Act1StudentReturnMotion>();

            phaseOffset = Random.Range(0f, 100f);
            personalitySpeed = Random.Range(0.85f, 1.18f);
            socialCooldown = Random.Range(1.5f, 6.0f);

            ResolveRig();
            ResolveLaptop();
            EnterInitialState();
        }

        void ResolveRig()
        {
            Transform root = FindChildRecursive(transform, "Hips");
            if (root == null) return;

            spine = FindChildRecursive(root, "Spine");
            chest = spine != null ? FindChildRecursive(spine, "Chest") : null;
            neck = chest != null ? FindChildRecursive(chest, "Neck") : null;
            head = neck != null ? FindChildRecursive(neck, "Head") : null;

            upperArmL = chest != null ? FindChildRecursive(chest, "UpperArm.L") : null;
            lowerArmL = upperArmL != null ? FindChildRecursive(upperArmL, "LowerArm.L") : null;
            handL = lowerArmL != null ? FindChildRecursive(lowerArmL, "Hand.L") : null;

            upperArmR = chest != null ? FindChildRecursive(chest, "UpperArm.R") : null;
            lowerArmR = upperArmR != null ? FindChildRecursive(upperArmR, "LowerArm.R") : null;
            handR = lowerArmR != null ? FindChildRecursive(lowerArmR, "Hand.R") : null;

            if (upperArmL != null && lowerArmL != null && handL != null)
            {
                float d1 = Vector3.Distance(upperArmL.position, lowerArmL.position);
                float d2 = Vector3.Distance(lowerArmL.position, handL.position);
                if (d1 > 0.05f) upperLenL = d1;
                if (d2 > 0.05f) lowerLenL = d2;
            }
            if (upperArmR != null && lowerArmR != null && handR != null)
            {
                float d1 = Vector3.Distance(upperArmR.position, lowerArmR.position);
                float d2 = Vector3.Distance(lowerArmR.position, handR.position);
                if (d1 > 0.05f) upperLenR = d1;
                if (d2 > 0.05f) lowerLenR = d2;
            }

            visibilityProbe = GetComponentInChildren<SkinnedMeshRenderer>(true);
            rigResolved = spine != null && chest != null && head != null;
        }

        void ResolveLaptop()
        {
            hasLaptop = false;
            Transform laptop = null;
            if (returnMotion != null)
            {
                string laptopName = "Laptop_" + returnMotion.Row + "_" + returnMotion.Column;
                var pupitres = GameObject.Find("Acto1 Alumnos/Pupitres");
                if (pupitres != null)
                    laptop = pupitres.transform.Find(laptopName);
                if (laptop == null)
                {
                    var go = GameObject.Find(laptopName);
                    if (go != null) laptop = go.transform;
                }
            }

            if (laptop == null) return;
            var rend = laptop.GetComponentInChildren<Renderer>();
            Vector3 c = rend != null ? rend.bounds.center : laptop.position + Vector3.up * 0.13f;

            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = Vector3.up;

            // Puntos sobre teclado, touchpad y centro de pantalla en espacio mundial
            laptopKeyboardL = c - right * 0.075f - up * 0.11f - fwd * 0.11f;
            laptopKeyboardR = c + right * 0.075f - up * 0.11f - fwd * 0.11f;
            laptopTouchpad = c + right * 0.02f - up * 0.12f - fwd * 0.16f;
            laptopScreen = c + up * 0.04f + fwd * 0.04f;

            // Puntos de descanso natural sobre el borde frontal del escritorio
            deskRestL = transform.position + fwd * 0.36f + up * 0.77f - right * 0.15f;
            deskRestR = transform.position + fwd * 0.36f + up * 0.77f + right * 0.15f;
            hasLaptop = true;
        }

        void EnterInitialState()
        {
            // Arranca escalonado entre actividades reales para evitar sincronización inicial
            float r = Random.value;
            if (hasLaptop && r < 0.45f)
                EnterTypeOnKeyboard();
            else if (hasLaptop && r < 0.75f)
                EnterReadScreen();
            else if (hasLaptop && r < 0.92f)
                EnterUseTouchpad();
            else
                EnterAdjustPosture();

            stateTimer *= Random.Range(0.35f, 1.0f);
            cTargetL = laptopKeyboardL;
            cTargetR = laptopKeyboardR;
        }

        static Transform FindChildRecursive(Transform parent, string targetName)
        {
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildRecursive(parent.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        // ---- API Social (llamada por Act1ClassroomActivityDirector) ------------------------------------------------

        public void StartConverseSpeaker(Act1StudentSeatedPosture targetPartner, float duration, bool nearOwnLaptop)
        {
            partner = targetPartner;
            partnerIsHost = nearOwnLaptop;
            state = ActivityState.ConverseSpeaker;
            stateTimer = duration;
            nodTimer = Random.Range(0.4f, 1.2f);
        }

        public void StartConverseListener(Act1StudentSeatedPosture speaker, float duration)
        {
            partner = speaker;
            state = ActivityState.ConverseListener;
            stateTimer = duration;
            nodTimer = Random.Range(0.5f, 1.4f);
        }

        public void StartPointAtScreen(Act1StudentSeatedPosture targetPartner, Vector3 screenWorld, float duration)
        {
            partner = targetPartner;
            sharedScreenWorld = screenWorld;
            state = ActivityState.PointAtScreen;
            stateTimer = duration;
        }

        public void StartCollaborateWatch(Act1StudentSeatedPosture host, Vector3 screenWorld, float duration)
        {
            partner = host;
            sharedScreenWorld = screenWorld;
            state = ActivityState.CollaborateWatch;
            stateTimer = duration;
            nodTimer = Random.Range(0.7f, 1.8f);
        }

        // ---- Bucle principal (LateUpdate) ------------------------------------------------------------------------

        void LateUpdate()
        {
            if (!rigResolved) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            clock += dt * personalitySpeed;
            if (socialCooldown > 0f) socialCooldown -= dt;

            bool sitting = rigDriver == null || rigDriver.IsSittingPose;
            float targetWeight = sitting ? intensity : 0f;
            activeWeight = Mathf.Lerp(activeWeight, targetWeight, 1f - Mathf.Exp(-4.5f * dt));

            if (!sitting && IsInSocialState)
            {
                // Si lo llamaron al frente, termina la interacción social limpiamente
                partner = null;
                EnterReadScreen();
            }

            if (sitting)
            {
                UpdateActivity(dt);
            }
            else
            {
                ClearTargets();
            }

            // Culling para Meta Quest 3: si no es visible, no resolvemos IK ni escribimos huesos
            if (cullWhenInvisible && visibilityProbe != null && !visibilityProbe.isVisible) return;
            if (activeWeight < 0.005f) return;

            float rotSmooth = 1f - Mathf.Exp(-4.2f * dt);
            cSpine = Vector3.Lerp(cSpine, tSpine, rotSmooth);
            cChest = Vector3.Lerp(cChest, tChest, rotSmooth);
            cNeck = Vector3.Lerp(cNeck, tNeck, rotSmooth);
            cHead = Vector3.Lerp(cHead, tHead, rotSmooth);

            float armSmooth = 1f - Mathf.Exp(-6.5f * dt);
            cIkL = Mathf.Lerp(cIkL, tIkL, armSmooth);
            cIkR = Mathf.Lerp(cIkR, tIkR, armSmooth);
            cTargetL = Vector3.Lerp(cTargetL, tTargetL, 1f - Mathf.Exp(-10f * dt));
            cTargetR = Vector3.Lerp(cTargetR, tTargetR, 1f - Mathf.Exp(-10f * dt));

            // 1. Aplicar torso y cabeza primero (los brazos heredan esta rotación de Chest)
            ApplyAdditive(spine, cSpine * activeWeight);
            ApplyAdditive(chest, cChest * activeWeight);
            ApplyAdditive(neck, cNeck * activeWeight);
            ApplyAdditive(head, cHead * activeWeight);

            // 2. Resolver IK analítica de 2 huesos hacia teclado, touchpad, pantalla o gestos naturales
            float ikWeightL = cIkL * activeWeight;
            if (ikWeightL > 0.01f && upperArmL != null && lowerArmL != null && handL != null)
            {
                Vector3 poleL = (-transform.right * 0.45f - transform.up * 0.85f - transform.forward * 0.25f).normalized;
                SolveArmIK(upperArmL, lowerArmL, handL, cTargetL, poleL, upperLenL, lowerLenL, ikWeightL);
            }

            float ikWeightR = cIkR * activeWeight;
            if (ikWeightR > 0.01f && upperArmR != null && lowerArmR != null && handR != null)
            {
                Vector3 poleR = (transform.right * 0.45f - transform.up * 0.85f - transform.forward * 0.25f).normalized;
                SolveArmIK(upperArmR, lowerArmR, handR, cTargetR, poleR, upperLenR, lowerLenR, ikWeightR);
            }
        }

        void UpdateActivity(float dt)
        {
            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                if (IsInSocialState)
                {
                    partner = null;
                    socialCooldown = Random.Range(4.0f, 9.0f);
                }
                PickNextIndividualState();
            }

            // Si el compañero social se levantó de su silla, volver a trabajar en la laptop
            if (IsInSocialState && partner != null && partner.rigDriver != null && !partner.rigDriver.IsSittingPose)
            {
                partner = null;
                socialCooldown = 3.0f;
                EnterReadScreen();
            }

            switch (state)
            {
                case ActivityState.TypeOnKeyboard:
                    TickTypeOnKeyboard(dt);
                    break;
                case ActivityState.ReadScreen:
                    TickReadScreen();
                    break;
                case ActivityState.UseTouchpad:
                    TickUseTouchpad();
                    break;
                case ActivityState.AdjustPosture:
                    // Pose estática suave en targets
                    break;
                case ActivityState.ConverseSpeaker:
                    TickConverseSpeaker(dt);
                    break;
                case ActivityState.ConverseListener:
                    TickConverseListener(dt);
                    break;
                case ActivityState.PointAtScreen:
                    TickPointAtScreen();
                    break;
                case ActivityState.CollaborateWatch:
                    TickCollaborateWatch(dt);
                    break;
            }
        }

        void PickNextIndividualState()
        {
            if (!hasLaptop)
            {
                EnterAdjustPosture();
                return;
            }

            // Flujo natural: después de escribir suele leer o usar touchpad; después de leer vuelve a escribir o touchpad
            float r = Random.value;
            if (state == ActivityState.TypeOnKeyboard)
            {
                if (r < 0.55f) EnterReadScreen();
                else if (r < 0.88f) EnterUseTouchpad();
                else EnterAdjustPosture();
            }
            else if (state == ActivityState.ReadScreen)
            {
                if (r < 0.62f) EnterTypeOnKeyboard();
                else if (r < 0.88f) EnterUseTouchpad();
                else EnterAdjustPosture();
            }
            else if (state == ActivityState.UseTouchpad)
            {
                if (r < 0.50f) EnterReadScreen();
                else if (r < 0.88f) EnterTypeOnKeyboard();
                else EnterAdjustPosture();
            }
            else
            {
                if (r < 0.50f) EnterTypeOnKeyboard();
                else if (r < 0.82f) EnterReadScreen();
                else EnterUseTouchpad();
            }
        }

        // ---- Estados individuales con la laptop -------------------------------------------------------------------

        void EnterTypeOnKeyboard()
        {
            state = ActivityState.TypeOnKeyboard;
            stateTimer = Random.Range(4.0f, 8.2f);
            ClearTargets();

            tSpine = new Vector3(-10f, 0f, 0f);
            tChest = new Vector3(-8f, 0f, 0f);
            AimHeadToward(laptopScreen, 0.35f, 0.45f, -18f, 10f);

            tIkL = 1f;
            tIkR = 1f;
            tTargetL = laptopKeyboardL;
            tTargetR = laptopKeyboardR;
            typingBurstActive = true;
            typingBurstTimer = Random.Range(1.2f, 2.8f);
        }

        void TickTypeOnKeyboard(float dt)
        {
            typingBurstTimer -= dt;
            if (typingBurstTimer <= 0f)
            {
                typingBurstActive = !typingBurstActive;
                typingBurstTimer = typingBurstActive ? Random.Range(1.4f, 3.0f) : Random.Range(0.35f, 0.75f);
            }

            if (typingBurstActive)
            {
                float tapL = Mathf.Sin(clock * 14.5f + phaseOffset);
                float tapR = Mathf.Sin(clock * 16.2f + phaseOffset + 1.7f);
                float sweepL = Mathf.Sin(clock * 2.3f + phaseOffset);
                float sweepR = Mathf.Cos(clock * 2.7f + phaseOffset);

                tTargetL = laptopKeyboardL + transform.right * (0.018f * sweepL) + Vector3.up * (0.012f * tapL);
                tTargetR = laptopKeyboardR + transform.right * (0.018f * sweepR) + Vector3.up * (0.012f * tapR);
            }
            else
            {
                tTargetL = laptopKeyboardL;
                tTargetR = laptopKeyboardR;
            }

            // Pequeña lectura visual mientras escribe
            float glance = Mathf.Sin(clock * 0.9f + phaseOffset) * 2.5f;
            tHead.y += glance * 0.02f;
        }

        void EnterReadScreen()
        {
            state = ActivityState.ReadScreen;
            stateTimer = Random.Range(2.6f, 5.2f);
            ClearTargets();

            // Postura ligeramente más erguida o relajada mirando la pantalla
            tSpine = new Vector3(-2.5f, Random.Range(-2f, 2f), 0f);
            tChest = new Vector3(-2.5f, 0f, 0f);
            AimHeadToward(laptopScreen, 0.4f, 0.6f, -16f, 8f);

            // Manos descansan sobre el borde del escritorio
            tIkL = 0.85f;
            tIkR = 0.85f;
            tTargetL = deskRestL;
            tTargetR = deskRestR;
        }

        void TickReadScreen()
        {
            // Micro-movimiento sutil de lectura horizontal y asentimiento leve
            float scanYaw = Mathf.Sin(clock * 1.4f + phaseOffset) * 3.5f;
            float scanPitch = Mathf.Sin(clock * 0.7f + phaseOffset) * 1.8f;
            tHead.y = Mathf.Clamp(tHead.y * 0.95f + scanYaw * 0.05f, -25f, 25f);
            tNeck.x += scanPitch * 0.015f;
        }

        void EnterUseTouchpad()
        {
            state = ActivityState.UseTouchpad;
            stateTimer = Random.Range(2.4f, 4.4f);
            ClearTargets();

            tSpine = new Vector3(-8.5f, -1.5f, 0f);
            tChest = new Vector3(-6.5f, 0f, 0f);
            AimHeadToward(laptopScreen, 0.4f, 0.55f, -16f, 8f);

            // Mano izquierda relajada en el borde; mano derecha sobre el touchpad
            tIkL = 0.85f;
            tTargetL = deskRestL;

            tIkR = 1f;
            tTargetR = laptopTouchpad;
        }

        void TickUseTouchpad()
        {
            float glideX = Mathf.Sin(clock * 2.6f + phaseOffset) * 0.024f;
            float glideZ = Mathf.Cos(clock * 1.9f + phaseOffset) * 0.016f;
            float clickTap = Mathf.Max(0f, Mathf.Sin(clock * 5.2f + phaseOffset)) * -0.008f;

            tTargetR = laptopTouchpad + transform.right * glideX + transform.forward * glideZ + Vector3.up * clickTap;
        }

        void EnterAdjustPosture()
        {
            state = ActivityState.AdjustPosture;
            stateTimer = Random.Range(1.8f, 3.0f);
            ClearTargets();

            float side = Random.value < 0.5f ? -1f : 1f;
            tSpine = new Vector3(3.5f, side * 3f, side * 2.5f);
            tChest = new Vector3(3.0f, side * 2f, side * 1.5f);
            tNeck = new Vector3(2.0f, -side * 4f, 0f);
        }

        // ---- Estados sociales y colaborativos --------------------------------------------------------------------

        void TickConverseSpeaker(float dt)
        {
            ClearTargets();
            Vector3 lookPos = partner != null ? partner.HeadWorldPos : (hasLaptop ? laptopScreen : transform.position + transform.forward);

            // Gira torso y cabeza hacia el compañero
            AimBodyAndHeadToward(lookPos, 0.15f, 0.25f, 0.30f, 0.30f);

            // Gestos naturales de mano al hablar frente al pecho/escritorio mediante IK
            float beat = Mathf.Sin(clock * 4.2f + phaseOffset);
            float beat2 = Mathf.Cos(clock * 2.8f + phaseOffset);
            Vector3 chestOrigin = chest != null ? chest.position : transform.position + Vector3.up * 0.85f;
            Vector3 toPartnerDir = (lookPos - chestOrigin);
            toPartnerDir.y = 0f;
            toPartnerDir = toPartnerDir.sqrMagnitude > 0.001f ? toPartnerDir.normalized : transform.forward;

            tIkR = 0.9f;
            tTargetR = chestOrigin + toPartnerDir * 0.24f + transform.right * 0.08f + Vector3.up * (0.04f + beat * 0.035f);
            tIkL = 0.8f;
            tTargetL = hasLaptop ? deskRestL + Vector3.up * (beat2 * 0.015f) : chestOrigin + transform.forward * 0.22f - transform.right * 0.12f;

            if (partnerIsHost && hasLaptop)
            {
                // De vez en cuando mira brevemente su propia pantalla mientras explica
                nodTimer -= dt;
                if (nodTimer <= 0f) nodTimer = Random.Range(1.5f, 2.5f);
            }
        }

        void TickConverseListener(float dt)
        {
            ClearTargets();
            Vector3 lookPos = partner != null ? partner.HeadWorldPos : transform.position + transform.forward;
            AimBodyAndHeadToward(lookPos, 0.12f, 0.22f, 0.32f, 0.34f);

            // Asentimiento natural mientras escucha
            nodTimer -= dt;
            float nodWave = Mathf.Max(0f, Mathf.Sin(clock * 3.8f + phaseOffset));
            float nodAmt = (nodTimer < 0.8f) ? -nodWave * 7.5f : 0f;
            if (nodTimer <= 0f) nodTimer = Random.Range(1.4f, 2.6f);

            tNeck.x += nodAmt * 0.45f;
            tHead.x += nodAmt * 0.55f;

            // Manos apoyadas en el borde del escritorio mientras escucha
            tIkL = hasLaptop ? 0.8f : 0f;
            tIkR = hasLaptop ? 0.8f : 0f;
            tTargetL = deskRestL;
            tTargetR = deskRestR;
        }

        void TickPointAtScreen()
        {
            ClearTargets();
            Vector3 screenPos = sharedScreenWorld;
            Vector3 partnerPos = partner != null ? partner.HeadWorldPos : screenPos;

            // Alterna mirada entre la pantalla compartida y el compañero
            bool glanceAtPartner = Mathf.Sin(clock * 1.3f + phaseOffset) > 0.35f;
            Vector3 lookPos = glanceAtPartner ? partnerPos : screenPos;

            AimBodyAndHeadToward(screenPos, 0.18f, 0.24f, 0.15f, 0.15f);
            // La cabeza sigue entre pantalla y compañero
            AimHeadToward(lookPos, 0.25f, 0.35f, -20f, 12f);

            // Determina qué brazo está más cerca de la pantalla objetivo
            Vector3 localScreen = transform.InverseTransformPoint(screenPos);
            bool useRightArm = localScreen.x >= -0.05f;
            Vector3 pointTarget = screenPos - transform.forward * 0.05f + Vector3.up * (Mathf.Sin(clock * 4.5f + phaseOffset) * 0.015f);

            if (useRightArm)
            {
                tIkR = 1f;
                tTargetR = pointTarget;
                tIkL = hasLaptop ? 0.8f : 0f;
                tTargetL = deskRestL;
            }
            else
            {
                tIkL = 1f;
                tTargetL = pointTarget;
                tIkR = hasLaptop ? 0.8f : 0f;
                tTargetR = deskRestR;
            }
        }

        void TickCollaborateWatch(float dt)
        {
            ClearTargets();
            Vector3 screenPos = sharedScreenWorld;
            Vector3 partnerPos = partner != null ? partner.HeadWorldPos : screenPos;

            // Se inclina hacia la laptop compartida y observa atentamente, mirando ocasionalmente al compañero
            bool glanceHost = Mathf.Sin(clock * 1.1f + phaseOffset) > 0.55f;
            AimBodyAndHeadToward(screenPos, 0.20f, 0.26f, 0.22f, 0.24f);
            if (glanceHost)
                AimHeadToward(partnerPos, 0.25f, 0.35f, -18f, 12f);

            // Inclinación adicional hacia adelante para ver bien la pantalla del compañero
            tSpine.x -= 4f;
            tChest.x -= 3f;

            nodTimer -= dt;
            if (nodTimer < 0.7f)
            {
                float nod = -Mathf.Max(0f, Mathf.Sin(clock * 4.0f + phaseOffset)) * 6.0f;
                tNeck.x += nod * 0.4f;
                tHead.x += nod * 0.6f;
            }
            if (nodTimer <= 0f) nodTimer = Random.Range(1.8f, 3.2f);

            tIkL = hasLaptop ? 0.85f : 0f;
            tIkR = hasLaptop ? 0.85f : 0f;
            tTargetL = deskRestL;
            tTargetR = deskRestR;
        }

        // ---- Utilidades de orientación e IK ------------------------------------------------------------------------

        void AimBodyAndHeadToward(Vector3 worldPos, float wSpine, float wChest, float wNeck, float wHead)
        {
            Vector3 origin = chest != null ? chest.position : transform.position + Vector3.up * 0.9f;
            Vector3 local = transform.InverseTransformDirection(worldPos - origin);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
            float horiz = Mathf.Sqrt(local.x * local.x + local.z * local.z);
            float pitch = Mathf.Clamp(Mathf.Atan2(local.y, Mathf.Max(0.1f, horiz)) * Mathf.Rad2Deg, -22f, 14f);

            tSpine = new Vector3(pitch * 0.15f, yaw * wSpine, 0f);
            tChest = new Vector3(pitch * 0.20f, yaw * wChest, 0f);
            tNeck = new Vector3(pitch * 0.30f, yaw * wNeck, 0f);
            tHead = new Vector3(pitch * 0.35f, yaw * wHead, 0f);
        }

        void AimHeadToward(Vector3 worldPos, float wNeck, float wHead, float minPitch, float maxPitch)
        {
            Vector3 origin = head != null ? head.position : transform.position + Vector3.up * 1.15f;
            Vector3 local = transform.InverseTransformDirection(worldPos - origin);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -60f, 60f);
            float horiz = Mathf.Sqrt(local.x * local.x + local.z * local.z);
            float pitch = Mathf.Clamp(Mathf.Atan2(local.y, Mathf.Max(0.1f, horiz)) * Mathf.Rad2Deg, minPitch, maxPitch);

            tNeck = new Vector3(pitch * 0.45f, yaw * wNeck, 0f);
            tHead = new Vector3(pitch * 0.55f, yaw * wHead, 0f);
        }

        void ClearTargets()
        {
            tSpine = tChest = tNeck = tHead = Vector3.zero;
            tIkL = tIkR = 0f;
        }

        static void ApplyAdditive(Transform bone, Vector3 eulerOffset)
        {
            if (bone == null || eulerOffset.sqrMagnitude < 0.0001f) return;
            bone.localRotation *= Quaternion.Euler(eulerOffset);
        }

        void SolveArmIK(Transform upper, Transform lower, Transform hand, Vector3 targetWorld, Vector3 poleDir, float len1, float len2, float weight)
        {
            Vector3 a = upper.position;
            Vector3 b = lower.position;
            Vector3 toTarget = targetWorld - a;

            float maxReach = (len1 + len2) * 0.96f;
            float minReach = Mathf.Abs(len1 - len2) + 0.03f;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);
            Vector3 dir = toTarget.sqrMagnitude > 1e-6f ? toTarget.normalized : transform.forward;

            float cosA = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float angleA = Mathf.Acos(cosA);

            Vector3 bendDir = poleDir - Vector3.Dot(poleDir, dir) * dir;
            if (bendDir.sqrMagnitude < 1e-5f) bendDir = Vector3.down;
            else bendDir.Normalize();

            Vector3 desiredElbow = a + dir * (len1 * Mathf.Cos(angleA)) + bendDir * (len1 * Mathf.Sin(angleA));
            Vector3 curUpperDir = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : upper.up;
            Quaternion deltaUpper = Quaternion.FromToRotation(curUpperDir, (desiredElbow - a).normalized);
            upper.rotation = Quaternion.Slerp(upper.rotation, deltaUpper * upper.rotation, weight);

            Vector3 newB = lower.position;
            Vector3 curLowerDir = (hand.position - newB).sqrMagnitude > 1e-6f ? (hand.position - newB).normalized : lower.up;
            Vector3 desiredLowerDir = (a + dir * dist - newB).normalized;
            Quaternion deltaLower = Quaternion.FromToRotation(curLowerDir, desiredLowerDir);
            lower.rotation = Quaternion.Slerp(lower.rotation, deltaLower * lower.rotation, weight);
        }
    }
}
