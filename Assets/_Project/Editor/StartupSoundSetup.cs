using CrisisVR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrisisVR.EditorTools
{
    /// <summary>Configura de forma repetible el clip y emisor exclusivos del MainMenu.</summary>
    public static class StartupSoundSetup
    {
        const string ScenePath = "Assets/Scenes/MainMenu.unity";
        const string ClipPath = "Assets/_Project/Audio/UI/CrisisVR_Startup.wav";

        [MenuItem("CrisisVR/Audio/Configurar sonido de inicio")]
        public static void Configure()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new System.InvalidOperationException("Abre MainMenu antes de configurar su sonido de inicio.");

            GameObject systems = GameObject.Find("MainMenuSystems");
            if (systems == null)
                throw new System.InvalidOperationException("No se encontró MainMenuSystems en MainMenu.");

            ConfigureClipImport();
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (clip == null)
                throw new System.InvalidOperationException("No se encontró el clip local: " + ClipPath);

            Transform child = systems.transform.Find("StartupSound");
            GameObject emitter = child != null ? child.gameObject : new GameObject("StartupSound");
            if (child == null)
                emitter.transform.SetParent(systems.transform, false);

            AudioSource source = emitter.GetComponent<AudioSource>();
            if (source == null) source = emitter.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.priority = 64;

            StartupSoundPlayer player = emitter.GetComponent<StartupSoundPlayer>();
            if (player == null) player = emitter.AddComponent<StartupSoundPlayer>();
            var serialized = new SerializedObject(player);
            serialized.FindProperty("startupClip").objectReferenceValue = clip;
            serialized.FindProperty("volume").floatValue = 0.42f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(source);
            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[StartupSoundSetup] MainMenu configurado con audio local mono y emisor 2D.");
        }

        static void ConfigureClipImport()
        {
            AudioImporter importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
            if (importer == null) return;

            importer.forceToMono = true;
            importer.loadInBackground = false;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride = 22050;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.SetOverrideSampleSettings("Android", settings);
            importer.SaveAndReimport();
        }
    }
}
