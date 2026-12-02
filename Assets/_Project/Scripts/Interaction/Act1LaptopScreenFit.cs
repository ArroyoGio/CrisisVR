using TMPro;
using UnityEngine;

namespace CrisisVR
{
    // Ajuste común de las cuatro interfaces de la laptop (escritorio, entrega, revisión y corrección).
    // Calcula el rectángulo real de la tapa (malla de Tapa_Interactiva, que es el ancestro con MeshFilter) en el
    // espacio local de Laptop_Pantalla y encaja el lienzo lógico de 0,32 × 0,20 m conservando la proporción,
    // centrado y con un pequeño margen de bisel. No toca nada fuera de la raíz que recibe.
    public static class Act1LaptopScreenFit
    {
        public const float CanvasWidth = .32f;
        public const float CanvasHeight = .26f;
        // Las interfaces se diseñaron para 0,32 × 0,20; el estiramiento vertical las lleva al lienzo de 0,32 × 0,26.
        public const float LayoutStretch = CanvasHeight / .20f;
        // Lado mínimo (en unidades de lienzo) del área seleccionable de cualquier botón.
        public const float MinHit = .016f;
        public const float BezelMargin = .94f;

        // Escala de reserva si no se encuentra la tapa (valor histórico).
        const float FallbackScale = 1.5f;

        // Devuelve la escala uniforme aplicada (XY). Z queda en 1 para conservar las capas de profundidad existentes.
        public static float Apply(Transform root)
        {
            if (root == null) return FallbackScale;
            var frame = root.parent;
            if (frame == null || !TryGetScreenRect(frame, out var center, out var size))
            {
                root.localScale = new Vector3(FallbackScale, FallbackScale, 1f);
                return FallbackScale;
            }

            float scale = Mathf.Min(size.x * BezelMargin / CanvasWidth, size.y * BezelMargin / CanvasHeight);
            root.localPosition = new Vector3(center.x, center.y, root.localPosition.z);
            root.localScale = new Vector3(scale, scale, 1f);
            return scale;
        }

        // Texto más grande y legible: tamaño ampliado con autoajuste para que nunca se desborde de su caja.
        public static void StyleText(TMP_Text label, float size, float boost)
        {
            label.fontSize = size * boost;
            label.enableAutoSizing = true;
            label.fontSizeMax = size * boost;
            label.fontSizeMin = size * .8f;
        }

        // Rectángulo (centro y tamaño) de la cara de la tapa expresado en el espacio local de 'frame'.
        public static bool TryGetScreenRect(Transform frame, out Vector2 center, out Vector2 size)
        {
            center = Vector2.zero;
            size = Vector2.zero;

            MeshFilter lidMesh = null;
            for (var t = frame; t != null && lidMesh == null; t = t.parent)
                lidMesh = t.GetComponent<MeshFilter>();
            if (lidMesh == null || lidMesh.sharedMesh == null) return false;

            var b = lidMesh.sharedMesh.bounds;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var local = frame.InverseTransformPoint(lidMesh.transform.TransformPoint(corner));
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }

            size = max - min;
            center = (min + max) * .5f;
            return size.x > .01f && size.y > .01f;
        }
    }
}
