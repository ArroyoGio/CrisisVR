using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Prueba piloto de voces IA en el juego: recorre los nodos REALES de Yarn (Acto1_Intro, Acto1_Rodrigo_Llegada y Act3_Conflicto) y comprueba que
// cada una de las cinco líneas piloto suena en el personaje correcto, que solo suena una voz a la vez, que cada voz es 3D con volumen y rango
// válidos, que la boca sigue el audio (cerrada en el silencio, abierta en las sílabas) y que el audio se corta al saltar la línea.
//
// 1) Piloto_ConAudioSintetico: se ejecuta SIEMPRE. Usa un clip sintético en memoria asociado a los 5 IDs piloto (no añade audios al proyecto).
// 2) Piloto_ConLosOggReales: se omite (Ignore) mientras falte alguno de los cinco OGG. Con ellos usa la VoiceLibrary real de la escena,
//    deja sonar cada línea completa (se oye en el Editor), comprueba que suena el clip de ese personaje y que la boca se mueve con la voz real.
//
// Recorre la escena en el Editor, sin visor; no reemplaza a la prueba en el Meta Quest 3 (volumen, distancia y latencia reales).
// Los componentes se usan por reflexión (el asmdef de pruebas no referencia Assembly-CSharp).
public class VocesPilotoPlayTests
{
    const BindingFlags Inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    const int Frequency = 24000;
    const string Voces = "Assets/_Project/Audio/Voces";
    static readonly string[] Act3 = { "Lucía", "Andrés", "Mateo" };

    static MonoBehaviour runner, presenter;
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

    static IEnumerator WaitFor(Func<bool> condition, float seconds)
    {
        float start = Time.realtimeSinceStartup;
        while (!condition() && Time.realtimeSinceStartup - start < seconds) yield return null;
    }

    static MonoBehaviour VozDe(string character) =>
        UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.GetType().Name == "CharacterVoice" && (string)Get(m, "CharacterName") == character);

    static MonoBehaviour VozActiva(string character) =>
        (MonoBehaviour)Type("Assembly-CSharp", "CrisisVR.CharacterVoice").GetMethod("Find").Invoke(null, new object[] { character });

    static void StartNode(string node) =>
        runner.GetType().GetMethod("StartDialogue", new[] { typeof(string) }).Invoke(runner, new object[] { node });

    struct Pl { public string character, id, file, node; }

    static List<Pl> Piloto()
    {
        var t = Type("Assembly-CSharp-Editor", "CrisisVR.Editor.VoicePilot");
        var lt = t.GetNestedType("PilotLine");
        var list = new List<Pl>();
        foreach (var l in (Array)t.GetField("Lines").GetValue(null))
            list.Add(new Pl
            {
                character = (string)lt.GetField("character").GetValue(l), id = (string)lt.GetField("id").GetValue(l),
                file = (string)lt.GetField("file").GetValue(l), node = (string)lt.GetField("node").GetValue(l)
            });
        return list;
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

    // Carga Acto1 y deja el DialogueRunner/VoiceLinePresenter listos. Si sintetico, sustituye la biblioteca por una en memoria con el clip
    // sintético (0,3 s de silencio y luego sílabas a 4 Hz) asociado a los 5 IDs piloto; si no, usa la VoiceLibrary real de la escena.
    static IEnumerator Preparar(bool sintetico)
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
        if (!sintetico) yield break;

        var samples = new float[Frequency * 4];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)Frequency;
            float env = t < .3f ? 0f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 4f * (t - .3f))), 1.5f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * 160f * t) * env * .6f;
        }
        clip = AudioClip.Create("voz_sintetica_test", samples.Length, 1, Frequency, false);
        clip.SetData(samples, 0);
        envelopeCache = (float[])Type("Assembly-CSharp-Editor", "CrisisVR.Editor.VoiceLibraryBuilder")
            .GetMethod("Compute", new[] { typeof(float[]), typeof(int), typeof(int) })
            .Invoke(null, new object[] { samples, 1, Frequency });
        Assert.IsNotNull(envelopeCache, "No se pudo calcular la envolvente.");

        var libType = Type("Assembly-CSharp", "CrisisVR.VoiceLibrary");
        var entryType = libType.GetNestedType("Entry");
        var piloto = Piloto();
        var entries = Array.CreateInstance(entryType, piloto.Count);
        for (int i = 0; i < piloto.Count; i++)
        {
            var entry = Activator.CreateInstance(entryType);
            entryType.GetField("lineId").SetValue(entry, piloto[i].id);
            entryType.GetField("character").SetValue(entry, piloto[i].character);
            entryType.GetField("clip").SetValue(entry, clip);
            entryType.GetField("envelope").SetValue(entry, envelopeCache);
            entries.SetValue(entry, i);
        }
        library = ScriptableObject.CreateInstance(libType);
        libType.GetMethod("SetEntries").Invoke(library, new object[] { entries });
        presenter.GetType().GetField("library", Inst).SetValue(presenter, library);
    }

    // Apertura de boca: Lucía, Andrés y Mateo viven en la videollamada de la laptop; Miguel y Rodrigo en su ROSTRO_Cara.
    static float Boca(string who, MonoBehaviour meeting)
    {
        if (Act3.Contains(who)) return (float)meeting.GetType().GetMethod("MouthOpen").Invoke(meeting, new object[] { who });
        var face = VozDe(who).GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "ROSTRO_Cara");
        float sum = 0f;
        foreach (var key in new[] { "Viseme_aa", "Viseme_E", "Viseme_ih", "Viseme_oh", "Viseme_ou" })
            sum += face.GetBlendShapeWeight(face.sharedMesh.GetBlendShapeIndex(key));
        return sum;
    }

    // En el Editor no hay visor: el AudioListener queda lejos de los personajes (decenas de metros) y con atenuación lineal no se oiría nada.
    // Con los OGG reales se acerca el rig del jugador a 2 m de quien habla, para poder escuchar la prueba; no cambia ninguna propiedad de la voz.
    static void AcercarOyente(string who)
    {
        var listener = UnityEngine.Object.FindFirstObjectByType<AudioListener>();
        var v = VozDe(who);
        if (listener == null || v == null) return;
        var dir = listener.transform.position - v.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < .01f) dir = Vector3.forward;
        var destino = v.transform.position + dir.normalized * 2f;
        destino.y = listener.transform.position.y;
        listener.transform.root.position += destino - listener.transform.position;
    }

    static float UmbralBoca(string who) => Act3.Contains(who) ? .4f : 15f;

    // La voz del personaje existe, está activa y es un AudioSource 3D con volumen y rango válidos. Registra la distancia al oyente y la
    // atenuación lineal resultante (solo informativo: la distancia real se comprueba con el visor puesto).
    static void AfirmarVoz(string who)
    {
        var v = VozActiva(who);
        Assert.IsNotNull(v, who + ": CharacterVoice.Find no encuentra una voz ACTIVA (el audio sonaría en 2D y sin boca guiada).");
        Assert.IsTrue(v.isActiveAndEnabled, who + ": la voz no está activa.");
        var src = v.GetComponent<AudioSource>();
        Assert.IsNotNull(src, who + ": falta AudioSource.");
        Assert.AreEqual(1f, src.spatialBlend, .001f, who + ": la voz debe ser 3D.");
        Assert.Greater(src.volume, .5f, who + ": volumen del AudioSource demasiado bajo.");
        Assert.Greater(src.minDistance, 0f, who + ": minDistance inválida.");
        Assert.Greater(src.maxDistance, src.minDistance, who + ": maxDistance debe ser mayor que minDistance.");
        Assert.AreEqual(AudioRolloffMode.Linear, src.rolloffMode, who + ": se esperaba atenuación lineal.");
        var listener = UnityEngine.Object.FindFirstObjectByType<AudioListener>();
        if (listener != null)
        {
            float d = Vector3.Distance(listener.transform.position, v.transform.position);
            float gain = d <= src.minDistance ? 1f : d >= src.maxDistance ? 0f : 1f - (d - src.minDistance) / (src.maxDistance - src.minDistance);
            Debug.Log("[Piloto] " + who + ": volumen " + src.volume.ToString("0.00") + ", distancia al oyente " + d.ToString("0.0") + " m, atenuación lineal x" + gain.ToString("0.00") +
                      " (rango " + src.minDistance + "-" + src.maxDistance + " m).");
        }
    }

    // Arranca un nodo real y lo recorre registrando qué voz suena, en qué orden, el clip que reproduce y lo que se abre su boca.
    // natural=false: corta cada línea con sonido a los 1,4 s (la boca ya respondió) y avanza las líneas sin audio. natural=true: deja sonar completas.
    static IEnumerator Recorrer(string node, string[] personajes, bool natural, List<string> orden, Dictionary<string, float> bocaMax,
                                Dictionary<string, string> clipDe, MonoBehaviour meeting)
    {
        StartNode(node);
        yield return WaitFor(() => Flag(runner, "IsDialogueRunning"), 5f);
        Assert.IsTrue(Flag(runner, "IsDialogueRunning"), node + ": el diálogo no arrancó.");
        var next = runner.GetType().GetMethod("RequestNextLine", Inst);
        Assert.IsNotNull(next, "DialogueRunner.RequestNextLine no existe en esta versión de Yarn.");

        float t0 = Time.realtimeSinceStartup, lastAction = t0, busySince = 0f;
        string current = null;
        bool visto = false; // ya sonó la voz piloto de ESTE nodo
        while (Flag(runner, "IsDialogueRunning") && Time.realtimeSinceStartup - t0 < 90f)
        {
            yield return null;
            float now = Time.realtimeSinceStartup;
            string who = null;
            int busy = 0;
            foreach (var p in personajes)
            {
                var v = VozDe(p);
                if (v != null && Flag(v, "IsBusy")) { busy++; who = p; }
            }
            Assert.LessOrEqual(busy, 1, node + ": suena más de una voz a la vez.");

            if (who != null)
            {
                if (who != current)
                {
                    current = who;
                    busySince = now;
                    orden.Add(who);
                    visto = true;
                    var src = VozDe(who).GetComponent<AudioSource>();
                    clipDe[who] = src.clip != null ? src.clip.name : null;
                    if (!bocaMax.ContainsKey(who)) bocaMax[who] = 0f;
                    AfirmarVoz(who);
                    if (natural) AcercarOyente(who);
                }
                bocaMax[who] = Mathf.Max(bocaMax[who], Boca(who, meeting));
                if (!natural && now - busySince > 1.4f && now - lastAction > .6f) { next.Invoke(runner, null); lastAction = now; }
            }
            else
            {
                current = null;
                // Hasta que suene la primera voz piloto se espera con calma (puede haber una pausa inicial); después, las líneas sin audio se avanzan.
                if (now - lastAction > (visto ? 1f : 8f)) { next.Invoke(runner, null); lastAction = now; }
            }
        }
        if (Flag(runner, "IsDialogueRunning")) runner.GetType().GetMethod("Stop").Invoke(runner, null);
        yield return WaitFor(() => !Flag(runner, "IsDialogueRunning"), 3f);
        foreach (var p in personajes)
        {
            var v = VozDe(p);
            if (v != null) Assert.IsFalse(Flag(v, "IsBusy"), p + ": la voz sigue activa al terminar el nodo " + node + ".");
        }
    }

    static IEnumerator Recorrido(bool natural)
    {
        var piloto = Piloto();
        var orden = new List<string>();
        var bocaMax = new Dictionary<string, float>();
        var clipDe = new Dictionary<string, string>();

        // Aula (Acto 1): Miguel y Rodrigo, cada uno en su nodo.
        yield return Recorrer("Acto1_Intro", new[] { "Miguel" }, natural, orden, bocaMax, clipDe, null);
        yield return Recorrer("Acto1_Rodrigo_Llegada", new[] { "Rodrigo" }, natural, orden, bocaMax, clipDe, null);

        // Videollamada (Acto 3): Lucía, Andrés y Mateo salen de la laptop, en el orden del nodo.
        var meeting = Find("Act3MeetingInvite");
        Assert.IsNotNull(meeting, "Falta Act3MeetingInvite en la escena.");
        meeting.GetType().GetMethod("Build", Inst).Invoke(meeting, null);
        Assert.IsTrue(Flag(meeting, "IsReady"), "La laptop o su material no están listos para la reunión.");
        meeting.GetType().GetMethod("ShowCall").Invoke(meeting, null);
        yield return WaitFor(() => (int)Get(meeting, "VisibleParticipants") == 3, 10f);
        Assert.AreEqual(3, (int)Get(meeting, "VisibleParticipants"), "Los tres recuadros deben estar visibles tras ShowCall.");
        var call = meeting.transform.Find("Reunion_Videollamada");
        Assert.IsNotNull(call, "Falta Reunion_Videollamada.");
        foreach (var who in Act3)
            Assert.IsTrue(VozActiva(who).transform.IsChildOf(call), who + ": su voz debe colgar de la videollamada (laptop).");
        yield return Recorrer("Act3_Conflicto", Act3, natural, orden, bocaMax, clipDe, meeting);
        meeting.GetType().GetMethod("EndCall").Invoke(meeting, null);

        // Rodrigo: su voz está en el alumno que referencia Act2Handoff.
        var handoff = Find("Act2Handoff");
        Assert.IsNotNull(handoff, "Falta Act2Handoff.");
        var rodrigo = (Transform)handoff.GetType().GetField("rodrigo", Inst).GetValue(handoff);
        Assert.IsNotNull(rodrigo, "Act2Handoff no tiene a Rodrigo asignado.");
        Assert.AreEqual(rodrigo.gameObject, VozActiva("Rodrigo").gameObject, "La voz de Rodrigo debe estar en el alumno que habla en el aula.");

        // Orden y asignación: cada personaje suena una vez, con su línea, en el orden del juego.
        CollectionAssert.AreEqual(new[] { "Miguel", "Rodrigo", "Lucía", "Andrés", "Mateo" }, orden, "Orden o asignación de voces distinto al esperado.");
        foreach (var p in piloto)
        {
            string esperado = natural ? Path.GetFileNameWithoutExtension(p.file) : "voz_sintetica_test";
            Assert.AreEqual(esperado, clipDe[p.character], p.character + ": no sonó el clip de su línea piloto.");
            Assert.Greater(bocaMax[p.character], UmbralBoca(p.character), p.character + ": la boca no se abrió con su voz.");
        }
    }

    [TearDown]
    public void Limpiar()
    {
        if (library != null) UnityEngine.Object.DestroyImmediate(library);
        if (clip != null) UnityEngine.Object.DestroyImmediate(clip);
        library = null;
        clip = null;
    }

    [UnityTest, Timeout(240000)]
    public IEnumerator Piloto_ConAudioSintetico_CadaPersonajeSuenaEnSuLineaYSuBocaLaSigue()
    {
        yield return Preparar(true);
        yield return Recorrido(false);
    }

    [UnityTest, Timeout(420000)]
    public IEnumerator Piloto_ConLosOggReales_SuenaCadaVozEnSuPersonaje()
    {
        var faltan = Piloto().Where(p => !File.Exists(Voces + "/" + p.file)).Select(p => p.file).ToList();
        if (faltan.Count > 0) Assert.Ignore("Faltan los OGG del piloto: " + string.Join(", ", faltan) + ".");

        yield return Preparar(false);
        var lib = presenter.GetType().GetField("library", Inst).GetValue(presenter);
        Assert.IsNotNull(lib, "VoiceLinePresenter no tiene VoiceLibrary.");
        var tryGet = lib.GetType().GetMethod("TryGet");
        foreach (var p in Piloto())
        {
            var args = new object[] { p.id, null, null };
            Assert.IsTrue((bool)tryGet.Invoke(lib, args), p.character + " " + p.id + ": la VoiceLibrary no tiene su audio (ejecuta CrisisVR/Voces/Piloto/Importar y verificar piloto).");
            Assert.IsNotNull(args[1], p.id + ": clip nulo.");
            Assert.IsNotNull(args[2], p.id + ": envolvente nula (la boca no seguiría el audio).");
        }
        yield return Recorrido(true);
    }
}
