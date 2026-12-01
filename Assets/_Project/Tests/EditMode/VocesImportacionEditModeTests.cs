using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;

// Voces IA: el flujo de generación e importación (CSV -> OGG -> VoiceLibrary) debe quedar listo antes de tener los audios definitivos.
// No crea ni modifica audios: solo lee el CSV, el proyecto Yarn y las reglas de emparejamiento de VoiceLibraryBuilder (por reflexión,
// porque el asmdef de pruebas no referencia Assembly-CSharp-Editor).
public class VocesImportacionEditModeTests
{
    static Type Builder => AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "Assembly-CSharp-Editor")
        .Select(a => a.GetType("CrisisVR.Editor.VoiceLibraryBuilder", false)).First(t => t != null);

    static List<(string id, string key, string character)> Lineas()
    {
        var chars = (string[])Builder.GetField("PrototypeCharacters").GetValue(null);
        var legacy = (HashSet<string>)Builder.GetMethod("LegacyLineIds", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        var lineType = Builder.GetNestedType("Line");
        var result = new List<(string, string, string)>();
        foreach (var l in (System.Collections.IEnumerable)Builder.GetMethod("ReadLines").Invoke(null, new object[] { chars }))
        {
            var id = (string)lineType.GetField("id").GetValue(l);
            if (legacy.Contains(id)) continue;
            result.Add((id, (string)lineType.GetField("key").GetValue(l), (string)lineType.GetField("character").GetValue(l)));
        }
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
    public void ElGuionTieneLas50LineasConLosConteosEsperados()
    {
        var lineas = Lineas();
        Assert.AreEqual(50, lineas.Count);
        Assert.AreEqual(50, lineas.Select(l => l.id).Distinct().Count(), "IDs de línea repetidos.");
        var esperado = new Dictionary<string, int> { { "Miguel", 12 }, { "Rodrigo", 12 }, { "Lucía", 13 }, { "Andrés", 7 }, { "Mateo", 6 } };
        foreach (var kv in esperado) Assert.AreEqual(kv.Value, lineas.Count(l => l.character == kv.Key), kv.Key);
    }

    [Test]
    public void ElCsvCoincideConElYarn_ConNombresDeArchivoOgg()
    {
        var lineas = Lineas();
        var rows = File.ReadAllLines("Assets/_Project/Audio/Voces/guion_voces.csv").Skip(1).Where(r => r.Trim().Length > 0).Select(Campos).ToList();
        Assert.AreEqual(lineas.Count, rows.Count, "El CSV no tiene una fila por línea (ejecuta CrisisVR/Voces/Exportar guion).");
        CollectionAssert.AreEquivalent(lineas.Select(l => l.id).ToList(), rows.Select(r => r[0]).ToList(), "Los IDs del CSV no coinciden con los del Yarn.");
        foreach (var r in rows)
        {
            Assert.IsTrue(Regex.IsMatch(r[2], @"^(Miguel|Rodrigo|Lucia|Andres|Mateo)_[0-9a-f]{7}\.ogg$"), "Nombre de archivo inesperado: " + r[2]);
            Assert.IsTrue(r[0].EndsWith(Path.GetFileNameWithoutExtension(r[2]).Split('_')[1]), "El archivo no termina en el ID de su línea: " + r[2]);
        }
        Assert.AreEqual(rows.Count, rows.Select(r => r[2]).Distinct().Count(), "Nombres de archivo repetidos.");
    }

    [Test]
    public void CadaNombreDeArchivoEsperado_SeEmparejaConSuPropiaLinea()
    {
        var builder = Builder;
        var lineType = builder.GetNestedType("Line");
        var todas = builder.GetMethod("ReadLines").Invoke(null, new object[] { null });
        var match = builder.GetMethod("Match", BindingFlags.NonPublic | BindingFlags.Static);
        foreach (var l in Lineas())
            foreach (var nombre in new[] { FileSafe(l.character) + "_" + l.key, l.key, FileSafe(l.character) + "_" + l.key.ToUpperInvariant() })
            {
                var found = match.Invoke(null, new[] { todas, nombre });
                Assert.IsNotNull(found, nombre + ": no se empareja con ninguna línea.");
                Assert.AreEqual(l.id, (string)lineType.GetField("id").GetValue(found), nombre + ": se empareja con otra línea.");
            }
    }

    [Test]
    public void VerificarVoces_InformaDeLas50LineasSinFallar()
    {
        var informe = (string)Builder.GetMethod("Verify").Invoke(null, null);
        StringAssert.Contains("/50 líneas con archivo", informe);
        foreach (var who in new[] { "Miguel", "Rodrigo", "Lucía", "Andrés", "Mateo" }) StringAssert.Contains(who, informe);
    }
}
