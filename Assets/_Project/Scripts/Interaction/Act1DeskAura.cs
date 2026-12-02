using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): luz suave en el piso frente al escritorio del profesor, sin textos ni objetos flotantes.
    /// Aparece con un fundido cuando Miguel llama al participante (Act1ProjectReturn.BeginPlayerTurn llama a <see cref="Show"/>).
    /// Al entrar el participante en la luz:
    ///  - la luz se desvanece despacio y se desactiva;
    ///  - se bloquean los mandos de locomoción (caminar y girar; la gravedad sigue activa) y la cabeza queda limitada
    ///    a un radio alrededor del punto, para que solo escuche al profesor;
    ///  - Act1ProjectReturn considera que llegó al escritorio y Miguel da la retroalimentación (Act1Flow);
    ///  - al terminar la retroalimentación (Act1Flow.AwaitingDecision / DecisionRegistrada) se liberan los mandos.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1DeskAura : MonoBehaviour
    {
        [SerializeField] Act1Flow flow;
        [SerializeField] XROrigin origin;
        [Tooltip("Contenedor de la luz. Se enciende con Show() y se apaga cuando termina de desvanecerse.")]
        [SerializeField] GameObject visuals;
        [Tooltip("Punto del piso donde se para el participante. Si falta, se usa este objeto.")]
        [SerializeField] Transform center;
        [SerializeField, Min(.2f)] float arriveRadius = .5f;
        [Tooltip("Radio (m, en planta) máximo de la cabeza respecto al punto mientras los mandos están bloqueados. 0 = sin límite.")]
        [SerializeField, Min(0f)] float leashRadius = .6f;

        [Header("Luz en el piso (sutil)")]
        [SerializeField] Renderer glow;
        [SerializeField] Color tint = new Color(1f, .93f, .78f, 1f);
        [SerializeField, Range(0f, 1f)] float maxAlpha = .5f;
        [SerializeField, Min(.05f)] float fadeInSeconds = 1.5f;
        [SerializeField, Min(.05f)] float fadeOutSeconds = 1.2f;
        [Tooltip("Velocidad (rad/s) de la respiración lenta de la luz.")]
        [SerializeField, Min(0f)] float breathSpeed = 1.4f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        readonly List<Behaviour> lockedProviders = new List<Behaviour>();
        MaterialPropertyBlock block;
        bool shown, arrived, released;
        float alpha;

        public bool IsShown => shown && !released;
        /// <summary>True desde que el participante entró en la luz (queda en true hasta el siguiente Show).</summary>
        public bool Arrived => arrived;
        /// <summary>True mientras los mandos están bloqueados.</summary>
        public bool Locked => lockedProviders.Count > 0;
        public bool Released => released;

        Transform Center => center != null ? center : transform;

        void Awake()
        {
            if (flow == null) flow = FindAnyObjectByType<Act1Flow>();
            if (origin == null) origin = FindAnyObjectByType<XROrigin>();
            block = new MaterialPropertyBlock();
            if (visuals != null) visuals.SetActive(false);
        }

        void OnDisable() => UnlockMovement();
        void OnDestroy() => UnlockMovement();

        /// <summary>Muestra la luz (Miguel llamó al participante).</summary>
        public void Show()
        {
            if (shown) return;
            shown = true;
            arrived = false;
            released = false;
            alpha = 0f;
            Paint(0f);
            if (visuals != null) visuals.SetActive(true);
            SessionRuntime.LogEvent("ACTO1_AURA_ESCRITORIO_VISIBLE");
        }

        void Update()
        {
            if (!shown) return;

            UpdateGlow();
            if (released) return;

            if (!arrived)
            {
                Transform head = origin != null && origin.Camera != null ? origin.Camera.transform : null;
                if (head == null) return;
                Vector3 d = head.position - Center.position;
                d.y = 0f;
                if (d.sqrMagnitude <= arriveRadius * arriveRadius) Arrive();
                return;
            }

            // La retroalimentación terminó (se abre la ventana de corrección) o el acto acabó: se liberan los mandos.
            if (flow == null || flow.AwaitingDecision || flow.DecisionRegistrada || flow.Finished) Release();
        }

        void LateUpdate()
        {
            if (!Locked || leashRadius <= 0f || origin == null || origin.Camera == null) return;
            Vector3 off = origin.Camera.transform.position - Center.position;
            off.y = 0f;
            float excess = off.magnitude - leashRadius;
            if (excess <= 0f) return;
            MoveOrigin(-off.normalized * excess);
        }

        void Arrive()
        {
            arrived = true;
            LockMovement();
            SessionRuntime.LogEvent("ACTO1_AURA_ESCRITORIO_LLEGADA mandos=bloqueados");
        }

        void Release()
        {
            if (released) return;
            released = true;
            UnlockMovement();
            SessionRuntime.LogEvent("ACTO1_AURA_ESCRITORIO_LIBERADA mandos=desbloqueados");
        }

        // ---------------------------------------------------------------- luz

        void UpdateGlow()
        {
            // Respiración lenta mientras espera; al llegar se desvanece y se apaga sola.
            float target = arrived ? 0f : maxAlpha * (.8f + .2f * Mathf.Sin(Time.time * breathSpeed));
            float speed = maxAlpha / (arrived ? fadeOutSeconds : fadeInSeconds);
            alpha = Mathf.MoveTowards(alpha, target, speed * Time.deltaTime);
            Paint(alpha);
            if (arrived && alpha <= .001f && visuals != null && visuals.activeSelf) visuals.SetActive(false);
        }

        void Paint(float a)
        {
            if (glow == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            var c = tint;
            c.a = a;
            glow.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            glow.SetPropertyBlock(block);
        }

        // ---------------------------------------------------------------- bloqueo de mandos

        void LockMovement()
        {
            if (origin == null || lockedProviders.Count > 0) return;
            foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
            {
                // La gravedad se deja activa para que no flote (igual que el bloqueo de asiento de Act1ArrivalGate).
                if (provider.GetType().Name == "GravityProvider" || !provider.enabled) continue;
                provider.enabled = false;
                lockedProviders.Add(provider);
            }
        }

        void UnlockMovement()
        {
            foreach (var provider in lockedProviders)
                if (provider != null) provider.enabled = true;
            lockedProviders.Clear();
        }

        void MoveOrigin(Vector3 delta)
        {
            var cc = origin.GetComponent<CharacterController>();
            bool hadCc = cc != null && cc.enabled;
            if (hadCc) cc.enabled = false;
            origin.transform.position += delta;
            if (hadCc) cc.enabled = true;
        }
    }
}
