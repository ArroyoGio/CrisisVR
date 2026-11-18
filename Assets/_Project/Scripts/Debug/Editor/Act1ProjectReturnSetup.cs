using System.Collections.Generic;
using System.Text.RegularExpressions;
using CrisisVR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrisisVR.Editor
{
    /// <summary>
    /// Prepara en Acto1.unity la devolución de proyectos por orden de carpetas: quita el flag static a los alumnos para poder
    /// moverlos, les añade Act1StudentReturnMotion (fila/carpeta según el pupitre más cercano), crea el punto donde Miguel se
    /// detiene junto al participante y conecta Act1ProjectReturn en Miguel y en Act1Flow. Es idempotente.
    /// </summary>
    public static class Act1ProjectReturnSetup
    {
        const string ScenePath = "Assets/Scenes/Acto1.unity";
        // El participante ocupa la tercera carpeta de la primera fila.
        const int PlayerRow = 1, PlayerColumn = 3;

        [MenuItem("CrisisVR/Acto 1/Preparar devolución de proyectos")]
        public static void Prepare()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Transform students = Find(scene, "Acto1 Alumnos/Alumnos");
            Transform desks = Find(scene, "Acto1 Alumnos/Pupitres");
            Transform miguel = Find(scene, "Acto1 Interaccion/Miguel");
            Transform zones = Find(scene, "Acto1 Zonas VR");
            Transform flowHost = Find(scene, "Acto1 Interaccion");
            Transform sheet = Find(scene, "Acto1 Interaccion/Hoja_Escritorio_Miguel");
            if (students == null || desks == null || miguel == null || zones == null || flowHost == null)
                throw new System.InvalidOperationException("Acto1 no tiene la estructura esperada (alumnos, pupitres, Miguel o zonas).");

            var deskList = new List<(int row, int col, Vector3 pos)>();
            var rx = new Regex(@"^Escritorio_(\d+)_(\d+)$");
            foreach (Transform d in desks)
            {
                var m = rx.Match(d.name);
                if (m.Success) deskList.Add((int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), d.position));
            }

            var before = new List<(int row, int col, Act1StudentReturnMotion s)>();
            var after = new List<(int row, int col, Act1StudentReturnMotion s)>();
            foreach (Transform st in students)
            {
                // Se mueven en la escena: sin static (el batching estático los dejaría clavados).
                foreach (var t in st.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

                // Su pupitre está unos .75 m por delante de su silla.
                Vector2 seat = new Vector2(st.position.x, st.position.z + .756f);
                int bestRow = 1, bestCol = 1;
                float best = float.MaxValue;
                foreach (var d in deskList)
                {
                    float dist = (new Vector2(d.pos.x, d.pos.z) - seat).sqrMagnitude;
                    if (dist < best) { best = dist; bestRow = d.row; bestCol = d.col; }
                }

                var motion = st.GetComponent<Act1StudentReturnMotion>();
                if (motion == null) motion = Undo.AddComponent<Act1StudentReturnMotion>(st.gameObject);
                var so = new SerializedObject(motion);
                so.FindProperty("row").intValue = bestRow;
                so.FindProperty("column").intValue = bestCol;
                so.ApplyModifiedPropertiesWithoutUndo();

                var entry = (bestRow, bestCol, motion);
                if (bestRow < PlayerRow || (bestRow == PlayerRow && bestCol < PlayerColumn)) before.Add(entry); else after.Add(entry);
                EditorUtility.SetDirty(st.gameObject);
            }
            SortByFolder(before);
            SortByFolder(after);

            // Punto donde Miguel se detiene de frente al participante, delante de su pupitre.
            Transform point = zones.Find("Punto_Miguel_Jugador");
            if (point == null)
            {
                var go = new GameObject("Punto_Miguel_Jugador");
                Undo.RegisterCreatedObjectUndo(go, "Punto Miguel jugador");
                go.transform.SetParent(zones, false);
                point = go.transform;
                point.position = new Vector3(0f, 0f, 1.4f);
                point.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            var flow = flowHost.GetComponent<Act1Flow>();
            var ret = miguel.GetComponent<Act1ProjectReturn>();
            if (ret == null) ret = Undo.AddComponent<Act1ProjectReturn>(miguel.gameObject);
            var rso = new SerializedObject(ret);
            rso.FindProperty("flow").objectReferenceValue = flow;
            rso.FindProperty("playerApproachPoint").objectReferenceValue = point;
            if (sheet != null && sheet.GetComponent<Renderer>() != null)
                rso.FindProperty("sheetMaterial").objectReferenceValue = sheet.GetComponent<Renderer>().sharedMaterial;
            SetArray(rso.FindProperty("studentsBeforePlayer"), before);
            SetArray(rso.FindProperty("studentsAfterPlayer"), after);
            rso.ApplyModifiedPropertiesWithoutUndo();

            var fso = new SerializedObject(flow);
            fso.FindProperty("projectReturn").objectReferenceValue = ret;
            fso.FindProperty("introNode").stringValue = "Acto1_Intro";
            fso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Acto1: devolución de proyectos preparada. Antes del participante: " + before.Count + ", después: " + after.Count + ".");
        }

        static void SortByFolder(List<(int row, int col, Act1StudentReturnMotion s)> list)
        {
            list.Sort((a, b) => a.row != b.row ? a.row.CompareTo(b.row) : a.col.CompareTo(b.col));
        }

        static void SetArray(SerializedProperty prop, List<(int row, int col, Act1StudentReturnMotion s)> list)
        {
            prop.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = list[i].s;
        }

        static Transform Find(Scene scene, string path)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (path == root.name) return root.transform;
                string prefix = root.name + "/";
                if (path.StartsWith(prefix)) { var t = root.transform.Find(path.Substring(prefix.Length)); if (t != null) return t; }
            }
            return null;
        }
    }
}
