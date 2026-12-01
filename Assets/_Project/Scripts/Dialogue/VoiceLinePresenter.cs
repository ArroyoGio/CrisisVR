using System;
using UnityEngine;
using Yarn.Unity;

namespace CrisisVR
{
    /// <summary>
    /// Presentador de Yarn que reproduce la voz de cada línea (archivo local asociado al ID #line: de Yarn).
    ///
    /// - Convive con LinePresenter y SpeakerPresenter: no muestra texto ni marca quién habla.
    /// - Si la línea tiene clip en la VoiceLibrary, lo reproduce en el CharacterVoice del personaje (3D, con boca
    ///   guiada por amplitud). Si no hay CharacterVoice activo, reproduce en 2D sin movimiento de boca.
    /// - Si la línea NO tiene clip, no hace nada: el habla procedural actual (CVRSpeechMouth) sigue igual.
    /// - La línea no se da por terminada hasta que acaba el audio, salvo que el jugador la salte (siguiente línea)
    ///   o el diálogo se detenga; en ambos casos el audio se corta en el acto. HurryUp (mostrar el texto completo)
    ///   no corta la voz.
    /// </summary>
    public sealed class VoiceLinePresenter : DialoguePresenterBase
    {
        [SerializeField] VoiceLibrary library;
        [SerializeField] DialogueRunner runner;
        [Tooltip("Si el personaje no tiene CharacterVoice activo, reproduce igualmente en 2D (sin boca guiada).")]
        [SerializeField] bool fallbackTo2D = true;
        [SerializeField, Range(0f, 1f)] float fallbackVolume = 1f;

        /// <summary>Biblioteca de voces en uso. También la consultan las frases de C# (llamadas de Miguel en Act1ProjectReturn).</summary>
        public VoiceLibrary Library => library;

        AudioSource fallback;
        CharacterVoice active;

        void Awake()
        {
            if (runner == null) runner = GetComponent<DialogueRunner>();
        }

        public override async YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
        {
            StopCurrent();
            if (library == null || line == null) return;
            if (!library.TryGet(line.TextID, out AudioClip clip, out float[] envelope)) return; // sin audio: sigue el modo procedural

            var voice = CharacterVoice.Find(line.CharacterName);
            if (voice != null)
            {
                active = voice;
                voice.Play(clip, envelope);
            }
            else if (fallbackTo2D)
            {
                if (fallback == null)
                {
                    fallback = gameObject.AddComponent<AudioSource>();
                    fallback.playOnAwake = false;
                    fallback.spatialBlend = 0f;
                }
                fallback.clip = clip;
                fallback.volume = fallbackVolume;
                fallback.Play();
            }
            else return;

            try
            {
                // El predicado incluye la petición de siguiente línea y el fin del diálogo, de modo que esta tarea
                // nunca puede retener el avance aunque el token no se observe a tiempo.
                await YarnTask.WaitUntil(
                    () => !IsPlayingNow() || token.IsNextLineRequested || (runner != null && !runner.IsDialogueRunning),
                    token.NextLineToken);
            }
            catch (OperationCanceledException) { }

            if (IsPlayingNow()) StopCurrent();
        }

        public override YarnTask OnDialogueStartedAsync() => YarnTask.CompletedTask;

        public override YarnTask OnDialogueCompleteAsync()
        {
            StopCurrent();
            return YarnTask.CompletedTask;
        }

        bool IsPlayingNow()
        {
            if (active != null) return active.IsBusy;
            return fallback != null && fallback.isPlaying;
        }

        void StopCurrent()
        {
            if (active != null) { active.Stop(); active = null; }
            if (fallback != null && fallback.isPlaying) fallback.Stop();
        }

        void OnDisable() { StopCurrent(); }
    }
}
