using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CrisisVR;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Transición Acto 2 -> Acto 3 sobre la laptop (Act3MeetingInvite). Recorre en el Editor, sin visor, la ruta real del Acto 1 y del Acto 2 y comprueba:
// invitación a reunión virtual en la laptop al terminar con Rodrigo (aviso para abrir la tapa si está cerrada), «Unirse» mediante el rayo XR y el gatillo,
// videollamada con Lucía, Andrés y Mateo, y que el Acto 3 conserva sus diálogos (leídos de Act3.yarn), sus cuatro opciones A–D y su variable
// OpcionTrabajoEnEquipo. Es evidencia de Editor: no reemplaza la prueba en el Meta Quest 3.
// Los asmdef de prueba no pueden referenciar Assembly-CSharp, por eso los componentes se usan por reflexión.
public class Acto2Acto3ReunionPlayTests
{
    const float TimeoutSeconds = 180f;

    sealed class FakeButton : IXRInputButtonReader
    {
        public bool pressed;
        bool previous;
        public bool ReadIsPerformed() => pressed;
        public bool ReadWasPerformedThisFrame() { bool r = pressed && !previous; previous = pressed; return r; }
        public bool ReadWasCompletedThisFrame() => !pressed && previous;
        public float ReadValue() => pressed ? 1f : 0f;
        public bool TryReadValue(out float value) { value = ReadValue(); return true; }
    }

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

    sealed class Ctx { public MonoBehaviour flow, runner, act2, act3, handoff, gate, meeting; public MethodInfo nextLine; }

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
        c.act3 = Find("Act3Flow");
        c.handoff = Find("Act2Handoff");
        c.gate = Find("Act1ArrivalGate");
        c.meeting = Find("Act3MeetingInvite");
        Assert.IsNotNull(c.flow, "Falta Act1Flow");
        Assert.IsNotNull(c.runner, "Falta DialogueRunner");
        Assert.IsNotNull(c.act2, "Falta Act2Flow");
        Assert.IsNotNull(c.act3, "Falta Act3Flow");
        Assert.IsNotNull(c.handoff, "Falta Act2Handoff en Acto1.unity");
        Assert.IsNotNull(c.meeting, "Falta Act3MeetingInvite en la laptop de Acto1.unity");
        Assert.IsTrue(Flag(c.handoff, "IsReady"), "Act2Handoff no está listo.");
        Assert.IsTrue(Flag(c.meeting, "IsReady"), "Act3MeetingInvite no está listo: falta la tapa o el material de la laptop.");
        c.nextLine = c.runner.GetType().GetMethod("RequestNextLine");
        if (!Flag(c.gate, "Arrived")) Call(c.gate, "Arrive");
        yield return null;
        yield return null;
    }

    static IEnumerator LlegarADecisionActo1(Ctx c)
    {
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
                c.nextLine.Invoke(c.runner, null);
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

    // Cierra el Acto 1 sin actuar, avanza la transición y, con la elección del Acto 2 abierta, decide el plan original.
    static IEnumerator LlegarAReunionActo2(Ctx c)
    {
        yield return CargarActo1(c);
        yield return LlegarADecisionActo1(c);
        Call(c.flow, "DebugExpire");
        float start = Time.realtimeSinceStartup, nextAdvance = 0f;
        while (!Flag(c.act2, "AwaitingChoice"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, TimeoutSeconds, "El Acto 2 no llegó a la elección.");
            if (Time.realtimeSinceStartup >= nextAdvance) { c.nextLine.Invoke(c.runner, null); nextAdvance = Time.realtimeSinceStartup + .3f; }
            yield return null;
        }
        Call(c.act2, "Choose", 2);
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

    static string Stage(Ctx c) => Get(c.meeting, "CurrentStage").ToString();

    // Líneas esperadas de un nodo, leídas de Act3.yarn (sin el nombre del hablante ni la etiqueta #line:).
    static List<(string speaker, string text)> YarnNode(string title)
    {
        string path = Path.Combine(Application.dataPath, "_Project/Yarn/Act3.yarn");
        var lines = File.ReadAllLines(path);
        var result = new List<(string, string)>();
        int i = Array.FindIndex(lines, l => l.Trim() == "title: " + title);
        Assert.GreaterOrEqual(i, 0, "Act3.yarn no tiene el nodo " + title);
        for (i = Array.IndexOf(lines, "---", i) + 1; i < lines.Length && lines[i].Trim() != "==="; i++)
        {
            string l = lines[i].Trim();
            int colon = l.IndexOf(": ", StringComparison.Ordinal);
            if (colon <= 0) continue;
            string text = l.Substring(colon + 2);
            int tag = text.IndexOf("#line:", StringComparison.Ordinal); // los .yarn llevan #line:ID permanente (voces)
            if (tag >= 0) text = text.Substring(0, tag);
            result.Add((l.Substring(0, colon), text.Trim()));
        }
        return result;
    }

    static Transform LaptopLid(Ctx c) => ((MonoBehaviour)Find("Act1LaptopHingeGrabTransformer")).transform;

    static void SetLid(Ctx c, bool open) => LaptopLid(c).localRotation = open ? Quaternion.Euler(-100f, 0f, 0f) : Quaternion.identity;

    // ---- Prueba principal -------------------------------------------------------------------------------------------

    [UnityTest, Timeout(900000)]
    public IEnumerator Transicion_InvitacionEnLaptop_UnirseConRayo_IniciaActo3ConDialogosOriginales()
    {
        var c = new Ctx();
        yield return LlegarAReunionActo2(c);
        var lid = LaptopLid(c);
        Assert.AreEqual(Quaternion.identity, lid.localRotation, "La laptop debe empezar con la tapa cerrada.");

        // 1. Mientras Rodrigo termina: no hay invitación ni videollamada, y el Acto 3 no ha empezado.
        Assert.IsFalse(Flag(c.meeting, "InvitationVisible"));
        Assert.IsFalse(Flag(c.meeting, "CallVisible"));
        Assert.IsFalse(Has("ACTO3_INICIO"));

        // 2. Termina Rodrigo; pasan unos segundos y llega la invitación. Con la tapa cerrada se pide abrirla.
        float start = Time.realtimeSinceStartup, nextAdvance = 0f;
        while (Stage(c) != "WaitingLid")
        {
            Assert.Less(Time.realtimeSinceStartup - start, 90f, "No llegó la notificación de reunión. Etapa de la reunión: " + Stage(c) + "; handoff: " + Get(c.handoff, "CurrentStage"));
            if (Time.realtimeSinceStartup >= nextAdvance) { c.nextLine.Invoke(c.runner, null); nextAdvance = Time.realtimeSinceStartup + .3f; }
            yield return null;
        }
        Assert.AreEqual("Done", Get(c.handoff, "CurrentStage").ToString(), "La invitación debe llegar con Rodrigo ya sentado de nuevo.");
        Assert.IsTrue(Has("ACTO2_RODRIGO_FIN_PARTICIPACION"), "Falta el evento de fin de la participación de Rodrigo.");
        Assert.IsTrue(Has("ACTO3_NOTIFICACION_REUNION"), "Falta el evento de la notificación de reunión.");
        Assert.Less(Index("ACTO2_RODRIGO_FIN_PARTICIPACION"), Index("ACTO3_NOTIFICACION_REUNION"));
        Assert.IsTrue(Flag(c.meeting, "HintVisible"), "Con la tapa cerrada debe verse el aviso para abrir la laptop.");
        Assert.IsFalse(Flag(c.meeting, "InvitationVisible"), "La invitación no debe verse con la tapa cerrada.");
        Assert.IsFalse(Flag(c.act2, "Finished"), "El Acto 2 no debe cerrarse hasta que el participante se una.");
        Assert.IsFalse(Has("ACTO3_INICIO"), "El Acto 3 no debe empezar sin unirse.");

        // 3. Abre la tapa: aparece la invitación con el botón «Unirse»; el aviso desaparece.
        SetLid(c, true);
        start = Time.realtimeSinceStartup;
        while (Stage(c) != "Invited")
        {
            Assert.Less(Time.realtimeSinceStartup - start, 5f, "Al abrir la tapa no apareció la invitación.");
            yield return null;
        }
        Assert.IsTrue(Flag(c.meeting, "InvitationVisible"), "La invitación debe verse con la tapa abierta.");
        Assert.IsFalse(Flag(c.meeting, "HintVisible"));
        var join = ((MonoBehaviour)c.meeting).transform.Find("Reunion_Notificacion/Unirse");
        Assert.IsNotNull(join, "Falta el botón «Unirse».");
        var joinInteractable = join.GetComponent<XRSimpleInteractable>();
        Assert.IsNotNull(joinInteractable, "El botón «Unirse» debe ser interactuable por XR.");
        Assert.IsFalse(Flag(c.act2, "Finished"));
        Assert.IsFalse(Has("ACTO3_INICIO"));

        // 4. El participante apunta con el rayo del mando derecho y presiona el gatillo sobre «Unirse».
        foreach (var manager in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(m => m.GetType().Name == "XRInputModalityManager"))
            manager.enabled = false;
        var interactor = UnityEngine.Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(i => i.transform.parent != null && i.transform.parent.name.Contains("Right"));
        Assert.IsNotNull(interactor, "No hay NearFarInteractor en el mando derecho.");
        for (var t = interactor.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
        yield return null;
        var controller = interactor.transform.parent;
        foreach (var driver in controller.GetComponents<MonoBehaviour>().Where(m => m.GetType().Name.Contains("TrackedPoseDriver")))
            driver.enabled = false;
        var trigger = new FakeButton();
        interactor.selectInput.bypass = trigger;

        // El espectador queda delante de la pantalla (cara con z local negativa), a ~35 cm.
        Vector3 from = join.TransformPoint(new Vector3(0f, 0f, -.25f));
        controller.SetPositionAndRotation(from, Quaternion.LookRotation(join.position - from));
        for (int i = 0; i < 10; i++) yield return null;
        Assert.IsTrue(joinInteractable.isHovered, "El rayo del mando debe apuntar al botón «Unirse».");
        trigger.pressed = true;
        start = Time.realtimeSinceStartup;
        while (Stage(c) == "Invited")
        {
            Assert.Less(Time.realtimeSinceStartup - start, 5f, "El gatillo no seleccionó «Unirse».");
            yield return null;
        }
        trigger.pressed = false;
        interactor.selectInput.bypass = null;
        Assert.IsFalse(Flag(c.meeting, "AutoJoined"), "La reunión debió abrirse por la selección del participante, no automáticamente.");
        Assert.IsFalse(Has("ACTO3_REUNION_UNIDO_AUTOMATICO"));

        // 5. Cierra el Acto 2, empieza el Acto 3 con «Conectando…» y luego Lucía, Andrés y Mateo.
        start = Time.realtimeSinceStartup;
        while (!Flag(c.act2, "Finished"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, 10f, "El Acto 2 no se cerró tras unirse.");
            yield return null;
        }
        Assert.IsTrue(Has("ACTO2_COMPLETADO"));
        Assert.IsTrue(Has("ACTO3_INICIO"), "Debe empezar el Acto 3 tras unirse.");
        Assert.IsTrue(Flag(c.meeting, "CallVisible"), "Debe verse la pantalla de videollamada en la laptop.");
        start = Time.realtimeSinceStartup;
        while ((int)Get(c.meeting, "VisibleParticipants") < 3)
        {
            Assert.Less(Time.realtimeSinceStartup - start, 10f, "No aparecieron los tres participantes. Visibles: " + Get(c.meeting, "VisibleParticipants"));
            yield return null;
        }
        var callRoot = ((MonoBehaviour)c.meeting).transform.Find("Reunion_Videollamada");
        foreach (var name in new[] { "Lucía", "Andrés", "Mateo" })
        {
            var tile = callRoot.Find("Recuadro " + name);
            Assert.IsNotNull(tile, "Falta el recuadro de " + name);
            Assert.IsTrue(tile.gameObject.activeInHierarchy, "El recuadro de " + name + " debe estar visible.");
        }

        // 6. Diálogos originales de Act3_Intro y Act3_Conflicto (texto exacto de Act3.yarn, en orden) y borde del hablante.
        var esperado = YarnNode("Act3_Intro").Concat(YarnNode("Act3_Conflicto")).ToList();
        var vistos = new List<string>();
        var hablantes = new HashSet<string>();
        string lastText = string.Empty;
        float lastChange = Time.realtimeSinceStartup;
        start = Time.realtimeSinceStartup;
        while (!Flag(c.act3, "AwaitingChoice"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, TimeoutSeconds, "El Acto 3 no llegó a las opciones. Vistos: " + string.Join(" || ", vistos));
            string text = LineText();
            if (text != lastText) { lastText = text; lastChange = Time.realtimeSinceStartup; }
            if (Flag(c.runner, "IsDialogueRunning") && !string.IsNullOrEmpty(text) && Time.realtimeSinceStartup - lastChange >= .7f)
            {
                if (vistos.Count == 0 || vistos.Last() != text) vistos.Add(text);
                string who = (string)Get(c.meeting, "CurrentSpeaker");
                if (!string.IsNullOrEmpty(who)) hablantes.Add(who);
                c.nextLine.Invoke(c.runner, null);
                lastChange = Time.realtimeSinceStartup;
            }
            yield return null;
        }
        CollectionAssert.AreEqual(esperado.Select(e => e.text).ToArray(), vistos.Where(v => esperado.Any(e => e.text == v)).ToArray(),
            "Los diálogos del Acto 3 no coinciden con Act3.yarn. Vistos: " + string.Join(" || ", vistos));
        CollectionAssert.IsSubsetOf(new[] { "Lucía", "Andrés", "Mateo" }, hablantes.ToArray(), "El borde de hablante debió encenderse en Lucía, Andrés y Mateo. Observados: " + string.Join(", ", hablantes));

        // 7. Opciones originales A–D y variable OpcionTrabajoEnEquipo.
        var optionsRoot = Inactive("Opciones A-D");
        Assert.IsTrue(optionsRoot != null && optionsRoot.activeInHierarchy, "Deben verse las opciones A–D.");
        foreach (var n in new[] { "opcion_A", "opcion_B", "opcion_C", "opcion_D" })
            Assert.IsNotNull(optionsRoot.transform.Find(n) ?? GameObject.Find(n)?.transform, "Falta " + n);
        Assert.AreEqual(0, CurrentSession().OpcionTrabajoEnEquipo, "Antes de elegir no debe haber nada registrado.");
        Call(c.act3, "Choose", 2); // B
        Assert.AreEqual(2, CurrentSession().OpcionTrabajoEnEquipo, "La opción B debe registrar OpcionTrabajoEnEquipo = 2.");

        // 8. Reacción y cierre del Acto 3: la videollamada termina.
        start = Time.realtimeSinceStartup;
        while (Stage(c) != "Ended")
        {
            Assert.Less(Time.realtimeSinceStartup - start, 90f, "La videollamada no terminó tras el cierre del Acto 3.");
            c.nextLine.Invoke(c.runner, null);
            yield return new WaitForSecondsRealtime(.3f);
        }
        Assert.IsFalse(Flag(c.meeting, "CallVisible"));

        string[] orden = { "ACTO2_RODRIGO_FIN_PARTICIPACION", "ACTO3_NOTIFICACION_REUNION", "ACTO2_COMPLETADO", "ACTO3_INICIO", "ACTO3_REUNION_UNIDO" };
        int prev = -1;
        foreach (var e in orden)
        {
            int idx = Index(e);
            Assert.GreaterOrEqual(idx, 0, "Falta el evento " + e);
            Assert.Greater(idx, prev, "Evento fuera de orden: " + e);
            prev = idx;
        }
        runnerStop(c);
    }

    // ---- Respaldo: si el participante no se une, la reunión se abre sola y no bloquea el avance ----------------------

    [UnityTest, Timeout(900000)]
    public IEnumerator SinUnirse_LaReunionSeAbreSola_YNoBloqueaElAvance()
    {
        var c = new Ctx();
        yield return LlegarAReunionActo2(c);
        c.meeting.GetType().GetField("autoJoinAfter", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(c.meeting, 6f);
        float start = Time.realtimeSinceStartup, nextAdvance = 0f;
        while (!Has("ACTO3_INICIO"))
        {
            Assert.Less(Time.realtimeSinceStartup - start, TimeoutSeconds, "El Acto 3 no empezó solo. Etapa: " + Stage(c));
            if (Time.realtimeSinceStartup >= nextAdvance) { c.nextLine.Invoke(c.runner, null); nextAdvance = Time.realtimeSinceStartup + .3f; }
            yield return null;
        }
        Assert.IsTrue(Flag(c.meeting, "AutoJoined"));
        Assert.IsTrue(Has("ACTO3_REUNION_UNIDO_AUTOMATICO"), "El unirse automático debe quedar registrado para no confundirlo con una decisión.");
        runnerStop(c);
    }

    static void runnerStop(Ctx c)
    {
        // Aislamiento: no dejar un diálogo a medias para la prueba siguiente.
        if (c.runner != null) c.runner.GetType().GetMethod("Stop").Invoke(c.runner, null);
    }
}
