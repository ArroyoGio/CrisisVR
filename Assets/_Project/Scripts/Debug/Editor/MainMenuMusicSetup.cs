using CrisisVR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrisisVR.Editor
{
    public static class MainMenuMusicSetup
    {
        const string ScenePath = "Assets/Scenes/MainMenu.unity";
        const string ClipPath = "Assets/_Project/Audio/UI/Relax_Study_Focus.mp3";

        [MenuItem("CrisisVR/Setup/Main Menu Background Music")]
        static void Apply()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (clip == null)
            {
                Debug.LogError($"No se encontró la música: {ClipPath}");
                return;
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject musicObject = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "MenuBackgroundMusic") { musicObject = root; break; }

            if (musicObject == null)
            {
                musicObject = new GameObject("MenuBackgroundMusic");
                SceneManager.MoveGameObjectToScene(musicObject, scene);
            }

            var player = musicObject.GetComponent<MainMenuMusic>();
            if (player == null) player = musicObject.AddComponent<MainMenuMusic>();
            var serialized = new SerializedObject(player);
            serialized.FindProperty("music").objectReferenceValue = clip;
            serialized.FindProperty("volume").floatValue = 0.12f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            Debug.Log("Música de fondo configurada para MainMenu y Tutorial.");
        }
    }
}
