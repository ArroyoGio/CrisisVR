using System.Linq;
using CrisisVR;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrisisVR.EditorTools
{
    /// <summary>Prepara una escena inicial XR y traslada a ella el emisor ya existente.</summary>
    public static class StartupPresentationSetup
    {
        const string StartupScenePath = "Assets/Scenes/Startup.unity";
        const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        const string LogoPath = "Assets/_Project/Art/UI/CrisisVR_StartupLogo.png";
        const string RigPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";

        [MenuItem("CrisisVR/Presentación/Configurar pantalla de inicio")]
        public static void Configure()
        {
            ConfigureLogoImport();
            Scene originalActive = SceneManager.GetActiveScene();
            Scene menuScene = GetOrOpenScene(MainMenuScenePath);
            if (menuScene.isDirty)
                throw new System.InvalidOperationException("MainMenu tiene cambios sin guardar; guárdalos antes de mover el emisor de audio.");

            if (FindRoot(menuScene, "MainMenuSystems") == null)
                throw new System.InvalidOperationException("No se encontró MainMenuSystems en MainMenu.");
            Scene startupScene = GetOrCreateStartupScene();
            StartupSoundPlayer sound = FindInScene<StartupSoundPlayer>(menuScene) ?? FindInScene<StartupSoundPlayer>(startupScene);
            if (sound == null)
                throw new System.InvalidOperationException("No se encontró el StartupSoundPlayer existente en MainMenu ni en Startup.");
            if (sound.ClipDuration <= 0f)
                throw new System.InvalidOperationException("El sonido de inicio existente no tiene un clip asignado.");

            SceneManager.SetActiveScene(startupScene);

            GameObject presentationRoot = FindRoot(startupScene, "StartupPresentation");
            if (presentationRoot == null)
            {
                presentationRoot = new GameObject("StartupPresentation");
                SceneManager.MoveGameObjectToScene(presentationRoot, startupScene);
            }

            GameObject playerRoot = GetOrCreateXrRig(startupScene);
            Camera camera = playerRoot.GetComponentInChildren<Camera>(true);
            if (camera == null)
                throw new System.InvalidOperationException("El prefab XR no contiene una cámara.");

            bool soundWasInMenu = sound.gameObject.scene == menuScene;
            MoveExistingSound(sound, startupScene, null);
            ConfigurePresentationCanvas(startupScene, camera, AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath));
            ConfigureTransitionOverlay(presentationRoot.transform, camera);

            StartupPresentationController controller = presentationRoot.GetComponent<StartupPresentationController>();
            if (controller == null) controller = presentationRoot.AddComponent<StartupPresentationController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("startupSound").objectReferenceValue = sound;
            serialized.FindProperty("mainMenuSceneName").stringValue = "MainMenu";
            Transform overlayTransform = presentationRoot.transform.Find("Startup Fade Overlay");
            serialized.FindProperty("transitionCanvas").objectReferenceValue = overlayTransform.GetComponent<Canvas>();
            serialized.FindProperty("transitionGroup").objectReferenceValue = overlayTransform.GetComponent<CanvasGroup>();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (soundWasInMenu)
            {
                EditorSceneManager.MarkSceneDirty(menuScene);
                EditorSceneManager.SaveScene(menuScene);
            }
            EditorSceneManager.MarkSceneDirty(startupScene);
            EditorSceneManager.SaveScene(startupScene, StartupScenePath);
            EditorBuildSetup.AsegurarEscenas();

            if (originalActive.IsValid() && originalActive.isLoaded)
                SceneManager.SetActiveScene(originalActive);
            Debug.Log("[StartupPresentationSetup] Startup quedó primero en el build; reutiliza el emisor existente.");
        }

        static void ConfigureLogoImport()
        {
            TextureImporter importer = AssetImporter.GetAtPath(LogoPath) as TextureImporter;
            if (importer == null)
                throw new System.InvalidOperationException("No se encontró el logo: " + LogoPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            if (AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath) == null)
                throw new System.InvalidOperationException("Unity no pudo importar el logo como Sprite.");
        }

        static Scene GetOrOpenScene(string path)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            return scene.isLoaded ? scene : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        static Scene GetOrCreateStartupScene()
        {
            Scene scene = SceneManager.GetSceneByPath(StartupScenePath);
            if (scene.isLoaded) return scene;
            if (System.IO.File.Exists(StartupScenePath))
                return EditorSceneManager.OpenScene(StartupScenePath, OpenSceneMode.Additive);
            return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        }

        static GameObject FindRoot(Scene scene, string name)
        {
            return scene.GetRootGameObjects().FirstOrDefault(root => root.name == name);
        }

        static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null) return component;
            }
            return null;
        }

        static GameObject GetOrCreateXrRig(Scene scene)
        {
            XROrigin existing = FindInScene<XROrigin>(scene);
            if (existing != null) return existing.gameObject;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
            if (prefab == null)
                throw new System.InvalidOperationException("No se encontró el prefab XR Origin incluido en el proyecto.");

            var instance = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (instance == null)
                throw new System.InvalidOperationException("No se pudo crear el rig XR de la presentación.");
            instance.name = "Startup XR Origin";
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return instance;
        }

        static void MoveExistingSound(StartupSoundPlayer sound, Scene targetScene, Transform parent)
        {
            if (sound.gameObject.scene != targetScene)
            {
                sound.transform.SetParent(null, true);
                SceneManager.MoveGameObjectToScene(sound.gameObject, targetScene);
            }
            sound.transform.SetParent(parent, false);
            sound.transform.localPosition = Vector3.zero;
            sound.transform.localRotation = Quaternion.identity;
            sound.transform.localScale = Vector3.one;
        }

        static void ConfigurePresentationCanvas(Scene scene, Camera camera, Sprite logo)
        {
            if (logo == null)
                throw new System.InvalidOperationException("No se encontró el Sprite del logo de inicio.");

            GameObject canvasObject = FindRoot(scene, "Startup Logo Canvas");
            if (canvasObject == null)
            {
                canvasObject = new GameObject("Startup Logo Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
            }

            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.SetParent(camera.transform, false);
            canvasRect.sizeDelta = new Vector2(6000f, 3375f);
            canvasRect.localPosition = new Vector3(0f, 0f, 2f);
            canvasRect.localRotation = Quaternion.identity;
            canvasRect.localScale = Vector3.one * 0.001f;

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.dynamicPixelsPerUnit = 10f;

            Image background = GetOrCreateImage(canvasObject.transform, "Background");
            background.sprite = null;
            background.color = new Color(0.94f, 0.96f, 0.98f, 1f);
            background.type = Image.Type.Simple;
            Stretch(background.rectTransform);

            Image logoImage = GetOrCreateImage(canvasObject.transform, "CrisisVRLogo");
            logoImage.sprite = logo;
            logoImage.preserveAspect = true;
            logoImage.raycastTarget = false;
            logoImage.color = Color.white;
            logoImage.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            logoImage.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            logoImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            logoImage.rectTransform.anchoredPosition = Vector2.zero;
            logoImage.rectTransform.sizeDelta = new Vector2(1800f, 600f);
        }

        static void ConfigureTransitionOverlay(Transform presentationRoot, Camera camera)
        {
            Transform existing = presentationRoot.Find("Startup Fade Overlay");
            GameObject overlayObject = existing != null
                ? existing.gameObject
                : new GameObject("Startup Fade Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            if (existing == null) overlayObject.transform.SetParent(presentationRoot, false);

            RectTransform rect = overlayObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(6000f, 3375f);
            rect.localScale = Vector3.one * 0.001f;
            rect.SetPositionAndRotation(camera.transform.position + camera.transform.forward * 2f, camera.transform.rotation);

            Canvas canvas = overlayObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;

            CanvasGroup group = overlayObject.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            Image fadeImage = GetOrCreateImage(overlayObject.transform, "Black Fade");
            fadeImage.sprite = null;
            fadeImage.color = Color.black;
            fadeImage.type = Image.Type.Simple;
            fadeImage.raycastTarget = false;
            Stretch(fadeImage.rectTransform);
        }

        static Image GetOrCreateImage(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            GameObject imageObject = child != null ? child.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            if (child == null) imageObject.transform.SetParent(parent, false);
            var image = imageObject.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
