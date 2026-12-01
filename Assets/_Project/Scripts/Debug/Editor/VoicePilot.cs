using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace CrisisVR.Editor
{
    /// <summary>
    /// Prueba piloto de voces IA: UNA línea por personaje (Miguel, Rodrigo, Lucía, Andrés, Mateo), elegidas entre las 50 del guion
    /// sin cambiar textos ni IDs de Yarn. Sirve para comprobar de punta a punta, con archivos OGG reales, la importación, la
    /// reproducción, el volumen, la asignación de cada voz a su personaje y la sincronización labial, antes de generar las 50.
    ///
    /// Menús (CrisisVR/Voces/Piloto):
    ///  - Exportar guion piloto (CSV): regenera guion_piloto.csv desde el Yarn.
    ///  - Verificar piloto: informe sin modificar nada (existencia, formato OGG real, importador, duración, volumen, envolvente, enlace).
    ///  - Importar y verificar piloto: refresca, reconstruye la VoiceLibrary, actualiza los CSV y verifica.
    /// </summary>
    public static class VoicePilot
    {
        public const string PilotCsvPath = VoiceLibraryBuilder.VoicesFolder + "/guion_piloto.csv";

        // Umbrales de aviso (no bloquean la importación; solo avisan en el informe).
        public const float MinPeakDb = -12f;        // pico por debajo: audio muy bajo
        public const float MaxPeakDb = -1f;         // pico por encima: riesgo de saturación
        public const float MinRmsDb = -30f;         // nivel RMS de la parte hablada, en dBFS
        public const float MaxRmsDb = -14f;
        public const float MaxRmsSpreadDb = 4f;     // diferencia máxima de nivel entre personajes
        public const float WordsPerSecond = 2.6f;   // ritmo de habla de referencia para estimar la duración
        public const float VoicedLevel = .15f;      // envolvente por encima de este valor = hay voz

        public struct PilotLine
        {
            public string character, id, file, node, text, direction;
        }

        // Una línea por personaje. IDs y textos son los del Yarn (la prueba EditMode lo comprueba); no se tocan.
        public static readonly PilotLine[] Lines =
        {
            new PilotLine
            {
                character = "Miguel", id = "line:0757608", file = "Miguel_0757608.ogg", node = "Acto1_Intro",
                text = "Buenos días, chicos. Hoy vamos a revisar los avances de sus proyectos finales.",
                direction = "Docente adulto, voz serena y algo grave. Saludo cordial al inicio de la clase; ritmo pausado, con autoridad amable."
            },
            new PilotLine
            {
                character = "Rodrigo", id = "line:0e15279", file = "Rodrigo_0e15279.ogg", node = "Acto1_Rodrigo_Llegada",
                text = "Hola. Soy Rodrigo, del mismo salón. Estamos en el mismo grupo para la práctica.",
                direction = "Estudiante joven, amable y un poco nervioso al presentarse. Ritmo natural, sonrisa en la voz; pausa corta entre las frases."
            },
            new PilotLine
            {
                character = "Lucía", id = "line:02a025c", file = "Lucia_02a025c.ogg", node = "Act3_Conflicto",
                text = "Buenas. Ya estamos todos. Nos quedan tres días para entregar el trabajo final.",
                direction = "Estudiante joven que lidera el grupo. Tono organizado y práctico, con algo de presión por el plazo; frases claras."
            },
            new PilotLine
            {
                character = "Andrés", id = "line:068a909", file = "Andres_068a909.ogg", node = "Act3_Conflicto",
                text = "No estoy de acuerdo. El análisis ya lo avancé casi todo yo. Me toca la presentación.",
                direction = "Estudiante joven molesto. Tono cortante y firme, con más intensidad en la primera frase; sin gritar."
            },
            new PilotLine
            {
                character = "Mateo", id = "line:0ce2040", file = "Mateo_0ce2040.ogg", node = "Act3_Conflicto",
                text = "Sobre mi parte... todavía no la tengo lista.",
                direction = "Estudiante joven inseguro y evasivo. Voz más suave y baja; duda en los puntos suspensivos con una pausa breve."
            },
        };

        public enum Status { Ok, Pending, Review, Error }

        public sealed class LineResult
        {
            public PilotLine line;
            public Status status;
            public string path;
            public bool measured;
            public float seconds, peakDb, rmsDb;
            public readonly List<string> notes = new List<string>();
        }

        public struct EnvelopeStats
        {
            public float voicedFraction, leadingSilence, trailingSilence, lengthSeconds;
        }

        sealed class LibEntry
        {
            public string character;
            public AudioClip clip;
            public float[] envelope;
        }

        // ---- Funciones puras (se prueban con señales sintéticas) -------------------------------------------------------------------

        /// <summary>Pico (dBFS) y nivel RMS (dBFS) de la parte hablada: ventanas de 50 ms con energía por encima de -50 dBFS.</summary>
        public static void Measure(float[] data, int channels, int frequency, out float peakDb, out float rmsDb)
        {
            channels = Mathf.Max(1, channels);
            int frames = data.Length / channels;
            float peak = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float a = Mathf.Abs(data[i]);
                if (a > peak) peak = a;
            }
            int window = Mathf.Max(1, frequency / 20);
            double energy = 0;
            int active = 0;
            for (int start = 0; start + window <= frames; start += window)
            {
                double acc = 0;
                for (int i = 0; i < window; i++)
                {
                    double v = 0;
                    int b = (start + i) * channels;
                    for (int c = 0; c < channels; c++) v += data[b + c];
                    v /= channels;
                    acc += v * v;
                }
                double meanSquare = acc / window;
                if (meanSquare > 1e-5) { energy += meanSquare; active++; }
            }
            peakDb = peak > 1e-6f ? 20f * Mathf.Log10(peak) : -120f;
            rmsDb = active > 0 ? (float)(10.0 * Math.Log10(energy / active)) : -120f;
        }

        /// <summary>Fracción con voz, silencio inicial/final y duración de una envolvente (la última muestra es de cierre).</summary>
        public static EnvelopeStats AnalyzeEnvelope(float[] env)
        {
            var s = new EnvelopeStats();
            if (env == null || env.Length < 2) return s;
            int n = env.Length - 1;
            int first = -1, last = -1, voiced = 0;
            for (int i = 0; i < n; i++)
            {
                if (env[i] <= VoicedLevel) continue;
                if (first < 0) first = i;
                last = i;
                voiced++;
            }
            s.lengthSeconds = n / VoiceLibrary.EnvelopeRate;
            s.voicedFraction = voiced / (float)n;
            s.leadingSilence = first < 0 ? s.lengthSeconds : first / VoiceLibrary.EnvelopeRate;
            s.trailingSilence = last < 0 ? s.lengthSeconds : (n - 1 - last) / VoiceLibrary.EnvelopeRate;
            return s;
        }

        /// <summary>Distingue OGG Vorbis (compatible con Unity) de OGG Opus u otros contenedores, mirando la cabecera.</summary>
        public static string DetectOgg(byte[] head)
        {
            if (head == null || head.Length < 4 || head[0] != 'O' || head[1] != 'g' || head[2] != 'g' || head[3] != 'S') return "no-ogg";
            string ascii = Encoding.ASCII.GetString(head, 0, Mathf.Min(head.Length, 128));
            if (ascii.IndexOf("\u0001vorbis", StringComparison.Ordinal) >= 0) return "vorbis";
            if (ascii.IndexOf("OpusHead", StringComparison.Ordinal) >= 0) return "opus";
            return "ogg-otro";
        }

        public static float EstimateSeconds(string text)
        {
            int words = (text ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
            return words / WordsPerSecond + .3f;
        }

        // ---- Verificación ------------------------------------------------------------------------------------------------------------

        static string FindAudio(PilotLine l)
        {
            string exact = VoiceLibraryBuilder.VoicesFolder + "/" + l.file;
            if (File.Exists(exact)) return exact;
            string key = l.id.Substring(5).ToLowerInvariant();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { VoiceLibraryBuilder.VoicesFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                if (!n.EndsWith(key, StringComparison.Ordinal)) continue;
                int before = n.Length - key.Length - 1;
                if (before >= 0 && Uri.IsHexDigit(n[before])) continue;
                return p;
            }
            return null;
        }

        static Dictionary<string, LibEntry> ReadLibrary()
        {
            var result = new Dictionary<string, LibEntry>(StringComparer.Ordinal);
            var lib = AssetDatabase.LoadAssetAtPath<VoiceLibrary>(VoiceLibraryBuilder.LibraryPath);
            if (lib == null) return result;
            var entries = new SerializedObject(lib).FindProperty("entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var e = entries.GetArrayElementAtIndex(i);
                var env = e.FindPropertyRelative("envelope");
                var values = new float[env.arraySize];
                for (int k = 0; k < values.Length; k++) values[k] = env.GetArrayElementAtIndex(k).floatValue;
                result[e.FindPropertyRelative("lineId").stringValue] = new LibEntry
                {
                    character = e.FindPropertyRelative("character").stringValue,
                    clip = e.FindPropertyRelative("clip").objectReferenceValue as AudioClip,
                    envelope = values
                };
            }
            return result;
        }

        // Decodifica el archivo original (sin tocar el importador) para medir pico y nivel. Devuelve false si no se pudo.
        static bool TryMeasureFile(string assetPath, out float peakDb, out float rmsDb, out float seconds)
        {
            peakDb = rmsDb = -120f;
            seconds = 0f;
            try
            {
                string uri = new Uri(Path.GetFullPath(assetPath)).AbsoluteUri;
                using (var request = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS))
                {
                    var op = request.SendWebRequest();
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    while (!op.isDone)
                    {
                        if (watch.ElapsedMilliseconds > 8000) return false;
                        System.Threading.Thread.Sleep(5);
                    }
                    if (request.result != UnityWebRequest.Result.Success) return false;
                    var clip = DownloadHandlerAudioClip.GetContent(request);
                    if (clip == null) return false;
                    try
                    {
                        var data = new float[clip.samples * clip.channels];
                        if (!clip.GetData(data, 0)) return false;
                        Measure(data, clip.channels, clip.frequency, out peakDb, out rmsDb);
                        seconds = clip.length;
                        return true;
                    }
                    finally { UnityEngine.Object.DestroyImmediate(clip); }
                }
            }
            catch (Exception) { return false; }
        }

        public static List<LineResult> Check()
        {
            var yarn = VoiceLibraryBuilder.ReadLines(null);
            var library = ReadLibrary();
            var results = new List<LineResult>();

            foreach (var l in Lines)
            {
                var r = new LineResult { line = l };
                results.Add(r);

                var fromYarn = yarn.Where(y => y.id == l.id).Select(y => (VoiceLibraryBuilder.Line?)y).FirstOrDefault();
                if (fromYarn == null) r.notes.Add("ERROR: el ID " + l.id + " ya no existe en el Yarn.");
                else if (!string.Equals(fromYarn.Value.character, l.character, StringComparison.OrdinalIgnoreCase) || fromYarn.Value.text != l.text)
                    r.notes.Add("ERROR: el texto o el personaje de " + l.id + " cambió en el Yarn; el audio ya no coincidiría.");

                r.path = FindAudio(l);
                if (r.path == null)
                {
                    r.status = r.notes.Count > 0 ? Status.Error : Status.Pending;
                    r.notes.Insert(0, "Falta " + VoiceLibraryBuilder.VoicesFolder + "/" + l.file);
                    continue;
                }

                if (Path.GetFileName(r.path) != l.file)
                    r.notes.Add("AVISO: el nombre es " + Path.GetFileName(r.path) + " y debería ser " + l.file + " (se empareja igual por el ID).");

                string kind;
                using (var fs = File.OpenRead(r.path))
                {
                    var head = new byte[128];
                    int read = fs.Read(head, 0, head.Length);
                    if (read < head.Length) Array.Resize(ref head, read);
                    kind = DetectOgg(head);
                }
                if (kind == "opus") r.notes.Add("ERROR: es OGG Opus; Unity solo importa OGG Vorbis. Reconvierte con libvorbis.");
                else if (kind != "vorbis") r.notes.Add("ERROR: no es un OGG Vorbis válido (" + kind + ").");

                if (AssetImporter.GetAtPath(r.path) is AudioImporter importer)
                {
                    var s = importer.defaultSampleSettings;
                    if (!importer.forceToMono || s.compressionFormat != AudioCompressionFormat.Vorbis ||
                        s.sampleRateSetting != AudioSampleRateSetting.OverrideSampleRate || s.sampleRateOverride != 24000)
                        r.notes.Add("AVISO: el importador no está en mono, Vorbis, 24 kHz (se fija solo la primera vez que se importa).");
                }

                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(r.path);
                if (clip == null) r.notes.Add("ERROR: Unity no pudo importar el archivo como AudioClip.");
                else
                {
                    r.seconds = clip.length;
                    float expected = EstimateSeconds(l.text);
                    if (clip.length < .3f || clip.length > 30f) r.notes.Add("AVISO: duración fuera de 0,3-30 s (" + Fmt(clip.length) + " s).");
                    else if (clip.length < expected * .5f || clip.length > expected * 2f)
                        r.notes.Add("AVISO: dura " + Fmt(clip.length) + " s y para este texto se esperan unos " + Fmt(expected) + " s (¿audio recortado o de otra línea?).");
                }

                if (kind == "vorbis" && TryMeasureFile(r.path, out var peak, out var rms, out var secs))
                {
                    r.measured = true;
                    r.peakDb = peak;
                    r.rmsDb = rms;
                    if (peak > MaxPeakDb) r.notes.Add("AVISO: pico de " + Fmt(peak) + " dBFS, riesgo de saturación (baja la ganancia a menos de " + MaxPeakDb + " dBFS).");
                    if (peak < MinPeakDb) r.notes.Add("AVISO: pico de " + Fmt(peak) + " dBFS, el audio es muy bajo.");
                    if (rms < MinRmsDb || rms > MaxRmsDb) r.notes.Add("AVISO: nivel RMS de " + Fmt(rms) + " dBFS fuera de " + MinRmsDb + " a " + MaxRmsDb + " dBFS.");
                }
                else if (kind == "vorbis") r.notes.Add("AVISO: no se pudo medir el volumen del archivo.");

                if (!library.TryGetValue(l.id, out var entry) || entry.clip == null || entry.envelope == null || entry.envelope.Length < 2)
                    r.notes.Add("AVISO: sin enlazar en la VoiceLibrary (ejecuta Importar y verificar piloto).");
                else
                {
                    if (!string.Equals(entry.character, l.character, StringComparison.OrdinalIgnoreCase))
                        r.notes.Add("ERROR: la VoiceLibrary asigna este ID a " + entry.character + " y debería ser " + l.character + ".");
                    if (clip != null && entry.clip != clip) r.notes.Add("AVISO: la VoiceLibrary apunta a otro clip (reconstruye).");
                    var stats = AnalyzeEnvelope(entry.envelope);
                    if (clip != null && Mathf.Abs(stats.lengthSeconds - clip.length) > .15f)
                        r.notes.Add("AVISO: la envolvente dura " + Fmt(stats.lengthSeconds) + " s y el clip " + Fmt(clip.length) + " s (reconstruye la VoiceLibrary).");
                    if (stats.voicedFraction < .2f) r.notes.Add("AVISO: la envolvente casi no tiene voz (" + Fmt(stats.voicedFraction * 100f) + " %): la boca apenas se movería.");
                    if (stats.voicedFraction > .95f) r.notes.Add("AVISO: la envolvente no tiene pausas: la boca estaría siempre abierta.");
                    if (stats.leadingSilence > .8f) r.notes.Add("AVISO: " + Fmt(stats.leadingSilence) + " s de silencio al inicio: la boca llegaría tarde (recorta el audio).");
                    if (stats.trailingSilence > 1.2f) r.notes.Add("AVISO: " + Fmt(stats.trailingSilence) + " s de silencio al final (recorta el audio).");
                }

                r.status = r.notes.Any(n => n.StartsWith("ERROR", StringComparison.Ordinal)) ? Status.Error
                         : r.notes.Count > 0 ? Status.Review : Status.Ok;
            }

            var measured = results.Where(x => x.measured).ToList();
            if (measured.Count >= 2 && measured.Max(x => x.rmsDb) - measured.Min(x => x.rmsDb) > MaxRmsSpreadDb)
            {
                var loud = measured.OrderByDescending(x => x.rmsDb).First();
                var soft = measured.OrderBy(x => x.rmsDb).First();
                loud.notes.Add("AVISO: " + loud.line.character + " suena " + Fmt(loud.rmsDb - soft.rmsDb) + " dB más fuerte que " + soft.line.character + " (normaliza el volumen entre personajes).");
                if (loud.status == Status.Ok) loud.status = Status.Review;
            }
            return results;
        }

        static string StatusText(Status s)
        {
            switch (s)
            {
                case Status.Ok: return "OK";
                case Status.Pending: return "PENDIENTE";
                case Status.Review: return "REVISAR";
                default: return "ERROR";
            }
        }

        static string Fmt(float v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }

        [MenuItem("CrisisVR/Voces/Piloto/Verificar piloto")]
        public static string Verify()
        {
            var results = Check();
            var library = ReadLibrary();
            var sb = new StringBuilder();
            sb.Append("[Piloto] " + results.Count(r => r.path != null) + "/" + results.Count + " líneas con archivo, " +
                      results.Count(r => r.status == Status.Ok) + "/" + results.Count + " sin avisos, " +
                      results.Count(r => library.TryGetValue(r.line.id, out var e) && e.clip != null) + "/" + results.Count + " enlazadas en la VoiceLibrary.");
            foreach (var r in results)
            {
                sb.Append("\n  " + r.line.character.PadRight(8) + r.line.id + "  " + r.line.file.PadRight(22) + " " + StatusText(r.status));
                if (r.path != null && r.seconds > 0f) sb.Append("  " + Fmt(r.seconds) + " s");
                if (r.measured) sb.Append("  pico " + Fmt(r.peakDb) + " dBFS  RMS " + Fmt(r.rmsDb) + " dBFS");
                foreach (var n in r.notes) sb.Append("\n      " + n);
            }
            int others = AssetDatabase.FindAssets("t:AudioClip", new[] { VoiceLibraryBuilder.VoicesFolder }).Length
                         - results.Count(r => r.path != null);
            if (others > 0) sb.Append("\n  Hay " + others + " audio(s) más en la carpeta de voces que no son del piloto (no se evalúan aquí; usa Verificar voces).");
            string report = sb.ToString();
            if (results.Any(r => r.status == Status.Error)) Debug.LogError(report);
            else if (results.Any(r => r.status == Status.Review)) Debug.LogWarning(report);
            else Debug.Log(report);
            return report;
        }

        [MenuItem("CrisisVR/Voces/Piloto/Exportar guion piloto (CSV)")]
        public static void ExportPilotScript()
        {
            var yarn = VoiceLibraryBuilder.ReadLines(null);
            var sb = new StringBuilder();
            sb.AppendLine("Orden,ID_linea,Personaje,Archivo,Estado,Nodo_Yarn,Texto,Direccion_de_voz");
            int order = 1;
            foreach (var l in Lines)
            {
                var fromYarn = yarn.Where(y => y.id == l.id).Select(y => (VoiceLibraryBuilder.Line?)y).FirstOrDefault();
                string text = fromYarn != null ? fromYarn.Value.text : l.text;
                if (fromYarn == null || fromYarn.Value.text != l.text)
                    Debug.LogError("[Piloto] La línea " + l.id + " no coincide con el Yarn; revisa VoicePilot.Lines.");
                string state = File.Exists(VoiceLibraryBuilder.VoicesFolder + "/" + l.file) ? "OK" : "PENDIENTE";
                sb.AppendLine(string.Join(",", order++.ToString(CultureInfo.InvariantCulture), Csv(l.id), Csv(l.character), Csv(l.file),
                                          Csv(state), Csv(l.node), Csv(text), Csv(l.direction)));
            }
            File.WriteAllText(PilotCsvPath, sb.ToString(), new UTF8Encoding(true));
            AssetDatabase.ImportAsset(PilotCsvPath);
            Debug.Log("[Piloto] Guion piloto exportado: " + PilotCsvPath + " (" + Lines.Length + " líneas).");
        }

        [MenuItem("CrisisVR/Voces/Piloto/Importar y verificar piloto")]
        public static void ImportAndVerify()
        {
            AssetDatabase.Refresh();
            VoiceLibraryBuilder.Rebuild();
            VoiceLibraryBuilder.ExportScript();
            ExportPilotScript();
            Verify();
        }

        static string Csv(string s) { return "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\""; }
    }
}
