using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;

// Prueba piloto de voces IA (una línea por personaje). Estas pruebas NO necesitan audios: comprueban que las cinco líneas piloto existen en el
// Yarn con su texto e ID, que los nombres de archivo siguen la convención, que el guion piloto está al día y que las funciones de medición
// (volumen, envolvente, formato OGG) dan resultados correctos con señales sintéticas. Las pruebas con OGG reales se omiten (Ignore) mientras
// falten los cinco archivos. No crean ni modifican audios. VoicePilot y VoiceLibraryBuilder se usan por reflexión (el asmdef de pruebas
// no referencia Assembly-CSharp-Editor).
public class VocesPilotoEditModeTests
{
    const string Voces = "Assets/_Project/Audio/Voces";

    static Type EditorType(string fullName) => AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "Assembly-CSharp-Editor")
        .Select(a => a.GetType(fullName, false)).First(t => t != null);

    static Type Pilot => EditorType("CrisisVR.Editor.VoicePilot");
    static Type Builder => EditorType("CrisisVR.Editor.VoiceLibraryBuilder");

    struct Pl { public string character, id, file, node, text; }

    static List<Pl> Piloto()
    {
        var lt = Pilot.GetNestedType("PilotLine");
        var list = new List<Pl>();
        foreach (var l in (Array)Pilot.GetField("Lines").GetValue(null))
            list.Add(new Pl
            {
                character = (string)lt.GetField("character").GetValue(l), id = (string)lt.GetField("id").GetValue(l),
                file = (string)lt.GetField("file").GetValue(l), node = (string)lt.GetField("node").GetValue(l),
                text = (string)lt.GetField("text").GetValue(l)
            });
        return list;
    }

    static Dictionary<string, (string character, string text)> YarnPorId()
    {
        var lineType = Builder.GetNestedType("Line");
        var result = new Dictionary<string, (string, string)>();
        foreach (var l in (IEnumerable)Builder.GetMethod("ReadLines").Invoke(null, new object[] { null }))
            result[(string)lineType.GetField("id").GetValue(l)] = ((string)lineType.GetField("character").GetValue(l), (string)lineType.GetField("text").GetValue(l));
        return result;
    }

    static string FileSafe(string character) => (string)Builder.GetMethod("FileSafe", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { character });

    static List<string> Campos(string row)
    {
        var fields = new List<string>();
        foreach (Match m in Regex.Matches(row, "\"((?:[^\"]|\"\")*)\"")) fields.Add(m.Groups[1].Value.Replace("\"\"", "\""));
        return fields;
    }

    [Test]
    public void ElPilotoTieneUnaLineaPorPersonaje()
    {
        var piloto = Piloto();
        Assert.AreEqual(5, piloto.Count);
        CollectionAssert.AreEquivalent(new[] { "Miguel", "Rodrigo", "Lucía", "Andrés", "Mateo" }, piloto.Select(p => p.character).ToList());
        Assert.AreEqual(5, piloto.Select(p => p.id).Distinct().Count(), "IDs repetidos en el piloto.");
        Assert.AreEqual(5, piloto.Select(p => p.file).Distinct().Count(), "Nombres de archivo repetidos en el piloto.");
    }

    [Test]
    public void LasLineasPilotoExistenEnElYarn_ConElMismoPersonajeYTexto()
    {
        var yarn = YarnPorId();
        foreach (var p in Piloto())
        {
            Assert.IsTrue(yarn.ContainsKey(p.id), p.id + ": no existe en el Yarn (no se deben cambiar los IDs).");
            Assert.AreEqual(p.character, yarn[p.id].character, p.id + ": el personaje no coincide con el Yarn.");
            Assert.AreEqual(p.text, yarn[p.id].text, p.id + ": el texto no coincide con el Yarn (no se deben cambiar los diálogos).");
        }
    }

    [Test]
    public void LasLineasPilotoEstanEnLosNodosIndicados()
    {
        foreach (var p in Piloto())
        {
            var archivo = p.node.StartsWith("Acto1_") ? "Acto1.yarn" : "Act3.yarn";
            var yarn = File.ReadAllText("Assets/_Project/Yarn/" + archivo);
            int at = yarn.IndexOf("title: " + p.node, StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, p.node + ": nodo no encontrado en " + archivo);
            int end = yarn.IndexOf("===", at, StringComparison.Ordinal);
            StringAssert.Contains(p.id, yarn.Substring(at, end - at), p.id + " no está en el nodo " + p.node + ".");
        }
    }

    [Test]
    public void LosNombresDeArchivoPilotoSiguenLaConvencionYSeEmparejanConSuLinea()
    {
        var lineType = Builder.GetNestedType("Line");
        var todas = Builder.GetMethod("ReadLines").Invoke(null, new object[] { null });
        var match = Builder.GetMethod("Match", BindingFlags.NonPublic | BindingFlags.Static);
        foreach (var p in Piloto())
        {
            Assert.AreEqual(FileSafe(p.character) + "_" + p.id.Substring(5) + ".ogg", p.file, p.id + ": nombre de archivo fuera de convención.");
            Assert.IsTrue(Regex.IsMatch(p.file, @"^(Miguel|Rodrigo|Lucia|Andres|Mateo)_[0-9a-f]{7}\.ogg$"), "Nombre inesperado: " + p.file);
            var found = match.Invoke(null, new[] { todas, Path.GetFileNameWithoutExtension(p.file) });
            Assert.IsNotNull(found, p.file + ": no se empareja con ninguna línea.");
            Assert.AreEqual(p.id, (string)lineType.GetField("id").GetValue(found), p.file + ": se empareja con otra línea.");
        }
    }

    [Test]
    public void ElPilotoCoincideConElGuionCompleto()
    {
        var rows = File.ReadAllLines(Voces + "/guion_voces.csv").Skip(1).Where(r => r.Trim().Length > 0).Select(Campos).ToDictionary(r => r[0]);
        foreach (var p in Piloto())
        {
            Assert.IsTrue(rows.ContainsKey(p.id), p.id + ": no está en guion_voces.csv.");
            Assert.AreEqual(p.file, rows[p.id][2], p.id + ": nombre de archivo distinto al de guion_voces.csv.");
            Assert.AreEqual(p.text, rows[p.id][4], p.id + ": texto distinto al de guion_voces.csv.");
        }
    }

    [Test]
    public void ElGuionPilotoCsvEstaAlDia()
    {
        var path = Voces + "/guion_piloto.csv";
        Assert.IsTrue(File.Exists(path), "Falta guion_piloto.csv (ejecuta CrisisVR/Voces/Piloto/Exportar guion piloto).");
        var rows = File.ReadAllLines(path).Skip(1).Where(r => r.Trim().Length > 0).Select(Campos).ToList();
        var piloto = Piloto();
        Assert.AreEqual(5, rows.Count);
        for (int i = 0; i < piloto.Count; i++)
        {
            Assert.AreEqual(piloto[i].id, rows[i][0], "El orden o los IDs de guion_piloto.csv no coinciden (re-exporta).");
            Assert.AreEqual(piloto[i].character, rows[i][1]);
            Assert.AreEqual(piloto[i].file, rows[i][2]);
            Assert.AreEqual(piloto[i].text, rows[i][5]);
        }
    }

    [Test]
    public void VerificarPiloto_InformaDeLasCincoLineasSinFallar()
    {
        var informe = (string)Pilot.GetMethod("Verify").Invoke(null, null);
        StringAssert.Contains("/5 líneas con archivo", informe);
        foreach (var who in new[] { "Miguel", "Rodrigo", "Lucía", "Andrés", "Mateo" }) StringAssert.Contains(who, informe);
    }

    // ---- Funciones de medición con señales sintéticas ----------------------------------------------------------------------------

    static float[] Seno(float amplitud, float segundos, int hz = 24000, float frecuencia = 160f)
    {
        var d = new float[(int)(hz * segundos)];
        for (int i = 0; i < d.Length; i++) d[i] = amplitud * (float)Math.Sin(2 * Math.PI * frecuencia * i / hz);
        return d;
    }

    static object[] Medir(float[] datos, int canales, int hz)
    {
        var args = new object[] { datos, canales, hz, 0f, 0f };
        Pilot.GetMethod("Measure").Invoke(null, args);
        return args;
    }

    [Test]
    public void Medicion_SenoDeAmplitudMedia_DaPico6yRms9dB()
    {
        var r = Medir(Seno(.5f, 1f), 1, 24000);
        Assert.AreEqual(-6.02f, (float)r[3], .1f, "Pico (dBFS).");
        Assert.AreEqual(-9.03f, (float)r[4], .1f, "Nivel RMS (dBFS).");
    }

    [Test]
    public void Medicion_ElSilencioNoBajaElNivelDeLaParteHablada()
    {
        var voz = Seno(.5f, 1f);
        var con = new float[24000 * 3];
        Array.Copy(voz, 0, con, 24000, voz.Length); // 1 s de silencio, 1 s de voz, 1 s de silencio
        var r = Medir(con, 1, 24000);
        Assert.AreEqual(-6.02f, (float)r[3], .1f);
        Assert.AreEqual(-9.03f, (float)r[4], .15f, "El RMS debe medirse solo sobre la parte hablada.");
    }

    [Test]
    public void Medicion_EstereoYAudioVacio()
    {
        var mono = Seno(.25f, 1f);
        var estereo = new float[mono.Length * 2];
        for (int i = 0; i < mono.Length; i++) { estereo[i * 2] = mono[i]; estereo[i * 2 + 1] = mono[i]; }
        var a = Medir(mono, 1, 24000);
        var b = Medir(estereo, 2, 24000);
        Assert.AreEqual((float)a[3], (float)b[3], .05f);
        Assert.AreEqual((float)a[4], (float)b[4], .05f);
        var vacio = Medir(new float[24000], 1, 24000);
        Assert.Less((float)vacio[3], -100f);
        Assert.Less((float)vacio[4], -100f);
    }

    [Test]
    public void Envolvente_DetectaSilencioInicialYSilabas()
    {
        const int hz = 24000;
        var datos = new float[hz * 4];
        for (int i = 0; i < datos.Length; i++)
        {
            float t = i / (float)hz;
            float env = t < .3f ? 0f : (float)Math.Pow(Math.Max(0f, Math.Sin(2 * Math.PI * 4 * (t - .3f))), 1.5);
            datos[i] = (float)Math.Sin(2 * Math.PI * 160 * t) * env * .6f;
        }
        var envolvente = (float[])Builder.GetMethod("Compute", new[] { typeof(float[]), typeof(int), typeof(int) }).Invoke(null, new object[] { datos, 1, hz });
        Assert.IsNotNull(envolvente);
        var stats = Pilot.GetMethod("AnalyzeEnvelope").Invoke(null, new object[] { envolvente });
        var st = stats.GetType();
        float lead = (float)st.GetField("leadingSilence").GetValue(stats);
        float voiced = (float)st.GetField("voicedFraction").GetValue(stats);
        float len = (float)st.GetField("lengthSeconds").GetValue(stats);
        Assert.AreEqual(4f, len, .05f, "Duración de la envolvente.");
        Assert.That(lead, Is.InRange(.25f, .6f), "Silencio inicial detectado.");
        Assert.That(voiced, Is.InRange(.25f, .8f), "Fracción con voz.");
    }

    [Test]
    public void Envolvente_VaciaOSinVoz_NoFalla()
    {
        var analyze = Pilot.GetMethod("AnalyzeEnvelope");
        var nula = analyze.Invoke(null, new object[] { null });
        Assert.AreEqual(0f, (float)nula.GetType().GetField("lengthSeconds").GetValue(nula));
        var muda = analyze.Invoke(null, new object[] { new float[101] });
        Assert.AreEqual(0f, (float)muda.GetType().GetField("voicedFraction").GetValue(muda));
        Assert.AreEqual(2f, (float)muda.GetType().GetField("leadingSilence").GetValue(muda), .01f);
    }

    [Test]
    public void FormatoOgg_DistingueVorbisDeOpusYOtros()
    {
        var detect = Pilot.GetMethod("DetectOgg");
        byte[] Cabecera(string payload)
        {
            var head = new byte[128];
            var tag = System.Text.Encoding.ASCII.GetBytes("OggS");
            Array.Copy(tag, head, 4);
            var p = System.Text.Encoding.ASCII.GetBytes(payload);
            Array.Copy(p, 0, head, 28, p.Length);
            return head;
        }
        Assert.AreEqual("vorbis", detect.Invoke(null, new object[] { Cabecera("\u0001vorbis") }));
        Assert.AreEqual("opus", detect.Invoke(null, new object[] { Cabecera("OpusHead") }));
        Assert.AreEqual("ogg-otro", detect.Invoke(null, new object[] { Cabecera("xxxx") }));
        Assert.AreEqual("no-ogg", detect.Invoke(null, new object[] { System.Text.Encoding.ASCII.GetBytes("RIFF....WAVEfmt ") }));
        Assert.AreEqual("no-ogg", detect.Invoke(null, new object[] { new byte[2] }));
    }

    [Test]
    public void DuracionEstimada_EsRazonablePorTexto()
    {
        var estimate = Pilot.GetMethod("EstimateSeconds");
        foreach (var p in Piloto())
            Assert.That((float)estimate.Invoke(null, new object[] { p.text }), Is.InRange(1.5f, 8f), p.id);
    }

    // ---- Con los OGG reales (se omiten mientras falten) ----------------------------------------------------------------------------

    [Test]
    public void ConLosCincoOggReales_TodasLasLineasPasanLaVerificacion()
    {
        var faltan = Piloto().Where(p => !File.Exists(Voces + "/" + p.file)).Select(p => p.file).ToList();
        if (faltan.Count > 0) Assert.Ignore("Faltan los OGG del piloto: " + string.Join(", ", faltan) + ".");

        var results = (IList)Pilot.GetMethod("Check").Invoke(null, null);
        Assert.AreEqual(5, results.Count);
        foreach (var r in results)
        {
            var status = r.GetType().GetField("status").GetValue(r).ToString();
            var notes = string.Join(" | ", ((List<string>)r.GetType().GetField("notes").GetValue(r)));
            Assert.AreNotEqual("Error", status, "Error en el piloto: " + notes);
            Assert.AreNotEqual("Pending", status, "Falta un archivo: " + notes);
        }
    }
}
