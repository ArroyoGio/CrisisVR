using System;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Sincroniza las Shape Keys (blend shapes) de la cara con las del cabello del personaje base.
    /// Reemplaza los drivers de Blender (CABELLO_Casquete.key_blocks[X] = ROSTRO_Cara.key_blocks[X], expresion 'v', escala 1),
    /// que el FBX no exporta. Se ejecuta en LateUpdate, despues del Animator, por lo que tambien sigue
    /// a las expresiones animadas con clips. Sin asignaciones de memoria por frame (apto para Quest).
    /// Escala: Blender 0..1 equivale a Unity 0..100.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class CVRFaceExpressions : MonoBehaviour
    {
        [Serializable]
        public struct Link
        {
            public string faceKey;   // Shape Key de ROSTRO_Cara que actua como fuente
            public string hairKey;   // Shape Key de CABELLO_Casquete que la sigue
            public float scale;      // multiplicador (1 = identico al driver de Blender)
        }

        public const string FaceRendererName = "ROSTRO_Cara";
        public const string HairRendererName = "CABELLO_Casquete";

        [Header("Renderers (se autodetectan por nombre si estan vacios)")]
        [SerializeField] private SkinnedMeshRenderer face;
        [SerializeField] private SkinnedMeshRenderer hair;

        [Header("Equivalente a los drivers de Blender")]
        [SerializeField] private Link[] links = DefaultLinks();

        private int[] faceIdx;
        private int[] hairIdx;
        private float[] lastWritten;
        private bool ready;

        public SkinnedMeshRenderer Face => face;
        public SkinnedMeshRenderer Hair => hair;

        private static Link[] DefaultLinks()
        {
            return new[] { Make("Exp_Surprise"), Make("Exp_Fear"), Make("Exp_Happy"), Make("Exp_Worry") };
        }

        private static Link Make(string key) { return new Link { faceKey = key, hairKey = key, scale = 1f }; }

        private void Reset() { AutoFind(); }
        private void Awake() { Initialize(); }
        private void OnValidate() { ready = false; }
        private void LateUpdate() { Sync(); }

        /// <summary>Busca los SkinnedMeshRenderer por nombre entre los hijos.</summary>
        public void AutoFind()
        {
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (face == null && r.name == FaceRendererName) face = r;
                else if (hair == null && r.name == HairRendererName) hair = r;
            }
        }

        /// <summary>Construye la cache de indices. Devuelve false si faltan renderers o mallas.</summary>
        public bool Initialize()
        {
            ready = false;
            if (face == null || hair == null) AutoFind();
            if (face == null || hair == null || face.sharedMesh == null || hair.sharedMesh == null)
            {
                Debug.LogWarning("[CVRFaceExpressions] Faltan los renderers de cara/cabello en " + name, this);
                return false;
            }
            int n = links != null ? links.Length : 0;
            faceIdx = new int[n]; hairIdx = new int[n]; lastWritten = new float[n];
            for (int i = 0; i < n; i++)
            {
                faceIdx[i] = face.sharedMesh.GetBlendShapeIndex(links[i].faceKey);
                hairIdx[i] = hair.sharedMesh.GetBlendShapeIndex(links[i].hairKey);
                lastWritten[i] = -1f;   // fuerza la primera escritura
                if (faceIdx[i] < 0 || hairIdx[i] < 0)
                    Debug.LogWarning("[CVRFaceExpressions] Shape Key no encontrada: " + links[i].faceKey + " -> " + links[i].hairKey, this);
            }
            ready = true;
            return true;
        }

        /// <summary>Copia los pesos de la cara al cabello (se llama solo en LateUpdate; publico para pruebas).</summary>
        public void Sync()
        {
            if (!ready && !Initialize()) return;
            for (int i = 0; i < faceIdx.Length; i++)
            {
                if (faceIdx[i] < 0 || hairIdx[i] < 0) continue;
                float w = Mathf.Clamp(face.GetBlendShapeWeight(faceIdx[i]) * links[i].scale, 0f, 100f);
                if (Mathf.Approximately(w, lastWritten[i])) continue;
                hair.SetBlendShapeWeight(hairIdx[i], w);
                lastWritten[i] = w;
            }
        }

        /// <summary>Fija un peso 0..1 en una Shape Key de la cara (el cabello la sigue en LateUpdate).</summary>
        public bool TrySetWeight(string key, float weight01)
        {
            if (face == null || face.sharedMesh == null) return false;
            int i = face.sharedMesh.GetBlendShapeIndex(key);
            if (i < 0) return false;
            face.SetBlendShapeWeight(i, Mathf.Clamp01(weight01) * 100f);
            return true;
        }

        /// <summary>Peso 0..1 actual de una Shape Key de la cara, o -1 si no existe.</summary>
        public float GetWeight(string key)
        {
            if (face == null || face.sharedMesh == null) return -1f;
            int i = face.sharedMesh.GetBlendShapeIndex(key);
            return i < 0 ? -1f : face.GetBlendShapeWeight(i) / 100f;
        }

        /// <summary>Pone a 0 todas las Shape Keys de cara y cabello.</summary>
        public void ResetAll()
        {
            if (face != null && face.sharedMesh != null)
                for (int i = 0; i < face.sharedMesh.blendShapeCount; i++) face.SetBlendShapeWeight(i, 0f);
            if (hair != null && hair.sharedMesh != null)
                for (int i = 0; i < hair.sharedMesh.blendShapeCount; i++) hair.SetBlendShapeWeight(i, 0f);
            ready = false;
        }
    }
}
