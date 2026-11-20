using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CrisisVR
{
    // Puente entre los MonoBehaviour de los actos y la lógica pura de CrisisVR.Logic.
    // Guarda la sesión activa entre escenas y escribe el reporte en los momentos que fija la guía.
    public static class SessionRuntime
    {
        static SessionRecorder recorder;
        static readonly System.Random Random = new System.Random();

        public static SessionData Current => recorder?.Data;
        public static bool IsFinished => recorder != null && recorder.IsFinished;
        // Ruta del último reporte escrito (se conserva al empezar otra sesión, para quien conduce y las pruebas).
        public static string LastReportPath { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void LogReportFolder()
        {
            // La guía pide escribir la ruta en la consola al iniciar, para copiar el reporte con adb o MQDH.
            Debug.Log("CrisisVR: los reportes se guardan en " + Application.persistentDataPath);
        }

        public static string NewSessionId() => SessionIdFactory.Create(DateTime.Now, Random);

        public static void Begin(string sessionId)
        {
            recorder = new SessionRecorder(sessionId, DateTime.Now, Application.version);
        }

        public static void EnsureSession()
        {
            // Una sesión completa o interrumpida nunca se reutiliza: cada recorrido tiene su propio código y archivo.
            if (recorder != null && !recorder.IsFinished) return;
            if (recorder == null && !string.IsNullOrEmpty(SessionCode.Current))
                Begin(SessionCode.Current);
            else
                SessionCode.NewSession();
        }

        public static void LogEvent(string eventName)
        {
            if (recorder == null) EnsureSession();
            // Tras completar o interrumpir, el registro queda cerrado (p. ej. el evento CIERRE no abre otra sesión).
            if (recorder.IsFinished)
            {
                Debug.Log("SESSION_EVENT (sesión cerrada, no se registra): " + eventName);
                return;
            }
            Debug.Log("SESSION_EVENT: " + recorder.LogEvent(eventName));
        }

        public static void RecordAct1(bool reintento)
        {
            EnsureSession();
            recorder.RecordAct1(reintento);
        }

        public static string CompleteAct1()
        {
            EnsureSession();
            if (!Current.act1Registered)
            {
                Debug.LogError("No se puede cerrar el Acto 1 sin registrar una decisión.");
                return null;
            }
            recorder.CompleteAct1();
            // Reporte de respaldo «En curso»: si la aplicación se cierra a la fuerza, queda lo registrado.
            return WriteReport();
        }

        public static void RecordAct2(int opcion)
        {
            EnsureSession();
            recorder.RecordAct2(opcion);
        }

        public static string CompleteAct2()
        {
            EnsureSession();
            if (!Current.act2Registered)
            {
                Debug.LogError("No se puede cerrar el Acto 2 sin registrar una decisión.");
                return null;
            }
            recorder.CompleteAct2();
            return WriteReport();
        }

        public static void RecordAct3(int opcion)
        {
            EnsureSession();
            recorder.RecordAct3(opcion);
        }

        public static string CompleteAct3()
        {
            EnsureSession();
            if (!Current.act3Registered)
            {
                Debug.LogError("No se puede cerrar el Acto 3 sin registrar una decisión.");
                return null;
            }
            recorder.CompleteAct3();
            return WriteReport();
        }

        // TERMINAR SESIÓN desde la pausa: reporte parcial con estado «Interrumpida».
        public static string Interrupt()
        {
            if (recorder == null || recorder.IsFinished) return LastReportPath;
            recorder.Interrupt();
            return WriteReport();
        }

        public static string WriteReport()
        {
            if (recorder == null) return null;
            LastReportPath = ReportWriter.Write(recorder.Data);
            return LastReportPath;
        }

        // El botón final vuelve a escribir el reporte y compara el archivo cerrado con los datos
        // completos de la sesión antes de permitir que la aplicación salga.
        public static bool ConfirmAndSaveFinalReport(out string path, out string error)
        {
            path = null;
            error = null;
            SessionData data = Current;
            if (data == null)
            {
                error = "No hay una sesión activa para confirmar.";
                return false;
            }

            if (!data.sessionCompleted || data.endReason != SessionData.EndCompleted ||
                !data.act1Registered || !data.act1Completed ||
                !data.act2Registered || !data.act2Completed ||
                !data.act3Registered || !data.act3Completed)
            {
                error = "La sesión todavía no tiene las tres situaciones registradas y completadas.";
                return false;
            }

            string expected = ReportBuilder.Build(data);
            path = WriteReport();
            if (string.IsNullOrEmpty(path))
            {
                error = "No se pudo escribir el reporte descriptivo.";
                return false;
            }

            try
            {
                if (!File.Exists(path))
                {
                    error = "El reporte no aparece en el almacenamiento persistente.";
                    return false;
                }

                string saved = File.ReadAllText(path, new UTF8Encoding(false));
                if (!string.Equals(saved, expected, StringComparison.Ordinal))
                {
                    error = "El reporte guardado no coincide con los registros de la sesión.";
                    return false;
                }
            }
            catch (Exception exception)
            {
                error = "No se pudo confirmar el reporte guardado: " + exception.Message;
                return false;
            }

            return true;
        }
    }
}
