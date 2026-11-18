using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Acto 1 (Acto1.unity): nueva secuencia de clase. Miguel empieza sentado trabajando; al sentarse el participante se levanta,
// va al frente, saluda e indica que todos envíen su proyecto desde su laptop. El participante envía sentado y con el movimiento
// bloqueado; Miguel vuelve a su escritorio y llama por orden de lista (los dos primeros antes del participante). Solo al llamarlo
// se desbloquea el movimiento: el participante camina al escritorio, recibe su calificación (08/20), regresa a su carpeta
// (se vuelve a sentar y bloquear) y Miguel sigue atendiendo a los demás. Recorre la escena en el Editor, sin visor; es evidencia de Editor, no reemplaza al Quest 3.
// Los componentes se usan por reflexión (el asmdef de pruebas no referencia Assembly-CSharp).
public class Acto1SecuenciaClasePlayTests
{
    const float Timeout = 150f;

    static MonoBehaviour Find(string typeName) =>
        UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.GetType().Name == typeName);

    static object Get(object target, string property) =>
        target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)?.GetValue(target);

    static bool Flag(object target, string property) => target != null && (bool)Get(target, property);

    static void Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance).Invoke(target, args);

    static Type Runtime() =>
        AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "Assembly-CSharp")
            .Select(a => a.GetType("CrisisVR.SessionRuntime", false)).First(t => t != null);

    static object CurrentSession() => Runtime().GetProperty("Current").GetValue(null);

    // Log completo de la sesión actual (vacío si todavía no hay sesión).
    static string[] RawLog()
    {
        var session = CurrentSession();
        if (session == null) return new string[0];
        return ((IEnumerable)session.GetType().GetField("eventLog").GetValue(session)).Cast<object>().Select(o => o.ToString()).ToArray();
    }

    static string[] NewLog()
    {
        var session = Runtime().GetProperty("Current").GetValue(null);
        if (session == null) return new string[0];
        var all = ((IEnumerable)session.GetType().GetField("eventLog").GetValue(session)).Cast<object>().Select(o => o.ToString()).ToArray();
        int start = Array.FindLastIndex(all, l => l.Contains("ACTO1_INICIO"));
        return start < 0 ? all : all.Skip(start).ToArray();
    }

    // Coloca la cabeza del participante sobre un punto (en planta) moviendo el XR Origin, como lo haría el joystick.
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

    static int Index(string[] log, string evt) => Array.FindIndex(log, l => l.Contains(evt));
    static int Count(string[] log, string evt) => log.Count(l => l.Contains(evt));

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

    [UnityTest, Timeout(400000)]
    public IEnumerator SecuenciaCompleta_DesdeLaLlegadaHastaLaCalificacion()
    {
        yield return Aislar();
        Runtime().GetMethod("Interrupt").Invoke(null, null);
        SceneManager.LoadScene("Acto1");
        yield return null;
        yield return null;

        var flow = Find("Act1Flow");
        var runner = Find("DialogueRunner");
        var gate = Find("Act1ArrivalGate");
        var desk = Find("Act1MiguelDeskRoutine");
        var ret = Find("Act1MiguelReturnToDesk");
        var students = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(m => m.GetType().Name == "Act1StudentReturnMotion").ToArray();
        Assert.IsNotNull(flow); Assert.IsNotNull(runner); Assert.IsNotNull(gate); Assert.IsNotNull(desk); Assert.IsNotNull(ret);
        Assert.AreEqual(14, students.Length, "Deben seguir los 14 alumnos del aula.");

        // 1) Antes de la llegada: Miguel sentado en su escritorio, con silla y laptop; todos los alumnos con ambientación.
        Assert.IsTrue(Flag(desk, "HasSeat"), "Miguel debe tener su silla/ruta configurada.");
        Assert.IsTrue(Flag(desk, "IsSeated"), "Miguel debe empezar sentado.");
        Assert.IsNotNull(GameObject.Find("Silla_Miguel"));
        Assert.IsNotNull(GameObject.Find("Laptop_Miguel"));
        Assert.Less(desk.transform.position.y, -0.3f, "Sentado, su figura está más baja.");
        Assert.AreEqual(4.78f, desk.transform.position.z, .05f, "Miguel está tras su escritorio.");
        foreach (var s in students) Assert.IsNotNull(s.GetComponent(Type.GetType("CrisisVR.Act1StudentIdle, Assembly-CSharp")), s.name + " debe tener ambientación.");
        yield return new WaitForSeconds(2f);
        Assert.IsTrue(Flag(desk, "IsSeated"), "Miguel sigue trabajando sentado mientras el participante no llega.");
        Assert.IsFalse(Flag(flow, "AwaitingDelivery"));

        // 2) Llegada del participante.
        var sessionBefore = CurrentSession();
        int iniciosBefore = Count(RawLog(), "ACTO1_INICIO");
        Call(gate, "Arrive");
        // Act1Flow arranca (Start/EnsureSession) un frame después de Arrive(): esperar a que haya sesión nueva con ACTO1_INICIO
        // antes de leer el log; si no, se lee una sesión anterior (obsoleta) o ninguna.
        float armed = Time.realtimeSinceStartup;
        while (true)
        {
            var cur = CurrentSession();
            int inicios = Count(RawLog(), "ACTO1_INICIO");
            if (cur != null && inicios > 0 && (!ReferenceEquals(cur, sessionBefore) || inicios > iniciosBefore)) break;
            Assert.Less(Time.realtimeSinceStartup - armed, 15f, "Act1Flow no arrancó tras la llegada del participante.");
            yield return null;
        }

        var nextLine = runner.GetType().GetMethod("RequestNextLine");
        float start = Time.realtimeSinceStartup, nextAdvance = 0f;
        var awayOrder = new List<string>();
        string[] log;
        bool seatedWhenFirstStudentLeft = false, sawFrontBeforeGreeting = false, calledPlayer = false, movedToDesk = false, lockedWhileWaiting = false;
        var ret0 = Find("Act1ProjectReturn");
        var deskPoint = GameObject.Find("Punto_Alumno_Escritorio_Miguel").transform.position;
        var seatPoint = GameObject.Find("Spawn_Participante").transform.position;
        var awayBeforePlayerCall = new List<string>();

        while (!Flag(flow, "AwaitingDecision"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, Timeout, "El acto no llegó a la espera de decisión.");
            log = NewLog();
            if (Index(log, "ACTO1_SALUDO_INICIO") >= 0 && !sawFrontBeforeGreeting)
            {
                sawFrontBeforeGreeting = Flag(desk, "Finished") && Index(log, "ACTO1_MIGUEL_FRENTE_AULA") >= 0;
                Assert.IsTrue(sawFrontBeforeGreeting, "Miguel debe estar delante del aula cuando saluda.");
            }
            if (Index(log, "ACTO1_LLAMADA_PARTICIPANTE") >= 0) calledPlayer = true;
            // Enviado el proyecto y hasta que Miguel lo llame, el participante sigue sentado y sin poder moverse.
            if (Index(log, "ACTO1_PARTICIPANTE_ESPERA_TURNO") >= 0 && !Flag(ret0, "PlayerTurnStarted"))
            {
                if (Flag(gate, "IsSeated")) lockedWhileWaiting = true;
                Assert.IsFalse(Flag(gate, "FreeRoam"), "El movimiento no puede desbloquearse antes de que Miguel llame al participante.");
                Assert.IsFalse(calledPlayer && Flag(gate, "FreeRoam"));
            }
            // Llamado: se desbloquea y camina al escritorio de Miguel.
            if (Flag(ret0, "PlayerTurnStarted") && !movedToDesk)
            {
                movedToDesk = true;
                Assert.IsTrue(calledPlayer, "El desbloqueo debe ocurrir después de la llamada.");
                Assert.IsTrue(Flag(gate, "FreeRoam"), "Al ser llamado, el participante queda libre de su asiento.");
                PlaceHead(deskPoint);
            }
            foreach (var s in students)
            {
                if (Flag(s, "IsAway") && !awayOrder.Contains(s.name))
                {
                    awayOrder.Add(s.name);
                    if (!calledPlayer) awayBeforePlayerCall.Add(s.name);
                    if (awayOrder.Count == 1) seatedWhenFirstStudentLeft = Flag(desk, "IsSeated");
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

        log = NewLog();
        // Orden de la secuencia y ausencia de eventos duplicados.
        string[] orden = {
            "ACTO1_MIGUEL_SE_LEVANTA", "ACTO1_MIGUEL_FRENTE_AULA", "ACTO1_SALUDO_INICIO", "ACTO1_SALUDO_FIN",
            "ACTO1_ENVIO_INDICADO", "ACTO1_MIGUEL_VUELVE_AL_ESCRITORIO", "ACTO1_ENTREGA_ENVIADA", "ACTO1_PARTICIPANTE_ESPERA_TURNO",
        "ACTO1_MIGUEL_REVISA_ENTREGAS", "ACTO1_MIGUEL_INICIA_LISTA", "ACTO1_LLAMADA_PARTICIPANTE", "ACTO1_MOVIMIENTO_DESBLOQUEADO", "ACTO1_PARTICIPANTE_EN_ESCRITORIO" };
        int prev = -1;
        foreach (var e in orden)
        {
            int i = Index(log, e);
            Assert.GreaterOrEqual(i, 0, "Falta el evento " + e + "\n" + string.Join("\n", log));
            Assert.Greater(i, prev, "Evento fuera de orden: " + e + "\n" + string.Join("\n", log));
            Assert.AreEqual(1, Count(log, e), "Evento duplicado: " + e);
            prev = i;
        }
        Assert.IsTrue(seatedWhenFirstStudentLeft, "Miguel debe estar sentado en su escritorio cuando llama al primer alumno.");
        CollectionAssert.AreEqual(new[] { "Alumno_01", "Alumno_02" }, awayBeforePlayerCall, "Antes del participante solo se llama a los dos primeros alumnos, en orden de carpeta.");
        Assert.IsTrue(lockedWhileWaiting, "El participante debe esperar sentado y bloqueado tras enviar.");
        Assert.IsTrue(Flag(ret0, "PlayerAtDesk"), "El participante debe llegar al escritorio de Miguel antes de la nota.");
        Assert.IsTrue(Flag(desk, "IsSeated"), "Miguel recibe al participante desde su escritorio.");

        // Retroalimentación dada: el participante vuelve a su carpeta, se sienta y se bloquea de nuevo.
        Assert.IsFalse(Flag(ret0, "PlayerBackAtSeat"));
        PlaceHead(seatPoint);
        float tSeat = Time.realtimeSinceStartup;
        while (!Flag(ret0, "PlayerBackAtSeat"))
        {
            Assert.Less(Time.realtimeSinceStartup - tSeat, 10f, "El participante no pudo volver a su carpeta.");
            yield return null;
        }
        Assert.IsTrue(Flag(gate, "IsSeated") && !Flag(gate, "FreeRoam"), "Al volver a su carpeta queda sentado y bloqueado.");

        // 3) Miguel vuelve a sentarse y sigue con los demás (primero Alumno_03).
        float t0 = Time.realtimeSinceStartup;
        while (!Flag(ret, "Finished"))
        {
            Assert.Less(Time.realtimeSinceStartup - t0, 30f, "Miguel no volvió a sentarse.");
            yield return null;
        }
        Assert.IsTrue(Flag(desk, "IsSeated"));
        log = NewLog();
        Assert.IsTrue(Index(log, "ACTO1_MIGUEL_RETIRO_INICIO") >= 0);
        Assert.IsTrue(Index(log, "ACTO1_MIGUEL_EN_ESCRITORIO") >= 0);
        Assert.IsTrue(Index(log, "ACTO1_MIGUEL_SENTADO") >= Index(log, "ACTO1_MIGUEL_EN_ESCRITORIO"));
        var third = students.First(s => s.name == "Alumno_03");
        t0 = Time.realtimeSinceStartup;
        while (!Flag(third, "IsAway"))
        {
            Assert.Less(Time.realtimeSinceStartup - t0, 30f, "Miguel no siguió atendiendo a los demás alumnos.");
            yield return null;
        }
        Assert.IsTrue(Flag(desk, "IsSeated"), "Atiende a los demás desde su escritorio.");

        // 4) Se conserva el cierre: la decisión sigue registrándose.
        Call(flow, "DebugExpire");
        // Al vencer la espera sin corregir, la pantalla de la laptop ya no debe seguir mostrando «Entrega enviada».
        var screen = Find("Act1LaptopScreen");
        Assert.IsNotNull(screen);
        var overlay = (GameObject)screen.GetType().GetField("overlay", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(screen);
        yield return null;
        Assert.IsFalse(overlay.activeSelf, "Sin corrección presentada, la laptop no debe mostrar «Entrega enviada».");
        float t1 = Time.realtimeSinceStartup;
        while (!Flag(flow, "Finished"))
        {
            Assert.Less(Time.realtimeSinceStartup - t1, 60f, "El acto no terminó.");
            if (Time.realtimeSinceStartup >= nextAdvance) { nextLine.Invoke(runner, null); nextAdvance = Time.realtimeSinceStartup + .25f; }
            yield return null;
        }
        log = NewLog();
        Assert.IsTrue(Index(log, "ACTO1_SIN_ACCION") >= 0);
        Debug.Log("Secuencia registro:\n" + string.Join("\n", log));
    }
}
