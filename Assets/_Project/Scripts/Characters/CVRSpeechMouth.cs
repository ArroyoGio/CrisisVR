using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Habla procedural del personaje: mientras SetSpeaking(true) mueve labios y apertura de mandíbula con las
    /// Shape Keys Viseme_* de ROSTRO_Cara, y al terminar la boca vuelve suavemente al reposo.
    ///
    /// - Modo procedural (línea sin audio): Yarn solo marca quién habla, así que el movimiento es silábico (con un clip
    ///   sonando en CharacterVoice, la amplitud del audio guía la apertura; ver AdvanceGuided):
    ///   vocales variadas (aa/E/ih/oh/ou) con amplitud irregular, cierre de labios (PP) entre palabras y pausas
    ///   de frase. Cada personaje tiene un ritmo propio levemente distinto.
    /// - Solo escribe Viseme_aa/E/ih/oh/ou/PP. No toca Exp_Blink, Exp_* ni Look_*: el parpadeo
    ///   (Act1StudentBlink) y las demás expresiones (CVRFaceExpressions) siguen intactos.
    /// - Se escribe en LateUpdate (orden 120, después del Animator, de CVRFaceExpressions y del parpadeo): los
    ///   clips AN_* tienen curvas Viseme_*, así que escribir antes del Animator lo anularía.
    /// - Sin Jaw ni huesos: la apertura de mandíbula sale de las propias Shape Keys (Viseme_aa/oh), de modo que
    ///   no se modifica ninguna animación corporal.
    /// - Coste mínimo para Quest: sin asignaciones por frame, índices en caché y, en reposo, no escribe nada.
    /// - Lo activa Act1ProfessorMotion.SetSpeaking (único punto por el que pasan Miguel y Rodrigo).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(120)]
    public sealed class CVRSpeechMouth : MonoBehaviour
    {
        // Canales: vocales (forma de labios + apertura) y cierre de labios entre palabras.
        const int Aa = 0, E = 1, Ih = 2, Oh = 3, Ou = 4, Pp = 5, Count = 6;
        static readonly string[] Keys = { "Viseme_aa", "Viseme_E", "Viseme_ih", "Viseme_oh", "Viseme_ou", "Viseme_PP" };

        [Header("Intensidad")]
        [Tooltip("Peso máximo (0-100) de una Shape Key de visema. Bajo = habla contenida y natural.")]
        [SerializeField, Range(0f, 100f)] float maxWeight = 60f;
        [Tooltip("Multiplicador global del movimiento (1 = normal, 0 = boca quieta).")]
        [SerializeField, Range(0f, 1.5f)] float intensity = 1f;

        [Header("Ritmo")]
        [Tooltip("Duración de una sílaba en segundos (mín, máx).")]
        [SerializeField] Vector2 syllableTime = new Vector2(.12f, .22f);
        [Tooltip("Sílabas por palabra (mín, máx).")]
        [SerializeField] Vector2Int wordSyllables = new Vector2Int(2, 5);
        [Tooltip("Probabilidad de que el fin de una palabra sea una pausa de frase en lugar de un simple cierre de labios.")]
        [SerializeField, Range(0f, 1f)] float phrasePauseChance = .16f;
        [SerializeField] Vector2 phrasePause = new Vector2(.18f, .38f);

        [Header("Suavizado (s)")]
        [SerializeField] float speakSmooth = .045f;
        [Tooltip("Tiempo de relajación al volver al reposo cuando termina el diálogo.")]
        [SerializeField] float restSmooth = .10f;

        enum Phase { Onset, Vowel, Closure, Pause }

        readonly float[] target = new float[Count];
        readonly float[] current = new float[Count];
        readonly float[] vel = new float[Count];
        readonly float[] lastWritten = new float[Count];
        readonly int[] idx = new int[Count];

        SkinnedMeshRenderer face;
        Phase phase;
        float phaseTimer, personality = 1f;
        int syllablesLeft;
        bool speaking, active, resolved, usable;

        // Modo guiado por audio (CharacterVoice). Sin voz sonando se usa el habla procedural de siempre.
        const float GuidedThreshold = .08f;
        CharacterVoice voice;
        int guidedVowel = Aa, guidedSecond = -1;
        float guidedPrev, guidedPeak, ppTimer, ppWeight;
        bool guidedHigh, guidedValley;

        /// <summary>true mientras el personaje está en modo habla (incluye el ataque inicial).</summary>
        public bool IsSpeaking => speaking;
        /// <summary>true mientras el componente escribe en las Shape Keys (habla + relajación final).</summary>
        public bool IsActive => active;

        /// <summary>Asocia la voz del personaje; mientras suene un clip con envolvente, la boca sigue su amplitud.</summary>
        public void BindVoice(CharacterVoice value) { voice = value; }

        /// <summary>Inicia o termina el habla. Es idempotente: llamar varias veces con true no reinicia el ritmo.</summary>
        public void SetSpeaking(bool value)
        {
            if (value == speaking) return;
            speaking = value;
            if (!value) return; // LateUpdate relaja la boca hasta el reposo y luego deja de escribir.
            if (!Resolve()) { speaking = false; return; }
            Begin();
        }

        void OnEnable()
        {
            if (speaking && usable) Begin();
        }

        void OnDisable()
        {
            // Si se desactiva a mitad de una frase, no dejar la boca abierta.
            if (usable && face != null)
                for (int i = 0; i < Count; i++)
                    if (idx[i] >= 0 && lastWritten[i] > 0f) face.SetBlendShapeWeight(idx[i], 0f);
            for (int i = 0; i < Count; i++) { target[i] = 0f; current[i] = 0f; vel[i] = 0f; lastWritten[i] = 0f; }
            active = false;
        }

        void Begin()
        {
            active = true;
            phase = Phase.Onset;
            phaseTimer = Random.Range(.05f, .14f) * personality; // pequeño retardo natural antes de la primera sílaba
            syllablesLeft = 0;
        }

        bool Resolve()
        {
            if (resolved) return usable;
            resolved = true;
            personality = Random.Range(.9f, 1.15f);

            var fx = GetComponentInParent<CVRFaceExpressions>(true);
            if (fx == null) fx = GetComponentInChildren<CVRFaceExpressions>(true);
            if (fx != null)
            {
                if (fx.Face == null) fx.AutoFind();
                face = fx.Face;
            }
            if (face == null)
            {
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.name == CVRFaceExpressions.FaceRendererName) { face = r; break; }
            }
            if (face == null || face.sharedMesh == null)
            {
                Debug.LogWarning("[CVRSpeechMouth] No se encontró ROSTRO_Cara en " + name, this);
                return false;
            }

            int found = 0;
            for (int i = 0; i < Count; i++)
            {
                idx[i] = face.sharedMesh.GetBlendShapeIndex(Keys[i]);
                if (idx[i] >= 0) found++;
                else Debug.LogWarning("[CVRSpeechMouth] Shape Key no encontrada: " + Keys[i] + " en " + name, this);
            }
            usable = found > 0;
            return usable;
        }

        void LateUpdate()
        {
            if (!active) return;
            float dt = Time.unscaledDeltaTime; // mismo reloj que Act1ProfessorMotion
            if (dt <= 0f) return;

            if (speaking)
            {
                if (voice != null && voice.IsGuided) AdvanceGuided(dt);
                else Advance(dt);
            }
            else ClearTargets();

            float smooth = speaking ? speakSmooth : restSmooth;
            float peak = 0f;
            for (int i = 0; i < Count; i++)
            {
                float s = i == Pp && speaking ? smooth * .8f : smooth;
                current[i] = Mathf.SmoothDamp(current[i], target[i], ref vel[i], Mathf.Max(.01f, s), Mathf.Infinity, dt);
                if (current[i] > peak) peak = current[i];
            }

            if (!speaking && peak < .15f)
            {
                // Reposo alcanzado: deja exactamente 0 y deja de escribir hasta la próxima frase.
                for (int i = 0; i < Count; i++) { current[i] = 0f; vel[i] = 0f; Write(i, 0f, true); }
                active = false;
                return;
            }

            for (int i = 0; i < Count; i++) Write(i, current[i], false);
        }

        void Write(int i, float w, bool force)
        {
            if (idx[i] < 0) return;
            if (!force && Mathf.Abs(w - lastWritten[i]) < .05f) return;
            if (force && lastWritten[i] == 0f && w == 0f) return;
            face.SetBlendShapeWeight(idx[i], w);
            lastWritten[i] = w;
        }

        void Advance(float dt)
        {
            phaseTimer -= dt;
            if (phaseTimer > 0f) return;

            if (phase == Phase.Vowel && syllablesLeft > 0) { StartVowel(); return; }
            if (phase == Phase.Vowel)
            {
                // Fin de palabra: cierre de labios breve o pausa de frase.
                if (Random.value < phrasePauseChance) StartPause(); else StartClosure();
                return;
            }
            // Tras el ataque, un cierre o una pausa: empieza una palabra nueva.
            syllablesLeft = Random.Range(wordSyllables.x, wordSyllables.y + 1);
            StartVowel();
        }

        // Boca guiada por la amplitud del audio: abre con la energía, elige vocal en cada sílaba (la energía baja y vuelve
        // a subir) y cierra labios (PP) a veces al caer al silencio. Solo escribe los mismos canales Viseme_* que el modo procedural.
        void AdvanceGuided(float dt)
        {
            float lvl = voice.Level;
            ClearTargets();

            if (lvl < GuidedThreshold)
            {
                if (guidedHigh)
                {
                    guidedHigh = false;
                    if (Random.value < .55f) { ppTimer = Random.Range(.04f, .07f); ppWeight = Random.Range(.45f, .8f) * maxWeight * intensity; }
                }
                if (ppTimer > 0f) { ppTimer -= dt; target[Pp] = ppWeight; }
                guidedPeak = 0f; guidedValley = false; guidedPrev = lvl;
                return;
            }

            if (!guidedHigh)
            {
                guidedHigh = true; guidedPeak = lvl; guidedValley = false; ppTimer = 0f;
                PickGuidedVowels();
            }
            else
            {
                if (lvl > guidedPeak) guidedPeak = lvl;
                else if (lvl < guidedPeak * .62f) guidedValley = true;
                if (guidedValley && lvl > guidedPrev + .02f) { guidedPeak = lvl; guidedValley = false; PickGuidedVowels(); }
            }
            guidedPrev = lvl;

            float amp = Mathf.Clamp01(lvl) * maxWeight * intensity;
            target[guidedVowel] = amp;
            if (guidedSecond >= 0) target[guidedSecond] = amp * .3f;
        }

        void PickGuidedVowels()
        {
            guidedVowel = PickVowel();
            guidedSecond = -1;
            if (Random.value < .35f)
            {
                int v2 = PickVowel();
                if (v2 != guidedVowel) guidedSecond = v2;
            }
        }

        void StartVowel()
        {
            syllablesLeft--;
            phase = Phase.Vowel;
            phaseTimer = Random.Range(syllableTime.x, syllableTime.y) * personality;
            ClearTargets();
            int v = PickVowel();
            float amp = Random.Range(.4f, 1f) * maxWeight * intensity; // sílabas átonas y tónicas
            target[v] = amp;
            if (Random.value < .35f)
            {
                // Mezcla leve con otra vocal: evita una boca "de robot" que solo abre y cierra.
                int v2 = PickVowel();
                if (v2 != v) target[v2] = amp * Random.Range(.2f, .4f);
            }
        }

        void StartClosure()
        {
            phase = Phase.Closure;
            phaseTimer = Random.Range(.05f, .09f) * personality;
            ClearTargets();
            target[Pp] = Random.Range(.45f, .8f) * maxWeight * intensity;
        }

        void StartPause()
        {
            phase = Phase.Pause;
            phaseTimer = Random.Range(phrasePause.x, phrasePause.y);
            ClearTargets();
        }

        void ClearTargets()
        {
            for (int i = 0; i < Count; i++) target[i] = 0f;
        }

        static int PickVowel()
        {
            float r = Random.value;
            if (r < .32f) return Aa;
            if (r < .57f) return E;
            if (r < .72f) return Ih;
            if (r < .88f) return Oh;
            return Ou;
        }
    }
}
