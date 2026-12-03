using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CrisisVR.Editor
{
    /// <summary>
    /// Crea en Acto1.unity el papel con la nota que Miguel entrega al participante (Act1GradePaper) y lo conecta a Act1Flow.
    /// Solo toca Acto1.unity: añade el contenedor «Papel Nota» bajo «Acto1 Interaccion/Interactivos» y asigna Act1Flow.gradePaper.
    /// No modifica el aula, la laptop, Miguel ni los alumnos. Es idempotente (si ya existe, solo repone las referencias).
    /// </summary>
    public static class Act1GradePaperSetup
    {
        const string ScenePath = "Assets/Scenes/Acto1.unity";
        const string ContainerName = "Papel Nota";

        // Medidas en metros. La hoja es vertical (alto > ancho) y su cara con la nota mira a -Z local.
        static readonly Vector3 SheetSize = new Vector3(.21f, .30f, .004f);

        // Mano de Miguel sentado (sobre su escritorio, hacia su laptop) → borde del escritorio hacia el participante → su sitio.
        static readonly Vector3 HandStartPos = new Vector3(-.12f, 1.00f, 4.30f);
        static readonly Vector3 OfferPos = new Vector3(0f, .896f, 3.84f);
        static readonly Vector3 RestPos = new Vector3(-.36f, .774f, .72f);

        [MenuItem("CrisisVR/Acto 1/Agregar papel de la nota")]
        public static void Apply()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Transform interactivos = Find(scene, "Acto1 Interaccion/Interactivos");
            Transform flowHost = Find(scene, "Acto1 Interaccion");
            Transform gradeCard = Find(scene, "Acto1 Interaccion/Interactivos/grade_card");
            if (interactivos == null || flowHost == null || gradeCard == null)
                throw new System.InvalidOperationException("Acto1 no tiene la estructura esperada (Interactivos o grade_card).");
            var flow = flowHost.GetComponent<Act1Flow>();
            if (flow == null) throw new System.InvalidOperationException("Falta Act1Flow en «Acto1 Interaccion».");
            var speakers = Object.FindAnyObjectByType<SpeakerPresenter>(FindObjectsInactive.Include);
            if (speakers == null) throw new System.InvalidOperationException("Falta el SpeakerPresenter de Yarn en la escena.");

            // Mismo material y misma tipografía que la tarjeta grade_card, para que el papel se vea igual que el resto del aula.
            var cardBase = gradeCard.Find("Base");
            var cardLabel = gradeCard.Find("Etiqueta");
            Material paperMaterial = cardBase != null ? cardBase.GetComponent<Renderer>().sharedMaterial : null;
            TMP_Text oldText = cardLabel != null ? cardLabel.GetComponent<TMP_Text>() : null;

            Transform container = interactivos.Find(ContainerName);
            if (container == null)
            {
                var go = new GameObject(ContainerName);
                Undo.RegisterCreatedObjectUndo(go, "Agregar papel de la nota");
                go.transform.SetParent(interactivos, false);
                container = go.transform;
            }

            Transform hand = EnsureChild(container, "Papel_Mano_Miguel", HandStartPos, Quaternion.Euler(80f, 0f, 0f));
            Transform offer = EnsureChild(container, "Papel_Entrega_Escritorio_Miguel", OfferPos, Quaternion.Euler(90f, 4f, 0f));
            Transform rest = EnsureChild(container, "Papel_Reposo_Escritorio_Participante", RestPos, Quaternion.Euler(90f, 6f, 0f));

            Transform paper = container.Find("Papel_Nota");
            if (paper == null)
            {
                var go = new GameObject("Papel_Nota", typeof(Rigidbody), typeof(BoxCollider));
                Undo.RegisterCreatedObjectUndo(go, "Agregar papel de la nota");
                go.transform.SetParent(container, false);
                paper = go.transform;
                paper.SetPositionAndRotation(hand.position, hand.rotation);

                var box = go.GetComponent<BoxCollider>();
                box.size = new Vector3(SheetSize.x, SheetSize.y, .03f);
                var body = go.GetComponent<Rigidbody>();
                body.mass = .05f;
                body.useGravity = false;
                body.isKinematic = true;

                // Hoja
                var sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sheet.name = "Hoja";
                Object.DestroyImmediate(sheet.GetComponent<Collider>());
                sheet.transform.SetParent(paper, false);
                sheet.transform.localScale = SheetSize;
                var sheetRenderer = sheet.GetComponent<Renderer>();
                if (paperMaterial != null) sheetRenderer.sharedMaterial = paperMaterial;
                sheetRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // Nota (en la cara -Z, legible para quien la mira de frente)
                var textGo = new GameObject("Texto", typeof(RectTransform));
                textGo.transform.SetParent(paper, false);
                textGo.transform.localPosition = new Vector3(0f, 0f, -(SheetSize.z * .5f + .0006f));
                textGo.transform.localRotation = Quaternion.identity;
                var tmp = textGo.AddComponent<TextMeshPro>();
                if (oldText != null) tmp.font = oldText.font;
                tmp.rectTransform.sizeDelta = new Vector2(.19f, .28f);
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = .26f;
                tmp.color = oldText != null ? oldText.color : new Color(.16f, .13f, .11f, 1f);
                tmp.textWrappingMode = TextWrappingModes.Normal;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.richText = true;
                tmp.text = "<b>CALIFICACIÓN</b>\n<size=190%><b>08 / 20</b></size>\n<size=70%>Proyecto final</size>";

                // Por dónde se sostiene: el borde inferior de la hoja.
                var grip = new GameObject("Agarre");
                grip.transform.SetParent(paper, false);
                grip.transform.localPosition = new Vector3(0f, -.09f, 0f);

                var grab = go.AddComponent<XRGrabInteractable>();
                grab.attachTransform = grip.transform;
            }

            var component = paper.GetComponent<Act1GradePaper>();
            if (component == null) component = paper.gameObject.AddComponent<Act1GradePaper>();

            var sheetT = paper.Find("Hoja");
            var textT = paper.Find("Texto");
            var renderers = new System.Collections.Generic.List<Renderer>();
            if (sheetT != null) renderers.Add(sheetT.GetComponent<Renderer>());
            if (textT != null) renderers.Add(textT.GetComponent<Renderer>());

            var so = new SerializedObject(component);
            so.FindProperty("speakers").objectReferenceValue = speakers;
            var vis = so.FindProperty("visuals");
            vis.arraySize = renderers.Count;
            for (int i = 0; i < renderers.Count; i++) vis.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            so.FindProperty("highlightTarget").objectReferenceValue = sheetT != null ? sheetT.GetComponent<Renderer>() : null;
            so.FindProperty("paperCollider").objectReferenceValue = paper.GetComponent<Collider>();
            so.FindProperty("handStart").objectReferenceValue = hand;
            so.FindProperty("offerPoint").objectReferenceValue = offer;
            so.FindProperty("restPoint").objectReferenceValue = rest;
            so.ApplyModifiedPropertiesWithoutUndo();

            var flowSo = new SerializedObject(flow);
            flowSo.FindProperty("gradePaper").objectReferenceValue = component;
            flowSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[CrisisVR] Papel de la nota listo en Acto1.unity (Act1Flow.gradePaper asignado).");
        }

        static Transform EnsureChild(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            Transform t = parent.Find(name);
            if (t == null)
            {
                var go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Agregar papel de la nota");
                go.transform.SetParent(parent, false);
                t = go.transform;
                t.SetPositionAndRotation(pos, rot);
            }
            return t;
        }

        static Transform Find(Scene scene, string path)
        {
            string[] parts = path.Split('/');
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != parts[0]) continue;
                Transform t = root.transform;
                for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
                if (t != null) return t;
            }
            return null;
        }
    }
}
