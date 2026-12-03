using System.Collections;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): permite que un alumno que ya existe en el aula (figura de piezas simples, sin Animator)
    /// se levante de su carpeta, camine, reciba las observaciones del profesor, regrese y se vuelva a sentar.
    /// No crea personajes: solo mueve la raíz del alumno y sus propias piezas (torso, cabeza, muslos, piernas y brazos)
    /// con transformaciones baratas, mezclando la pose sentada original con una pose de pie. Mientras actúa suspende su
    /// <see cref="Act1StudentIdle"/> (si lo tiene) y se lo devuelve al sentarse, en la misma carpeta y con la misma orientación.
    /// Lo dirige <see cref="Act1ProjectReturn"/>; sin él no hace nada.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1StudentReturnMotion : MonoBehaviour
    {
        enum SheetMode { Hidden, Traveling, InHand, ToDesk }

        [Tooltip("Fila de su carpeta (1 = la más cercana al profesor).")]
        [SerializeField, Min(1)] int row = 1;
        [Tooltip("Posición de su carpeta dentro de la fila (1 = la primera de la izquierda).")]
        [SerializeField, Min(1)] int column = 1;
        [SerializeField, Min(.3f)] float walkSpeed = 1.1f;
        [Tooltip("Cuánto avanza al levantarse (m) para quedar libre del respaldo de la silla.")]
        [SerializeField, Min(0f)] float standForward = .16f;
        [Header("Hoja en la mano")]
        [Tooltip("Inclinación (grados) con la que sostiene la hoja: 0 = horizontal, 90 = colgando vertical.")]
        [SerializeField, Range(0f, 90f)] float sheetHoldTilt = 60f;
        [Tooltip("Distancia (m) desde la palma al centro de la hoja, para que la agarre por el borde.")]
        [SerializeField, Min(0f)] float sheetGripOffset = .11f;

        const int Torso = 0, Head = 1, Thighs = 2, LegL = 3, LegR = 4, ArmL = 5, ArmR = 6, PartCount = 7;
        static readonly string[] PartNames = { "Torso", "Cabeza", "Muslos", "Pierna_Izq", "Pierna_Der", "Brazo_Izq", "Brazo_Der" };

        // Pose de pie en el espacio local del alumno (pies en y = 0). La sentada es la que ya tiene la escena.
        const float LegHeight = .86f;
        const float ReachAngle = -75f;   // brazo derecho extendido hacia adelante (grados sobre X)
        static readonly Vector3 SeatHip = new Vector3(0f, .6f, -.05f);
        static readonly Vector3 StandHip = new Vector3(0f, LegHeight, 0f);
        static readonly Vector3 SeatNeck = new Vector3(0f, 1.08f, -.03f);
        static readonly Vector3 StandNeck = new Vector3(0f, 1.42f, 0f);
        static readonly Vector3 StandTorso = new Vector3(0f, 1.13f, 0f);
        static readonly Vector3 StandHead = new Vector3(0f, 1.56f, 0f);
        static readonly Vector3 StandPelvis = new Vector3(0f, LegHeight, 0f);
        static readonly Vector3 StandPelvisScale = new Vector3(.3f, .16f, .2f);
        static readonly Quaternion StandArmRot = Quaternion.Euler(-90f, 0f, 0f);

        struct Part
        {
            public Transform t;
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 scale;
        }

        readonly Part[] parts = new Part[PartCount];
        readonly Vector3[] snapPos = new Vector3[PartCount];
        readonly Quaternion[] snapRot = new Quaternion[PartCount];
        readonly Vector3[] snapScale = new Vector3[PartCount];

        Vector3 seatPos;
        Quaternion seatRot;
        Act1StudentIdle idle;
        Material sheetMaterial;
        Transform sheet;
        SheetMode sheetMode;
        Vector3 sheetFrom;
        Quaternion sheetFromRot;
        float sheetBlend;
        bool active;
        bool speaking;
        CVRSpeechMouth mouth;
        bool mouthResolved;
        Transform handBone;
        bool handResolved;

        // Estado de la pose (grados salvo stand/reach/snapW, que van de 0 a 1).
        float stand, lean, nod, headYaw, swing, reach, walkAmt, walkPhase, snapW;

        public int Row => row;
        public int Column => column;
        public Vector3 SeatPosition => seatPos;
        /// <summary>Lugar donde queda de pie, justo delante de su silla.</summary>
        public Vector3 StandPosition => seatPos + seatRot * Vector3.forward * standForward;
        public bool IsAway { get; private set; }

        public void SetSpeaking(bool value)
        {
            speaking = value;
            ResolveMouth();
            if (mouth != null) mouth.SetSpeaking(value);
        }

        // Boca: delega en CVRSpeechMouth (Shape Keys Viseme_* de ROSTRO_Cara). Si el alumno ya tiene su modelo CVR_Est_NN
        // y no trae el componente, se añade aquí. Sin modelo con cara (figura de piezas) no hace nada.
        void ResolveMouth()
        {
            if (mouthResolved) return;
            mouthResolved = true;
            mouth = GetComponentInChildren<CVRSpeechMouth>(true);
            if (mouth != null) return;
            var face = GetComponentInChildren<CVRFaceExpressions>(true);
            if (face != null) mouth = face.gameObject.AddComponent<CVRSpeechMouth>();
        }

        float ArmAngleL => -swing * .75f * stand;
        float ArmAngleR => (swing * .75f + reach * ReachAngle) * stand;
        Vector3 DeskSheetPos => seatPos + seatRot * new Vector3(.33f, .782f, .70f);
        Quaternion DeskSheetRot => seatRot * Quaternion.Euler(0f, 8f, 0f);

        public void SetSheetMaterial(Material material) => sheetMaterial = material;

        void Awake()
        {
            for (int i = 0; i < PartCount; i++)
            {
                var t = transform.Find(PartNames[i]);
                parts[i] = new Part { t = t };
                if (t != null) { parts[i].pos = t.localPosition; parts[i].rot = t.localRotation; parts[i].scale = t.localScale; }
            }
            seatPos = transform.position;
            seatRot = transform.rotation;
            idle = GetComponent<Act1StudentIdle>();
        }

        void LateUpdate()
        {
            if (active) ApplyPose();
        }

        // ---- Acciones (corrutinas que dirige Act1ProjectReturn) --------------------------------------------------

        /// <summary>Se recompone en su silla y se levanta con un ligero impulso hacia adelante.</summary>
        public IEnumerator StandUp(float duration = 1.2f)
        {
            BeginControl();
            for (float t = 0f; t < .35f; t += Time.deltaTime)
            {
                snapW = 1f - Smooth(t / .35f);
                yield return null;
            }
            snapW = 0f;

            Vector3 from = seatPos;
            Vector3 to = StandPosition;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Smooth(t / duration);
                stand = k;
                lean = 24f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k));
                transform.position = Vector3.Lerp(from, to, k);
                yield return null;
            }
            stand = 1f;
            lean = 0f;
            transform.position = to;
        }

        /// <summary>Camina en línea recta (en planta) hasta el punto indicado, girando hacia donde va.</summary>
        public IEnumerator WalkTo(Vector3 target)
        {
            while (true)
            {
                Vector3 flat = target - transform.position;
                flat.y = 0f;
                float dist = flat.magnitude;
                float dt = Time.deltaTime;
                float step = walkSpeed * dt;
                if (dist <= Mathf.Max(step, .001f))
                {
                    transform.position = new Vector3(target.x, seatPos.y, target.z);
                    yield break;
                }
                Vector3 dir = flat / dist;
                TickWalk(dt, true);
                Vector3 next = transform.position + dir * step;
                next.y = seatPos.y + Mathf.Abs(Mathf.Sin(walkPhase)) * walkAmt * .02f;
                transform.position = next;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 280f * dt);
                yield return null;
            }
        }

        /// <summary>Se detiene: el paso se asienta solo.</summary>
        public IEnumerator Halt(float duration = .25f)
        {
            float from = walkAmt;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                walkAmt = from * (1f - Smooth(t / duration));
                swing = Mathf.Sin(walkPhase) * walkAmt * 26f;
                yield return null;
            }
            walkAmt = 0f;
            swing = 0f;
            Vector3 p = transform.position;
            transform.position = new Vector3(p.x, seatPos.y, p.z);
        }

        /// <summary>Se para frente al profesor, extiende la mano, recibe la hoja de observaciones y la escucha asintiendo.</summary>
        public IEnumerator Receive(Transform professor, float duration)
        {
            yield return StartCoroutine(Halt());
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                Vector3 look = professor.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude < .0001f) break;
                Quaternion goal = Quaternion.LookRotation(look.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 320f * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation, goal) < 2f) break;
                yield return null;
            }

            EnsureSheet();
            for (float t = 0f; t < .45f; t += Time.deltaTime)
            {
                reach = Smooth(t / .45f);
                yield return null;
            }
            reach = 1f;

            // El profesor le entrega la hoja: viaja de su mano a la del alumno.
            var professorHand = FindRightHand(professor);
            sheetFrom = professorHand != null ? professorHand.position : professor.position + Vector3.up * 1.05f + professor.forward * .3f;
            sheetBlend = 0f;
            sheetMode = SheetMode.Traveling;
            sheet.gameObject.SetActive(true);
            for (float t = 0f; t < .5f; t += Time.deltaTime)
            {
                sheetBlend = t / .5f;
                yield return null;
            }
            sheetBlend = 1f;
            sheetMode = SheetMode.InHand;

            // Escucha las observaciones: asiente con la cabeza.
            float listen = Mathf.Max(.5f, duration - 1.5f);
            for (float t = 0f; t < listen; t += Time.deltaTime)
            {
                float envelope = Mathf.Clamp01(Mathf.Min(t / .4f, (listen - t) / .4f));
                nod = Mathf.Sin(t * 5.2f) * 6f * envelope;
                yield return null;
            }
            nod = 0f;

            // Baja la mano con la hoja.
            for (float t = 0f; t < .5f; t += Time.deltaTime)
            {
                reach = Mathf.Lerp(1f, .3f, Smooth(t / .5f));
                yield return null;
            }
            reach = .3f;
        }

        /// <summary>De pie junto a su silla: se gira, se sienta, deja la hoja en su pupitre y recupera su rutina.</summary>
        public IEnumerator SitDown(float duration = 1.4f)
        {
            Quaternion rotFrom = transform.rotation;
            for (float t = 0f; t < .5f; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(rotFrom, seatRot, Smooth(t / .5f));
                yield return null;
            }
            transform.rotation = seatRot;

            Vector3 from = transform.position;
            float reachFrom = reach;
            bool toDesk = false;
            float deskStart = duration * .5f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Smooth(t / duration);
                stand = 1f - k;
                lean = 20f * Mathf.Sin(Mathf.PI * k);
                reach = reachFrom * (1f - k);
                transform.position = Vector3.Lerp(from, seatPos, k);
                if (sheetMode != SheetMode.Hidden)
                {
                    if (!toDesk)
                    {
                        toDesk = true;
                        sheetFrom = sheet.position;
                        sheetFromRot = sheet.rotation;
                        sheetMode = SheetMode.ToDesk;
                    }
                    sheetBlend = Mathf.Clamp01((t - deskStart) / (duration - deskStart));
                }
                yield return null;
            }
            if (sheetMode == SheetMode.ToDesk)
            {
                sheetBlend = 1f;
                UpdateSheet();
            }
            transform.SetPositionAndRotation(seatPos, seatRot);
            EndControl();
        }

        /// <summary>Gira en su sitio (solo en planta) hasta mirar al punto indicado.</summary>
        public IEnumerator FaceToward(Vector3 worldPoint, float degreesPerSecond = 260f)
        {
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                Vector3 look = worldPoint - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude < .0001f) yield break;
                Quaternion goal = Quaternion.LookRotation(look.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, degreesPerSecond * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation, goal) < 1.5f) yield break;
                yield return null;
            }
        }

        /// <summary>
        /// Ruta de ida (misma regla que Act1ProjectReturn): sale de su carpeta por el pasillo más cercano al destino, sube por él
        /// hasta la línea frontal y se acerca. Evita atravesar los pupitres, que una línea recta sí cruzaba.
        /// </summary>
        public Vector3[] BuildAisleRoute(Vector3 destination, float frontLineZ)
        {
            Vector3 stand = StandPosition;
            float left = stand.x - 1f, right = stand.x + 1f;
            float aisle = Mathf.Abs(left - destination.x) < Mathf.Abs(right - destination.x) ? left : right;
            float front = Mathf.Min(frontLineZ, destination.z);
            float y = seatPos.y;
            return new[]
            {
                new Vector3(aisle, y, stand.z),
                new Vector3(aisle, y, front),
                new Vector3(destination.x, y, destination.z),
            };
        }

        // ---- Control de la pose ----------------------------------------------------------------------------------

        void BeginControl()
        {
            IsAway = true;
            if (idle != null) idle.enabled = false;
            for (int i = 0; i < PartCount; i++)
            {
                var t = parts[i].t;
                if (t == null) continue;
                snapPos[i] = t.localPosition;
                snapRot[i] = t.localRotation;
                snapScale[i] = t.localScale;
            }
            stand = lean = nod = headYaw = swing = reach = walkAmt = 0f;
            snapW = 1f;
            active = true;
        }

        void EndControl()
        {
            stand = lean = nod = headYaw = swing = reach = walkAmt = snapW = 0f;
            ApplyPose();
            active = false;
            IsAway = false;
            if (idle != null)
            {
                idle.ResetPose();
                idle.enabled = true;
            }
        }

        void TickWalk(float dt, bool moving)
        {
            walkAmt = Mathf.MoveTowards(walkAmt, moving ? 1f : 0f, dt * 4f);
            if (moving) walkPhase += dt * walkSpeed * 5.5f;
            swing = Mathf.Sin(walkPhase) * walkAmt * 26f;
        }

        static float Smooth(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        void Put(int i, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var t = parts[i].t;
            if (t == null) return;
            if (snapW > 0f)
            {
                pos = Vector3.Lerp(pos, snapPos[i], snapW);
                rot = Quaternion.Slerp(rot, snapRot[i], snapW);
                scale = Vector3.Lerp(scale, snapScale[i], snapW);
            }
            t.localPosition = pos;
            t.localRotation = rot;
            t.localScale = scale;
        }

        // Mezcla la pose sentada original con la de pie y le suma el balanceo de la marcha, la inclinación y el cabeceo.
        void ApplyPose()
        {
            float s = stand;
            Vector3 hip = Vector3.Lerp(SeatHip, StandHip, s);
            Quaternion body = Quaternion.Euler(lean, 0f, 0f);

            // Muslos al sentarse / pelvis de pie: no se inclinan con el tronco.
            Put(Thighs, Vector3.Lerp(parts[Thighs].pos, StandPelvis, s), parts[Thighs].rot,
                Vector3.Lerp(parts[Thighs].scale, StandPelvisScale, s));

            Vector3 torsoPos = Vector3.Lerp(parts[Torso].pos, StandTorso, s);
            Put(Torso, hip + body * (torsoPos - hip), body * parts[Torso].rot, parts[Torso].scale);

            Vector3 headPos = Vector3.Lerp(parts[Head].pos, StandHead, s);
            Vector3 neck = Vector3.Lerp(SeatNeck, StandNeck, s);
            float speechNod = speaking ? Mathf.Sin(Time.unscaledTime * 3.2f) * 3f : 0f;
            Quaternion nodQ = Quaternion.Euler(nod + speechNod, headYaw, 0f);
            Vector3 head = neck + nodQ * (headPos - neck);
            Put(Head, hip + body * (head - hip), body * (nodQ * parts[Head].rot), parts[Head].scale);

            // Piernas: de la pose sentada (muslos + espinillas) a dos piernas largas que se balancean desde la cadera.
            for (int k = 0; k < 2; k++)
            {
                int i = k == 0 ? LegL : LegR;
                float x = parts[i].pos.x;
                Vector3 standPos = new Vector3(x, LegHeight * .5f, 0f);
                Vector3 pivot = new Vector3(x, LegHeight, 0f);
                Vector3 scale = Vector3.Lerp(parts[i].scale, new Vector3(parts[i].scale.x, LegHeight, parts[i].scale.z), s);
                Vector3 pos0 = Vector3.Lerp(parts[i].pos, standPos, s);
                Quaternion q = Quaternion.Euler((k == 0 ? swing : -swing) * s, 0f, 0f);
                Put(i, pivot + q * (pos0 - pivot), q * parts[i].rot, scale);
            }

            // Brazos: de apoyados en la carpeta a colgando, con balanceo opuesto a las piernas y el derecho que recibe la hoja.
            for (int k = 0; k < 2; k++)
            {
                int i = k == 0 ? ArmL : ArmR;
                float sign = k == 0 ? -1f : 1f;
                Vector3 pos0 = Vector3.Lerp(parts[i].pos, new Vector3(sign * .235f, 1.10f, 0f), s);
                Quaternion rot0 = Quaternion.Slerp(parts[i].rot, StandArmRot, s);
                Vector3 shoulder = Vector3.Lerp(new Vector3(sign * .21f, .86f, -.05f), new Vector3(sign * .235f, 1.30f, 0f), s);
                Quaternion qa = Quaternion.Euler(k == 0 ? ArmAngleL : ArmAngleR, 0f, 0f);
                Vector3 p1 = shoulder + qa * (pos0 - shoulder);
                Put(i, hip + body * (p1 - hip), body * (qa * rot0), parts[i].scale);
            }

            UpdateSheet();
        }

        // ---- Hoja de observaciones -------------------------------------------------------------------------------

        void EnsureSheet()
        {
            if (sheet != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Hoja_Devolucion_" + name;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            go.transform.SetParent(transform.parent, true);
            go.transform.localScale = new Vector3(.21f, .004f, .30f);
            var renderer = go.GetComponent<Renderer>();
            if (sheetMaterial != null) renderer.sharedMaterial = sheetMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sheet = go.transform;
            go.SetActive(false);
        }

        Transform ResolveHand()
        {
            if (handResolved) return handBone;
            handResolved = true;
            handBone = FindRightHand(transform);
            return handBone;
        }

        // Hueso de la mano derecha del rig (humanoide o generic). Ignora las mallas "BASE_*" que no se animan.
        static Transform FindRightHand(Transform root)
        {
            if (root == null) return null;
            var animator = root.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.avatar != null && animator.avatar.isHuman)
            {
                var bone = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (bone != null) return bone;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("BASE_")) continue;
                if (n == "Hand.R" || n == "Hand_R" || n == "hand_r" || n == "RightHand" || n == "mixamorig:RightHand")
                    return t;
            }
            return null;
        }

        void UpdateSheet()
        {
            if (sheet == null || sheetMode == SheetMode.Hidden) return;

            // Mano derecha: el hueso real del rig (Hand.R). Si el alumno aún fuera la figura de piezas, se usa la mano de piezas.
            Vector3 handWorld;
            Quaternion handRot;
            Transform handTransform = ResolveHand();
            if (handTransform != null)
            {
                handRot = transform.rotation * Quaternion.Euler(sheetHoldTilt, 0f, 0f);
                Vector3 palm = handTransform.position + transform.rotation * new Vector3(0f, -.02f, .03f);
                // La hoja se sostiene por su borde de arriba: el centro queda un poco más allá de la palma.
                handWorld = palm + handRot * new Vector3(0f, 0f, sheetGripOffset);
            }
            else
            {
                Vector3 hip = Vector3.Lerp(SeatHip, StandHip, stand);
                Quaternion body = Quaternion.Euler(lean, 0f, 0f);
                Vector3 hand = new Vector3(.235f, 1.30f, 0f) + Quaternion.Euler(ArmAngleR, 0f, 0f) * new Vector3(0f, -.4f, 0f);
                handWorld = transform.TransformPoint(hip + body * (hand - hip));
                float raised = Mathf.InverseLerp(0f, ReachAngle, ArmAngleR);
                handRot = transform.rotation * Quaternion.Euler(Mathf.Lerp(78f, 6f, raised), 0f, 0f);
            }


            switch (sheetMode)
            {
                case SheetMode.Traveling:
                    sheet.SetPositionAndRotation(Vector3.Lerp(sheetFrom, handWorld, Smooth(sheetBlend)), handRot);
                    break;
                case SheetMode.InHand:
                    sheet.SetPositionAndRotation(handWorld, handRot);
                    break;
                case SheetMode.ToDesk:
                    float k = Smooth(sheetBlend);
                    sheet.SetPositionAndRotation(Vector3.Lerp(sheetFrom, DeskSheetPos, k), Quaternion.Slerp(sheetFromRot, DeskSheetRot, k));
                    break;
            }
        }
    }
}
