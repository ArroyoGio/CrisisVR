#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace CrisisVR.EditorTools
{
    /// <summary>
    /// LAB 15 – Testing en PC (Editor, Play Mode, escena Acto1).
    ///   RunInput()            Ejercicio 1: pruebas de input (teclado/mouse) inyectando eventos reales del Input System.
    ///   RunPresets()          Ejercicio 2: Low/Medium/High/Ultra, 60 s por preset, FPS/frame time/draw calls/memoria + captura.
    ///   RunResolutions(q)     Ejercicio 2: 1080p / 1440p / 4K (tamaño fijo del Game view) con el preset q.
    ///   RunKpi()              Ejercicio 3: ANTES / DESPUÉS de una mejora en memoria (se restaura al terminar) + repetición de ANTES.
    /// Solo cambia estado en memoria y lo restaura. Salidas: Docs/evidence/Lab15.
    /// OJO: son métricas del Editor en PC (Windows), NO del Meta Quest 3 ni de un build.
    /// </summary>
    public static class Lab15Benchmark
    {
        const string OutDir = "Docs/evidence/Lab15";
        const int Warmup = 40;
        static string Root() { return Path.GetDirectoryName(Application.dataPath); }
        static string OutPath(params string[] p) { var d = Path.Combine(Root(), OutDir); Directory.CreateDirectory(Path.Combine(d, "shots")); return Path.Combine(new[] { d }.Concat(p).ToArray()); }

        // ---------- estado común ----------
        public static string Status = "idle";
        static Stack<IEnumerator> stack = new Stack<IEnumerator>();
        static string mode;
        static Camera cam; static Transform origin, camT, lc, rc; static CharacterController cc; static bool origCc;
        static Vector3 origPos; static Quaternion origRot; static Vector3 seatPos; static float seatYaw;
        static Keyboard kb; static Mouse ms; static XRInteractionSimulator sim; static AxisControl trigR;
        static InputSettings.EditorInputBehaviorInPlayMode prevEditorBehavior; static InputSettings.BackgroundBehavior prevBackground;
        static int prevVsync, prevTarget, prevQuality; static int errCount;
        static object prevGameViewIndex; static object gameViewObj;

        static void Log(string s) { Status = s; Debug.Log("[LAB15] " + s); }
        static void OnLog(string c, string st, LogType t) { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) errCount++; }

        public static void RunInput() { Start("input", InputRoutine()); }
        public static void RunPresets() { Start("presets", PresetsRoutine()); }
        public static void RunResolutions(int quality) { Start("res", ResRoutine(quality)); }
        public static void RunKpi() { Start("kpi", KpiRoutine()); }

        static void Start(string m, IEnumerator r)
        {
            if (!EditorApplication.isPlaying) { Log("ERROR: entra a Play Mode primero."); return; }
            if (mode != null) { Log("ERROR: ya hay una fase en curso: " + mode); return; }
            cam = Camera.main; var go = GameObject.Find("Acto1 XR Origin");
            if (cam == null || go == null) { Log("ERROR: falta Main Camera o Acto1 XR Origin."); return; }
            mode = m; origin = go.transform; camT = cam.transform; cc = go.GetComponent<CharacterController>();
            lc = GameObject.Find("Left Controller").transform; rc = GameObject.Find("Right Controller").transform;
            origPos = origin.position; origRot = origin.rotation; origCc = cc != null && cc.enabled;
            var seat = GameObject.Find("Spawn_Participante");
            seatPos = seat != null ? seat.transform.position : origPos; seatYaw = seat != null ? seat.transform.eulerAngles.y : 0f;
            kb = Keyboard.current; ms = Mouse.current; sim = UnityEngine.Object.FindAnyObjectByType<XRInteractionSimulator>();
            trigR = null;
            foreach (var d in InputSystem.devices)
                if (d.GetType().Name == "XRSimulatedController" && d.usages.Any(u => u.ToString() == "RightHand")) trigR = d.TryGetChildControl<AxisControl>("trigger");
            var s = InputSystem.settings;
            prevEditorBehavior = s.editorInputBehaviorInPlayMode; prevBackground = s.backgroundBehavior;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            prevVsync = QualitySettings.vSyncCount; prevTarget = Application.targetFrameRate; prevQuality = QualitySettings.GetQualityLevel();
            errCount = 0; Application.logMessageReceived += OnLog;
            stack.Clear(); stack.Push(r);
            EditorApplication.update += Tick;
            Log("Fase '" + m + "' iniciada.");
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { Finish(false, "Play Mode terminó antes de acabar."); return; }
            try
            {
                if (kb != null && !kb.enabled) InputSystem.EnableDevice(kb);
                if (ms != null && !ms.enabled) InputSystem.EnableDevice(ms);
                if (!Step()) Finish(true, "OK");
            }
            catch (Exception e) { Finish(false, e.ToString()); }
        }

        static bool Step()
        {
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (top.MoveNext())
                {
                    var inner = top.Current as IEnumerator;
                    if (inner != null) { stack.Push(inner); continue; }
                    return true;
                }
                stack.Pop();
            }
            return false;
        }

        static IEnumerator Wait(int n) { for (int i = 0; i < n; i++) yield return null; }

        static void Finish(bool ok, string msg)
        {
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
            try
            {
                ReleaseAll();
                if (origin != null) { origin.position = origPos; origin.rotation = origRot; }
                if (cc != null) cc.enabled = origCc;
                var s = InputSystem.settings; s.editorInputBehaviorInPlayMode = prevEditorBehavior; s.backgroundBehavior = prevBackground;
                QualitySettings.SetQualityLevel(prevQuality, true); QualitySettings.vSyncCount = prevVsync; Application.targetFrameRate = prevTarget;
                RestoreGameView();
                Time.timeScale = 1f;
            }
            catch (Exception e) { Debug.LogWarning("[LAB15] restauración parcial: " + e.Message); }
            try { WriteOutputs(ok, msg); } catch (Exception e) { Debug.LogError("[LAB15] error al escribir: " + e); }
            var m = mode; mode = null;
            Log("Fase '" + m + "' terminada. ok=" + ok + " " + msg);
        }

        // ---------- utilidades de input ----------
        static void Keys(params Key[] k) { InputSystem.QueueStateEvent(kb, new KeyboardState(k)); }
        static void SendMouse(Vector2 pos, Vector2 delta, bool left, bool right, Vector2 scroll)
        {
            var st = new MouseState { position = pos, delta = delta, scroll = scroll };
            if (left) st = st.WithButton(MouseButton.Left);
            if (right) st = st.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(ms, st);
        }
        static Vector2 Center() { return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f); }
        static void ReleaseAll()
        {
            if (kb != null) InputSystem.QueueStateEvent(kb, new KeyboardState());
            if (ms != null) InputSystem.QueueStateEvent(ms, new MouseState { position = Center() });
        }
        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }
        static float Pitch() { var x = camT.eulerAngles.x; return x > 180f ? x - 360f : x; }

        // ---------- Ejercicio 1: input ----------
        class Row { public string id, name, expected, observed, result, bug, rec; }
        static List<Row> inputRows = new List<Row>();
        static float peakTrig; static float maxFrameMs;

        struct Snap { public Vector3 cam, rc, lc, fwd, right; public Quaternion rcRot; public float yaw, pitch; public bool paused; public float peakTrig; }
        static Snap Take()
        {
            var par = camT.parent != null ? camT.parent : camT;
            return new Snap { cam = camT.position, rc = rc.position, lc = lc.position, rcRot = rc.rotation, yaw = camT.eulerAngles.y, pitch = Pitch(), paused = GamePause.IsPaused, peakTrig = peakTrig, fwd = Flat(par.forward).normalized, right = Flat(par.right).normalized };
        }

        static void Add(string id, string name, string expected, string observed, bool ok, string bug, string rec)
        {
            inputRows.Add(new Row { id = id, name = name, expected = expected, observed = observed, result = ok ? "OK" : "Falla", bug = ok ? "—" : bug, rec = ok ? "—" : rec });
            Log(id + " " + (ok ? "OK" : "FALLA") + " | " + observed);
        }

        static IEnumerator Drive(Action<int> per, int frames)
        {
            peakTrig = 0f; maxFrameMs = 0f;
            for (int i = 0; i < frames; i++)
            {
                per(i);
                yield return null;
                if (trigR != null) peakTrig = Mathf.Max(peakTrig, trigR.ReadValue());
                maxFrameMs = Mathf.Max(maxFrameMs, Time.unscaledDeltaTime * 1000f);
            }
            ReleaseAll();
            yield return Wait(8);
        }

        static IEnumerator Case(string id, string name, string expected, Action<int> per, int frames, Func<Snap, Snap, KeyValuePair<bool, string>> eval, string bug, string rec)
        {
            yield return Wait(4);
            var a = Take();
            yield return Drive(per, frames);
            var b = Take();
            var r = eval(a, b);
            Add(id, name, expected, r.Value, r.Key, bug, rec);
        }

        static KeyValuePair<bool, string> R(bool ok, string s) { return new KeyValuePair<bool, string>(ok, s); }

        static IEnumerator InputRoutine()
        {
            inputRows.Clear();
            if (cc != null) cc.enabled = false;
            yield return Wait(20);
            string f(float v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }

            yield return Case("CP-01", "W: avanzar (mantener 30 cuadros)", "La cámara avanza hacia el frente del jugador", i => { if (i == 0) Keys(Key.W); }, 30,
                (a, b) => { var d = Flat(b.cam - a.cam); float fw = Vector3.Dot(d, a.fwd); return R(fw > 0.05f, "Δ frontal = " + f(fw) + " m (|Δ| = " + f(d.magnitude) + " m)"); }, "Crítico", "Revisar el mapeo de W en el simulador");
            yield return Case("CP-02", "S: retroceder", "La cámara retrocede", i => { if (i == 0) Keys(Key.S); }, 30,
                (a, b) => { var d = Flat(b.cam - a.cam); float fw = Vector3.Dot(d, a.fwd); return R(fw < -0.05f, "Δ frontal = " + f(fw) + " m"); }, "Crítico", "Revisar el mapeo de S");
            yield return Case("CP-03", "A: desplazamiento lateral izquierdo", "La cámara se desplaza a la izquierda", i => { if (i == 0) Keys(Key.A); }, 30,
                (a, b) => { var d = Flat(b.cam - a.cam); float lat = Vector3.Dot(d, a.right); return R(lat < -0.05f, "Δ lateral = " + f(lat) + " m"); }, "Crítico", "Revisar el mapeo de A");
            yield return Case("CP-04", "D: desplazamiento lateral derecho", "La cámara se desplaza a la derecha", i => { if (i == 0) Keys(Key.D); }, 30,
                (a, b) => { var d = Flat(b.cam - a.cam); float lat = Vector3.Dot(d, a.right); return R(lat > 0.05f, "Δ lateral = " + f(lat) + " m"); }, "Crítico", "Revisar el mapeo de D");
            yield return Case("CP-05", "W + D a la vez (diagonal)", "Avanza y se desplaza a la derecha simultáneamente", i => { if (i == 0) Keys(Key.W, Key.D); }, 30,
                (a, b) => { var d = Flat(b.cam - a.cam); float fw = Vector3.Dot(d, a.fwd), lat = Vector3.Dot(d, a.right); return R(fw > 0.05f && lat > 0.05f, "Δ frontal = " + f(fw) + " m, Δ lateral = " + f(lat) + " m"); }, "No crítico", "Normalizar la velocidad en diagonal");
            yield return Case("CP-06", "Q: bajar altura de la cabeza", "La cámara baja", i => { if (i == 0) Keys(Key.Q); }, 30,
                (a, b) => { float dy = b.cam.y - a.cam.y; return R(dy < -0.05f, "Δ altura = " + f(dy) + " m"); }, "No crítico", "Revisar mapeo de Q");
            yield return Case("CP-07", "E: subir altura de la cabeza", "La cámara sube", i => { if (i == 0) Keys(Key.E); }, 30,
                (a, b) => { float dy = b.cam.y - a.cam.y; return R(dy > 0.05f, "Δ altura = " + f(dy) + " m"); }, "No crítico", "Revisar mapeo de E");
            yield return Case("CP-08", "Flecha izquierda: girar la vista", "La vista gira a la izquierda", i => { if (i == 0) Keys(Key.LeftArrow); }, 30,
                (a, b) => { float dy = Mathf.DeltaAngle(a.yaw, b.yaw); return R(dy < -5f, "Δ giro = " + f(dy) + "°"); }, "No crítico", "Revisar mapeo de flechas");
            yield return Case("CP-09", "Flecha arriba: inclinar la vista", "La vista cambia de inclinación (pitch)", i => { if (i == 0) Keys(Key.UpArrow); }, 30,
                (a, b) => { float dp = b.pitch - a.pitch; return R(Mathf.Abs(dp) > 2f, "Δ inclinación = " + f(dp) + "° (cámara) | Δ pos. mando der. = " + f((b.rc - a.rc).magnitude) + " m"); }, "No crítico", "Revisar que las flechas arriba/abajo inclinen la vista");
            yield return Case("CP-10", "Mouse: botón derecho + mover a la derecha", "La vista gira con el movimiento del mouse", i => SendMouse(Center(), new Vector2(30f, 0f), false, true, Vector2.zero), 30,
                (a, b) => { float dy = Mathf.DeltaAngle(a.yaw, b.yaw); return R(Mathf.Abs(dy) > 2f, "Δ giro = " + f(dy) + "° con 30 cuadros de delta (30,0)"); }, "No crítico", "Revisar el mouse look del simulador");

            // CP-11 sensibilidad 0.5x / 2.0x
            {
                yield return Wait(4);
                float baseSens = sim.rotateYSensitivity, baseX = sim.rotateXSensitivity;
                float[] mult = { 0.5f, 2.0f }; float[] dyaw = new float[2];
                for (int k = 0; k < 2; k++)
                {
                    sim.rotateYSensitivity = baseSens * mult[k]; sim.rotateXSensitivity = baseX * mult[k];
                    var a = Take();
                    yield return Drive(i => SendMouse(Center(), new Vector2(30f, 0f), false, true, Vector2.zero), 20);
                    dyaw[k] = Mathf.Abs(Mathf.DeltaAngle(a.yaw, Take().yaw));
                }
                sim.rotateYSensitivity = baseSens; sim.rotateXSensitivity = baseX;
                float ratio = dyaw[0] > 0.01f ? dyaw[1] / dyaw[0] : 0f;
                Add("CP-11", "Sensibilidad del mouse 0.5x vs 2.0x", "El giro con 2.0x es ≈4 veces el de 0.5x", "Giro 0.5x = " + f(dyaw[0]) + "°, 2.0x = " + f(dyaw[1]) + "° (razón " + f(ratio) + ")", ratio > 3f && ratio < 5f, "No crítico", "Exponer la sensibilidad en el menú de opciones");
            }

            yield return Case("CP-12", "Click izquierdo (gatillo del mando derecho)", "El gatillo simulado se presiona (>0.5)", i => SendMouse(Center(), Vector2.zero, true, false, Vector2.zero), 10,
                (a, b) => R(b.peakTrig > 0.5f, "Pico del gatillo = " + f(b.peakTrig)), "Crítico", "Revisar el click del simulador / el mapeo del gatillo");
            yield return Case("CP-13", "Rueda del mouse (scroll)", "Cambia la pose del mando derecho", i => SendMouse(Center(), Vector2.zero, false, false, new Vector2(0f, 120f)), 10,
                (a, b) => { float dp = (b.rc - a.rc).magnitude, dr = Quaternion.Angle(a.rcRot, b.rcRot); return R(dp > 0.002f || dr > 0.5f, "Δ pos. = " + f(dp) + " m, Δ rot. = " + f(dr) + "°"); }, "No crítico", "Documentar/ajustar el uso del scroll");
            yield return Case("CP-14", "Space: acción rápida (gatillo)", "El gatillo simulado se activa", i => { if (i == 0) Keys(Key.Space); }, 12,
                (a, b) => R(b.peakTrig > 0.5f, "Pico del gatillo = " + f(b.peakTrig)), "No crítico", "Revisar la acción rápida activa");
            yield return Case("CP-15", "Shift + W (acciones del dispositivo izquierdo)", "Se mueve el mando izquierdo de forma distinta al cuerpo", i => { if (i == 0) Keys(Key.LeftShift, Key.W); }, 30,
                (a, b) => { var dc = b.cam - a.cam; var dl = b.lc - a.lc; float diff = (dl - dc).magnitude; return R(diff > 0.02f, "|Δ mando izq. − Δ cámara| = " + f(diff) + " m (cámara " + f(dc.magnitude) + " m)"); }, "No crítico", "Documentar el uso de Shift en la guía de controles");

            // CP-16 Tab
            {
                yield return Wait(4);
                bool before = sim.manipulatingFPS;
                yield return Drive(i => { if (i == 0) Keys(Key.Tab); }, 4);
                bool after = sim.manipulatingFPS;
                int guard = 0;
                while (sim.manipulatingFPS != before && guard++ < 8) yield return Drive(i => { if (i == 0) Keys(Key.Tab); }, 4);
                Add("CP-16", "Tab: cambiar dispositivo manipulado", "Cambia el modo/dispositivo manipulado", "FPS antes = " + before + ", después = " + after + " (restaurado en " + guard + " pulsaciones extra)", before != after, "No crítico", "Mostrar el dispositivo activo en pantalla");
            }

            // CP-17 Esc
            {
                yield return Wait(4);
                int menus = UnityEngine.Object.FindObjectsByType<PauseMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                var a = Take();
                yield return Drive(i => { if (i == 0) Keys(Key.Escape); }, 6);
                var b = Take();
                bool paused = b.paused; if (paused) { yield return Drive(i => { if (i == 0) Keys(Key.Escape); }, 6); }
                Add("CP-17", "Esc: pausar la sesión", "Se abre el menú de pausa (GamePause.IsPaused = true)", "IsPaused = " + paused + "; PauseMenu en la escena Acto1 = " + menus + " (Act1 y Tutorial sí lo tienen)", paused, "No crítico", "Agregar el PauseMenu a la escena Acto1 (hoy solo está en Act1 y Tutorial)");
            }

            // Casos edge
            {
                yield return Wait(4);
                bool allThree = false; var a = Take();
                yield return Drive(i => { if (i == 0) Keys(Key.W, Key.LeftShift, Key.Space); if (i == 10) allThree = kb.wKey.isPressed && kb.leftShiftKey.isPressed && kb.spaceKey.isPressed; }, 30);
                var b = Take(); float fw = Vector3.Dot(Flat(b.cam - a.cam), a.fwd);
                Add("CE-01", "Key ghosting: W + Shift + Space a la vez", "Se registran las 3 teclas y el avance continúa", "3 teclas activas en el mismo cuadro = " + allThree + "; Δ frontal = " + f(fw) + " m. Nota: el ghosting físico depende del teclado y no se puede reproducir por software.", allThree && fw > 0.05f, "Crítico", "Evitar combinaciones de 3 teclas en controles críticos (p. ej. reasignar a Q)");
            }
            {
                yield return Wait(4);
                int e0 = errCount; var a = Take();
                yield return Drive(i => SendMouse(Center(), Vector2.zero, i % 2 == 0, false, Vector2.zero), 60);
                float mx = maxFrameMs; var b = Take(); float trigNow = trigR != null ? trigR.ReadValue() : -1f;
                Add("CE-02", "Spam de clicks izquierdos (30 clicks en 60 cuadros)", "Sin errores, sin lag y sin gatillo atascado", "Errores de consola = " + (errCount - e0) + "; frame time máx. = " + f(mx) + " ms; gatillo al soltar = " + f(trigNow), (errCount - e0) == 0 && mx < 100f && trigNow < 0.1f, "No crítico", "Añadir antirrebote a las acciones repetibles");
            }
            {
                yield return Wait(4);
                int e0 = errCount; var a = Take(); float ts = Time.timeScale;
                var outside1 = new Vector2(-400f, -400f); var outside2 = new Vector2(Screen.width + 400f, Screen.height + 400f);
                yield return Drive(i => SendMouse(i < 15 ? outside1 : outside2, new Vector2(i % 2 == 0 ? 20f : -20f, 0f), false, i % 5 == 0, Vector2.zero), 30);
                var b = Take();
                bool stable = !b.paused && Time.timeScale == ts && (errCount - e0) == 0;
                Add("CE-03", "Mouse fuera de la ventana (posiciones fuera del Game view)", "No se pausa, no hay errores y no se bloquea el cursor", "Errores = " + (errCount - e0) + "; pausado = " + b.paused + "; Cursor.lockState = " + Cursor.lockState + "; Cursor.visible = " + Cursor.visible + ". Nota: el comportamiento del cursor del SO fuera de la ventana solo se confirma en un build en modo Windowed.", stable, "No crítico", "Confinar el cursor (Cursor.lockState = Confined) en modo Windowed");
            }
            ReleaseAll();
        }

        // ---------- mediciones ----------
        class Run
        {
            public string label, kind; public int quality; public int w, h; public float seconds; public int bugs; public string shot;
            public List<float> ms = new List<float>(), cpu = new List<float>(), gpu = new List<float>();
            public List<float> batches = new List<float>(), draw = new List<float>(), setpass = new List<float>(), tris = new List<float>(), verts = new List<float>(), shadow = new List<float>();
            public List<float> memTotal = new List<float>(), memGfx = new List<float>(), memSys = new List<float>();
        }
        static List<Run> runs = new List<Run>();

        static void PoseAt(float u)
        {
            // Recorrido fijo: barrido de 720° de yaw en el asiento del participante (aula).
            if (cc != null) cc.enabled = false;
            origin.position = seatPos; origin.rotation = Quaternion.Euler(0f, seatYaw + u * 720f, 0f);
        }

        static IEnumerator Measure(Run r, float seconds, string shotName)
        {
            r.seconds = seconds; int e0 = errCount;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            r.w = Screen.width; r.h = Screen.height;
            for (int i = 0; i < Warmup; i++) { PoseAt(0f); yield return null; }
            ProfilerRecorder mTot = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            ProfilerRecorder mGfx = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            ProfilerRecorder mSys = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            float t0 = Time.realtimeSinceStartup, lastMem = -10f; var ft = new FrameTiming[1];
            while (true)
            {
                float t = Time.realtimeSinceStartup - t0; if (t >= seconds) break;
                PoseAt(t / seconds);
                FrameTimingManager.CaptureFrameTimings();
                r.ms.Add(Time.unscaledDeltaTime * 1000f);
                r.batches.Add(UnityStats.batches); r.draw.Add(UnityStats.drawCalls); r.setpass.Add(UnityStats.setPassCalls);
                r.tris.Add(UnityStats.triangles); r.verts.Add(UnityStats.vertices); r.shadow.Add(UnityStats.shadowCasters);
                if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { r.cpu.Add((float)ft[0].cpuFrameTime); r.gpu.Add((float)ft[0].gpuFrameTime); }
                if (t - lastMem >= 1f)
                {
                    lastMem = t;
                    if (mTot.Valid) r.memTotal.Add(mTot.LastValue / 1048576f);
                    if (mGfx.Valid) r.memGfx.Add(mGfx.LastValue / 1048576f);
                    if (mSys.Valid) r.memSys.Add(mSys.LastValue / 1048576f);
                }
                yield return null;
            }
            mTot.Dispose(); mGfx.Dispose(); mSys.Dispose();
            r.bugs = errCount - e0;
            if (!string.IsNullOrEmpty(shotName))
            {
                PoseAt(0f); yield return Wait(10);
                var file = OutPath("shots", shotName + ".png"); ScreenCapture.CaptureScreenshot(file); r.shot = "shots/" + shotName + ".png";
                yield return Wait(8);
            }
            runs.Add(r);
            Log(r.kind + " " + r.label + ": n=" + r.ms.Count + " fps(mediana)=" + (1000f / Median(r.ms)).ToString("0.0", CultureInfo.InvariantCulture) + " draw=" + Median(r.draw).ToString("0", CultureInfo.InvariantCulture));
        }

        static IEnumerator PresetsRoutine()
        {
            runs.Clear(); SetGameViewSize(1920, 1080); yield return Wait(15);
            int[] lv = { 1, 2, 3, 5 };
            foreach (var q in lv)
            {
                QualitySettings.SetQualityLevel(q, true); yield return Wait(10);
                yield return Measure(new Run { label = QualitySettings.names[q], kind = "preset", quality = q }, 60f, "preset_" + QualitySettings.names[q].Replace(" ", ""));
            }
        }

        static IEnumerator ResRoutine(int q)
        {
            runs.Clear(); QualitySettings.SetQualityLevel(q, true);
            var sizes = new[] { new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3840, 2160) };
            foreach (var s in sizes)
            {
                SetGameViewSize(s.x, s.y); yield return Wait(20);
                yield return Measure(new Run { label = s.x + "x" + s.y, kind = "resolution", quality = q }, 30f, "res_" + s.y + "p");
            }
        }

        static object Prop(object o, string n) { var p = o.GetType().GetProperty(n, BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic); return p != null ? p.GetValue(o, null) : null; }
        static void SetProp(object o, string n, object v) { var p = o.GetType().GetProperty(n, BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic); if (p == null || !p.CanWrite) throw new Exception("Propiedad no escribible: " + n); p.SetValue(o, v, null); }

        static IEnumerator KpiRoutine()
        {
            runs.Clear(); SetGameViewSize(1920, 1080); yield return Wait(15);
            QualitySettings.SetQualityLevel(5, true); yield return Wait(15);
            var rp = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            bool oDyn = (bool)Prop(rp, "supportsDynamicBatching"); int oLights = (int)Prop(rp, "maxAdditionalLightsCount"); object oRes = Prop(rp, "additionalLightsShadowmapResolution");
            Log("URP medido: " + rp.name + " dyn=" + oDyn + " lucesPorObjeto=" + oLights + " resShadowAdic=" + oRes);
            yield return Measure(new Run { label = "ANTES", kind = "kpi", quality = 5 }, 60f, "kpi_antes");
            try { SetProp(rp, "supportsDynamicBatching", true); SetProp(rp, "maxAdditionalLightsCount", 2); SetProp(rp, "additionalLightsShadowmapResolution", Enum.ToObject(oRes.GetType(), 512)); } catch (Exception e) { Debug.LogError("[LAB15] no se pudo aplicar la mejora: " + e.Message); }
            yield return Wait(30);
            yield return Measure(new Run { label = "DESPUES", kind = "kpi", quality = 5 }, 60f, "kpi_despues");
            SetProp(rp, "supportsDynamicBatching", oDyn); SetProp(rp, "maxAdditionalLightsCount", oLights); SetProp(rp, "additionalLightsShadowmapResolution", oRes);
            yield return Wait(30);
            yield return Measure(new Run { label = "ANTES_REPETICION", kind = "kpi", quality = 5 }, 60f, null);
        }

        // ---------- Game view ----------
        static void SetGameViewSize(int w, int h)
        {
            var asm = typeof(UnityEditor.Editor).Assembly;
            var gvType = asm.GetType("UnityEditor.GameView");
            var gv = Resources.FindObjectsOfTypeAll(gvType).FirstOrDefault();
            if (gv == null) throw new Exception("No hay Game view abierto.");
            var sizesType = asm.GetType("UnityEditor.GameViewSizes");
            var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var inst = single.GetProperty("instance").GetValue(null, null);
            var group = sizesType.GetMethod("GetGroup").Invoke(inst, new object[] { 0 });
            var gType = group.GetType();
            int count = (int)gType.GetMethod("GetTotalCount").Invoke(group, null);
            var sizeProp = gv.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (gameViewObj == null) { gameViewObj = gv; prevGameViewIndex = sizeProp.GetValue(gv, null); }
            int idx = -1;
            for (int i = 0; i < count; i++)
            {
                var s = gType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                int sw = (int)Prop(s, "width"), sh = (int)Prop(s, "height"); var st = Prop(s, "sizeType").ToString();
                if (sw == w && sh == h && st == "FixedResolution") { idx = i; break; }
            }
            if (idx < 0)
            {
                var gvsType = asm.GetType("UnityEditor.GameViewSize"); var enumType = asm.GetType("UnityEditor.GameViewSizeType");
                var size = Activator.CreateInstance(gvsType, Enum.ToObject(enumType, 1), w, h, "LAB15 " + w + "x" + h);
                gType.GetMethod("AddCustomSize").Invoke(group, new object[] { size });
                idx = count;
            }
            sizeProp.SetValue(gv, idx, null);
            ((EditorWindow)gv).Repaint();
        }

        static void RestoreGameView()
        {
            if (gameViewObj == null) return;
            var sizeProp = gameViewObj.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            sizeProp.SetValue(gameViewObj, prevGameViewIndex, null); gameViewObj = null;
        }

        // ---------- estadística y salida ----------
        static float Median(List<float> l) { if (l.Count == 0) return 0f; var s = l.OrderBy(x => x).ToList(); int n = s.Count; return n % 2 == 1 ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) / 2f; }
        static float Pct(List<float> l, float p) { if (l.Count == 0) return 0f; var s = l.OrderBy(x => x).ToList(); return s[Mathf.Clamp(Mathf.CeilToInt(s.Count * p) - 1, 0, s.Count - 1)]; }
        static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        static string Q(string s) { return "\"" + (s ?? "").Replace("\"", "\"\"") + "\""; }

        static void WriteOutputs(bool ok, string msg)
        {
            if (inputRows.Count > 0 && mode == "input")
            {
                var sb = new StringBuilder(); sb.AppendLine("id,caso,esperado,observado,resultado,tipo_bug,recomendacion");
                foreach (var r in inputRows) sb.AppendLine(string.Join(",", new[] { r.id, Q(r.name), Q(r.expected), Q(r.observed), r.result, r.bug, Q(r.rec) }));
                File.WriteAllText(OutPath("lab15_input.csv"), sb.ToString(), new UTF8Encoding(false));
            }
            if (runs.Count > 0 && mode != "input")
            {
                var sb = new StringBuilder();
                sb.AppendLine("kind,label,quality,w,h,seconds,n,fps_median,fps_mean,ms_median,ms_p95,ms_p99,ms_max,cpu_ms_median,cpu_ms_p95,gpu_ms_median,batches_median,drawcalls_median,setpass_median,triangles_median,vertices_median,shadowcasters_median,mem_total_MB_median,mem_gfx_MB_median,mem_sys_MB_median,errors,shot");
                foreach (var r in runs)
                {
                    float fpsMed = 1000f / Median(r.ms), fpsMean = r.ms.Count / (r.ms.Sum() / 1000f);
                    sb.AppendLine(string.Join(",", new[] { r.kind, r.label, r.quality.ToString(), r.w.ToString(), r.h.ToString(), F(r.seconds), r.ms.Count.ToString(), F(fpsMed), F(fpsMean), F(Median(r.ms)), F(Pct(r.ms, 0.95f)), F(Pct(r.ms, 0.99f)), F(r.ms.Max()), F(Median(r.cpu)), F(Pct(r.cpu, 0.95f)), F(Median(r.gpu)), F(Median(r.batches)), F(Median(r.draw)), F(Median(r.setpass)), F(Median(r.tris)), F(Median(r.verts)), F(Median(r.shadow)), F(Median(r.memTotal)), F(Median(r.memGfx)), F(Median(r.memSys)), r.bugs.ToString(), r.shot ?? "" }));
                }
                File.WriteAllText(OutPath("lab15_" + mode + ".csv"), sb.ToString(), new UTF8Encoding(false));
            }
            var env = new StringBuilder();
            env.AppendLine("LAB15 – entorno (fase " + mode + ")");
            env.AppendLine("Fecha: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | resultado: ok=" + ok + " " + msg);
            env.AppendLine("Unity: " + Application.unityVersion + " | Target: " + EditorUserBuildSettings.activeBuildTarget + " | MEDIDO EN EDITOR (Play Mode), no en build ni en Quest");
            env.AppendLine("CPU: " + SystemInfo.processorType + " (" + SystemInfo.processorCount + " hilos) | GPU: " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsMemorySize + " MB) | API: " + SystemInfo.graphicsDeviceType + " | RAM: " + SystemInfo.systemMemorySize + " MB | " + SystemInfo.operatingSystem);
            env.AppendLine("Escena: " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().path + " | Calidad original restaurada: " + QualitySettings.names[prevQuality] + " | vSync original=" + prevVsync);
            env.AppendLine("Recorrido de medición: barrido de 720° de yaw en el asiento del participante (Spawn_Participante), 60 s por preset, " + Warmup + " cuadros de calentamiento, vSync=0, targetFrameRate=-1.");
            File.WriteAllText(OutPath("lab15_entorno_" + mode + ".txt"), env.ToString(), new UTF8Encoding(false));
        }
    }
}
#endif
