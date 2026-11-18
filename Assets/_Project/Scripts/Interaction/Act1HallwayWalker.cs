using Unity.XR.CoreUtils;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): persona de ambientación que cruza la puerta del instituto, camina por el pasillo y entra a otro
    /// salón (abre la puerta, se mete en el vano y la puerta se cierra). Es solo decorado: sin colliders, sin animator, sin
    /// asignaciones por fotograma; mueve la raíz por una ruta y balancea piernas y brazos con transformaciones baratas.
    /// Empieza cuando el participante está a cierta distancia (y nunca encima de él), para que se la vea en movimiento.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1HallwayWalker : MonoBehaviour
    {
        enum State { Waiting, Walking, AtDoor, Entering, Inside, Cooldown }

        [Tooltip("Hijo con las piezas del cuerpo. Se oculta mientras la persona no está en escena.")]
        [SerializeField] Transform visual;
        [SerializeField] Transform legL;
        [SerializeField] Transform legR;
        [SerializeField] Transform armL;
        [SerializeField] Transform armR;
        [Tooltip("Puntos del recorrido, en orden. Con puerta: el penúltimo es donde se detiene a abrirla y el último queda dentro del vano (ahí desaparece). Sin puerta: desaparece en el último.")]
        [SerializeField] Transform[] route;
        [SerializeField] Act1HallwayDoor door;
        [SerializeField, Min(.3f)] float speed = 1.2f;
        [SerializeField, Min(0f)] float startDelay;
        [Tooltip("Solo empieza si la cabeza del participante está a menos de esta distancia (m) del primer punto. 0 = sin condición.")]
        [SerializeField, Min(0f)] float startWhenPlayerWithin;
        [Tooltip("...y a más de esta distancia, para que nunca aparezca encima del participante.")]
        [SerializeField, Min(0f)] float minSpawnDistance = 4f;
        [Tooltip("0 = una sola vez. Mayor que 0 = vuelve a empezar tras esta pausa (s).")]
        [SerializeField, Min(0f)] float repeatDelay;

        State state = State.Waiting;
        Transform head;
        float nextHeadSearch;
        float timer;
        float swing, phase;
        int index;
        bool finished;

        void Awake()
        {
            timer = startDelay;
            if (visual != null) visual.gameObject.SetActive(false);
        }

        void Update()
        {
            if (route == null || route.Length < 2 || visual == null || finished) return;
            if (GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            bool moving = false;

            switch (state)
            {
                case State.Waiting: TickWaiting(dt); break;
                case State.Walking: moving = Walk(dt); break;
                case State.AtDoor: TickAtDoor(dt); break;
                case State.Entering: moving = Enter(dt); break;
                case State.Inside: TickInside(dt); break;
                case State.Cooldown: TickCooldown(dt); break;
            }

            if (state == State.Walking || state == State.AtDoor || state == State.Entering) Animate(dt, moving);
        }

        // ---- Estados ---------------------------------------------------------------------------------------------

        void TickWaiting(float dt)
        {
            if (startWhenPlayerWithin > 0f)
            {
                if (head == null) { FindHead(); return; }
                Vector3 d = head.position - route[0].position;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > startWhenPlayerWithin || dist < minSpawnDistance) return;
            }
            timer -= dt;
            if (timer > 0f) return;

            Vector3 first = route[0].position;
            Vector3 toNext = route[1].position - first;
            toNext.y = 0f;
            transform.position = first;
            if (toNext.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(toNext.normalized, Vector3.up);
            swing = 0f;
            visual.gameObject.SetActive(true);
            index = 1;
            state = State.Walking;
        }

        bool Walk(float dt)
        {
            int last = route.Length - 1;
            if (MoveToward(route[index].position, speed, dt))
            {
                // Con puerta: se detiene en el penúltimo punto y la abre antes de entrar.
                if (door != null && index == last - 1)
                {
                    state = State.AtDoor;
                    timer = .35f;
                    door.SetOpen(true);
                    return false;
                }
                if (index >= last) { Vanish(); return false; }
                index++;
            }
            return true;
        }

        void TickAtDoor(float dt)
        {
            TurnToward(route[route.Length - 1].position, dt);
            timer -= dt;
            if (timer > 0f || door.OpenAmount < .85f) return;
            index = route.Length - 1;
            state = State.Entering;
        }

        bool Enter(float dt)
        {
            if (!MoveToward(route[index].position, speed * .85f, dt)) return true;
            // Ya quedó detrás del vano oscuro: desaparece y la puerta se deja cerrar.
            visual.gameObject.SetActive(false);
            timer = .9f;
            state = State.Inside;
            return false;
        }

        void TickInside(float dt)
        {
            timer -= dt;
            if (timer > 0f) return;
            if (door != null) door.SetOpen(false);
            EndCycle();
        }

        void TickCooldown(float dt)
        {
            timer -= dt;
            if (timer > 0f) return;
            timer = 0f;
            state = State.Waiting;
        }

        void Vanish()
        {
            visual.gameObject.SetActive(false);
            EndCycle();
        }

        void EndCycle()
        {
            if (repeatDelay <= 0f) { finished = true; return; }
            timer = repeatDelay;
            state = State.Cooldown;
        }

        // ---- Movimiento ------------------------------------------------------------------------------------------

        // Devuelve true al llegar al punto.
        bool MoveToward(Vector3 target, float spd, float dt)
        {
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            float dist = flat.magnitude;
            float step = spd * dt;
            if (dist <= step)
            {
                transform.position = new Vector3(target.x, target.y, target.z);
                return true;
            }
            Vector3 dir = flat / dist;
            transform.position += dir * step;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 360f * dt);
            return false;
        }

        void TurnToward(Vector3 target, float dt)
        {
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < .0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat.normalized, Vector3.up), 360f * dt);
        }

        // Paso natural: piernas y brazos opuestos, con un pequeño rebote de la cadera. Al detenerse se asientan solos.
        void Animate(float dt, bool moving)
        {
            swing = Mathf.MoveTowards(swing, moving ? 1f : 0f, dt * 4f);
            if (moving) phase += dt * speed * 5.2f;
            float s = Mathf.Sin(phase) * swing;
            if (legL != null) legL.localRotation = Quaternion.Euler(s * 28f, 0f, 0f);
            if (legR != null) legR.localRotation = Quaternion.Euler(-s * 28f, 0f, 0f);
            if (armL != null) armL.localRotation = Quaternion.Euler(-s * 22f, 0f, 0f);
            if (armR != null) armR.localRotation = Quaternion.Euler(s * 22f, 0f, 0f);
            visual.localPosition = new Vector3(0f, Mathf.Abs(s) * .018f, 0f);
        }

        void FindHead()
        {
            if (Time.unscaledTime < nextHeadSearch) return;
            nextHeadSearch = Time.unscaledTime + 1f;
            var origin = FindAnyObjectByType<XROrigin>();
            if (origin != null && origin.Camera != null) head = origin.Camera.transform;
            else if (Camera.main != null) head = Camera.main.transform;
        }
    }
}
