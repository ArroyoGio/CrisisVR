#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CrisisVR.EditorTools
{
    /// <summary>
    /// Herramienta de Editor (no hay codigo en runtime): acopla una pieza de catalogo (FBX con 1 SkinnedMeshRenderer
    /// y la misma armature de 25 huesos) a una instancia de CVR_PersonajeBase / Prefab Variant.
    /// Los huesos se remapean POR NOMBRE a la armature de la instancia (nunca por indice) y los materiales se
    /// resuelven por nombre de slot (CVR_MAT_Top, CVR_MAT_Accent...). No modifica ningun asset existente:
    /// solo crea un hijo bajo "Model" en la instancia que se le pasa.
    /// </summary>
    public static class CVRAttachPiece
    {
        public const string ModelChildName = "Model";
        public const string RigName = "CVR_Rig";
        public const string RootBoneName = "Root";

        public sealed class Report
        {
            public SkinnedMeshRenderer renderer;
            public int bonesMapped;
            public readonly List<string> unmapped = new List<string>();
            public readonly List<string> unresolvedSlots = new List<string>();
            public float maxBindposeDiff;
            public string error;
            public bool Ok { get { return error == null && unmapped.Count == 0 && unresolvedSlots.Count == 0 && maxBindposeDiff < 1e-3f; } }
            public override string ToString()
            {
                if (error != null) return "ERROR: " + error;
                return (renderer != null ? renderer.name : "?") + ": huesos=" + bonesMapped + " sinMapear=" + unmapped.Count
                    + " slotsSinMaterial=" + unresolvedSlots.Count + " maxDiffBindpose=" + maxBindposeDiff.ToString("F6");
            }
        }

        /// <param name="instanceRoot">Instancia (en escena/preview scene o en un prefab stage) de CVR_PersonajeBase o de una variante.</param>
        /// <param name="piecePath">Ruta del FBX de catalogo, p. ej. Assets/_Project/Art/Characters/Catalogo/CrisisVR_Cat_Cabello.fbx</param>
        /// <param name="materialForSlot">Nombre de slot (material del FBX) -> material del estudiante. Null = conservar el del FBX.</param>
        public static Report Attach(GameObject instanceRoot, string piecePath, Func<string, Material> materialForSlot)
        {
            var rep = new Report();
            Transform model = instanceRoot != null ? instanceRoot.transform.Find(ModelChildName) : null;
            if (model == null) { rep.error = "La instancia no tiene el hijo '" + ModelChildName + "'"; return rep; }
            Transform rig = model.Find(RigName);
            if (rig == null) { rep.error = "No se encontro '" + RigName + "' bajo Model"; return rep; }

            var piece = AssetDatabase.LoadAssetAtPath<GameObject>(piecePath);
            if (piece == null) { rep.error = "No se pudo cargar " + piecePath; return rep; }
            var src = piece.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (src == null || src.sharedMesh == null) { rep.error = "El FBX no contiene un SkinnedMeshRenderer con malla"; return rep; }

            var rigBones = new Dictionary<string, Transform>();
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) rigBones[t.name] = t;

            // Reemplaza una pieza previa con el mismo nombre (idempotente)
            var prev = model.Find(src.name);
            if (prev != null) UnityEngine.Object.DestroyImmediate(prev.gameObject);

            var go = new GameObject(src.name);
            go.layer = model.gameObject.layer;
            go.transform.SetParent(model, false);
            go.transform.localPosition = src.transform.localPosition;
            go.transform.localRotation = src.transform.localRotation;
            go.transform.localScale = src.transform.localScale;

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = src.sharedMesh;

            var bones = new Transform[src.bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                Transform b;
                if (src.bones[i] != null && rigBones.TryGetValue(src.bones[i].name, out b)) { bones[i] = b; rep.bonesMapped++; }
                else rep.unmapped.Add(src.bones[i] != null ? src.bones[i].name : "#" + i);
            }
            smr.bones = bones;
            Transform root;
            smr.rootBone = rigBones.TryGetValue(RootBoneName, out root) ? root : null;
            smr.localBounds = src.localBounds;
            smr.quality = src.quality;
            smr.updateWhenOffscreen = false;
            smr.shadowCastingMode = src.shadowCastingMode;
            smr.receiveShadows = src.receiveShadows;

            var srcMats = src.sharedMaterials;
            var mats = new Material[srcMats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                string slot = srcMats[i] != null ? srcMats[i].name : "#" + i;
                Material m = materialForSlot != null ? materialForSlot(slot) : null;
                if (m == null && materialForSlot != null) rep.unresolvedSlots.Add(slot);
                mats[i] = m != null ? m : srcMats[i];
            }
            smr.sharedMaterials = mats;

            // Comprobacion: bindposes de la pieza == bindposes de la malla de la cabeza base, hueso por hueso (por nombre)
            var baseSmr = model.Find("BASE_Cabeza") != null ? model.Find("BASE_Cabeza").GetComponent<SkinnedMeshRenderer>() : null;
            if (baseSmr != null && baseSmr.sharedMesh != null)
            {
                var bp = baseSmr.sharedMesh.bindposes;
                var byName = new Dictionary<string, Matrix4x4>();
                for (int i = 0; i < baseSmr.bones.Length; i++) byName[baseSmr.bones[i].name] = bp[i];
                var pbp = smr.sharedMesh.bindposes;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null) continue;
                    Matrix4x4 m;
                    if (!byName.TryGetValue(bones[i].name, out m)) continue;   // el hueso no esta en la cabeza base: no comparable aqui
                    for (int k = 0; k < 16; k++) rep.maxBindposeDiff = Mathf.Max(rep.maxBindposeDiff, Mathf.Abs(m[k] - pbp[i][k]));
                }
            }
            rep.renderer = smr;
            return rep;
        }
    }
}
#endif
