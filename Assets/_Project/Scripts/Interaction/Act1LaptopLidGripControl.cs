using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): permite levantar y cerrar la tapa de la laptop manteniendo presionado GRIP con la mano cerca de ella.
    /// No sustituye el agarre existente con el rayo y el gatillo: ambos mueven la tapa con la misma geometría de bisagra
    /// (Act1LaptopHingeGrabTransformer.GripBegin/GripDrag) y comparten el mismo ángulo. Si el rayo tiene agarrada la tapa, GRIP no interviene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1LaptopLidGripControl : MonoBehaviour
    {
        [SerializeField] Act1LaptopHingeGrabTransformer hinge;
        [SerializeField] XRGrabInteractable lidInteractable;
        [SerializeField] Collider lidCollider;
        [SerializeField] Transform leftHand;
        [SerializeField] Transform rightHand;
        [Tooltip("Distancia máxima de la mano a la tapa para poder agarrarla con GRIP.")]
        [SerializeField, Min(.02f)] float reachRadius = .18f;

        InputAction leftGrip;
        InputAction rightGrip;
        Transform activeHand;
        string activeHandName = string.Empty;

        /// <summary>Solo para pruebas en el Editor sin visor: trata GRIP como presionado mientras haya una mano agarrando.</summary>
        public bool HoldOverride { get; set; }

        public bool Gripping => activeHand != null;
        public float OpenAngle => hinge != null ? hinge.OpenAngle : 0f;

        void Awake()
        {
            leftGrip = new InputAction("CrisisVR Acto1 Tapa GRIP izquierda", InputActionType.Button);
            leftGrip.AddBinding("<XRController>{LeftHand}/{GripButton}");
            rightGrip = new InputAction("CrisisVR Acto1 Tapa GRIP derecha", InputActionType.Button);
            rightGrip.AddBinding("<XRController>{RightHand}/{GripButton}");
        }

        void OnEnable()
        {
            leftGrip.Enable();
            rightGrip.Enable();
        }

        void OnDisable()
        {
            leftGrip.Disable();
            rightGrip.Disable();
            if (activeHand != null) EndGrip();
        }

        void OnDestroy()
        {
            leftGrip?.Dispose();
            rightGrip?.Dispose();
        }

        void Update()
        {
            if (hinge == null || lidCollider == null || lidInteractable == null) return;

            if (activeHand != null)
            {
                bool held = HoldOverride || (activeHand == leftHand ? leftGrip : rightGrip).IsPressed();
                if (!held || GamePause.IsPaused || lidInteractable.isSelected)
                {
                    EndGrip();
                    return;
                }
                hinge.GripDrag(HandPoint(activeHand));
                return;
            }

            if (GamePause.IsPaused || lidInteractable.isSelected) return;
            if (leftHand != null && leftGrip.WasPressedThisFrame() && BeginGrip(leftHand)) return;
            if (rightHand != null && rightGrip.WasPressedThisFrame()) BeginGrip(rightHand);
        }

        // Punto de la mano que "toca" la tapa: un poco por delante de la pose del mando.
        static Vector3 HandPoint(Transform hand) => hand.position + hand.forward * .05f;

        /// <summary>Intenta agarrar la tapa con esa mano (solo si está al alcance). Es el único punto de entrada: GRIP y las pruebas pasan por aquí.</summary>
        public bool BeginGrip(Transform hand)
        {
            if (hinge == null || lidCollider == null || hand == null || activeHand != null) return false;
            Vector3 point = HandPoint(hand);
            if (Vector3.Distance(lidCollider.ClosestPoint(point), point) > reachRadius) return false;

            activeHand = hand;
            activeHandName = hand == leftHand ? "izquierda" : "derecha";
            hinge.GripBegin(point);
            Haptic(hand, .25f, .06f);
            SessionRuntime.LogEvent("ACTO1_LAPTOP_TAPA_GRIP_INICIO mano=" + activeHandName + " angulo=" + Degrees(hinge.OpenAngle) +
                " t=" + Seconds(Time.timeSinceLevelLoad));
            return true;
        }

        public void EndGrip()
        {
            if (activeHand == null) return;
            var hand = activeHand;
            activeHand = null;
            hinge.GripEnd();
            Haptic(hand, .15f, .04f);
            SessionRuntime.LogEvent("ACTO1_LAPTOP_TAPA_GRIP_FIN mano=" + activeHandName + " angulo=" + Degrees(hinge.OpenAngle) +
                " t=" + Seconds(Time.timeSinceLevelLoad));
        }

        static void Haptic(Transform hand, float amplitude, float duration)
        {
            var player = hand.GetComponent("HapticImpulsePlayer");
            if (player == null) return;
            var method = player.GetType().GetMethod("SendHapticImpulse", new[] { typeof(float), typeof(float) });
            method?.Invoke(player, new object[] { amplitude, duration });
        }

        static string Degrees(float value) => value.ToString("0", CultureInfo.InvariantCulture) + "deg";
        static string Seconds(float s) => s.ToString("0.0", CultureInfo.InvariantCulture) + "s";
    }
}
