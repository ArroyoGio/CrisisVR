using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Voces del prototipo (Miguel y Rodrigo) en Acto1.unity. Usa un clip SINTÉTICO en memoria (0,3 s de silencio y luego sílabas
// a 4 Hz) asociado al ID real de la primera línea de Miguel en Acto1_Intro; no añade audios al proyecto.
// Comprueba: (1) la boca sigue la amplitud del audio (cerrada en el silencio, abierta en las sílabas), (2) el audio se corta al
// saltar la línea y al detener el diálogo, (3) sin audio sigue el habla procedural de siempre.
// Recorre la escena en el Editor, sin visor; no reemplaza a la prueba en el Quest 3.
// Los componentes se usan por reflexión (el asmdef de pruebas no referencia Assembly-CSharp).
public class VocesPrototipoPlayTests
{
    const BindingFlags Inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    const int Frequency = 24000;

    static MonoBehaviour runner, presenter, voice, motion;
    static SkinnedMeshRenderer face;
    static AudioSource source;
    static string lineId;
    static ScriptableObject library;
    static AudioClip clip;

    static MonoBehaviour Find(string typeName) =>
        UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.GetType().Name == typeName);

    static Type Type(string assembly, string fullName) =>
        AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == assembly)
            .Select(a => a.GetType(fullName, false)).First(t => t != null);

    static object Get(object target, string property) => target.GetType().GetProperty(property, Inst).GetValue(target);
    static bool Flag(object target, string property) => (bool)Get(target, property);

    static float Vowels()
    {
        float sum = 0f;
        foreach (var key in new[] { "Viseme_aa", "Viseme_E", "Viseme_ih", "Viseme_oh", "Viseme_ou" })
            sum += face.GetBlendShapeWeight(face.sharedMesh.GetBlendShapeIndex(key));
        return sum;
    }

    static IEnumerator WaitFor(Func<bool> condition, float seconds)
    {
        float start = Time.realtimeSinceStartup;
        while (!condition() && Time.realtimeSinceStartup - start < seconds) yield return null;
    }

    static IEnumerator Aislar()
    {
        foreach (var n in new[] { "Act1Flow", "Act2Flow", "Act3Flow", "ClosingFlow" })
        {
            var f = Find(n);
            if (f != null) UnityEngine.Object.Destroy(f);
        }
        var prev = Find("DialogueRunner");
        if (prev != null)
        {
            if (Flag(prev, "IsDialogueRunning")) prev.GetType().GetMethod("Stop")?.Invoke(prev, null);
            for (int i = 0; i < 120 && Flag(prev, "IsDialogueRunning"); i++) yield return null;
            yield return new WaitForSecondsRealtime(.6f);
        }
        yield return null;
        yield return null;
    }

    static IEnumerator Preparar()
    {
        yield return Aislar();
        SceneManager.LoadScene("Acto1");
        yield return null;
        yield return null;
        yield return Aislar();

        runner = Find("DialogueRunner");
        presenter = Find("VoiceLinePresenter");
        Assert.IsNotNull(runner, "Falta el DialogueRunner.");
        Assert.IsNotNull(presenter, "Falta VoiceLinePresenter (ejecuta CrisisVR/Voces/Configurar prototipo).");
        voice = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.GetType().Name == "CharacterVoice" && (string)Get(m, "CharacterName") == "Miguel");
        Assert.IsNotNull(voice, "Miguel no tiene CharacterVoice.");
        motion = voice.GetComponent(Type("Assembly-CSharp", "CrisisVR.Act1ProfessorMotion")) as MonoBehaviour;
        Assert.IsNotNull(motion);
        face = voice.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "ROSTRO_Cara");
        source = voice.GetComponent<AudioSource>();

        // ID real de la primera línea de Miguel en Acto1_Intro (ya con #line: permanente).
        var yarn = File.ReadAllText("Assets/_Project/Yarn/Acto1.yarn");
        int at = yarn.IndexOf("title: Acto1_Intro", StringComparison.Ordinal);
        Assert.GreaterOrEqual(at, 0);
        var match = Regex.Match(yarn.Substring(at), @"^Miguel:.*#line:([0-9a-fA-F]+)", RegexOptions.Multiline);
        Assert.IsTrue(match.Success, "La primera línea de Miguel en Acto1_Intro no tiene #line:.");
        lineId = "line:" + match.Groups[1].Value;

        // Clip sintético: 0,3 s de silencio y luego "sílabas" a 4 Hz, 4 s en total.
        var samples = new float[Frequency * 4];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)Frequency;
            float env = t < .3f ? 0f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 4f * (t - .3f))), 1.5f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * 160f * t) * env * .6f;
        }
        clip = AudioClip.Create("voz_sintetica_test", samples.Length, 1, Frequency, false);
        clip.SetData(samples, 0);
        var envelope = (float[])Type("Assembly-CSharp-Editor", "CrisisVR.Editor.VoiceLibraryBuilder")
            .GetMethod("Compute", new[] { typeof(float[]), typeof(int), typeof(int) })
            .Invoke(null, new object[] { samples, 1, Frequency });
        Assert.IsNotNull(envelope, "No se pudo calcular la envolvente.");

        var libType = Type("Assembly-CSharp", "CrisisVR.VoiceLibrary");
        var entryType = libType.GetNestedType("Entry");
        var entry = Activator.CreateInstance(entryType);
        entryType.GetField("lineId").SetValue(entry, lineId);
        entryType.GetField("character").SetValue(entry, "Miguel");
        entryType.GetField("clip").SetValue(entry, clip);
        entryType.GetField("envelope").SetValue(entry, envelope);
        var entries = Array.CreateInstance(entryType, 1);
        entries.SetValue(entry, 0);
        library = ScriptableObject.CreateInstance(libType);
        libType.GetMethod("SetEntries").Invoke(library, new object[] { entries });
        presenter.GetType().GetField("library", Inst).SetValue(presenter, library);
    }

    static void StartNode(string node) =>
        runner.GetType().GetMethod("StartDialogue", new[] { typeof(string) }).Invoke(runner, new object[] { node });

    [TearDown]
    public void Limpiar()
    {
        if (library != null) UnityEngine.Object.DestroyImmediate(library);
        if (clip != null) UnityEngine.Object.DestroyImmediate(clip);
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator LaBocaSigueElAudio_YSeCortaAlSaltarLaLinea()
    {
        yield return Preparar();
        StartNode("Acto1_Intro");
        yield return WaitFor(() => Flag(voice, "IsBusy"), 6f);
        Assert.IsTrue(Flag(voice, "IsBusy"), "La voz de Miguel no empezó a sonar con la primera línea.");
        Assert.IsTrue(source.isPlaying);

        float t0 = Time.realtimeSinceStartup, silentMax = 0f, voicedMax = 0f;
        bool guided = false;
        while (Time.realtimeSinceStartup - t0 < 1.6f)
        {
            yield return null;
            float t = Time.realtimeSinceStartup - t0, v = Vowels();
            guided |= Flag(voice, "IsGuided");
            if (t < .2f) silentMax = Mathf.Max(silentMax, v);
            else if (t > .45f) voicedMax = Mathf.Max(voicedMax, v);
        }
        Assert.IsTrue(guided, "La boca no entró en modo guiado por audio.");
        Assert.Less(silentMax, 5f, "La boca debe estar cerrada durante el silencio inicial del audio (sería habla procedural).");
        Assert.Greater(voicedMax, 15f, "La boca debe abrirse con las sílabas del audio.");

        // Saltar la línea: el audio se corta en el acto.
        var next = runner.GetType().GetMethod("RequestNextLine", Inst);
        Assert.IsNotNull(next, "DialogueRunner.RequestNextLine no existe en esta versión de Yarn.");
        next.Invoke(runner, null);
        yield return WaitFor(() => !Flag(voice, "IsBusy"), 1.5f);
        Assert.IsFalse(Flag(voice, "IsBusy"), "La voz sigue activa tras saltar la línea.");
        Assert.IsFalse(source.isPlaying, "El AudioSource sigue sonando tras saltar la línea.");
        yield return WaitFor(() => Vowels() < 1f, 1.5f);
        Assert.Less(Vowels(), 1f, "La boca no volvió al reposo tras cortar el audio.");

        runner.GetType().GetMethod("Stop").Invoke(runner, null);
        yield return WaitFor(() => !Flag(runner, "IsDialogueRunning"), 3f);
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator ElAudioSeCortaAlDetenerElDialogo()
    {
        yield return Preparar();
        StartNode("Acto1_Intro");
        yield return WaitFor(() => Flag(voice, "IsBusy"), 6f);
        Assert.IsTrue(Flag(voice, "IsBusy"));
        yield return new WaitForSecondsRealtime(.5f);
        Assert.IsTrue(source.isPlaying, "El clip debería seguir sonando antes de detener el diálogo.");

        runner.GetType().GetMethod("Stop").Invoke(runner, null);
        yield return WaitFor(() => !Flag(voice, "IsBusy"), 3f);
        Assert.IsFalse(Flag(voice, "IsBusy"), "La voz sigue activa tras detener el diálogo.");
        Assert.IsFalse(source.isPlaying, "El AudioSource sigue sonando tras detener el diálogo.");
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator SinAudio_SigueElHablaProcedural()
    {
        yield return Preparar();
        Assert.IsFalse(Flag(voice, "IsBusy"));
        motion.GetType().GetMethod("SetSpeaking").Invoke(motion, new object[] { true });
        float t0 = Time.realtimeSinceStartup, max = 0f;
        while (Time.realtimeSinceStartup - t0 < 1.5f) { yield return null; max = Mathf.Max(max, Vowels()); }
        Assert.IsFalse(Flag(voice, "IsGuided"));
        Assert.Greater(max, 5f, "Sin audio, la boca procedural debe moverse como antes.");

        motion.GetType().GetMethod("SetSpeaking").Invoke(motion, new object[] { false });
        yield return WaitFor(() => Vowels() < 1f, 1.5f);
        Assert.Less(Vowels(), 1f, "La boca procedural no volvió al reposo.");
    }
}
