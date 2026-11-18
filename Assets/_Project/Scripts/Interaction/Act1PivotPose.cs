using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Utilidad mínima para los personajes del aula (sin rostro, formas simples): rota una pieza alrededor de un pivote
    /// (cadera, cuello u hombro) partiendo de su pose original. Así la postura (inclinarse, enderezarse) se ve aunque
    /// las cabezas sean esferas.
    /// </summary>
    internal static class Act1PivotPose
    {
        public static void Apply(Transform t, Vector3 restPos, Quaternion restRot, Vector3 pivot, Quaternion q)
        {
            t.localPosition = pivot + q * (restPos - pivot);
            t.localRotation = q * restRot;
        }
    }
}
