using System.Collections.Generic;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Voz de un personaje: un AudioSource 3D y el nivel de amplitud que guía a CVRSpeechMouth.
    ///
    /// - Reproduce el clip que le entrega VoiceLinePresenter y lo detiene al saltar la línea o al cerrar el diálogo.
    /// - Level devuelve la envolvente precalculada en el instante actual del clip (un float por fotograma,
    ///   sin GetOutputData ni FFT, sin asignaciones): apto para Quest.
    /// - No toca Act1ProfessorMotion ni las Shape Keys directamente: solo avisa a CVRSpeechMouth (BindVoice) y,
    ///   si nadie más estaba haciendo hablar al personaje, llama a SetSpeaking(true/false) por la duración del clip.
    ///   Si un flujo ya lo tenía en modo habla, esa propiedad no se altera.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class CharacterVoice : MonoBehaviour
    {
        static readonly List<CharacterVoice> Enabled = new List<CharacterVoice>(4);

        [Tooltip("Nombre tal como aparece en el .yarn (Miguel, Rodrigo...). No distingue mayúsculas.")]
        [SerializeField] string characterName = "";
        [SerializeField] AudioSource source;
        [SerializeField, Range(0f, 1f)] float volume = 1f;
        [SerializeField] float minDistance = 1.5f;
        [SerializeField] float maxDistance = 15f;
        [Tooltip("Compensa la latencia de salida de audio: la boca lee la envolvente este número de segundos antes.")]
        [SerializeField, Range(0f, .15f)] float outputLatency = .04f;

        CVRSpeechMouth mouth;
        float[] envelope;
        bool playing, ownsSpeaking;

        public string CharacterName => characterName;
        public bool IsBusy => playing;

        /// <summary>Asigna el nombre del personaje cuando el componente se crea por código (los participantes de la videollamada del Acto 3).</summary>
        public void Configure(string name) { characterName = name ?? ""; }

        /// <summary>true mientras suena un clip con envolvente: la boca debe seguir la amplitud en vez del ritmo procedural.</summary>
        public bool IsGuided => playing && envelope != null && source != null && source.isPlaying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Enabled.Clear(); }

        /// <summary>Voz activa de un personaje por nombre, o null si no hay (en ese caso el presenter reproduce en 2D).</summary>
        public static CharacterVoice Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < Enabled.Count; i++)
                if (string.Equals(Enabled[i].characterName, name, System.StringComparison.OrdinalIgnoreCase)) return Enabled[i];
            return null;
        }

        /// <summary>Amplitud 0..1 del clip en este instante (0 si no suena o no tiene envolvente).</summary>
        public float Level
        {
            get
            {
                if (!IsGuided || source.clip == null) return 0f;
                float t = (float)source.timeSamples / source.clip.frequency - outputLatency;
                if (t <= 0f) return 0f;
                float pos = t * VoiceLibrary.EnvelopeRate;
                int i = (int)pos;
                if (i >= envelope.Length - 1) return 0f;
                return Mathf.Lerp(envelope[i], envelope[i + 1], pos - i);
            }
        }

        void Awake()
        {
            if (source == null) source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.priority = 64;
        }

        void OnEnable() { if (!Enabled.Contains(this)) Enabled.Add(this); }

        void OnDisable()
        {
            Enabled.Remove(this);
            Stop();
        }

        void Update()
        {
            if (!playing) return;
            if (source != null && source.isPlaying) return;
            Finish(); // fin natural del clip
        }

        /// <summary>Reproduce un clip. Si el anterior seguía sonando, lo corta.</summary>
        public void Play(AudioClip clip, float[] clipEnvelope)
        {
            if (clip == null || source == null) return;
            bool wasOwning = playing && ownsSpeaking;
            if (source.isPlaying) source.Stop();

            envelope = clipEnvelope;
            source.clip = clip;
            source.volume = volume;
            source.Play();
            playing = true;

            ResolveMouth();
            if (mouth == null) return;
            if (wasOwning) { ownsSpeaking = true; return; }   // continuidad entre líneas seguidas
            ownsSpeaking = !mouth.IsSpeaking;
            if (ownsSpeaking) mouth.SetSpeaking(true);
        }

        /// <summary>Corta el audio y deja la boca a cargo del habla procedural (o en reposo).</summary>
        public void Stop()
        {
            if (source != null && source.isPlaying) source.Stop();
            Finish();
        }

        void Finish()
        {
            playing = false;
            envelope = null;
            if (ownsSpeaking && mouth != null) mouth.SetSpeaking(false);
            ownsSpeaking = false;
        }

        // Mismo criterio que Act1ProfessorMotion.ResolveMouth: reutiliza el CVRSpeechMouth existente o lo añade a la cara.
        void ResolveMouth()
        {
            if (mouth == null) mouth = GetComponentInChildren<CVRSpeechMouth>(true);
            if (mouth == null)
            {
                var face = GetComponentInChildren<CVRFaceExpressions>(true);
                if (face != null) mouth = face.gameObject.AddComponent<CVRSpeechMouth>();
            }
            if (mouth != null) mouth.BindVoice(this);
        }
    }
}
