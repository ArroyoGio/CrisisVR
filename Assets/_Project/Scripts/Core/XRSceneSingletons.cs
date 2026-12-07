using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace CrisisVR
{
    /// <summary>
    /// Mantiene un único XRInteractionManager y un único EventSystem por escena y deja las acciones de input listas.
    ///
    /// Reglas de la arquitectura XR del proyecto:
    ///  1. Cada escena con XR (Startup, MainMenu, Tutorial, Acto1) trae su propio XRInteractionManager y su EventSystem,
    ///     con este componente en el objeto del XRInteractionManager.
    ///  2. Si XRI tuvo que crear uno automático (DontDestroyOnLoad) o queda uno de la escena anterior, aquí se elimina antes
    ///     de que los interactores busquen su manager. XRI guarda el primero que encuentra en una caché estática; con dos managers,
    ///     los mandos y los objetos con referencia serializada (p. ej. las opciones A-D del Acto 3) quedaban en managers distintos
    ///     y el mando no podía seleccionarlos.
    ///  3. Al descargarse la escena anterior, su InputActionManager puede desactivar las acciones compartidas. Dos fotogramas después
    ///     se reactivan solo si todas quedaron apagadas (si no, se respetan las acciones que una escena apagó a propósito).
    ///
    /// Se ejecuta antes que cualquier otro script (Awake) para que el manager heredado ya no exista cuando los interactores se registren.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    [DisallowMultipleComponent]
    public sealed class XRSceneSingletons : MonoBehaviour
    {
        void Awake()
        {
            RemoveStrays<XRInteractionManager>();
            RemoveStrays<EventSystem>();
        }

        IEnumerator Start()
        {
            // Deja que termine la descarga de la escena anterior (su InputActionManager.OnDisable).
            yield return null;
            yield return null;
            EnsureInputActionsEnabled();
        }

        void RemoveStrays<T>() where T : Component
        {
            var scene = gameObject.scene;
            var all = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            bool sceneHasOwn = false;
            foreach (var c in all)
            {
                if (c.gameObject.scene == scene) { sceneHasOwn = true; break; }
            }
            // Si esta escena no trae el suyo, el que haya (el heredado) es el único y debe conservarse.
            if (!sceneHasOwn) return;

            foreach (var c in all)
            {
                if (c == null || c.gameObject.scene == scene) continue;
                Debug.Log($"[XRSceneSingletons] Se elimina {typeof(T).Name} heredado de otra escena ('{c.gameObject.name}', escena '{c.gameObject.scene.name}').", c.gameObject);
                // Inmediato: la caché estática de XRI debe quedar nula antes de que los interactores busquen su manager.
                DestroyImmediate(c.gameObject);
            }
        }

        void EnsureInputActionsEnabled()
        {
            var scene = gameObject.scene;
            foreach (var manager in FindObjectsByType<InputActionManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (manager.gameObject.scene != scene || manager.actionAssets == null) continue;
                foreach (var asset in manager.actionAssets)
                {
                    if (asset == null || asset.enabled) continue;
                    Debug.Log($"[XRSceneSingletons] Acciones de input '{asset.name}' estaban desactivadas tras el cambio de escena: se reactivan.");
                    asset.Enable();
                }
            }
        }
    }
}
