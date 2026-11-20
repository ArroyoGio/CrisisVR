using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CrisisVR
{
    /// <summary>
    /// Legibilidad de las opciones A–D del Acto 3 (se aplica una vez al empezar el acto; es idempotente):
    ///  - Tablero más alto y texto más grande con ajuste automático (el texto de cada opción no cambia).
    ///  - La letra A/B/C/D pasa a una insignia grande en la esquina, para ubicar la opción de un vistazo.
    ///  - Zona de selección un poco más generosa y realce (leve aumento) al apuntar con el rayo.
    /// Los colores de estado siguen siendo los de la guía (gris inactivo, azul activo, celeste al apuntar) vía SelectableHighlight.
    /// Si el escenario no tiene la estructura esperada (Fondo y Texto), la opción se deja como estaba.
    /// </summary>
    public static class Act3OptionBoards
    {
        // PROPUESTA – VALIDAR CON CLIENTA: tamaño de los tableros y del texto.
        public const float BoardWidth = .42f;
        public const float BoardHeight = .34f;
        public const float FontMin = .22f;
        public const float FontMax = .34f;
        const string BadgeName = "Insignia";

        static Mesh circle;

        public static void Prepare(params XRSimpleInteractable[] options)
        {
            if (options == null) return;
            foreach (var option in options)
                if (option != null) Style(option);
        }

        static void Style(XRSimpleInteractable option)
        {
            var root = option.transform;
            if (root.Find(BadgeName) != null) return;
            var board = root.Find("Fondo");
            var textTransform = root.Find("Texto");
            var body = textTransform != null ? textTransform.GetComponent<TextMeshPro>() : null;
            if (board == null || body == null) return;

            // Letra (primera línea de una sola letra) + texto literal de la opción.
            string full = body.text ?? string.Empty;
            string letter = string.Empty;
            int newline = full.IndexOf('\n');
            if (newline == 1) { letter = full.Substring(0, 1); full = full.Substring(2).TrimStart(); }
            else letter = ExpectedLetter(option.name);
            if (string.IsNullOrEmpty(letter)) return;

            board.localScale = new Vector3(BoardWidth, BoardHeight, board.localScale.z);
            var box = board.GetComponent<BoxCollider>();
            if (box != null) box.size = new Vector3(1.05f, 1.05f, 1f);

            body.text = full;
            body.enableAutoSizing = true;
            body.fontSizeMin = FontMin;
            body.fontSizeMax = FontMax;
            body.alignment = TextAlignmentOptions.Center;
            body.rectTransform.sizeDelta = new Vector2(BoardWidth - .04f, BoardHeight - .09f);
            body.rectTransform.localPosition = new Vector3(0f, -.035f, textTransform.localPosition.z);
            body.ForceMeshUpdate();

            // Insignia con la letra, en la esquina superior izquierda.
            float bx = -BoardWidth / 2f + .045f, by = BoardHeight / 2f - .045f;
            var badge = new GameObject(BadgeName, typeof(MeshFilter), typeof(MeshRenderer));
            badge.transform.SetParent(root, false);
            badge.transform.localPosition = new Vector3(bx, by, textTransform.localPosition.z + .004f);
            badge.transform.localScale = new Vector3(.074f, .074f, 1f);
            badge.GetComponent<MeshFilter>().sharedMesh = Circle();
            var fondoRenderer = board.GetComponent<Renderer>();
            var badgeRenderer = badge.GetComponent<MeshRenderer>();
            if (fondoRenderer != null) badgeRenderer.sharedMaterial = fondoRenderer.sharedMaterial;
            var block = new MaterialPropertyBlock();
            badgeRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", Color.white);
            block.SetColor("_Color", Color.white);
            badgeRenderer.SetPropertyBlock(block);

            var letterGo = new GameObject("Letra", typeof(RectTransform));
            letterGo.transform.SetParent(root, false);
            letterGo.transform.localPosition = new Vector3(bx, by, textTransform.localPosition.z - .001f);
            var label = letterGo.AddComponent<TextMeshPro>();
            label.font = body.font;
            label.rectTransform.sizeDelta = new Vector2(.07f, .07f);
            label.fontSize = .55f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = new Color(.05f, .16f, .42f);
            label.text = letter;

            if (root.GetComponent<Act3OptionHover>() == null) root.gameObject.AddComponent<Act3OptionHover>();
        }

        static string ExpectedLetter(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return string.Empty;
            char c = char.ToUpperInvariant(objectName[objectName.Length - 1]);
            return c >= 'A' && c <= 'D' ? c.ToString() : string.Empty;
        }

        static Mesh Circle()
        {
            if (circle != null) return circle;
            const int seg = 32;
            var v = new Vector3[seg + 1];
            var n = new Vector3[seg + 1];
            var tri = new int[seg * 3];
            n[0] = Vector3.back;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v[i + 1] = new Vector3(Mathf.Cos(a) * .5f, Mathf.Sin(a) * .5f, 0f);
                n[i + 1] = Vector3.back;
                tri[i * 3] = 0;
                tri[i * 3 + 1] = (i + 1) % seg + 1;
                tri[i * 3 + 2] = i + 1;
            }
            circle = new Mesh { name = "Act3Opcion_Insignia", vertices = v, normals = n, triangles = tri };
            circle.RecalculateBounds();
            return circle;
        }
    }

    /// <summary>Realce al apuntar: la opción crece un poco mientras el rayo la señala (solo si está activa).</summary>
    [DisallowMultipleComponent]
    public sealed class Act3OptionHover : MonoBehaviour
    {
        const float Growth = .05f;

        XRSimpleInteractable interactable;
        Vector3 baseScale;
        bool hovered;
        float amount;

        public bool Hovered => hovered;

        void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            baseScale = transform.localScale;
            if (interactable == null) return;
            interactable.hoverEntered.AddListener(_ => hovered = true);
            interactable.hoverExited.AddListener(_ => hovered = false);
        }

        void OnDisable()
        {
            hovered = false;
            amount = 0f;
            transform.localScale = baseScale;
        }

        void Update()
        {
            float target = hovered && interactable != null && interactable.enabled ? 1f : 0f;
            if (Mathf.Approximately(amount, target)) return;
            amount = Mathf.MoveTowards(amount, target, Time.unscaledDeltaTime * 8f);
            transform.localScale = baseScale * (1f + Growth * amount);
        }
    }
}
