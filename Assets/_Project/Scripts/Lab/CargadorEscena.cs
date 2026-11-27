using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// GLAB-S14: mide tiempo de carga de escena (PC) y MB cargados (Total Allocated antes/despues).
public class CargadorEscena : MonoBehaviour
{
    public IEnumerator Cargar(string nombre)
    {
        float t0 = Time.realtimeSinceStartup;
        long antes = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
        var op = SceneManager.LoadSceneAsync(nombre);
        while (!op.isDone) yield return null;
        long despues = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
        Debug.Log($"[LAB] Carga '{nombre}' PC: {Time.realtimeSinceStartup - t0:F2} s | " +
                  $"MB cargados: {(despues - antes) / 1048576f:F1} | Estimado Xbox: {Mathf.Max(0, despues - antes) / 1048576f / 100f:F2} s");
    }
}
