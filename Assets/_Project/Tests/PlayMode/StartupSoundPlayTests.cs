using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class StartupSoundPlayTests
{
    [UnityTest]
    public IEnumerator MainMenu_ReproduceElSonidoDeInicioUnaSolaVez()
    {
        SceneManager.LoadScene("MainMenu");
        yield return null;

        AudioSource source = FindStartupSource();
        Assert.IsNotNull(source, "MainMenu debe crear el AudioSource del sonido de inicio.");
        Assert.IsNotNull(source.clip, "El emisor debe tener el clip local asignado.");
        Assert.IsTrue(source.isPlaying, "El clip debe estar reproduciéndose en Play Mode.");
        Assert.IsFalse(source.loop, "El clip de inicio no debe repetirse en bucle.");
        Assert.AreEqual(0f, source.spatialBlend, "El sonido de inicio debe ser 2D.");

        // Al volver a cargar el menú dentro de la misma ejecución, se conserva el primer emisor.
        SceneManager.LoadScene("MainMenu");
        yield return null;
        yield return null;

        AudioSource[] emitters = FindStartupSources();
        Assert.AreEqual(1, emitters.Length, "Una ejecución de la app debe tener un solo emisor de inicio.");
        Assert.AreSame(source, emitters[0], "El menú no debe iniciar una segunda reproducción.");
        Assert.IsTrue(source.isPlaying, "La reproducción inicial debe continuar durante el cambio de escena.");
    }

    static AudioSource FindStartupSource()
    {
        AudioSource[] sources = FindStartupSources();
        return sources.Length == 0 ? null : sources[0];
    }

    static AudioSource[] FindStartupSources()
    {
        var matches = new System.Collections.Generic.List<AudioSource>();
        AudioSource[] sources = Object.FindObjectsByType<AudioSource>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (AudioSource source in sources)
            if (source.clip != null && source.clip.name == "CrisisVR_Startup")
                matches.Add(source);
        return matches.ToArray();
    }
}
