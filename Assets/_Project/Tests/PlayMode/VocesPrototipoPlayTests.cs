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

// Voces IA (Miguel y Rodrigo en el aula; Lucía, Andrés y Mateo en la laptop del Acto 3) en Acto1.unity. Usa un clip SINTÉTICO en memoria (0,3 s de silencio y luego sílabas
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
    static float[] envelopeCache;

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
        var envelope = envelopeCache = (float[])Type("Assembly-CSharp-Editor", "CrisisVR.Editor.VoiceLibraryBuilder")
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

    // Sustituye la biblioteca de la prueba por una con el clip sintético asociado a una sola línea real.
    static void UsarBiblioteca(string id, string character)
    {
        var libType = Type("Assembly-CSharp", "CrisisVR.VoiceLibrary");
        var entryType = libType.GetNestedType("Entry");
        var entry = Activator.CreateInstance(entryType);
        entryType.GetField("lineId").SetValue(entry, id);
        entryType.GetField("character").SetValue(entry, character);
        entryType.GetField("clip").SetValue(entry, clip);
        entryType.GetField("envelope").SetValue(entry, envelopeCache);
        var entries = Array.CreateInstance(entryType, 1);
        entries.SetValue(entry, 0);
        if (library != null) UnityEngine.Object.DestroyImmediate(library);
        library = ScriptableObject.CreateInstance(libType);
        libType.GetMethod("SetEntries").Invoke(library, new object[] { entries });
        presenter.GetType().GetField("library", Inst).SetValue(presenter, library);
    }

    static MonoBehaviour VozDe(string character) =>
        UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.GetType().Name == "CharacterVoice" && (string)Get(m, "CharacterName") == character);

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

    // Acto 3: Lucía, Andrés y Mateo no son personajes 3D. Act3MeetingInvite crea una voz por participante bajo la raíz de la
    // videollamada (laptop); suena en 3D desde ahí, la boca del avatar sigue la amplitud y el audio se corta al saltar la línea.
    [UnityTest, Timeout(120000)]
    public IEnumerator Acto3_LasVocesDeLosParticipantesSalenDeLaLaptop()
    {
        yield return Preparar();
        var meeting = Find("Act3MeetingInvite");
        Assert.IsNotNull(meeting, "Falta Act3MeetingInvite en la escena.");
        meeting.GetType().GetMethod("Build", Inst).Invoke(meeting, null);
        var call = meeting.transform.Find("Reunion_Videollamada");
        Assert.IsNotNull(call, "Falta Reunion_Videollamada.");
        // Camino real de producción: ShowCall activa la videollamada y hace aparecer los recuadros uno tras otro.
        // Con los recuadros ocultos Act3MeetingInvite.Update no anima la boca (no hay nada que mostrar), así que hay que esperarlos.
        Assert.IsTrue(Flag(meeting, "IsReady"), "La laptop o su material no están listos para la reunión.");
        meeting.GetType().GetMethod("ShowCall").Invoke(meeting, null);
        yield return WaitFor(() => (int)Get(meeting, "VisibleParticipants") == 3, 10f);
        Assert.AreEqual(3, (int)Get(meeting, "VisibleParticipants"), "Los tres recuadros deben estar visibles tras ShowCall.");
        Assert.IsTrue(Flag(meeting, "CallVisible"), "La videollamada debe estar visible.");

        foreach (var who in new[] { "Lucía", "Andrés", "Mateo" })
        {
            var v = VozDe(who);
            Assert.IsNotNull(v, who + " no tiene CharacterVoice en la laptop.");
            Assert.IsTrue(v.transform.IsChildOf(call), who + ": su voz debe colgar de la videollamada (laptop).");
            Assert.IsTrue(v.isActiveAndEnabled, who + ": la voz debe estar activa durante la llamada.");
        }
        var lucia = VozDe("Lucía");
        var andres = VozDe("Andrés");
        var mateo = VozDe("Mateo");

        // ID real de la primera línea de Lucía en Act3_Conflicto.
        var yarn = File.ReadAllText("Assets/_Project/Yarn/Act3.yarn");
        int at = yarn.IndexOf("title: Act3_Conflicto", StringComparison.Ordinal);
        Assert.GreaterOrEqual(at, 0);
        var match = Regex.Match(yarn.Substring(at), @"^Lucía:.*#line:([0-9a-fA-F]+)", RegexOptions.Multiline);
        Assert.IsTrue(match.Success, "La primera línea de Lucía en Act3_Conflicto no tiene #line:.");
        UsarBiblioteca("line:" + match.Groups[1].Value, "Lucía");

        StartNode("Act3_Conflicto");
        yield return WaitFor(() => Flag(lucia, "IsBusy"), 6f);
        Assert.IsTrue(Flag(lucia, "IsBusy"), "La voz de Lucía no empezó a sonar.");
        Assert.IsFalse(Flag(andres, "IsBusy"), "Solo debe sonar quien habla.");
        Assert.IsFalse(Flag(mateo, "IsBusy"), "Solo debe sonar quien habla.");
        var src = lucia.GetComponent<AudioSource>();
        Assert.IsTrue(src.isPlaying);
        Assert.AreEqual(1f, src.spatialBlend, .001f, "La voz de la laptop debe ser 3D.");

        var mouthOpen = meeting.GetType().GetMethod("MouthOpen");
        float t0 = Time.realtimeSinceStartup, silentMax = 0f, voicedMax = 0f;
        bool guided = false;
        while (Time.realtimeSinceStartup - t0 < 1.6f)
        {
            yield return null;
            float t = Time.realtimeSinceStartup - t0, open = (float)mouthOpen.Invoke(meeting, new object[] { "Lucía" });
            guided |= Flag(lucia, "IsGuided");
            if (t < .2f) silentMax = Mathf.Max(silentMax, open);
            else if (t > .45f) voicedMax = Mathf.Max(voicedMax, open);
        }
        Assert.IsTrue(guided, "La boca del avatar no entró en modo guiado por audio.");
        Assert.Less(silentMax, .25f, "La boca debe estar casi cerrada durante el silencio inicial (sería habla procedural).");
        Assert.Greater(voicedMax, .4f, "La boca debe abrirse con las sílabas del audio.");

        runner.GetType().GetMethod("RequestNextLine", Inst).Invoke(runner, null);
        yield return WaitFor(() => !Flag(lucia, "IsBusy"), 1.5f);
        Assert.IsFalse(Flag(lucia, "IsBusy"), "La voz sigue activa tras saltar la línea.");
        Assert.IsFalse(src.isPlaying, "El AudioSource sigue sonando tras saltar la línea.");

        runner.GetType().GetMethod("Stop").Invoke(runner, null);
        yield return WaitFor(() => !Flag(runner, "IsDialogueRunning"), 3f);
    }


// Acto 3: cada uno de los tres participantes mueve SU boca con SU voz, y solo la de quien habla.
    // Se dirige cada voz directamente (SetSpeaker + CharacterVoice.Play) para no depender de las opciones del Yarn ni cambiar diálogos.
    [UnityTest, Timeout(120000)]
    public IEnumerator Acto3_CadaParticipanteMueveSuBocaConSuPropiaVoz()
    {
        yield return Preparar();
        var meeting = Find("Act3MeetingInvite");
        Assert.IsNotNull(meeting, "Falta Act3MeetingInvite en la escena.");
        meeting.GetType().GetMethod("Build", Inst).Invoke(meeting, null);
        Assert.IsTrue(Flag(meeting, "IsReady"), "La laptop o su material no están listos para la reunión.");
        meeting.GetType().GetMethod("ShowCall").Invoke(meeting, null);
        yield return WaitFor(() => (int)Get(meeting, "VisibleParticipants") == 3, 10f);
        Assert.AreEqual(3, (int)Get(meeting, "VisibleParticipants"), "Los tres recuadros deben estar visibles tras ShowCall.");

        var mouthOpen = meeting.GetType().GetMethod("MouthOpen");
        var setSpeaker = meeting.GetType().GetMethod("SetSpeaker");
        var participants = new[] { "Lucía", "Andrés", "Mateo" };

        foreach (var who in participants)
        {
            var v = VozDe(who);
            Assert.IsNotNull(v, who + " no tiene CharacterVoice en la laptop.");
            var src = v.GetComponent<AudioSource>();
            Assert.AreEqual(1f, src.spatialBlend, .001f, who + ": la voz de la laptop debe ser 3D.");

            setSpeaker.Invoke(meeting, new object[] { who });
            v.GetType().GetMethod("Play").Invoke(v, new object[] { clip, envelopeCache });
            Assert.IsTrue(Flag(v, "IsBusy"), who + ": su voz no empezó a sonar.");
            Assert.IsTrue(src.isPlaying, who + ": su AudioSource no está sonando.");

            float t0 = Time.realtimeSinceStartup, silentMax = 0f, voicedMax = 0f, othersMax = 0f;
            bool guided = false;
            while (Time.realtimeSinceStartup - t0 < 1.6f)
            {
                yield return null;
                float t = Time.realtimeSinceStartup - t0;
                float open = (float)mouthOpen.Invoke(meeting, new object[] { who });
                guided |= Flag(v, "IsGuided");
                if (t < .2f) silentMax = Mathf.Max(silentMax, open);
                else if (t > .45f) voicedMax = Mathf.Max(voicedMax, open);
                foreach (var other in participants)
                    if (other != who) othersMax = Mathf.Max(othersMax, (float)mouthOpen.Invoke(meeting, new object[] { other }));
            }
            Assert.IsTrue(guided, who + ": su boca no entró en modo guiado por audio.");
            Assert.Less(silentMax, .25f, who + ": la boca debe estar casi cerrada durante el silencio inicial.");
            Assert.Greater(voicedMax, .4f, who + ": la boca debe abrirse con las sílabas de su audio.");
            Assert.Less(othersMax, .1f, who + ": las bocas de los demás participantes no deben moverse con su voz.");

            v.GetType().GetMethod("Stop").Invoke(v, null);
            setSpeaker.Invoke(meeting, new object[] { null });
            Assert.IsFalse(Flag(v, "IsBusy"), who + ": la voz sigue activa tras detenerla.");
            Assert.IsFalse(src.isPlaying, who + ": el AudioSource sigue sonando tras detenerla.");
            yield return WaitFor(() => (float)mouthOpen.Invoke(meeting, new object[] { who }) < .1f, 1.5f);
            Assert.Less((float)mouthOpen.Invoke(meeting, new object[] { who }), .1f, who + ": la boca no volvió al reposo.");
        }

        meeting.GetType().GetMethod("EndCall").Invoke(meeting, null);
    }

    // ---- Las 50 líneas del guion y Rodrigo en el aula ----------------------------------------------------------------------------

    // Líneas con voz IA del guion actual (las mismas que exporta guion_voces.csv): ID y personaje.
    static System.Collections.Generic.List<(string id, string character)> LineasConVoz()
    {
        var builder = Type("Assembly-CSharp-Editor", "CrisisVR.Editor.VoiceLibraryBuilder");
        var characters = (string[])builder.GetField("PrototypeCharacters").GetValue(null);
        var legacy = (System.Collections.Generic.HashSet<string>)builder.GetMethod("LegacyLineIds", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        var lineType = builder.GetNestedType("Line");
        var lines = (System.Collections.IEnumerable)builder.GetMethod("ReadLines").Invoke(null, new object[] { characters });
        var result = new System.Collections.Generic.List<(string, string)>();
        foreach (var l in lines)
        {
            var id = (string)lineType.GetField("id").GetValue(l);
            if (legacy.Contains(id)) continue;
            result.Add((id, (string)lineType.GetField("character").GetValue(l)));
        }
        return result;
    }

    // Biblioteca en memoria con el clip sintético asociado a TODAS las líneas del guion (no añade audios al proyecto).
    static void UsarBibliotecaCompleta()
    {
        var libType = Type("Assembly-CSharp", "CrisisVR.VoiceLibrary");
        var entryType = libType.GetNestedType("Entry");
        var lines = LineasConVoz();
        var entries = Array.CreateInstance(entryType, lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            var entry = Activator.CreateInstance(entryType);
            entryType.GetField("lineId").SetValue(entry, lines[i].id);
            entryType.GetField("character").SetValue(entry, lines[i].character);
            entryType.GetField("clip").SetValue(entry, clip);
            entryType.GetField("envelope").SetValue(entry, envelopeCache);
            entries.SetValue(entry, i);
        }
        if (library != null) UnityEngine.Object.DestroyImmediate(library);
        library = ScriptableObject.CreateInstance(libType);
        libType.GetMethod("SetEntries").Invoke(library, new object[] { entries });
        presenter.GetType().GetField("library", Inst).SetValue(presenter, library);
    }

    static MonoBehaviour VozActiva(string character) =>
        (MonoBehaviour)Type("Assembly-CSharp", "CrisisVR.CharacterVoice").GetMethod("Find").Invoke(null, new object[] { character });

    [UnityTest, Timeout(120000)]
    public IEnumerator LasCincuentaLineas_TienenAudioYUnPersonajeConVozActivo()
    {
        yield return Preparar();
        UsarBibliotecaCompleta();
        var meeting = Find("Act3MeetingInvite");
        Assert.IsNotNull(meeting, "Falta Act3MeetingInvite en la escena.");
        meeting.GetType().GetMethod("Build", Inst).Invoke(meeting, null);
        Assert.IsTrue(Flag(meeting, "IsReady"), "La laptop o su material no están listos para la reunión.");
        meeting.GetType().GetMethod("ShowCall").Invoke(meeting, null);
        yield return WaitFor(() => (int)Get(meeting, "VisibleParticipants") == 3, 10f);

        var lines = LineasConVoz();
        Assert.AreEqual(50, lines.Count, "El guion debe tener 50 líneas con voz IA.");
        var expected = new System.Collections.Generic.Dictionary<string, int> { { "Miguel", 12 }, { "Rodrigo", 12 }, { "Lucía", 13 }, { "Andrés", 7 }, { "Mateo", 6 } };
        foreach (var kv in expected)
            Assert.AreEqual(kv.Value, lines.Count(l => l.character == kv.Key), kv.Key + ": número de líneas distinto al esperado.");
        Assert.AreEqual(50, lines.Select(l => l.id).Distinct().Count(), "Hay IDs de línea repetidos.");

        var tryGet = library.GetType().GetMethod("TryGet");
        foreach (var l in lines)
        {
            var args = new object[] { l.id, null, null };
            Assert.IsTrue((bool)tryGet.Invoke(library, args), l.character + " " + l.id + ": VoiceLibrary no devuelve su audio.");
            Assert.IsNotNull(args[1], l.id + ": clip nulo.");
            Assert.IsNotNull(args[2], l.id + ": envolvente nula.");
        }

        foreach (var who in expected.Keys)
        {
            var v = VozActiva(who);
            Assert.IsNotNull(v, who + ": CharacterVoice.Find no encuentra una voz ACTIVA (el audio sonaría en 2D y sin boca guiada).");
            Assert.IsTrue(v.isActiveAndEnabled, who + ": la voz no está activa.");
            Assert.IsNotNull(v.GetComponent<AudioSource>(), who + ": falta AudioSource.");
        }

        // Rodrigo en pantalla es el alumno que referencia Act2Handoff: su voz debe estar en ese mismo objeto.
        var handoff = Find("Act2Handoff");
        Assert.IsNotNull(handoff, "Falta Act2Handoff.");
        var rodrigo = (Transform)handoff.GetType().GetField("rodrigo", Inst).GetValue(handoff);
        Assert.IsNotNull(rodrigo, "Act2Handoff no tiene a Rodrigo asignado.");
        Assert.AreEqual(rodrigo.gameObject, VozActiva("Rodrigo").gameObject, "La voz de Rodrigo debe estar en el alumno que habla en el Acto 2.");
        Assert.IsTrue(rodrigo.gameObject.activeInHierarchy, "Rodrigo (alumno) debe estar activo en el aula.");

        meeting.GetType().GetMethod("EndCall").Invoke(meeting, null);
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator Rodrigo_HablaEnElAulaConSuVozYLaBocaGuiada()
    {
        yield return Preparar();
        UsarBibliotecaCompleta();
        var rv = VozActiva("Rodrigo");
        Assert.IsNotNull(rv, "Rodrigo no tiene CharacterVoice activo.");
        var rface = rv.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "ROSTRO_Cara");
        var rsrc = rv.GetComponent<AudioSource>();
        Func<float> vowels = () =>
        {
            float sum = 0f;
            foreach (var key in new[] { "Viseme_aa", "Viseme_E", "Viseme_ih", "Viseme_oh", "Viseme_ou" })
                sum += rface.GetBlendShapeWeight(rface.sharedMesh.GetBlendShapeIndex(key));
            return sum;
        };

        StartNode("Acto1_Rodrigo_Llegada");
        yield return WaitFor(() => Flag(rv, "IsBusy"), 6f);
        Assert.IsTrue(Flag(rv, "IsBusy"), "La voz de Rodrigo no empezó a sonar con su primera línea.");
        Assert.IsTrue(rsrc.isPlaying, "El AudioSource de Rodrigo no suena.");
        Assert.AreEqual(1f, rsrc.spatialBlend, .001f, "La voz de Rodrigo debe ser 3D.");

        float t0 = Time.realtimeSinceStartup, silentMax = 0f, voicedMax = 0f;
        bool guided = false;
        while (Time.realtimeSinceStartup - t0 < 1.6f)
        {
            yield return null;
            float t = Time.realtimeSinceStartup - t0, v = vowels();
            guided |= Flag(rv, "IsGuided");
            if (t < .2f) silentMax = Mathf.Max(silentMax, v);
            else if (t > .45f) voicedMax = Mathf.Max(voicedMax, v);
        }
        Assert.IsTrue(guided, "La boca de Rodrigo no entró en modo guiado por audio.");
        Assert.Less(silentMax, 5f, "La boca de Rodrigo debe estar cerrada durante el silencio inicial del audio.");
        Assert.Greater(voicedMax, 15f, "La boca de Rodrigo debe abrirse con las sílabas del audio.");

        // Saltar la línea: el audio se corta y la siguiente línea de Rodrigo vuelve a sonar con su propia voz.
        runner.GetType().GetMethod("RequestNextLine", Inst).Invoke(runner, null);
        yield return WaitFor(() => !Flag(rv, "IsBusy") || (Flag(rv, "IsBusy") && rsrc.time < .3f), 1.5f);
        yield return WaitFor(() => Flag(rv, "IsBusy") && rsrc.isPlaying, 3f);
        Assert.IsTrue(Flag(rv, "IsBusy") && rsrc.isPlaying, "La segunda línea de Rodrigo no sonó.");

        runner.GetType().GetMethod("Stop").Invoke(runner, null);
        yield return WaitFor(() => !Flag(rv, "IsBusy"), 3f);
        Assert.IsFalse(Flag(rv, "IsBusy"), "La voz de Rodrigo sigue activa tras detener el diálogo.");
        Assert.IsFalse(rsrc.isPlaying, "El AudioSource de Rodrigo sigue sonando tras detener el diálogo.");
        yield return WaitFor(() => vowels() < 1f, 1.5f);
        Assert.Less(vowels(), 1f, "La boca de Rodrigo no volvió al reposo.");
    }
}
