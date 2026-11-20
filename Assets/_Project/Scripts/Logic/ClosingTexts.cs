namespace CrisisVR
{
    // Textos y nombres de evento del cierre de la experiencia (después de la última decisión del Acto 3).
    // Sin dependencias de Unity: las pruebas EditMode comprueban aquí el texto exacto que ve el estudiante.
    // PROPUESTA – VALIDAR CON CLIENTA: redacción del aviso y de la pantalla final (la clienta dictó los textos; se usan tal cual).
    public static class ClosingTexts
    {
        // Aviso que aparece en la laptop cuando termina la videollamada.
        public const string MeetingEnded = "La reunión ha finalizado";

        // Pantalla final de la experiencia.
        public const string Title = "CRISIS VR — Experiencia completada";
        public const string Message = "Gracias por participar. Has completado las tres situaciones de esta experiencia.";
        public const string FinalMessage = "Gracias por participar. La experiencia ha finalizado";
        public const string FinalButtonLabel = "FINALIZAR EXPERIENCIA";

        // Resumen descriptivo de las decisiones registradas. No asigna puntajes ni niveles.
        public static string BuildSummary(SessionData session)
        {
            if (session == null) return "No hay registros disponibles.";

            string act1 = !session.act1Registered
                ? "Sin registro."
                : session.Reintento
                    ? "Elegiste corregir el proyecto."
                    : "No seleccionaste una acción durante el tiempo disponible.";

            string act2 = session.OpcionAdaptabilidad switch
            {
                1 => "Elegiste el plan virtual.",
                2 => "Elegiste mantener el plan presencial.",
                3 => "No seleccionaste una opción durante el tiempo disponible.",
                _ => "Sin registro."
            };

            string act3 = session.OpcionTrabajoEnEquipo >= 1 && session.OpcionTrabajoEnEquipo <= 4
                ? "Elegiste: «" + ReportTexts.Act3OptionText(session.OpcionTrabajoEnEquipo) + "»"
                : "Sin registro.";

            return string.Join("\n",
                "Resumen de las tres situaciones",
                "1. Proyecto: " + act1,
                "2. Modalidad: " + act2,
                "3. Reunión de equipo: " + act3);
        }

        // Panel discreto para quien conduce la sesión (aparece unos segundos después; el estudiante no lo necesita).
        public const string ConductorCaption = "Para quien conduce la sesión";
        public const string NewSessionLabel = "NUEVA SESIÓN";
        public const string ExitLabel = "SALIR";

        // Eventos del registro de sesión. Se anotan ANTES de cerrar el Acto 3: después de CompleteAct3 el registro queda cerrado.
        public const string EventFarewell = "ACTO3_DESPEDIDA";
        public const string EventMeetingEnded = "ACTO3_REUNION_FINALIZADA";

        // Despedida (nodo Act3_Cierre de Act3.yarn): quién habla y qué dice, en orden.
        public static readonly string[] FarewellSpeakers = { "Lucía", "Andrés", "Mateo" };
        public static readonly string[] FarewellLines =
        {
            "Gracias por conectarse. Seguimos por el chat del grupo.",
            "De acuerdo, entonces avanzamos con lo que hemos coordinado.",
            "Está bien, me pongo a trabajar en mi parte.",
        };

        // El estudiante nunca ve puntajes, calificaciones ni diagnósticos: ninguna de estas palabras puede aparecer en lo que se le muestra.
        public static readonly string[] ForbiddenForStudent =
        {
            "puntaje", "puntos", "calificación", "calificaciones", "nota final", "diagnóstico", "evaluación", "resultado", "score", "aprobado", "desaprobado",
        };
    }
}
