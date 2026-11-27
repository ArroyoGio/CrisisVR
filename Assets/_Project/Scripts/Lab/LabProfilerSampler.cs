using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;

// GLAB-S14 - muestreador del laboratorio (temporal, se puede borrar al terminar).
// Se auto-activa SOLO si existe el archivo "LabSampler.on" en la raiz del proyecto (Editor) o se llama Lab.Start().
public class LabProfilerSampler : MonoBehaviour
{
    const string MarkerFile = "LabSampler.on";
    public static string Out => System.IO.Path.Combine(Application.dataPath, "..", "LabResults.txt");

    class Rec { public ProfilerRecorder r; public double max, sum; public int n; public double atPeak; }
    readonly Dictionary<string, Rec> recs = new();
    readonly StringBuilder log = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
#if UNITY_EDITOR
        if (!System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "..", MarkerFile))) return;
        var go = new GameObject("LabProfilerSampler");
        DontDestroyOnLoad(go);
        go.AddComponent<LabProfilerSampler>();
#endif
    }

    static ProfilerRecorder Find(string name)
    {
        var all = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(all);
        foreach (var h in all)
        {
            var d = ProfilerRecorderHandle.GetDescription(h);
            if (d.Name == name) return ProfilerRecorder.StartNew(new ProfilerCategory(d.Category.Name), d.Name, 8);
        }
        return default;
    }

    void Add(string key, string marker)
    {
        var r = Find(marker);
        if (r.Valid) recs[key] = new Rec { r = r };
    }

    IEnumerator Start()
    {
        Add("Scripts_Update", "Update.ScriptRunBehaviourUpdate");
        Add("Scripts_Late", "PreLateUpdate.ScriptRunBehaviourLateUpdate");
        Add("Physics", "FixedUpdate.PhysicsFixedUpdate");
        Add("Render_Cam", "Camera.Render");
        Add("Main_Thread", "Main Thread"); Add("Physics_Sim", "Physics.Simulate");
        Add("GC_Collect", "GC.Collect");
        log.AppendLine("== LAB SAMPLER ==  scene=" + SceneManager.GetActiveScene().name + " unity=" + Application.unityVersion);

        // 1) Estabilizar 3 s y muestrear 20 s
        yield return new WaitForSecondsRealtime(3f);
        var frames = new List<float>();
        double b = 0, sp = 0, tr = 0, vt = 0; int ns = 0; float t0 = Time.realtimeSinceStartup; float peak = 0;
        double peakScripts = 0, peakPhys = 0, peakRender = 0;
        while (Time.realtimeSinceStartup - t0 < 20f)
        {
            yield return null;
            float ms = Time.unscaledDeltaTime * 1000f; frames.Add(ms);
            double sc = Ms("Scripts_Update") + Ms("Scripts_Late"), ph = Ms("Physics"), rd = Ms("Render_Cam") + Ms("Render_Finish");
            if (ms > peak) { peak = ms; peakScripts = sc; peakPhys = ph; peakRender = rd; }
            foreach (var kv in recs) { double v = Ms(kv.Key); kv.Value.sum += v; kv.Value.n++; if (v > kv.Value.max) kv.Value.max = v; }
#if UNITY_EDITOR
            b += UnityEditor.UnityStats.batches; sp += UnityEditor.UnityStats.setPassCalls;
            tr += UnityEditor.UnityStats.triangles; vt += UnityEditor.UnityStats.vertices; ns++;
#endif
        }
        frames.Sort();
        log.AppendLine($"frames={frames.Count} avg={Avg(frames):F2}ms p95={frames[(int)(frames.Count * .95f)]:F2}ms peak={peak:F2}ms");
        log.AppendLine($"PEAK frame -> scripts={peakScripts:F2} physics={peakPhys:F2} render={peakRender:F2}");
        foreach (var kv in recs) log.AppendLine($"{kv.Key}: avg={(kv.Value.n > 0 ? kv.Value.sum / kv.Value.n : 0):F3} max={kv.Value.max:F3} ms");
        if (ns > 0) log.AppendLine($"RENDER avg: batches={b / ns:F0} setpass={sp / ns:F0} tris={tr / ns:F0} verts={vt / ns:F0}");
        log.AppendLine($"GC alloc frame(B)={ProfilerRecorderValue("GC Allocated In Frame")}  GCUsedMB={UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576.0:F1}");
        log.AppendLine($"TotalAllocatedMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576.0:F1}");
        System.IO.File.WriteAllText(Out, log.ToString());

        // 2) Cargas: Menu->Tutorial, Tutorial->Act1, recarga Act1
        string[] seq = { "MainMenu", "Tutorial", "Act1", "Act1" };
        string[] tag = { "carga inicial MainMenu", "Menu->primera escena", "Entre escenas gameplay", "Recarga misma escena" };
        for (int i = 0; i < seq.Length; i++)
        {
            yield return new WaitForSecondsRealtime(1f);
            long a0 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            float s0 = Time.realtimeSinceStartup;
            var op = SceneManager.LoadSceneAsync(seq[i]);
            while (!op.isDone) yield return null;
            float dt = Time.realtimeSinceStartup - s0;
            yield return null; yield return null;
            long a1 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            log.AppendLine($"LOAD {tag[i]} [{seq[i]}] pc={dt:F2}s antesMB={a0 / 1048576.0:F1} despuesMB={a1 / 1048576.0:F1} delta={(a1 - a0) / 1048576.0:F1}");
            System.IO.File.WriteAllText(Out, log.ToString());
        }
        log.AppendLine("DONE");
        System.IO.File.WriteAllText(Out, log.ToString());
    }

    double Ms(string k) { if (!recs.TryGetValue(k, out var r) || !r.r.Valid || r.r.Count == 0) return 0; return r.r.GetSample(r.r.Count - 1).Value / 1e6; }
    static double Avg(List<float> l) { double s = 0; foreach (var x in l) s += x; return s / l.Count; }
    static long ProfilerRecorderValue(string n) { var r = Find(n); return 0; }

    void OnDestroy() { foreach (var kv in recs) kv.Value.r.Dispose(); }
}
