using Unity.XR.CoreUtils;
using UnityEngine;

namespace CrisisVR
{
    public enum Act1StudentStyle
    {
        /// <summary>Se inclina sobre su carpeta y escribe a ratos; levanta la vista entre frases.</summary>
        Escribe,
        /// <summary>Atento: mira la pizarra, a su carpeta o a un compañero; voltea hacia quien entra al aula.</summary>
        Observa,
        /// <summary>Inquieto: se acomoda, se estira hacia atrás, mira alrededor.</summary>
        Inquieto
    }

    /// <summary>
    /// Acto 1 (solo Acto1.unity): movimiento sencillo y natural para un alumno sentado que ya existe en el aula.
    /// Solo mueve las piezas del propio alumno (torso, cabeza, brazos) con transformaciones baratas: sin animator,
    /// sin asignaciones por fotograma. Los alumnos no tienen rostro, así que la acción se lee por la postura.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1StudentIdle : MonoBehaviour
    {
        [SerializeField] Act1StudentStyle style = Act1StudentStyle.Observa;
        [SerializeField, Min(1f)] float noticeRadius = 4.8f;
        [Tooltip("Coordenada Z (mundo) de la pared de la entrada: solo notan al participante cuando ya está dentro del aula.")]
        [SerializeField] float doorLineZ = -5.2f;
        [SerializeField, Range(0f, 1.5f)] float intensity = 1f;

        // Pivotes en el espacio local del alumno (cadera, cuello, hombro derecho).
        static readonly Vector3 HipPivot = new Vector3(0f, .6f, -.05f);
        static readonly Vector3 NeckPivot = new Vector3(0f, 1.08f, -.03f);
        static readonly Vector3 ShoulderPivotR = new Vector3(.21f, .86f, -.05f);

        struct Part
        {
            public Transform t;
            public Vector3 pos;
            public Quaternion rot;
        }

        Part torso, head, armL, armR;
        Vector3 torsoScale;
        Transform player;
        float nextPlayerSearch;
        float clock, phaseOffset;

        // Objetivos y valores suavizados (grados).
        float tLean, tTurn, tRoll, tDip, tWrite;
        float lean, turn, roll, dip, write;
        float timer, noticeLeft, noticeCooldown;
        bool writing;

        void Awake()
        {
            torso = Grab("Torso");
            head = Grab("Cabeza");
            armL = Grab("Brazo_Izq");
            armR = Grab("Brazo_Der");
            if (torso.t != null) torsoScale = torso.t.localScale;
            phaseOffset = Random.value * 10f;
            timer = Random.Range(.5f, 3f);
            noticeCooldown = Random.Range(0f, 2f);
            writing = style == Act1StudentStyle.Escribe;
        }

        Part Grab(string childName)
        {
            var t = transform.Find(childName);
            var p = new Part { t = t };
            if (t != null) { p.pos = t.localPosition; p.rot = t.localRotation; }
            return p;
        }

        /// <summary>Vuelve a la postura de reposo (p. ej. al sentarse de nuevo tras ser llamado por el profesor).</summary>
        public void ResetPose()
        {
            lean = turn = roll = dip = write = 0f;
            tLean = tTurn = tRoll = tDip = tWrite = 0f;
            noticeLeft = 0f;
            timer = Random.Range(.5f, 2f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            clock += dt;
            noticeCooldown -= dt;
            if (player == null) FindPlayer();

            switch (style)
            {
                case Act1StudentStyle.Escribe: Escribe(dt); break;
                case Act1StudentStyle.Observa: Observa(dt); break;
                default: Inquieto(dt); break;
            }

            float k = 1f - Mathf.Exp(-3.2f * dt);
            lean = Mathf.Lerp(lean, tLean * intensity, k);
            turn = Mathf.Lerp(turn, tTurn * intensity, k);
            roll = Mathf.Lerp(roll, tRoll * intensity, k);
            dip = Mathf.Lerp(dip, tDip * intensity, k);
            write = Mathf.Lerp(write, tWrite, 1f - Mathf.Exp(-6f * dt));
            Apply();
        }

        // ---- Comportamientos -------------------------------------------------------------------------------------

        void Escribe(float dt)
        {
            timer -= dt;
            if (timer <= 0f)
            {
                writing = !writing;
                timer = writing ? Random.Range(3.5f, 7f) : Random.Range(1.2f, 2.8f);
                if (!writing) { tTurn = Random.Range(-14f, 14f); tDip = Random.Range(-6f, 0f); tLean = 3f; }
            }
            if (writing)
            {
                tLean = 11f;
                tDip = 14f + 2f * Mathf.Sin(clock * 1.3f + phaseOffset);
                tTurn = 3f * Mathf.Sin(clock * .5f + phaseOffset);
                tWrite = 1f;
            }
            else tWrite = 0f;
            tRoll = 0f;
        }

        void Observa(float dt)
        {
            tWrite = 0f;
            tRoll = 0f;
            if (NoticePlayer(dt)) return;
            timer -= dt;
            if (timer > 0f) return;
            timer = Random.Range(2.5f, 6.5f);
            float r = Random.value;
            if (r < .35f) { tTurn = Random.Range(-6f, 6f); tDip = -3f; tLean = 1f; }          // a la pizarra
            else if (r < .65f) { tTurn = Random.Range(-5f, 5f); tDip = 12f; tLean = 6f; }     // a su carpeta
            else { tTurn = (Random.value < .5f ? -1f : 1f) * Random.Range(18f, 32f); tDip = 0f; tLean = 2f; } // a un compañero
        }

        void Inquieto(float dt)
        {
            tWrite = 0f;
            if (NoticePlayer(dt)) return;
            timer -= dt;
            if (timer > 0f) return;
            float r = Random.value;
            float side = Random.value < .5f ? -1f : 1f;
            if (r < .3f) { tRoll = side * Random.Range(3f, 5f); tLean = 3f; tTurn = 0f; tDip = 0f; timer = Random.Range(1.6f, 2.8f); }   // se acomoda
            else if (r < .55f) { tLean = -6f; tDip = -9f; tRoll = 0f; tTurn = 0f; timer = Random.Range(1.8f, 3f); }                      // se estira
            else if (r < .8f) { tTurn = side * Random.Range(30f, 45f); tDip = 0f; tLean = 1f; tRoll = 0f; timer = Random.Range(1.2f, 2.2f); } // mira alrededor
            else { tLean = 12f; tDip = 10f; tRoll = 0f; tTurn = 0f; timer = Random.Range(2f, 3.5f); }                                   // se inclina sobre la carpeta
        }

        // Voltea un momento hacia el participante cuando entra al aula y pasa cerca. Devuelve true mientras lo mira.
        bool NoticePlayer(float dt)
        {
            if (noticeLeft > 0f)
            {
                noticeLeft -= dt;
                LookAtPlayer();
                return noticeLeft > 0f;
            }
            if (player == null || noticeCooldown > 0f) return false;
            Vector3 p = player.position;
            if (p.z <= doorLineZ) return false;
            Vector3 d = p - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > noticeRadius * noticeRadius) return false;
            noticeLeft = Random.Range(2.2f, 3.4f);
            noticeCooldown = 40f;
            LookAtPlayer();
            return true;
        }

        void LookAtPlayer()
        {
            if (player == null) return;
            Vector3 local = transform.InverseTransformPoint(player.position);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            tTurn = Mathf.Clamp(yaw * .6f, -45f, 45f);
            tDip = -4f;
            tLean = 0f;
        }

        // ---- Aplicación de la pose -------------------------------------------------------------------------------

        void Apply()
        {
            Quaternion body = Quaternion.Euler(lean, turn, roll);

            if (torso.t != null)
            {
                // Respiración: el pecho se infla apenas (≈1.4 %).
                float b = 1f + .014f * Mathf.Sin(clock * 1.6f + phaseOffset);
                float side = 1f + (b - 1f) * .5f;
                torso.t.localScale = new Vector3(torsoScale.x * side, torsoScale.y * b, torsoScale.z * side);
                Act1PivotPose.Apply(torso.t, torso.pos, torso.rot, HipPivot, body);
            }
            if (head.t != null)
            {
                Quaternion neck = Quaternion.Euler(dip, 0f, 0f);
                Vector3 p = NeckPivot + neck * (head.pos - NeckPivot);
                head.t.localPosition = HipPivot + body * (p - HipPivot);
                head.t.localRotation = body * (neck * head.rot);
            }
            if (armL.t != null) Act1PivotPose.Apply(armL.t, armL.pos, armL.rot, HipPivot, body);
            if (armR.t != null)
            {
                // Escritura: vaivén corto del brazo derecho sobre el hombro (≈2.4 Hz con deriva lenta).
                float w = write * (4f * Mathf.Sin(clock * 15f) + 2.5f * Mathf.Sin(clock * 3.1f) + 3f);
                Quaternion q = Quaternion.Euler(0f, w, 0f);
                Vector3 p = ShoulderPivotR + q * (armR.pos - ShoulderPivotR);
                armR.t.localPosition = HipPivot + body * (p - HipPivot);
                armR.t.localRotation = body * (q * armR.rot);
            }
        }

        void FindPlayer()
        {
            if (Time.unscaledTime < nextPlayerSearch) return;
            nextPlayerSearch = Time.unscaledTime + 1f;
            var origin = FindAnyObjectByType<XROrigin>();
            if (origin != null && origin.Camera != null) player = origin.Camera.transform;
            else if (Camera.main != null) player = Camera.main.transform;
        }
    }
}
