using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class StartupPresentationPlayTests
{
    [UnityTest]
    public IEnumerator Startup_MuestraLogo_SincronizaAudio_YAbreMainMenuUnaVez()
    {
        SceneManager.LoadScene("Startup");
        yield return null;

        Image[] images = Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Image logo = null;
        foreach (Image image in images)
            if (image.sprite != null && image.sprite.name == "CrisisVR_StartupLogo") logo = image;
        Assert.IsNotNull(logo, "La presentación debe mostrar el logo importado.");
        Assert.IsTrue(logo.gameObject.activeInHierarchy, "El logo debe estar visible.");

        Image fadeImage = null;
        foreach (Image image in images)
            if (image.name == "Black Fade") fadeImage = image;
        Assert.IsNotNull(fadeImage, "Startup debe incluir el telón de transición.");
        CanvasGroup fadeGroup = fadeImage.GetComponentInParent<CanvasGroup>();
        Assert.IsNotNull(fadeGroup, "El telón debe controlar la opacidad de la transición.");
        yield return new WaitForSecondsRealtime(0.1f);
        Assert.Greater(fadeGroup.alpha, 0f, "El fundido inicial debe comenzar desde negro.");
        Assert.Less(fadeGroup.alpha, 1f, "El logo debe empezar a revelarse al inicio.");

        AudioSource source = FindStartupSource();
        Assert.IsNotNull(source, "Startup debe reutilizar el clip de inicio existente.");
        Assert.IsTrue(source.isPlaying, "El audio debe reproducirse mientras se muestra el logo.");
        Assert.IsFalse(source.loop, "El audio de inicio no debe reiniciarse en bucle.");

        yield return new WaitForSecondsRealtime(source.clip.length + 0.2f);
        Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "Al terminar el audio, Startup debe abrir MainMenu.");
        Assert.Greater(fadeGroup.alpha, 0f, "MainMenu debe revelarse mediante un fundido.");
        Assert.Less(fadeGroup.alpha, 1f, "El telón debe estar retirándose sobre MainMenu.");
        yield return new WaitForSecondsRealtime(0.6f);
        Assert.AreEqual(0, FindStartupSources().Length, "El audio de inicio debe terminar y limpiarse.");

        // Una carga posterior de Startup debe redirigir al menú sin crear otra reproducción.
        SceneManager.LoadScene("Startup");
        yield return null;
        yield return null;
        Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "MainMenu no debe redirigir de vuelta a Startup.");
        Assert.AreEqual(0, FindStartupSources().Length, "Cambiar de escena no debe iniciar otra vez el audio.");
    }

    static AudioSource FindStartupSource()
    {
        AudioSource[] sources = FindStartupSources();
        return sources.Length == 0 ? null : sources[0];
    }

    static AudioSource[] FindStartupSources()
    {
        var matches = new List<AudioSource>();
        AudioSource[] sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (AudioSource source in sources)
            if (source.clip != null && source.clip.name == "CrisisVR_Startup") matches.Add(source);
        return matches.ToArray();
    }
}
