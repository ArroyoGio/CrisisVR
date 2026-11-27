using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

// GLAB-S14: muestreador para Development Build. Solo corre si Debug.isDebugBuild y existe LabSampler.on junto al .exe.
public class LabBuildSampler : MonoBehaviour
{
    static string Dir => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
    class R { public ProfilerRecorder rec; public double sum, max; public int n; }
    readonly Dictionary<string, R> rs = new();
    readonly StringBuilder log = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
#if !UNITY_EDITOR
        if (!Debug.isDebugBuild) return;
        if (!System.IO.File.Exists(System.IO.Path.Combine(Dir, "LabSampler.on"))) return;
        var go = new GameObject("LabBuildSampler");
        DontDestroyOnLoad(go);
        go.AddComponent<LabBuildSampler>();
#endif
    }

    void Add(string key, ProfilerCategory cat, string name)
    {
        var r = ProfilerRecorder.StartNew(cat, name, 8);
        rs[key] = new R { rec = r };
    }
    double V(string k, double div = 1) { var r = rs[k].rec; if (!r.Valid || r.Count == 0) return 0; return r.GetSample(r.Count - 1).Value / div; }
    void Save() { System.IO.File.WriteAllText(System.IO.Path.Combine(Dir, "LabBuildResults.txt"), log.ToString()); }

    IEnumerator Start()
    {
        Add("batches", ProfilerCategory.Render, "Batches Count");
        Add("setpass", ProfilerCategory.Render, "SetPass Calls Count");
        Add("tris", ProfilerCategory.Render, "Triangles Count");
        Add("verts", ProfilerCategory.Render, "Vertices Count");
        Add("main", ProfilerCategory.Internal, "Main Thread");
        Add("scripts", ProfilerCategory.Scripts, "Update.ScriptRunBehaviourUpdate");
        Add("late", ProfilerCategory.Scripts, "PreLateUpdate.ScriptRunBehaviourLateUpdate");
        Add("physics", ProfilerCategory.Scripts, "FixedUpdate.PhysicsFixedUpdate");
        Add("gccollect", ProfilerCategory.Memory, "GC.Collect");
        Add("m_total", ProfilerCategory.Memory, "Total Used Memory");
        Add("m_tex", ProfilerCategory.Memory, "Texture Memory");
        Add("m_mesh", ProfilerCategory.Memory, "Mesh Memory");
        Add("m_audio", ProfilerCategory.Memory, "Audio Used Memory");
        Add("m_gc", ProfilerCategory.Memory, "GC Used Memory");
        Add("gcframe", ProfilerCategory.Memory, "GC Allocated In Frame");

        log.AppendLine("BUILD Unity=" + Application.unityVersion + " res=" + Screen.width + "x" + Screen.height);
        yield return null;
        // Ir a Acto1 (escena pesada) y medir
        var op0 = SceneManager.LoadSceneAsync("Acto1");
        while (!op0.isDone) yield return null;
        yield return new WaitForSecondsRealtime(4f);

        var frames = new List<float>(); float t0 = Time.realtimeSinceStartup; float peak = 0;
        double pS = 0, pP = 0, pM = 0;
        var peakMem = new Dictionary<string, double>();
        while (Time.realtimeSinceStartup - t0 < 30f)
        {
            yield return null;
            float ms = Time.unscaledDeltaTime * 1000f; frames.Add(ms);
            double sc = V("scripts", 1e6) + V("late", 1e6), ph = V("physics", 1e6), mt = V("main", 1e6);
            if (ms > peak) { peak = ms; pS = sc; pP = ph; pM = mt; }
            foreach (var kv in rs) { double v = V(kv.Key); kv.Value.sum += v; kv.Value.n++; if (v > kv.Value.max) kv.Value.max = v; }
        }
        frames.Sort(); double avg = 0; foreach (var f in frames) avg += f; avg /= frames.Count;
        log.AppendLine($"frames={frames.Count} avg={avg:F2}ms p95={frames[(int)(frames.Count * .95f)]:F2}ms peak={peak:F2}ms");
        log.AppendLine($"PEAK frame: scripts={pS:F2} physics={pP:F2} mainthread={pM:F2} ms");
        foreach (var kv in rs)
        {
            double a = kv.Value.n > 0 ? kv.Value.sum / kv.Value.n : 0;
            bool time = kv.Key == "main" || kv.Key == "scripts" || kv.Key == "late" || kv.Key == "physics" || kv.Key == "gccollect";
            bool mem = kv.Key.StartsWith("m_");
            double d = time ? 1e6 : (mem ? 1048576.0 : 1);
            log.AppendLine($"{kv.Key}: avg={a / d:F3} max={kv.Value.max / d:F3}" + (time ? " ms" : mem ? " MB" : ""));
        }
        Save();

        string[] seq = { "MainMenu", "Tutorial", "Act1", "Act1" };
        string[] tag = { "carga MainMenu", "Menu->primera escena", "Entre escenas gameplay", "Recarga misma escena" };
        for (int i = 0; i < seq.Length; i++)
        {
            yield return new WaitForSecondsRealtime(2f);
            double a0 = V("m_total", 1048576.0); float s0 = Time.realtimeSinceStartup;
            var op = SceneManager.LoadSceneAsync(seq[i]);
            while (!op.isDone) yield return null;
            float dt = Time.realtimeSinceStartup - s0;
            yield return null; yield return null;
            double a1 = V("m_total", 1048576.0);
            log.AppendLine($"LOAD {tag[i]} [{seq[i]}] pc={dt:F2}s antesMB={a0:F1} despuesMB={a1:F1} delta={a1 - a0:F1}");
            Save();
        }
        log.AppendLine("DONE"); Save();
        Application.Quit();
    }
}
