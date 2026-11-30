using System;
using CrisisVR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Yarn.Unity;

namespace CrisisVR.Editor
{
    public static class VoiceSetup
    {
        const string ScenePath = "Assets/Scenes/Acto1.unity";

        [MenuItem("CrisisVR/Voces/Configurar prototipo (Miguel y Rodrigo)")]
        public static void ConfigureScene()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Sal de Play Mode antes de configurar las voces.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("Abre Assets/Scenes/Acto1.unity antes de configurar las voces.");

            var runner = UnityEngine.Object.FindAnyObjectByType<DialogueRunner>();
            if (runner == null)
                throw new InvalidOperationException("No hay DialogueRunner en la escena (ejecuta CrisisVR/Yarn/Configurar diálogo VR).");

            var library = VoiceLibraryBuilder.EnsureLibrary();

            var presenter = runner.GetComponent<VoiceLinePresenter>();
            if (presenter == null) presenter = runner.gameObject.AddComponent<VoiceLinePresenter>();
            var so = new SerializedObject(presenter);
            so.FindProperty("library").objectReferenceValue = library;
            so.FindProperty("runner").objectReferenceValue = runner;
            so.ApplyModifiedPropertiesWithoutUndo();

            var runnerSo = new SerializedObject(runner);
            var list = runnerSo.FindProperty("dialoguePresenters");
            bool listed = false;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == presenter) { listed = true; break; }
            if (!listed)
            {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = presenter;
                runnerSo.ApplyModifiedPropertiesWithoutUndo();
            }

            int configured = 0;
            foreach (var motion in UnityEngine.Object.FindObjectsByType<Act1ProfessorMotion>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string character = null;
                foreach (var who in VoiceLibraryBuilder.PrototypeCharacters)
                    if (motion.name.StartsWith(who, StringComparison.OrdinalIgnoreCase)) { character = who; break; }
                if (character == null) continue;

                var voice = motion.GetComponent<CharacterVoice>();
                if (voice == null) voice = motion.gameObject.AddComponent<CharacterVoice>();
                var voiceSo = new SerializedObject(voice);
                voiceSo.FindProperty("characterName").stringValue = character;
                voiceSo.FindProperty("source").objectReferenceValue = voice.GetComponent<AudioSource>();
                voiceSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(voice);
                configured++;
            }

            EditorUtility.SetDirty(presenter);
            EditorUtility.SetDirty(runner);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Voces] Prototipo configurado: VoiceLinePresenter en el DialogueRunner y CharacterVoice en " + configured + " personaje(s).");
        }
    }
}
