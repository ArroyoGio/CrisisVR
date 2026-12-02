using UnityEngine;

namespace CrisisVR.Core
{
    /// <summary>
    /// Mantiene al jugador siempre a nivel del piso: no puede saltar, escalar ni subirse
    /// a sillas, mesas u otros objetos. Se coloca en el XR Origin.
    /// - Reduce el stepOffset del CharacterController para que no "suba escalones" del alto de una silla.
    /// - Desactiva los providers de salto, escalada y grab-move (mover el cuerpo agarrando el mundo).
    /// - Como salvaguarda, si el rig sube por encima del piso inicial lo devuelve al piso.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public class PlayerGroundLock : MonoBehaviour
    {
        [Header("CharacterController")]
        [Tooltip("Altura maxima de escalon que el jugador puede subir. Debe ser menor que cualquier silla o mesa.")]
        [SerializeField] float stepOffset = 0.05f;

        [Header("Bloqueo de movimiento vertical")]
        [SerializeField] bool disableJump = true;
        [SerializeField] bool disableClimb = true;
        [SerializeField] bool disableGrabMove = true;

        [Header("Salvaguarda de piso")]
        [Tooltip("Si esta activo, el rig nunca puede quedar por encima del piso inicial.")]
        [SerializeField] bool lockToStartFloor = true;
        [Tooltip("Tolerancia (m) sobre el piso inicial antes de bajar al jugador.")]
        [SerializeField] float maxRiseAboveFloor = 0.06f;

        CharacterController _cc;
        float _floorY;

        static readonly string[] JumpTypes = { "JumpProvider" };
        static readonly string[] ClimbTypes = { "ClimbProvider", "ClimbTeleportInteractor", "ClimbInteractable" };
        static readonly string[] GrabMoveTypes = { "GrabMoveProvider", "TwoHandedGrabMoveProvider" };

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _floorY = transform.position.y;
            ApplyLimits();
        }

        void OnEnable()
        {
            // Por si algun otro script reactiva los providers o cambia el stepOffset.
            ApplyLimits();
        }

        void ApplyLimits()
        {
            if (_cc != null)
                _cc.stepOffset = Mathf.Min(_cc.stepOffset, stepOffset);

            if (disableJump) DisableByTypeName(JumpTypes);
            if (disableClimb) DisableByTypeName(ClimbTypes);
            if (disableGrabMove) DisableByTypeName(GrabMoveTypes);
        }

        // Se busca por nombre de tipo para no depender de los asmdef/namespaces del XRI.
        void DisableByTypeName(string[] typeNames)
        {
            var behaviours = GetComponentsInChildren<Behaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                var b = behaviours[i];
                if (b == null || !b.enabled) continue;
                var n = b.GetType().Name;
                for (int t = 0; t < typeNames.Length; t++)
                {
                    if (n == typeNames[t]) { b.enabled = false; break; }
                }
            }
        }

        void LateUpdate()
        {
            if (!lockToStartFloor) return;

            var p = transform.position;
            if (p.y <= _floorY + maxRiseAboveFloor) return;

            // Bajar al piso. El CharacterController se desactiva un instante para poder reubicarlo.
            bool hadCc = _cc != null && _cc.enabled;
            if (hadCc) _cc.enabled = false;
            transform.position = new Vector3(p.x, _floorY, p.z);
            if (hadCc) _cc.enabled = true;
        }
    }
}
