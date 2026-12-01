using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Yarn.Unity;

namespace CrisisVR.Editor
{
    /// <summary>
    /// Flujo de voces:
    ///  1) CrisisVR/Voces/Exportar guion (CSV): lista ID, personaje, nombre de archivo esperado y texto de cada línea.
    ///  2) Se generan los audios fuera de Unity y se guardan como OGG en Assets/_Project/Audio/Voces con ese nombre.
    ///  3) CrisisVR/Voces/Reconstruir VoiceLibrary: asocia cada clip a su ID y calcula la envolvente de amplitud.
    /// El nombre de archivo debe TERMINAR en el ID de la línea (sin "line:"): Miguel_0a18b5e.ogg, 0a18b5e.ogg...
    /// </summary>
    public static class VoiceLibraryBuilder
    {
        public const string VoicesFolder = "Assets/_Project/Audio/Voces";
        public const string LibraryPath = VoicesFolder + "/VoiceLibrary.asset";
        public const string CsvPath = VoicesFolder + "/guion_voces.csv";
        const string ProjectPath = "Assets/_Project/Yarn/CrisisVR.yarnproject";

        // Personajes con voz IA en los tres actos (Miguel y Rodrigo en el aula; Lucía, Andrés y Mateo en la videollamada del Acto 3).
        // «Tú», Indicaciones, Sistema, Laptop, Tablet, avisos y el tutorial no tienen voz. Para añadir personajes basta incluirlos aquí.
        public static readonly string[] PrototypeCharacters = { "Miguel", "Rodrigo", "Lucía", "Andrés", "Mateo" };

        // Archivos .yarn fuera de la versión actual (Act1.unity salió del build en T-15): se conservan con sus etiquetas #line:,
        // pero sus líneas no entran al guion de voces ni a la generación de audios.
        public static readonly string[] LegacyYarnFiles = { "Assets/_Project/Scripts/Build/Acts/Act1.yarn" };

        public struct Line { public string id, key, character, text; }

        static HashSet<string> LegacyLineIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var path in LegacyYarnFiles)
            {
                if (!File.Exists(path)) continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(path), @"#line:([0-9a-fA-F]+)"))
                    ids.Add("line:" + m.Groups[1].Value);
            }
            return ids;
        }

        public static List<Line> ReadLines(string[] onlyCharacters)
        {
            var project = AssetDatabase.LoadAssetAtPath<YarnProject>(ProjectPath);
            if (project == null || project.baseLocalization == null)
                throw new InvalidOperationException("CrisisVR.yarnproject no se importó o tiene errores de Yarn.");
            var result = new List<Line>();
            foreach (var id in project.baseLocalization.GetLineIDs())
            {
                var raw = project.baseLocalization.GetLocalizedString(id);
                var m = Regex.Match(raw ?? "", @"^\s*([^:\r\n]+):\s*(.*)$", RegexOptions.Singleline);
                if (!m.Success) continue;
                var character = m.Groups[1].Value.Trim();
                if (onlyCharacters != null && !onlyCharacters.Contains(character, StringComparer.OrdinalIgnoreCase)) continue;
                result.Add(new Line
                {
                    id = id,
                    key = id.StartsWith("line:", StringComparison.Ordinal) ? id.Substring(5) : id,
                    character = character,
                    text = m.Groups[2].Value.Trim()
                });
            }
            // Llamadas de Miguel a las carpetas de la pizarra (frases de C#, no de Yarn): ID «llamada:fRcC», archivo Miguel_llamada_fRcC.ogg.
            if (onlyCharacters == null || onlyCharacters.Contains(CrisisVR.StudentCallLines.Speaker, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var (row, column) in CrisisVR.StudentCallLines.Known)
                    result.Add(new Line
                    {
                        id = CrisisVR.StudentCallLines.Id(row, column),
                        key = CrisisVR.StudentCallLines.Key(row, column),
                        character = CrisisVR.StudentCallLines.Speaker,
                        text = CrisisVR.StudentCallLines.Text(row, column)
                    });
            }
            return result;return result;
        }

        public static VoiceLibrary EnsureLibrary()
        {
            if (!AssetDatabase.IsValidFolder(VoicesFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Audio", "Voces");
            var lib = AssetDatabase.LoadAssetAtPath<VoiceLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<VoiceLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            return lib;
        }

        [MenuItem("CrisisVR/Voces/Exportar guion (CSV)")]
        public static void ExportScript()
        {
            var lib = EnsureLibrary();
            var have = new HashSet<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { VoicesFolder }))
                have.Add(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)).ToLowerInvariant());

            var legacy = LegacyLineIds();
            var lines = ReadLines(PrototypeCharacters).Where(l => !legacy.Contains(l.id)).ToList();
            var sb = new StringBuilder();
            sb.AppendLine("ID_linea,Personaje,Archivo,Estado,Texto");
            int pending = 0;
            foreach (var l in lines)
            {
                var file = FileSafe(l.character) + "_" + l.key;
                bool done = have.Contains(file.ToLowerInvariant()) || have.Contains(l.key.ToLowerInvariant());
                if (!done) pending++;
                sb.AppendLine(string.Join(",", Csv(l.id), Csv(l.character), Csv(file + ".ogg"), Csv(done ? "OK" : "PENDIENTE"), Csv(l.text)));
            }
            File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(true)); // BOM: Excel respeta las tildes
            AssetDatabase.ImportAsset(CsvPath);
            Debug.Log("[Voces] Guion exportado: " + CsvPath + " (" + lines.Count + " líneas de " + string.Join(", ", PrototypeCharacters) + ", " + pending + " pendientes; " + legacy.Count + " IDs del flujo antiguo excluidos).");
        }

        /// <summary>
        /// Comprueba el estado de las voces sin modificar nada: por personaje, cuántas de las líneas del guion tienen su OGG y cuántas están
        /// enlazadas en la VoiceLibrary (con clip y envolvente); y avisa de archivos que no son OGG, que no coinciden con ningún ID,
        /// duplicados, demasiado cortos/largos o con audio sin reconstruir. Devuelve el informe (también va a la consola).
        /// </summary>
        [MenuItem("CrisisVR/Voces/Verificar voces")]
        public static string Verify()
        {
            var legacy = LegacyLineIds();
            var lines = ReadLines(PrototypeCharacters).Where(l => !legacy.Contains(l.id)).ToList();
            var all = ReadLines(null);
            var lib = EnsureLibrary();

            var inLibrary = new Dictionary<string, bool>(StringComparer.Ordinal); // ID -> tiene clip y envolvente
            var entries = new SerializedObject(lib).FindProperty("entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var e = entries.GetArrayElementAtIndex(i);
                inLibrary[e.FindPropertyRelative("lineId").stringValue] =
                    e.FindPropertyRelative("clip").objectReferenceValue != null && e.FindPropertyRelative("envelope").arraySize > 1;
            }

            var problems = new List<string>();
            var fileFor = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { VoicesFolder }))
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!assetPath.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) problems.Add("No es OGG: " + assetPath);
                var match = Match(all, Path.GetFileNameWithoutExtension(assetPath));
                if (match == null) { problems.Add("No coincide con ningún ID de Yarn: " + assetPath); continue; }
                if (fileFor.TryGetValue(match.Value.id, out var other)) { problems.Add("Duplicado para " + match.Value.id + ": " + other + " y " + assetPath); continue; }
                fileFor[match.Value.id] = assetPath;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
                if (clip != null && clip.length < .3f) problems.Add("Audio muy corto (<0,3 s): " + assetPath);
                if (clip != null && clip.length > 30f) problems.Add("Audio muy largo (>30 s): " + assetPath);
                if (!inLibrary.TryGetValue(match.Value.id, out var linked) || !linked)
                    problems.Add("Con archivo pero sin enlazar en la VoiceLibrary (ejecuta Reconstruir VoiceLibrary): " + assetPath);
            }

            var report = new StringBuilder("[Voces] Verificación: " + fileFor.Count + "/" + lines.Count + " líneas con archivo, " + inLibrary.Count(kv => kv.Value) + " enlazadas en la VoiceLibrary.");
            foreach (var who in PrototypeCharacters)
            {
                var mine = lines.Where(l => string.Equals(l.character, who, StringComparison.OrdinalIgnoreCase)).ToList();
                report.Append(" | " + who + ": archivos " + mine.Count(l => fileFor.ContainsKey(l.id)) + "/" + mine.Count +
                              ", biblioteca " + mine.Count(l => inLibrary.TryGetValue(l.id, out var ok) && ok) + "/" + mine.Count);
            }
            var missing = lines.Where(l => !fileFor.ContainsKey(l.id)).Select(l => FileSafe(l.character) + "_" + l.key + ".ogg").ToList();
            if (missing.Count > 0) report.Append("\nPendientes (" + missing.Count + "): " + string.Join(", ", missing));
            foreach (var p in problems) report.Append("\nAVISO: " + p);
            Debug.Log(report.ToString());
            return report.ToString();
        }

        static string Csv(string s) { return "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\""; }

        // Nombre de archivo sin tildes (Lucia_02a025c.ogg): evita problemas de codificación al generar y copiar los audios.
        // Rebuild empareja por el ID final del nombre, así que no depende de esto.
        static string FileSafe(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in (s ?? "").Normalize(NormalizationForm.FormD))
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString().Normalize(NormalizationForm.FormC).Replace(' ', '_');
        }

        [MenuItem("CrisisVR/Voces/Reconstruir VoiceLibrary")]
        public static void Rebuild()
        {
            var lib = EnsureLibrary();
            var lines = ReadLines(null);
            var entries = new List<VoiceLibrary.Entry>();
            var taken = new Dictionary<string, string>();
            int unmatched = 0;

            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { VoicesFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(path);
                var line = Match(lines, name);
                if (line == null)
                {
                    unmatched++;
                    Debug.LogWarning("[Voces] El archivo no coincide con ningún ID de línea de Yarn: " + path +
                                     ". El nombre debe terminar en el ID (p. ej. Miguel_0a18b5e.ogg).", AssetDatabase.LoadAssetAtPath<AudioClip>(path));
                    continue;
                }
                if (taken.TryGetValue(line.Value.id, out var other))
                {
                    Debug.LogWarning("[Voces] Dos archivos para " + line.Value.id + ": " + other + " y " + path + ". Se usa el primero.");
                    continue;
                }
                taken[line.Value.id] = path;

                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                var envelope = EnvelopeFor(clip, path);
                if (envelope == null)
                    Debug.LogWarning("[Voces] No se pudo calcular la envolvente de " + path + "; esa línea usará la boca procedural.", clip);
                entries.Add(new VoiceLibrary.Entry { lineId = line.Value.id, character = line.Value.character, clip = clip, envelope = envelope });
            }

            lib.SetEntries(entries.OrderBy(e => e.lineId, StringComparer.Ordinal).ToArray());
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();

            var report = new StringBuilder("[Voces] VoiceLibrary: " + entries.Count + " clips enlazados");
            foreach (var who in PrototypeCharacters)
            {
                int total = lines.Count(l => string.Equals(l.character, who, StringComparison.OrdinalIgnoreCase));
                int withAudio = entries.Count(e => string.Equals(e.character, who, StringComparison.OrdinalIgnoreCase));
                report.Append(" | " + who + ": " + withAudio + "/" + total);
            }
            if (unmatched > 0) report.Append(" | sin coincidencia: " + unmatched);
            Debug.Log(report.ToString());
        }

        static Line? Match(List<Line> lines, string fileName)
        {
            var lower = fileName.ToLowerInvariant();
            foreach (var l in lines)
            {
                var key = l.key.ToLowerInvariant();
                if (!lower.EndsWith(key, StringComparison.Ordinal)) continue;
                int before = lower.Length - key.Length - 1;
                if (before >= 0 && Uri.IsHexDigit(lower[before])) continue; // evita coincidencias parciales de un ID más largo
                return l;
            }
            return null;
        }

        // El clip se decodifica solo en el editor. Si no está en "Decompress On Load", se cambia un instante y se restaura.
        static float[] EnvelopeFor(AudioClip clip, string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return Compute(clip);
            var original = importer.defaultSampleSettings;
            bool originalBackground = importer.loadInBackground;
            if (original.loadType == AudioClipLoadType.DecompressOnLoad) return Compute(clip);

            var temp = original;
            temp.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = temp;
            importer.loadInBackground = false; // con carga en segundo plano el clip queda en «Loading» y GetData falla
            importer.SaveAndReimport();
            try { return Compute(AssetDatabase.LoadAssetAtPath<AudioClip>(path)); }
            finally
            {
                importer.defaultSampleSettings = original;
                importer.loadInBackground = originalBackground;
                importer.SaveAndReimport();
            }
        }

        /// <summary>RMS cada 20 ms, normalizado por el percentil 95 del propio clip (0..1) y con un piso de ruido.</summary>
        public static float[] Compute(AudioClip clip)
        {
            if (clip == null || clip.samples <= 0) return null;
            int ch = Mathf.Max(1, clip.channels);
            var data = new float[clip.samples * ch];
            if (!clip.GetData(data, 0)) return null;
            return Compute(data, ch, clip.frequency);
        }

        public static float[] Compute(float[] data, int channels, int frequency)
        {
            int window = Mathf.Max(1, Mathf.RoundToInt(frequency / VoiceLibrary.EnvelopeRate));
            int frames = data.Length / channels;
            int count = frames / window;
            if (count < 2) return null;
            var rms = new float[count + 1];
            for (int w = 0; w < count; w++)
            {
                double acc = 0;
                for (int i = 0; i < window; i++)
                {
                    double v = 0;
                    int baseIdx = (w * window + i) * channels;
                    for (int c = 0; c < channels; c++) v += data[baseIdx + c];
                    v /= channels;
                    acc += v * v;
                }
                rms[w] = (float)Math.Sqrt(acc / window);
            }
            var audible = rms.Where(v => v > 1e-3f).OrderBy(v => v).ToArray();
            float p95 = audible.Length > 0 ? audible[Mathf.Min(audible.Length - 1, (int)(audible.Length * .95f))] : 1f;
            p95 = Mathf.Max(p95, 1e-4f);
            float floor = p95 * .06f;
            var env = new float[rms.Length];
            for (int i = 0; i < env.Length; i++)
                env[i] = rms[i] < floor ? 0f : Mathf.Pow(Mathf.Clamp01(rms[i] / p95), .8f);
            return env;
        }
    }

    /// <summary>Ajustes de importación para voces: mono, Vorbis, 24 kHz, comprimido en memoria. Solo al importar por primera vez.</summary>
    public sealed class VoiceAudioPostprocessor : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(VoiceLibraryBuilder.VoicesFolder + "/", StringComparison.Ordinal)) return;
            if (!assetImporter.importSettingsMissing) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            importer.loadInBackground = true;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = .5f;
            s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            s.sampleRateOverride = 24000;
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
        }
    }
}
