using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Acto 1 (Acto1.unity): estado REAL de la locomoción (Behaviour.enabled de los proveedores del XR Origin), no solo las banderas del gate.
// Sentado al llegar = bloqueado; llamado por Miguel = libre; de vuelta en su carpeta = bloqueado de forma definitiva.
// Los componentes se usan por reflexión (el asmdef de pruebas no referencia Assembly-CSharp).
public class Acto1LocomocionPlayTests
{
    static readonly string[] MovementTypes = { "DynamicMoveProvider", "ContinuousMoveProvider", "ContinuousTurnProvider", "SnapTurnProvider", "TeleportationProvider" };

    static MonoBehaviour Find(string typeName) =>
        UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.GetType().Name == typeName);

    static object Get(object target, string property) =>
        target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)?.GetValue(target);

    static bool Flag(object target, string property) => target != null && (bool)Get(target, property);

    static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance).Invoke(target, args);

    static Type Runtime() =>
        AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "Assembly-CSharp")
            .Select(a => a.GetType("CrisisVR.SessionRuntime", false)).First(t => t != null);

    static Behaviour[] Providers() =>
        GameObject.Find("Acto1 XR Origin").GetComponentsInChildren<Behaviour>(true)
            .Where(b => b != null && MovementTypes.Contains(b.GetType().Name)).ToArray();

    // Proveedores de desplazamiento y giro que están activos ahora mismo (los que el joystick podría usar).
    static string[] Active() => Providers().Where(b => b.enabled && b.gameObject.activeInHierarchy).Select(b => b.GetType().Name).ToArray();

static string Estado()
    {
        var origin = GameObject.Find("Acto1 XR Origin");
        var cc = origin.GetComponent<CharacterController>();
        string body = string.Join(", ", origin.GetComponentsInChildren<Behaviour>(true)
            .Where(b => b != null && (b.GetType().Name.Contains("BodyTransformer") || b.GetType().Name.Contains("BodyManipulator") || b.GetType().Name.Contains("CharacterControllerDriver") || b.GetType().Name == "LocomotionMediator"))
            .Select(b => b.GetType().Name + "=" + b.enabled));
        return string.Join(", ", Providers().Select(b => b.GetType().Name + "=" + b.enabled))
            + " | CC=" + (cc == null ? "none" : (cc.enabled + " step=" + cc.stepOffset + " h=" + cc.height + " r=" + cc.radius + " scale=" + cc.transform.lossyScale))
            + " | " + body;
    }

    static void PlaceHead(Vector3 target)
    {
        var origin = GameObject.Find("Acto1 XR Origin");
        var cam = origin.GetComponentInChildren<Camera>();
        var cc = origin.GetComponent<CharacterController>();
        bool had = cc != null && cc.enabled;
        if (had) cc.enabled = false;
        Vector3 d = target - cam.transform.position;
        d.y = 0f;
        origin.transform.position += d;
        if (had) cc.enabled = true;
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
            var running = prev.GetType().GetProperty("IsDialogueRunning");
            if (running != null && (bool)running.GetValue(prev)) prev.GetType().GetMethod("Stop")?.Invoke(prev, null);
            for (int i = 0; i < 120 && running != null && (bool)running.GetValue(prev); i++) yield return null;
            yield return new WaitForSecondsRealtime(.6f);
        }
        yield return null;
        yield return null;
    }

    // Sentado → llamado (libre) → de vuelta en la carpeta (bloqueado). Los proveedores deben seguir ese estado de verdad.
    [UnityTest, Timeout(120000)]
    public IEnumerator Gate_SentadoLlamadoYDeVueltaEnLaCarpeta_BloqueaYLiberaLosProveedores()
    {
        yield return Aislar();
        Runtime().GetMethod("Interrupt").Invoke(null, null);
        SceneManager.LoadScene("Acto1");
        yield return null;
        yield return null;

        var gate = Find("Act1ArrivalGate");
        Assert.IsNotNull(gate);
        Assert.Greater(Providers().Length, 0, "No se encontraron proveedores de locomoción en Acto1 XR Origin.");
        var seatPoint = GameObject.Find("Spawn_Participante").transform.position;

        // Antes de llegar el participante camina con el joystick.
        Assert.IsTrue(Active().Contains("DynamicMoveProvider"), "Antes de llegar debe poder caminar. " + Estado());

        // 1) Llega a su carpeta y se sienta: sin desplazamiento ni giro.
        Call(gate, "Arrive");
        float t = Time.realtimeSinceStartup;
        while (!Flag(gate, "IsSeated"))
        {
            Assert.Less(Time.realtimeSinceStartup - t, 15f, "El participante no llegó a sentarse. " + Estado());
            yield return null;
        }
        Assert.IsEmpty(Active(), "Sentado debe estar bloqueado. Activos: " + string.Join(",", Active()) + " | " + Estado());

        // 2) Miguel lo llama: se libera para levantarse y caminar.
        Call(gate, "ReleaseSeat");
        Assert.IsTrue(Flag(gate, "FreeRoam"), "ReleaseSeat debe dejarlo libre. " + Estado());
        Assert.IsTrue(Active().Contains("DynamicMoveProvider"), "Tras ReleaseSeat el desplazamiento debe estar habilitado. " + Estado());
        Debug.Log("[LOCO] tras ReleaseSeat: " + Estado());
        Assert.IsTrue(GameObject.Find("Acto1 XR Origin").GetComponent<CharacterController>().enabled, "El CharacterController debe seguir habilitado al soltarlo. " + Estado());
        for (int i = 0; i < 30; i++) yield return null;
        Assert.IsTrue(Active().Contains("DynamicMoveProvider"), "Algo volvió a bloquear el desplazamiento mientras debía estar libre. " + Estado());

        // 3) Vuelve a su carpeta: se sienta de nuevo y queda bloqueado.
        PlaceHead(seatPoint);
        Assert.IsTrue((bool)Call(gate, "TryReseat", .6f), "Cerca de su carpeta debe volver a sentarse. " + Estado());
        Assert.IsTrue(Flag(gate, "IsSeated") && !Flag(gate, "FreeRoam"));
        Assert.IsEmpty(Active(), "De vuelta en la carpeta debe quedar bloqueado. Activos: " + string.Join(",", Active()) + " | " + Estado());
        for (int i = 0; i < 30; i++) yield return null;
        Assert.IsEmpty(Active(), "Algo desbloqueó el movimiento tras volver a sentarse. " + Estado());
    }


// Flujo real del Acto 1 (Yarn, Miguel, aura del escritorio): el movimiento solo está libre desde que Miguel llama hasta que vuelve a su carpeta.
    [UnityTest, Timeout(400000)]
    public IEnumerator FlujoCompleto_SoloPuedeCaminarDesdeLaLlamadaHastaVolverALaCarpeta()
    {
        yield return Aislar();
        Runtime().GetMethod("Interrupt").Invoke(null, null);
        SceneManager.LoadScene("Acto1");
        yield return null;
        yield return null;

        var flow = Find("Act1Flow");
        var runner = Find("DialogueRunner");
        var gate = Find("Act1ArrivalGate");
        var ret = Find("Act1ProjectReturn");
        Assert.IsNotNull(flow); Assert.IsNotNull(runner); Assert.IsNotNull(gate); Assert.IsNotNull(ret);
        var deskPoint = GameObject.Find("Punto_Alumno_Escritorio_Miguel").transform.position;
        var seatPoint = GameObject.Find("Spawn_Participante").transform.position;

        Call(gate, "Arrive");
        var nextLine = runner.GetType().GetMethod("RequestNextLine");
        float start = Time.realtimeSinceStartup, nextAdvance = 0f;
        bool checkedAtCall = false, checkedLater = false, wasSeatedBlocked = false;
        int framesSinceCall = 0;

        while (!Flag(flow, "AwaitingDecision"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, 150f, "El acto no llegó a la espera de decisión. " + Estado());
            bool called = Flag(ret, "PlayerTurnStarted");
            // Sentado esperando su turno (ya enviado el proyecto): sin desplazamiento ni giro.
            if (!called && Flag(gate, "IsSeated") && !Flag(gate, "FreeRoam"))
            {
                wasSeatedBlocked = true;
                Assert.IsEmpty(Active(), "Sentado esperando su turno debe estar bloqueado. " + Estado());
            }
            if (called)
            {
                if (!checkedAtCall)
                {
                    checkedAtCall = true;
                    Assert.IsTrue(Flag(gate, "FreeRoam"), "Al llamarlo debe quedar libre del asiento. " + Estado());
                    Assert.IsTrue(Active().Contains("DynamicMoveProvider"), "Miguel lo llamó pero el desplazamiento NO está habilitado. " + Estado());
                }
                framesSinceCall++;
                if (framesSinceCall == 45 && !checkedLater)
                {
                    checkedLater = true;
                    Assert.IsTrue(Active().Contains("DynamicMoveProvider"), "Tras la llamada, algo volvió a bloquear el desplazamiento antes de llegar al escritorio. " + Estado());
                    PlaceHead(deskPoint);
                }
            }
            if (Flag(flow, "AwaitingDelivery")) Call(flow, "Deliver");
            else if (Time.realtimeSinceStartup >= nextAdvance)
            {
                nextLine.Invoke(runner, null);
                nextAdvance = Time.realtimeSinceStartup + .25f;
            }
            yield return null;
        }

        Assert.IsTrue(wasSeatedBlocked, "No se observó al participante sentado y bloqueado antes de la llamada.");
        Assert.IsTrue(checkedAtCall && checkedLater, "No se comprobó el estado tras la llamada.");

        // Retroalimentación dada: el aura suelta los mandos y puede volver a su carpeta.
        for (int i = 0; i < 20; i++) yield return null;
        Assert.IsTrue(Active().Contains("DynamicMoveProvider"), "Dada la retroalimentación debe poder volver a su carpeta caminando. " + Estado());

        PlaceHead(seatPoint);
        float tSeat = Time.realtimeSinceStartup;
        while (!Flag(ret, "PlayerBackAtSeat"))
        {
            Assert.Less(Time.realtimeSinceStartup - tSeat, 10f, "No volvió a sentarse en su carpeta. " + Estado());
            yield return null;
        }
        Assert.IsTrue(Flag(gate, "IsSeated") && !Flag(gate, "FreeRoam"));
        for (int i = 0; i < 90; i++)
        {
            Assert.IsEmpty(Active(), "De vuelta en su carpeta el movimiento debe quedar bloqueado (frame " + i + "). Activos: " + string.Join(",", Active()) + " | " + Estado());
            yield return null;
        }
    }


// Con el simulador XR (W/A/S/D): sentado no puede alejarse; llamado por Miguel puede caminar; de vuelta en su carpeta vuelve a quedar bloqueado.
    [UnityTest, Timeout(120000)]
    public IEnumerator Simulador_WASD_BloqueadoSentado_LibreTrasLaLlamada_BloqueadoAlVolver()
    {
        var settings = InputSystem.settings;
        var prevBehavior = settings.editorInputBehaviorInPlayMode;
        var prevBackground = settings.backgroundBehavior;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        try
        {
            yield return Aislar();
            Runtime().GetMethod("Interrupt").Invoke(null, null);
            SceneManager.LoadScene("Acto1");
            yield return null;
            yield return null;

            var gate = Find("Act1ArrivalGate");
            Assert.IsNotNull(gate);
            var cam = GameObject.Find("Acto1 XR Origin").GetComponentInChildren<Camera>().transform;
            var seatPoint = GameObject.Find("Spawn_Participante").transform.position;
            Func<float> distToSeat = () => { var d = cam.position - seatPoint; d.y = 0f; return d.magnitude; };

            Call(gate, "Arrive");
            float t = Time.realtimeSinceStartup;
            while (!Flag(gate, "IsSeated"))
            {
                Assert.Less(Time.realtimeSinceStartup - t, 15f, "No llegó a sentarse.");
                yield return null;
            }
            for (int i = 0; i < 30; i++) yield return null;

            // 1) Sentado: W no debe alejarlo de la carpeta.
            float movedSeated = -1f;
            yield return PressW(90, d => movedSeated = d);
            float seatedDist = distToSeat();
            Debug.Log("[LOCO-SIM] sentado: desplazamiento=" + movedSeated.ToString("0.00") + " distAlAsiento=" + seatedDist.ToString("0.00") + " | " + Estado());

            // 2) Miguel lo llama: W debe permitirle caminar.
            Call(gate, "ReleaseSeat");
            for (int i = 0; i < 10; i++) yield return null;
            float movedFree = -1f;
            yield return PressW(90, d => movedFree = d);
            Debug.Log("[LOCO-SIM] llamado: desplazamiento=" + movedFree.ToString("0.00") + " distAlAsiento=" + distToSeat().ToString("0.00") + " | " + Estado());

            // 3) Vuelve a su carpeta y se sienta: W otra vez no debe alejarlo.
            PlaceHead(seatPoint);
            Assert.IsTrue((bool)Call(gate, "TryReseat", .6f), "Cerca de su carpeta debe volver a sentarse.");
            for (int i = 0; i < 10; i++) yield return null;
            float movedBack = -1f;
            yield return PressW(90, d => movedBack = d);
            float backDist = distToSeat();
            Debug.Log("[LOCO-SIM] de vuelta: desplazamiento=" + movedBack.ToString("0.00") + " distAlAsiento=" + backDist.ToString("0.00") + " | " + Estado());

            string resumen = "sentado dist=" + seatedDist.ToString("0.00") + " | llamado mov=" + movedFree.ToString("0.00") + " | vuelta dist=" + backDist.ToString("0.00");
            Assert.LessOrEqual(seatedDist, .5f, "Sentado, W lo alejó de la carpeta. " + resumen);
            Assert.GreaterOrEqual(movedFree, .3f, "Llamado por Miguel, W NO lo deja caminar. " + resumen);
            Assert.LessOrEqual(backDist, .5f, "De vuelta en la carpeta, W volvió a alejarlo. " + resumen);
        }
        finally
        {
            InputSystem.QueueStateEvent(Keyboard.current ?? InputSystem.AddDevice<Keyboard>(), new KeyboardState());
            settings.editorInputBehaviorInPlayMode = prevBehavior;
            settings.backgroundBehavior = prevBackground;
        }
    }


// Mantiene W pulsada (como el XR Interaction Simulator con teclado) y devuelve cuánto se desplazó la cabeza en planta.
    static IEnumerator PressW(int frames, Action<float> done)
    {
        var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        if (!kb.enabled) InputSystem.EnableDevice(kb);
        var cam = GameObject.Find("Acto1 XR Origin").GetComponentInChildren<Camera>().transform;
        yield return null;
        yield return null;
        Vector3 a = cam.position;
        InputSystem.QueueStateEvent(kb, new KeyboardState(Key.W));
        for (int i = 0; i < frames; i++) yield return null;
        InputSystem.QueueStateEvent(kb, new KeyboardState());
        for (int i = 0; i < 8; i++) yield return null;
        Vector3 d = cam.position - a;
        d.y = 0f;
        done(d.magnitude);
    }
}
