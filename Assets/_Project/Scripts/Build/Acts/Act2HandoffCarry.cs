using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 2 (Acto1.unity): Rodrigo lleva en las manos los materiales que le entrega al participante (carpeta y tablet).
    /// Antes los objetos se reparentaban a Rodrigo con offsets fijos; como son hijos de un prefab, Unity rechaza ese SetParent
    /// y se quedaban flotando en el escenario. Ahora NO se reparenta nada: cada fotograma (LateUpdate, después del Animator)
    /// se resuelve un IK de dos huesos por brazo (hombro-codo-mano) hacia una pose de «sostener un fajo» delante del pecho y los
    /// objetos se colocan en el mundo apoyados en ambas manos (carpeta debajo, tablet encima).
    /// Al presentar el material, los brazos se extienden hacia el pupitre mientras los objetos se sueltan uno a uno.
    /// Sin rig (huesos UpperArm/LowerArm/Hand) <see cref="Valid"/> es falso y Act2Handoff usa su comportamiento anterior.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act2HandoffCarry : MonoBehaviour
    {
        sealed class Arm
        {
            public Transform upper, lower, hand;
            public float side; // +1 derecha, -1 izquierda (marco local de Rodrigo)
        }

        [Tooltip("Segundos para pasar de la animación a la pose de cargar (y de vuelta).")]
        [SerializeField, Min(.05f)] float blendSeconds = .5f;
        [Tooltip("Posición local (marco de Rodrigo) de la mano derecha al cargar; la izquierda es el espejo en X.")]
        [SerializeField] Vector3 handLocal = new Vector3(.12f, 1.05f, .20f);
        [Tooltip("Centro del fajo respecto al punto medio entre las dos manos (marco de Rodrigo).")]
        [SerializeField] Vector3 stackOffset = new Vector3(0f, .04f, .07f);
        [Tooltip("Inclinación del fajo (grados): el borde lejano baja, la tapa mira hacia arriba y hacia Rodrigo.")]
        [SerializeField] float stackPitch = 30f;
        [Tooltip("Separación entre la carpeta y la tablet apiladas (m).")]
        [SerializeField, Min(0f)] float itemGap = .024f;
        [Tooltip("Fracción del largo total del brazo al estirarlo para dejar el material.")]
        [SerializeField, Range(.5f, 1f)] float reachFactor = .92f;
        [Tooltip("Segundos que tarda un objeto en pasar de donde estaba a las manos (solo cuando se agarra desde su posición actual).")]
        [SerializeField, Min(.05f)] float grabSeconds = .55f;

        Transform body;
        Arm right, left;
        Transform bottom, top;          // carpeta (abajo) y tablet (arriba)
        float weight, goal;             // 0 = animación, 1 = pose de cargar
        float reach;                    // 0 = brazos recogidos, 1 = brazos extendidos hacia reachPoint
        bool reaching;
        bool reachStop;                 // true = las manos se detienen en el punto (agarrar); false = lo rebasan (dejar material)
        float reachSpread;              // separación lateral de las manos al alcanzar (m)
        float grab = 1f;                // 0 = el objeto aún está donde estaba, 1 = ya en las manos
        Vector3 bottomFrom, topFrom;
        Quaternion bottomFromRot, topFromRot;
        Vector3 reachPoint;

        public bool Valid { get; private set; }
        public bool Holding => bottom != null || top != null;

        /// <summary>Busca los huesos del rig de Rodrigo (CVR_Rig). Devuelve falso si no existen.</summary>
        public bool Setup(Transform bodyRoot)
        {
            body = bodyRoot;
            right = Find(bodyRoot, "R", +1f);
            left = Find(bodyRoot, "L", -1f);
            Valid = right != null && left != null;
            return Valid;
        }

        static Arm Find(Transform root, string suffix, float side)
        {
            var upper = FindDeep(root, "UpperArm." + suffix);
            var lower = FindDeep(root, "LowerArm." + suffix);
            var hand = FindDeep(root, "Hand." + suffix);
            if (upper == null || lower == null || hand == null) return null;
            return new Arm { upper = upper, lower = lower, hand = hand, side = side };
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>Empieza a cargar: carpeta debajo, tablet encima. Los objetos deben estar ya activos.</summary>
public void BeginCarry(Transform folder, Transform tablet, bool grabFromCurrent = false)
        {
            if (!Valid) return;
            bottom = folder;
            top = tablet;
            reaching = false;
            goal = 1f;
            grab = grabFromCurrent ? 0f : 1f;
            if (bottom != null) { bottomFrom = bottom.position; bottomFromRot = bottom.rotation; }
            if (top != null) { topFrom = top.position; topFromRot = top.rotation; }
        }

        /// <summary>Extiende los brazos hacia un punto del mundo (el pupitre) para dejar el material.</summary>
public void ReachToward(Vector3 worldPoint, bool stopAtPoint = false, float spread = 0f)
        {
            if (!Valid) return;
            reachPoint = worldPoint;
            reachStop = stopAtPoint;
            reachSpread = spread;
            reaching = true;
        }

        /// <summary>Suelta un objeto (Act2Handoff lo moverá al pupitre); deja de seguir a las manos.</summary>
        public void Release(Transform item)
        {
            if (item == bottom) bottom = null;
            if (item == top) top = null;
        }

        /// <summary>Termina: los brazos vuelven a la animación.</summary>
        public void EndCarry()
        {
            bottom = null;
            top = null;
            reaching = false;
            goal = 0f;
        }

        void LateUpdate()
        {
            if (!Valid || body == null) return;
            float dt = Time.deltaTime;
            weight = Mathf.MoveTowards(weight, goal, dt / blendSeconds);
            reach = Mathf.MoveTowards(reach, reaching ? 1f : 0f, dt / .35f);
            if (weight > 0f)
            {
                Solve(right);
                Solve(left);
            }
            PlaceItems();
        }

        void Solve(Arm a)
        {
            Quaternion upperAnim = a.upper.localRotation;
            Quaternion lowerAnim = a.lower.localRotation;
            Vector3 s = a.upper.position, e = a.lower.position, w = a.hand.position;
            float l1 = (e - s).magnitude, l2 = (w - e).magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f) return;

            Vector3 t = body.TransformPoint(new Vector3(handLocal.x * a.side, handLocal.y, handLocal.z));
            if (reach > 0f)
            {
                Vector3 dir = reachPoint + body.right * (a.side * reachSpread) - s;
                if (dir.sqrMagnitude > 1e-6f)
                {
                    float reachLen = (l1 + l2) * reachFactor;
                    if (reachStop) reachLen = Mathf.Min(reachLen, dir.magnitude);
                    Vector3 reachT = s + dir.normalized * reachLen;
                    t = Vector3.Lerp(t, reachT, Mathf.SmoothStep(0f, 1f, reach));
                }
            }

            Vector3 toT = t - s;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(l1 - l2) + .01f, (l1 + l2) * .995f);
            Vector3 dirT = toT.sqrMagnitude > 1e-8f ? toT.normalized : body.forward;
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            // Codo hacia abajo, un poco hacia fuera y hacia atrás.
            Vector3 pole = Vector3.ProjectOnPlane(body.right * (a.side * .45f) - body.up - body.forward * .25f, dirT);
            pole = pole.sqrMagnitude < 1e-6f ? -body.up : pole.normalized;
            Vector3 elbowGoal = s + dirT * along + pole * h;

            a.upper.rotation = Quaternion.FromToRotation(e - s, elbowGoal - s) * a.upper.rotation;
            Vector3 e2 = a.lower.position, w2 = a.hand.position;
            a.lower.rotation = Quaternion.FromToRotation(w2 - e2, s + dirT * d - e2) * a.lower.rotation;

            if (weight < 1f)
            {
                a.upper.localRotation = Quaternion.Slerp(upperAnim, a.upper.localRotation, weight);
                a.lower.localRotation = Quaternion.Slerp(lowerAnim, a.lower.localRotation, weight);
            }
        }

void PlaceItems()
        {
            if (!Holding) return;
            if (grab < 1f) grab = Mathf.MoveTowards(grab, 1f, Time.deltaTime / grabSeconds);
            float g = Mathf.SmoothStep(0f, 1f, grab);
            float lift = grab < 1f ? Mathf.Sin(Mathf.PI * g) * .05f : 0f;   // pequeño arco al levantarlo
            Vector3 mid = (right.hand.position + left.hand.position) * .5f;
            Quaternion rot = body.rotation * Quaternion.Euler(stackPitch, 0f, 0f);
            Vector3 center = mid + body.rotation * stackOffset;
            if (bottom != null) Put(bottom, center, rot, bottomFrom, bottomFromRot, g, lift);
            if (top != null) Put(top, center + rot * Vector3.up * itemGap, rot, topFrom, topFromRot, g, lift);
        }

        static void Put(Transform item, Vector3 pos, Quaternion rot, Vector3 fromPos, Quaternion fromRot, float g, float lift)
        {
            if (g < 1f)
            {
                pos = Vector3.Lerp(fromPos, pos, g);
                pos.y += lift;
                rot = Quaternion.Slerp(fromRot, rot, g);
            }
            item.SetPositionAndRotation(pos, rot);
        }
    }
}
