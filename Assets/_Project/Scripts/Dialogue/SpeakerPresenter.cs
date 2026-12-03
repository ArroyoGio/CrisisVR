using System;
using UnityEngine;
using Yarn.Unity;

namespace CrisisVR
{
    // Presentador de Yarn que no muestra texto: marca a quien habla. En la videollamada enciende el borde
    // del recuadro (Lucía, Andrés, Mateo) y en el aula hace cabecear a Miguel o a Rodrigo.
    public sealed class SpeakerPresenter : DialoguePresenterBase
    {
        [Serializable]
        public struct Speaker
        {
            public string characterName;
            public GameObject highlight;
            public Act1ProfessorMotion motion;
        }

        [SerializeField] Speaker[] speakers = Array.Empty<Speaker>();

        public string CurrentSpeaker { get; private set; }

        // La videollamada del Acto 3 sobre la laptop (Act3MeetingInvite) enciende el recuadro de quien habla.
        public event Action<string> SpeakerChanged;

        // Se dispara al empezar cada línea de Yarn, con su ID («line:xxxxxxx») y quien la dice. Act1GradePaper lo usa para entregar el papel
        // de la nota justo cuando Miguel dice la calificación y para dejar agarrarlo cuando indica que puede volver a su lugar.
        public event Action<string, string> LineStarted;

        public override YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
        {
            SetSpeaker(line.CharacterName);
            LineStarted?.Invoke(line.TextID, line.CharacterName);
            return YarnTask.CompletedTask;
        }

        public override YarnTask OnDialogueStartedAsync() => YarnTask.CompletedTask;

        public override YarnTask OnDialogueCompleteAsync()
        {
            SetSpeaker(null);
            return YarnTask.CompletedTask;
        }

        void SetSpeaker(string characterName)
        {
            CurrentSpeaker = characterName;
            SpeakerChanged?.Invoke(characterName);
            foreach (var speaker in speakers)
            {
                bool speaking = !string.IsNullOrEmpty(characterName)
                    && string.Equals(speaker.characterName, characterName, StringComparison.OrdinalIgnoreCase);
                if (speaker.highlight != null) speaker.highlight.SetActive(speaking);
                if (speaker.motion != null) speaker.motion.SetSpeaking(speaking);
            }
        }
    }
}
