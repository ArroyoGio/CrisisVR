using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrisisVR
{
    /// <summary>
    /// Evita que partes de los personajes CVR_* (rostro, lentes, cabello, accesorios) desaparezcan al
    /// acercar la cámara.
    ///
    /// Causa: los clips AN_Idle_Sit / AN_Walk / AN_Wave_Greet mueven la pelvis hasta ~0,57 m respecto a
    /// 'Root', que es el rootBone de todos los SkinnedMeshRenderer. Unity calcula el culling con
    /// localBounds (fijos, atados a rootBone), así que la caja de cada pieza queda lejos de su malla real.
    /// De cerca, el frustum deja de tocar esa caja y la pieza se descarta aunque esté a la vista.
    ///
    /// Solución: al cargar una escena, se amplía en memoria el localBounds de cada SkinnedMeshRenderer de un
    /// personaje CVR_*. No modifica prefabs, mallas, rig, shape keys, materiales ni animaciones.
    /// </summary>
    public static class CharacterSkinnedBoundsGuard
    {
        /// <summary>Prefijo del nombre del prefab raíz de los personajes.</summary>
        public const string CharacterPrefix = "CVR_";

        /// <summary>Margen por cada lado, en metros. El desfase máximo medido en los clips es ~0,57 m.</summary>
        public const float MarginMeters = 0.65f;

        static readonly HashSet<int> processed = new HashSet<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            // Con Domain Reload desactivado los estáticos sobreviven entre sesiones de Play, pero Unity restaura los
            // localBounds originales: sin limpiar, el guard saltaría todos los renderers como 'ya procesados'.
            processed.Clear();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyToLoadedScenes();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyToLoadedScenes();

        /// <summary>Procesa todos los personajes (activos o no) de las escenas cargadas.</summary>
        public static int ApplyToLoadedScenes()
        {
            var all = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int count = 0;
            for (int i = 0; i < all.Length; i++)
                if (Apply(all[i])) count++;
            if (count > 0)
                Debug.Log($"[CharacterSkinnedBoundsGuard] localBounds ampliados en {count} SkinnedMeshRenderer (margen {MarginMeters:0.00} m).");
            return count;
        }

        /// <summary>Amplía el localBounds de un renderer de personaje. Devuelve true si lo modificó.</summary>
        public static bool Apply(SkinnedMeshRenderer smr)
        {
            if (smr == null || smr.sharedMesh == null) return false;
            if (smr.updateWhenOffscreen) return false;           // Unity ya recalcula los bounds cada frame
            if (!IsCharacterRenderer(smr.transform)) return false;
            if (!processed.Add(smr.GetInstanceID())) return false; // idempotente: no amplía dos veces

            Transform space = smr.rootBone != null ? smr.rootBone : smr.transform; // localBounds vive en este espacio
            Vector3 s = space.lossyScale;
            float scale = (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f;
            if (scale < 1e-4f) scale = 1f;

            Bounds b = smr.localBounds;
            b.Expand(2f * MarginMeters / scale); // Expand suma 'amount' al tamaño total
            smr.localBounds = b;
            return true;
        }

        static bool IsCharacterRenderer(Transform t)
        {
            for (var c = t; c != null; c = c.parent)
                if (c.name.StartsWith(CharacterPrefix, System.StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
