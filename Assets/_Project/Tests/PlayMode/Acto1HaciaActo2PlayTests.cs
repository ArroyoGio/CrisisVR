using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using CrisisVR;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Acto 1 -> Acto 2 dentro de Acto1.unity (sin otra escena ni aula duplicada). Recorre en el Editor, sin visor, las dos rutas
// reales del Acto 1 (no actúa / corrige) hasta el cierre de la oportunidad de corregir y comprueba el paso automático al Acto 2:
// fundido a negro, mismo aula y misma posición del participante, Miguel fuera de la escena, carpeta del plan original delante del
// participante y secuencia del aviso de cambio en marcha, sin que el participante pulse nada para cambiar de acto.
// Los diálogos de Yarn se avanzan con DialogueRunner.RequestNextLine (CONTINUAR); eso es del diálogo, no del cambio de acto.
// Es evidencia de Editor: no reemplaza la prueba en el Meta Quest 3.
// Los asmdef de prueba no pueden referenciar Assembly-CSharp, por eso los componentes se usan por reflexión.
public class Acto1HaciaActo2PlayTests
{
    const float TimeoutSeconds = 120f;

    sealed class Ctx
    {
        public MonoBehaviour flow, runner, act2, miguel;
    }

    static MonoBehaviour Find(string typeName) =>
        UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.GetType().Name == typeName);

    static object Get(object target, string property) =>
        target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)?.GetValue(target);

    static bool Flag(object target, string property) => target != null && (bool)Get(target, property);

    static void Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance).Invoke(target, args);

    static Type RuntimeType() =>
        AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "Assembly-CSharp")
            .Select(a => a.GetType("CrisisVR.SessionRuntime", false)).First(t => t != null);

    static SessionData CurrentSession() => (SessionData)RuntimeType().GetProperty("Current").GetValue(null);

    static string[] Log()
    {
        var session = CurrentSession();
        if (session == null || session.eventLog == null) return new string[0];
        return ((IEnumerable)session.eventLog).Cast<object>().Select(o => o.ToString()).ToArray();
    }

    // Desde el último ACTO1_INICIO: así no se mezclan entradas de pruebas anteriores.
    static string[] NewLog()
    {
        var all = Log();
        int start = Array.FindLastIndex(all, l => l.Contains("ACTO1_INICIO"));
        return start < 0 ? all : all.Skip(start).ToArray();
    }

    static bool Has(string eventName) => NewLog().Any(l => l.Contains(eventName));
    static int Count(string eventName) => NewLog().Count(l => l.Contains(eventName));
    static int Index(string eventName) => Array.FindIndex(NewLog(), l => l.Contains(eventName));

    static IEnumerator Aislar()
    {
        foreach (var flowName in new[] { "Act1Flow", "Act2Flow", "Act3Flow", "ClosingFlow" })
        {
            var f = Find(flowName);
            if (f != null) UnityEngine.Object.Destroy(f);
        }
        var prevRunner = Find("DialogueRunner");
        if (prevRunner != null)
        {
            var running = prevRunner.GetType().GetProperty("IsDialogueRunning");
            if (running != null && (bool)running.GetValue(prevRunner)) prevRunner.GetType().GetMethod("Stop")?.Invoke(prevRunner, null);
            for (int i = 0; i < 120 && running != null && (bool)running.GetValue(prevRunner); i++) yield return null;
            yield return new WaitForSecondsRealtime(.6f);
        }
        yield return null;
        yield return null;
    }

    static IEnumerator CargarActo1(Ctx c)
    {
        yield return Aislar();
        RuntimeType().GetMethod("Interrupt").Invoke(null, null);
        SceneManager.LoadScene("Acto1");
        yield return null;
        yield return null;
        c.flow = Find("Act1Flow");
        c.runner = Find("DialogueRunner");
        c.act2 = Find("Act2Flow");
        c.miguel = Find("Act1MiguelDeskRoutine");
        Assert.IsNotNull(c.flow, "Falta Act1Flow");
        Assert.IsNotNull(c.runner, "Falta DialogueRunner");
        Assert.IsNotNull(c.act2, "Falta Act2Flow en Acto1.unity: el Acto 1 no tendría a qué pasar.");
        Assert.IsNotNull(Find("ActsDirector"), "Falta ActsDirector en Acto1.unity: nadie escucharía Act1Flow.ActCompleted.");
        Assert.IsNotNull(c.miguel, "Falta Miguel");
        // Act1ArrivalGate retiene Act1Flow hasta que la cabeza llega a la zona de la carpeta: aquí se simula esa llegada.
        var gate = Find("Act1ArrivalGate");
        Assert.IsNotNull(gate, "Falta Act1ArrivalGate");
        if (!Flag(gate, "Arrived")) Call(gate, "Arrive");
        yield return null;
        yield return null;
    }

    static Camera Head() => GameObject.Find("Acto1 XR Origin").GetComponentInChildren<Camera>();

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

    static IEnumerator Hasta(Func<bool> done, MonoBehaviour runner, string message, bool advance = true)
    {
        var nextLine = runner.GetType().GetMethod("RequestNextLine");
        float start = Time.realtimeSinceStartup, next = 0f;
        while (!done())
        {
            Assert.Less(Time.realtimeSinceStartup - start, TimeoutSeconds, message);
            if (advance && Time.realtimeSinceStartup >= next)
            {
                nextLine.Invoke(runner, null);
                next = Time.realtimeSinceStartup + .25f;
            }
            yield return null;
        }
    }

    // Entrega, espera a que Miguel llame, va a su escritorio y recibe la nota; avanza hasta que el acto espera la decisión.
    // Con volverAlAsiento se sienta de nuevo; si no, se queda junto al escritorio de Miguel (otra posición del aula).
    static IEnumerator LlegarADecision(Ctx c, bool volverAlAsiento)
    {
        var nextLine = c.runner.GetType().GetMethod("RequestNextLine");
        var ret = Find("Act1ProjectReturn");
        var deskPoint = GameObject.Find("Punto_Alumno_Escritorio_Miguel").transform.position;
        var seatPoint = GameObject.Find("Spawn_Participante").transform.position;
        bool movedToDesk = false;
        float start = Time.realtimeSinceStartup, nextAdvance = 0f;
        while (!Flag(c.flow, "AwaitingDecision"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, TimeoutSeconds, "El acto no llegó a la espera de decisión.");
            if (Flag(ret, "PlayerTurnStarted") && !movedToDesk) { movedToDesk = true; PlaceHead(deskPoint); }
            if (Flag(c.flow, "AwaitingDelivery")) Call(c.flow, "Deliver");
            else if (Time.realtimeSinceStartup >= nextAdvance)
            {
                nextLine.Invoke(c.runner, null);
                nextAdvance = Time.realtimeSinceStartup + .25f;
            }
            yield return null;
        }
        if (!volverAlAsiento) yield break;
        PlaceHead(seatPoint);
        float tSeat = Time.realtimeSinceStartup;
        while (!Flag(ret, "PlayerBackAtSeat"))
        {
            Assert.Less(Time.realtimeSinceStartup - tSeat, 10f, "El participante no pudo volver a su carpeta.");
            yield return null;
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    static IEnumerator Recorrido(bool corrige, bool volverAlAsiento)
    {
        var c = new Ctx();
        yield return CargarActo1(c);

        var stage = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.name == "Acto2 Escenario" && g.scene.IsValid());
        Assert.IsNotNull(stage, "Falta el escenario del Acto 2 en Acto1.unity.");
        Assert.IsFalse(stage.activeSelf, "El material del Acto 2 no debe verse durante el Acto 1.");
        var miguel = c.miguel.gameObject;
        Assert.IsTrue(miguel.activeSelf, "Miguel debe estar en el aula durante el Acto 1.");

        yield return LlegarADecision(c, volverAlAsiento);

        // Estado justo antes de cerrar la oportunidad de corregir.
        Vector3 headBefore = Head().transform.position;
        string sceneBefore = SceneManager.GetActiveScene().name;
        Assert.IsFalse(Has("ACTO2_INICIO"), "El Acto 2 no puede empezar antes de que cierre la oportunidad de corregir.");

        // Cierre de la oportunidad: corrige (mismo punto de entrada que Act1ProjectCorrection) o vence la espera de 45 s (no actúa).
        if (corrige) Call(c.flow, "Correct"); else Call(c.flow, "DebugExpire");

        // El Acto 1 termina por sí solo, con la reacción de Miguel (CONTINUAR del diálogo) y la tarjeta de salida.
        yield return Hasta(() => Flag(c.flow, "Finished"), c.runner, "El Acto 1 no terminó tras cerrar la oportunidad.");

        // ---- Paso automático: Acto 1 terminó y el Acto 2 ya empezó en el mismo instante, sin ninguna entrada del participante ----
        Assert.IsTrue(Has("ACTO1_COMPLETADO"));
        Assert.IsTrue(Has("ACTO2_INICIO"), "El Acto 2 debe empezar automáticamente al terminar el Acto 1.");
        Assert.Less(Index("ACTO1_COMPLETADO"), Index("ACTO2_INICIO"), "El Acto 2 empieza después de cerrar el Acto 1.");
        Assert.IsFalse(miguel.activeSelf, "Miguel debe desaparecer de la escena al empezar el Acto 2.");
        Assert.IsTrue(stage.activeSelf, "El escenario del Acto 2 debe aparecer.");
        Assert.AreEqual(sceneBefore, SceneManager.GetActiveScene().name, "Debe seguir en la misma escena (aula).");
        Assert.AreEqual("Acto1", SceneManager.GetActiveScene().name);

        // Sin pulsar nada (no se avanzan líneas): la tarjeta y el escenario siguen su curso y el jugador no se mueve.
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 2.5f) yield return null;
        Assert.IsTrue(stage.activeSelf);
        Assert.IsFalse(miguel.activeSelf);
        Vector3 headAfter = Head().transform.position;
        Assert.Less(Flat(headAfter - headBefore).magnitude, .05f, "El participante debe conservar su posición en el aula.");

        // Colocación respecto al participante: carpeta del plan original al frente-derecha, tablet al frente-izquierda.
        Vector3 fwd = Flat(Head().transform.forward).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        var folder = stage.transform.Find("carpeta_plan_original");
        var tablet = stage.transform.Find("tablet_plan_nuevo");
        Assert.IsNotNull(folder, "Falta la carpeta del plan original.");
        Assert.IsTrue(folder.gameObject.activeInHierarchy, "La carpeta del plan original debe aparecer.");
        Vector3 toFolder = Flat(folder.position - headAfter);
        Assert.AreEqual(1.68f, Vector3.Dot(toFolder, fwd), .2f, "La carpeta debe quedar delante del participante.");
        Assert.AreEqual(.34f, Vector3.Dot(toFolder, right), .15f);
        Assert.AreEqual(-.34f, Vector3.Dot(Flat(tablet.position - headAfter), right), .15f);

        // La secuencia del aviso de cambio corre y llega a la elección (el participante solo avanza los diálogos).
        yield return Hasta(() => Flag(c.act2, "AwaitingChoice"), c.runner, "El Acto 2 no llegó a la elección de material.");
        Assert.IsTrue(Has("ACTO2_AVISO"));
        Call(c.act2, "Choose", 2);
        yield return Hasta(() => Flag(c.act2, "Finished"), c.runner, "El Acto 2 no terminó.");
        Assert.IsTrue(Has("ACTO2_PLAN_ORIGINAL"));
        Assert.IsTrue(Has("ACTO2_COMPLETADO"));

        // Las decisiones y registros del Acto 1 quedan exactamente como los dejó su ruta.
        var session = CurrentSession();
        Assert.AreEqual(corrige, session.Reintento);
        Assert.AreEqual(corrige ? "Corregir" : "NoActuo", session.Act1Ruta);
        Assert.AreEqual(1, Count("ACTO1_ACCION_CORREGIR") + Count("ACTO1_SIN_ACCION"), "Debe haber una sola decisión del Acto 1.");
        Assert.AreEqual(corrige ? 1 : 0, Count("ACTO1_ACCION_CORREGIR"));
        Assert.AreEqual(corrige ? 0 : 1, Count("ACTO1_SIN_ACCION"));
        Assert.AreEqual(1, Count("ACTO1_COMPLETADO"));
        Assert.AreEqual(1, Count("ACTO2_INICIO"));
        Assert.AreEqual(2, Convert.ToInt32(session.OpcionAdaptabilidad));
    }

    // Ruta 1: el estudiante no actúa; vence la espera de 45 s. Sentado en su carpeta.
    [UnityTest, Timeout(420000)]
    public IEnumerator Ruta_NoActua_PasaSolaAlActo2()
    {
        yield return Recorrido(corrige: false, volverAlAsiento: true);
    }

    // Ruta 2: el estudiante corrige el proyecto. Sentado en su carpeta.
    [UnityTest, Timeout(420000)]
    public IEnumerator Ruta_Corrige_PasaSolaAlActo2()
    {
        yield return Recorrido(corrige: true, volverAlAsiento: true);
    }

    // Otra posición: el estudiante sigue junto al escritorio de Miguel cuando vence la espera; se queda ahí y el Acto 2 aparece frente a él.
    [UnityTest, Timeout(420000)]
    public IEnumerator Ruta_NoActua_JuntoAlEscritorio_ConservaPosicion()
    {
        yield return Recorrido(corrige: false, volverAlAsiento: false);
    }
}
