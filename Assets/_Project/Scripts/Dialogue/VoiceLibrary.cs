using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Tabla ID de línea de Yarn (#line:xxxxxxx) -> clip de voz local + envolvente de amplitud precalculada.
    /// Se genera desde el menú CrisisVR/Voces/Reconstruir VoiceLibrary (VoiceLibraryBuilder) a partir de los
    /// archivos OGG de Assets/_Project/Audio/Voces. En ejecución no hay red ni decodificación: solo una búsqueda
    /// en diccionario por línea y la lectura de un float por fotograma (ver CharacterVoice.Level).
    /// </summary>
    [CreateAssetMenu(menuName = "CrisisVR/Voice Library", fileName = "VoiceLibrary")]
    public sealed class VoiceLibrary : ScriptableObject
    {
        /// <summary>Muestras de envolvente por segundo (RMS cada 20 ms).</summary>
        public const float EnvelopeRate = 50f;

        [Serializable]
        public struct Entry
        {
            [Tooltip("ID de línea de Yarn, p. ej. line:0a18b5e.")]
            public string lineId;
            public string character;
            public AudioClip clip;
            [Tooltip("Amplitud normalizada 0..1 a EnvelopeRate muestras/s. Guía la apertura de la boca.")]
            public float[] envelope;
        }

        [SerializeField] Entry[] entries = Array.Empty<Entry>();

        Dictionary<string, int> index;

        public int Count => entries != null ? entries.Length : 0;

        /// <summary>Busca el clip de una línea. Devuelve false si todavía no tiene audio (el habla procedural sigue igual).</summary>
        public bool TryGet(string lineId, out AudioClip clip, out float[] envelope)
        {
            clip = null; envelope = null;
            if (string.IsNullOrEmpty(lineId) || entries == null) return false;
            if (index == null) BuildIndex();
            if (!index.TryGetValue(lineId, out int i)) return false;
            clip = entries[i].clip;
            envelope = entries[i].envelope;
            return clip != null;
        }

        void BuildIndex()
        {
            index = new Dictionary<string, int>(entries.Length, StringComparer.Ordinal);
            for (int i = 0; i < entries.Length; i++)
                if (!string.IsNullOrEmpty(entries[i].lineId)) index[entries[i].lineId] = i;
        }

        void OnValidate() { index = null; }

        /// <summary>Sustituye todas las entradas (lo usa el editor y las pruebas).</summary>
        public void SetEntries(Entry[] value)
        {
            entries = value ?? Array.Empty<Entry>();
            index = null;
        }
    }
}
