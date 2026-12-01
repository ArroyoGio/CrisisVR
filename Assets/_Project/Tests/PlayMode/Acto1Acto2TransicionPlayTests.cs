using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CrisisVR;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Transición Acto 1 -> Acto 2 dentro del aula (Act2Handoff). Recorre en el Editor, sin visor, la ruta real del Acto 1 hasta el cierre de la
// oportunidad de corregir y comprueba la secuencia: participante sentado y bloqueado, despedida de Miguel (dos líneas), Miguel recoge sus
// documentos y sale caminando por la puerta (sin desaparecer), notificación y aviso, Rodrigo se levanta de su asiento, ofrece la carpeta y la
// tablet, habla y regresa a sentarse. Es evidencia de Editor: no reemplaza la prueba en el Meta Quest 3.
// Los asmdef de prueba no pueden referenciar Assembly-CSharp, por eso los componentes se usan por reflexión.
public class Acto1Acto2TransicionPlayTests
{
    const float TimeoutSeconds = 150f;

    static readonly string[] Esperado =
    {
        "Bien, chicos. Ya terminé de revisar los proyectos. Recuerden tener en cuenta las observaciones para sus próximos trabajos.",
        "Voy a tener que retirarme porque tengo una reunión académica. Nos vemos más tarde.",
        "Debido a una reorganización académica, la práctica programada para hoy cambia de modalidad presencial a virtual. Se han reorganizado los grupos de trabajo.",
        "Hola. Soy Rodrigo, del mismo salón. Estamos en el mismo grupo para la práctica.",
        "Acabo de ver el aviso del campus. Parece que tendremos que cambiar la forma de trabajar. ¿Cómo crees que podemos organizarnos?",
    };

    static MonoBehaviour Find(string typeName) =>
        UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.GetType().Name == typeName);

    static object Get(object target, string property) =>
        target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)?.GetValue(target);

    static bool Flag(object target, string property) => target != null && (bool)Get(target, property);

    static void Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance).Invoke(target, args);

    static GameObject Inactive(string name) =>
        Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.name == name && g.scene.IsValid());

    static Type RuntimeType() =>
        AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "Assembly-CSharp")
            .Select(a => a.GetType("CrisisVR.SessionRuntime", false)).First(t => t != null);

    static SessionData CurrentSession() => (SessionData)RuntimeType().GetProperty("Current").GetValue(null);

    static string[] NewLog()
    {
        var s = CurrentSession();
        var all = s == null || s.eventLog == null ? new string[0] : ((IEnumerable)s.eventLog).Cast<object>().Select(o => o.ToString()).ToArray();
        int start = Array.FindLastIndex(all, l => l.Contains("ACTO1_INICIO"));
        return start < 0 ? all : all.Skip(start).ToArray();
    }

    static bool Has(string e) => NewLog().Any(l => l.Contains(e));
    static int Index(string e) => Array.FindIndex(NewLog(), l => l.Contains(e));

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

    sealed class Ctx { public MonoBehaviour flow, runner, act2, handoff, door, gate; }

    static Camera Head() => GameObject.Find("Acto1 XR Origin").GetComponentInChildren<Camera>();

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
        c.handoff = Find("Act2Handoff");
        c.door = Find("Act1ClassroomDoor");
        c.gate = Find("Act1ArrivalGate");
        Assert.IsNotNull(c.flow, "Falta Act1Flow");
        Assert.IsNotNull(c.runner, "Falta DialogueRunner");
        Assert.IsNotNull(c.act2, "Falta Act2Flow");
        Assert.IsNotNull(c.handoff, "Falta Act2Handoff en Acto1.unity");
        Assert.IsTrue(Flag(c.handoff, "IsReady"), "Act2Handoff no está listo: faltan referencias o rutas.");
        Assert.IsNotNull(c.door, "Falta la puerta del aula");
        if (!Flag(c.gate, "Arrived")) Call(c.gate, "Arrive");
        yield return null;
        yield return null;
    }

    // Entrega, espera a que Miguel llame, va a su escritorio, recibe la nota y vuelve a sentarse; avanza hasta que el acto espera la decisión.
    static IEnumerator LlegarADecision(Ctx c)
    {
        var nextLine = c.runner.GetType().GetMethod("RequestNextLine");
        var ret = Find("Act1ProjectReturn");
        var deskPoint = GameObject.Find("Punto_Alumno_Escritorio_Miguel").transform.position;
        var seatPoint = GameObject.Find("Spawn_Participante").transform.position;
        bool movedToDesk = false;
        float start = Time.realtimeSinceStartup, nextAdvance = 0f;
        while (!Flag(c.flow, "AwaitingDecision"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, TimeoutSeconds, "El acto 1 no llegó a la espera de decisión.");
            if (Flag(ret, "PlayerTurnStarted") && !movedToDesk) { movedToDesk = true; PlaceHead(deskPoint); }
            if (Flag(c.flow, "AwaitingDelivery")) Call(c.flow, "Deliver");
            else if (Time.realtimeSinceStartup >= nextAdvance)
            {
                nextLine.Invoke(c.runner, null);
                nextAdvance = Time.realtimeSinceStartup + .25f;
            }
            yield return null;
        }
        PlaceHead(seatPoint);
        float t = Time.realtimeSinceStartup;
        while (!Flag(ret, "PlayerBackAtSeat"))
        {
            Assert.Less(Time.realtimeSinceStartup - t, 10f, "El participante no pudo volver a su carpeta.");
            yield return null;
        }
    }

    static string LineText()
    {
        var lp = GameObject.Find("Line Presenter");
        var t = lp != null ? lp.transform.Find("Text") : null;
        if (t == null) return string.Empty;
        foreach (var comp in t.GetComponents<Component>())
            if (comp.GetType().Name == "TextMeshProUGUI") return (string)comp.GetType().GetProperty("text").GetValue(comp) ?? string.Empty;
        return string.Empty;
    }

    static string Handoff(Ctx c) => Get(c.handoff, "CurrentStage").ToString();

    [UnityTest, Timeout(600000)]
    public IEnumerator Transicion_Completa_MiguelSale_RodrigoSeLevantaYRegresa()
    {
        var c = new Ctx();
        yield return CargarActo1(c);
        var miguel = Find("Act1MiguelDeskRoutine").gameObject;
        var stage = Inactive("Acto2 Escenario");
        Assert.IsFalse(stage.activeSelf, "El material del Acto 2 no debe verse durante el Acto 1.");
        Assert.IsFalse(Inactive("Rodrigo (placeholder visual)").activeInHierarchy, "El placeholder separado de Rodrigo no debe aparecer en el aula.");
        var rodrigoGo = GameObject.Find("Alumno_02");
        Assert.IsNotNull(rodrigoGo, "Rodrigo debe corresponder a un compañero ya sentado en el aula.");
        Vector3 rodrigoSeatedPosition = rodrigoGo.transform.position;
        var rodrigoMotion = rodrigoGo.GetComponents<MonoBehaviour>().First(m => m.GetType().Name == "Act1StudentReturnMotion");

        yield return LlegarADecision(c);
        Vector3 headBefore = Head().transform.position;
        Assert.IsTrue(Flag(c.gate, "IsSeated"), "Antes de cerrar el acto el participante debe estar sentado y bloqueado.");
        Assert.IsFalse(Has("ACTO2_INICIO"));

        // ---- Cierra el Acto 1 (no actúa) y observa toda la transición ----
        Call(c.flow, "DebugExpire");

        var nextLine = c.runner.GetType().GetMethod("RequestNextLine");
        var vistos = new List<string>();
        string lastText = string.Empty;
        float lastChange = Time.realtimeSinceStartup;
        var door = c.door;
        float maxHeadDrift = 0f, miguelMaxJump = 0f, rodrigoMaxJump = 0f;
        float rodrigoMaxDistanceFromSeat = 0f;
        bool rodrigoStoodUp = false;
        bool seatedAlways = true, miguelCrossedOpenDoor = false, miguelSawOutside = false;
        bool panelSeen = false, doorClosedAfter = false, miguelDeactivatedOutside = false;
        float doorAtMiguelCross = -1f;
        Vector3 prevM = miguel.transform.position, prevR = rodrigoGo.transform.position;
        bool prevMActive = true;
        var stagesSeen = new List<string>();
        var panel = Inactive("aviso_panel");
        float start = Time.realtimeSinceStartup;

        // Estado ya iniciado el Acto 2: observa hasta que el handoff termine y Act2Flow abra la elección.
        while (!Flag(c.act2, "AwaitingChoice"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, TimeoutSeconds, "La transición no llegó a la elección de material. Etapa: " + (Has("ACTO2_INICIO") ? Handoff(c) : "sin iniciar"));

            // Avanza los diálogos (CONTINUAR) cuando la línea está completa y estable.
            bool running = Flag(c.runner, "IsDialogueRunning");
            string text = LineText();
            if (text != lastText) { lastText = text; lastChange = Time.realtimeSinceStartup; }
            if (running && !string.IsNullOrEmpty(text) && Time.realtimeSinceStartup - lastChange >= .7f)
            {
                if (Has("ACTO2_INICIO") && (vistos.Count == 0 || vistos.Last() != text)) vistos.Add(text);
                nextLine.Invoke(c.runner, null);
                lastChange = Time.realtimeSinceStartup;
            }

            if (Has("ACTO2_INICIO"))
            {
                string st = Handoff(c);
                if (stagesSeen.Count == 0 || stagesSeen.Last() != st) stagesSeen.Add(st);

                maxHeadDrift = Mathf.Max(maxHeadDrift, (new Vector3(Head().transform.position.x - headBefore.x, 0f, Head().transform.position.z - headBefore.z)).magnitude);
                if (!Flag(c.gate, "IsSeated")) seatedAlways = false;
                float openAmount = (float)Get(door, "OpenAmount");

                bool mActive = miguel.activeSelf;
                if (mActive && prevMActive)
                {
                    miguelMaxJump = Mathf.Max(miguelMaxJump, Vector3.Distance(prevM, miguel.transform.position));
                    // Cruza el umbral (z = -5.4) por el vano de la puerta con la puerta abierta.
                    if (prevM.z > -5.4f && miguel.transform.position.z <= -5.4f)
                    {
                        doorAtMiguelCross = openAmount;
                        miguelCrossedOpenDoor = Mathf.Abs(miguel.transform.position.x - 5.65f) < .7f && openAmount >= .8f;
                    }
                    if (miguel.transform.position.z < -6f) miguelSawOutside = true;
                }
                if (prevMActive && !mActive) miguelDeactivatedOutside = prevM.z < -5.8f && prevM.x < 2.5f;
                prevMActive = mActive; prevM = miguel.transform.position;

                Assert.IsTrue(rodrigoGo.activeInHierarchy, "Rodrigo debe seguir visible durante la transición.");
                rodrigoMaxJump = Mathf.Max(rodrigoMaxJump, Vector3.Distance(prevR, rodrigoGo.transform.position));
                rodrigoMaxDistanceFromSeat = Mathf.Max(rodrigoMaxDistanceFromSeat, Vector3.Distance(rodrigoSeatedPosition, rodrigoGo.transform.position));
                rodrigoStoodUp |= Flag(rodrigoMotion, "IsAway");
                prevR = rodrigoGo.transform.position;

                if (panel.activeSelf) panelSeen = true;
                if (!mActive && openAmount <= .01f && Flag(c.handoff, "MiguelOutside")) doorClosedAfter = true;
            }
            yield return null;
        }

        // ---- Verificaciones ----
        Assert.IsTrue(seatedAlways, "El participante debió permanecer sentado con el movimiento bloqueado durante toda la transición.");
        Assert.Less(maxHeadDrift, .4f, "El participante no debe desplazarse durante la transición.");
        CollectionAssert.AreEqual(new[] { "WaitingParticipant", "Farewell", "MiguelGathers", "MiguelLeaving", "MiguelGone", "Notice", "RodrigoPresenting", "RodrigoSpeaking" },
            stagesSeen.Where(s => s != "Idle").ToArray(), "Orden de etapas incorrecto.");

        // Textos exactos, en orden.
        string[] vistosEnOrden = vistos.Where(v => Esperado.Contains(v)).ToArray();
        CollectionAssert.AreEqual(Esperado, vistosEnOrden, "Los diálogos mostrados no coinciden con el guion. Vistos: " + string.Join(" || ", vistos));

        // Miguel sale físicamente: sin teletransportes, cruza la puerta abierta, queda fuera y la puerta se cierra.
        Assert.Less(miguelMaxJump, .25f, "Miguel dio un salto de posición (desaparición/teletransporte).");
        Assert.IsTrue(miguelCrossedOpenDoor, "Miguel debía cruzar el vano con la puerta abierta (apertura al cruzar: " + doorAtMiguelCross + ").");
        Assert.IsTrue(miguelSawOutside, "Miguel debía llegar al pasillo exterior.");
        Assert.IsTrue(miguelDeactivatedOutside, "Miguel solo debe ocultarse ya fuera del aula, tras el muro del pasillo.");
        Assert.IsTrue(doorClosedAfter, "La puerta debía cerrarse tras salir Miguel.");
        Assert.IsTrue(panelSeen, "El aviso debía aparecer en el aula.");

        // Rodrigo se levanta de su asiento, se acerca dentro del aula y vuelve a sentarse.
        Assert.IsTrue(rodrigoStoodUp, "Rodrigo debía levantarse de su asiento.");
        Assert.Greater(rodrigoMaxDistanceFromSeat, .75f, "Rodrigo debía acercarse al participante desde su sitio.");
        Assert.Less(rodrigoMaxJump, .25f, "Rodrigo dio un salto de posición (aparición/teletransporte).");
        // Rodrigo espera junto al participante mientras decide; vuelve a su asiento solo después de la decisión.
        Assert.AreEqual("RodrigoWaiting", Handoff(c), "Rodrigo debe esperar la decisión del participante.");
        // Distancia horizontal (XZ): la altura de la cabeza no mide cercanía (en el Editor la cámara va a 1.6 m, T-14) y con la distancia 3D
        // la prueba dependía del modo de seguimiento. Rodrigo no se movió: se mide lo mismo, sin la componente vertical.
        float rodrigoHorizontal = Vector3.ProjectOnPlane(Head().transform.position - rodrigoGo.transform.position, Vector3.up).magnitude;
        Assert.Less(rodrigoHorizontal, 2.2f, "Rodrigo debe permanecer cerca del participante mientras decide (distancia horizontal: " + rodrigoHorizontal.ToString("F2") + " m).");

        // Carpeta y tablet sobre la cara superior del pupitre, a derecha e izquierda del participante.
        var folder = GameObject.Find("carpeta_plan_original");
        var tablet = GameObject.Find("tablet_plan_nuevo");
        Assert.IsNotNull(folder, "La carpeta PLAN ORIGINAL debe estar activa en el aula.");
        Assert.IsNotNull(tablet, "La tablet PLAN NUEVO debe estar activa en el aula.");
        var desk = GameObject.Find("Escritorio_Participante").GetComponent<Renderer>().bounds;
        foreach (var item in new[] { folder.transform, tablet.transform })
        {
            Assert.AreEqual(desk.max.y, item.position.y, .02f, item.name + " debe apoyarse sobre el pupitre.");
            Assert.LessOrEqual(Mathf.Abs(item.position.x - desk.center.x), desk.extents.x, item.name + " fuera del pupitre (x).");
            Assert.LessOrEqual(Mathf.Abs(item.position.z - desk.center.z), desk.extents.z, item.name + " fuera del pupitre (z).");
        }
        Assert.Greater(folder.transform.position.x, tablet.transform.position.x, "La carpeta va a la derecha y la tablet a la izquierda del participante.");

        // Orden de eventos de la sesión.
        string[] orden = { "ACTO1_COMPLETADO", "ACTO2_INICIO", "ACTO2_DESPEDIDA_MIGUEL", "ACTO2_MIGUEL_RECOGE_DOCUMENTOS", "ACTO2_MIGUEL_SALE", "ACTO2_MIGUEL_FUERA", "ACTO2_AVISO", "ACTO2_RODRIGO_CONTINUA_EN_AULA", "ACTO2_RODRIGO_COLOCA_MATERIAL", "ACTO2_RODRIGO_HABLA" };
        int prev = -1;
        foreach (var e in orden)
        {
            int idx = Index(e);
            Assert.GreaterOrEqual(idx, 0, "Falta el evento " + e);
            Assert.Greater(idx, prev, "Evento fuera de orden: " + e);
            prev = idx;
        }

        // La elección del Acto 2 sigue funcionando igual que antes.
        Call(c.act2, "Choose", 2);
        float t0 = Time.realtimeSinceStartup;
        while (!Flag(c.act2, "Finished"))
        {
            Assert.Less(Time.realtimeSinceStartup - t0, 60f, "El Acto 2 no terminó tras elegir.");
            nextLine.Invoke(c.runner, null);
            yield return new WaitForSecondsRealtime(.25f);
        }
        Assert.Less(Vector3.Distance(rodrigoSeatedPosition, rodrigoGo.transform.position), .05f, "Rodrigo debía volver a su asiento tras la decisión.");
        Assert.IsTrue(Has("ACTO2_PLAN_ORIGINAL"));
        Assert.IsTrue(Has("ACTO2_COMPLETADO"));
    }
}
