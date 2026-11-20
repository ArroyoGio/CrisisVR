using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Presentación del pupitre del participante durante el Acto 2: un tapete de fieltro sobre la cara superior y una luz cálida y suave que
    /// ilumina el material. Va dentro de la raíz del Acto 2, así que solo existe mientras el acto está activo. Como esa raíz se coloca delante
    /// del participante, las piezas se ajustan al pupitre real (en el mundo) cada fotograma; no se toca el pupitre, su material ni su colisión.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act2DeskDressing : MonoBehaviour
    {
        [SerializeField] Renderer desk;
        [SerializeField] Transform mat;
        [SerializeField] Transform lightRig;
        [SerializeField] float matLift = .0007f;
        [SerializeField] float matShiftZ = -.06f;
        [SerializeField] float lightHeight = 1.05f;

        void Awake()
        {
            if (desk == null)
            {
                var go = GameObject.Find("Escritorio_Participante");
                if (go != null) desk = go.GetComponent<Renderer>();
            }
        }

        void LateUpdate()
        {
            if (desk == null) return;
            Bounds b = desk.bounds;
            if (mat != null) mat.SetPositionAndRotation(new Vector3(b.center.x, b.max.y + matLift, b.center.z + matShiftZ), Quaternion.identity);
            if (lightRig != null) lightRig.SetPositionAndRotation(new Vector3(b.center.x, b.max.y + lightHeight, b.center.z - .1f), Quaternion.Euler(90f, 0f, 0f));
        }
    }
}
