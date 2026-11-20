using TMPro;
using UnityEngine;
using Yarn.Unity;

namespace CrisisVR
{
    /// <summary>
    /// Despedida y fin de la videollamada del Acto 3 (parte de Act3MeetingInvite). Se ejecuta después del nodo Act3_Cierre:
    ///  1) Lucía, Andrés y Mateo se despiden con gestos propios: saludo con la mano (distinto ritmo en cada uno), dos asentimientos y sonrisa cortés.
    ///  2) Se van de la reunión uno por uno (Mateo, Andrés y, al final, Lucía, quien la convocó), con un tono suave.
    ///  3) La videollamada termina y la laptop queda en su escritorio (Act1LaptopDesktop, que ya estaba detrás).
    ///  4) Aparece el aviso «La reunión ha finalizado» en la pantalla; si la tapa está cerrada, flota sobre la laptop.
    /// Los gestos se aplican en LateUpdate, encima de la animación existente (Update), sin modificarla.
    /// No define diálogos: las líneas de despedida están en Act3.yarn.
    /// </summary>
    public sealed partial class Act3MeetingInvite
    {
        // PROPUESTA – VALIDAR CON CLIENTA: gestos de despedida, orden de salida y duración del aviso.
        static readonly float[] WaveDelay = { 0f, .35f, .70f };
        static readonly float[] WaveLength = { 2.4f, 1.9f, 1.7f };
        static readonly float[] WaveHz = { 1.9f, 1.5f, 1.3f };
        static readonly float[] WaveSwing = { 15f, 10f, 8f };
        static readonly float[] NodDepth = { .0010f, .0012f, .0009f };
        const float RaisedAngle = -12f, LoweredAngle = -50f;
        const float FarewellSeconds = 2.6f;
        const float LeaveGap = .55f;
        const float EndedNoticeSeconds = 3f;

        sealed class Wave
        {
            public Transform pivot;
            public float raised;
            public bool started;
        }

        readonly Wave[] waves = new Wave[3];
        float farewellTime;
        bool farewell, farewellProps;
        GameObject endedRoot, endedHintRoot;
        TextMeshPro endedText;
        AudioClip leaveTone;

        public bool FarewellActive => farewell;
        public int WavesStarted
        {
            get
            {
                int n = 0;
                foreach (var w in waves) if (w != null && w.started) n++;
                return n;
            }
        }
        public bool EndedNoticeVisible => built && endedRoot != null && endedRoot.activeInHierarchy;
        public bool EndedHintVisible => built && endedHintRoot != null && endedHintRoot.activeInHierarchy;
        public string EndedNoticeMessage => endedText != null ? endedText.text : null;

        /// <summary>Gestos de despedida, salida de los tres, fin de la llamada y aviso. Termina cuando el aviso desaparece.</summary>
        public async YarnTask PlayFarewell()
        {
            if (!built || stage != Stage.InCall)
            {
                EndCall();
                return;
            }
            SessionRuntime.LogEvent(ClosingTexts.EventFarewell);
            EnsureFarewellProps();
            farewellTime = 0f;
            foreach (var w in waves) if (w != null) { w.started = false; w.raised = 0f; }
            farewell = true;
            await Pause(FarewellSeconds);
            if (this == null) return;

            // Se van uno por uno; la anfitriona (Lucía) es la última.
            for (int k = tiles.Length - 1; k >= 0; k--)
            {
                if (tiles[k] != null) tiles[k].SetActive(false);
                PlayLeaveTone();
                await Pause(LeaveGap);
                if (this == null) return;
            }
            farewell = false;
            EndCall();
            SessionRuntime.LogEvent(ClosingTexts.EventMeetingEnded);
            await ShowEndedNotice();
        }

        async YarnTask ShowEndedNotice()
        {
            if (!built) return;
            EnsureFarewellProps();
            float t = 0f;
            while (this != null && t < EndedNoticeSeconds)
            {
                bool open = IsLidOpen();
                endedRoot.SetActive(open);
                endedHintRoot.SetActive(!open);
                if (!open) FaceViewer(endedHintRoot.transform);
                if (!GamePause.IsPaused) t += Time.deltaTime;
                await YarnTask.Yield();
            }
            if (this == null) return;
            endedRoot.SetActive(false);
            endedHintRoot.SetActive(false);
        }

        void LateUpdate()
        {
            if (!farewell || !built || callRoot == null || !callRoot.activeInHierarchy) return;
            float dt = GamePause.IsPaused ? 0f : Time.deltaTime;
            farewellTime += dt;
            float polite = Mathf.Clamp01(farewellTime / .5f);
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                var w = waves[i];
                if (v == null || w == null || tiles[i] == null || !tiles[i].activeInHierarchy) continue;
                float local = farewellTime - WaveDelay[i];

                // Mano: sube, saluda y baja.
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(local / .35f));
                float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((WaveLength[i] - local) / .35f));
                float raise = local <= 0f ? 0f : up * down;
                w.raised = raise;
                if (raise > .02f) w.started = true;
                w.pivot.gameObject.SetActive(raise > .02f);
                float swing = Mathf.Sin(Mathf.Max(0f, local) * Mathf.PI * 2f * WaveHz[i]) * WaveSwing[i] * raise;
                w.pivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(LoweredAngle, RaisedAngle, raise) + swing);

                // Dos asentimientos sobre lo que ya calculó Update.
                float nodT = local - .1f;
                float nod = nodT > 0f && nodT < 1.2f ? Mathf.Abs(Mathf.Sin(nodT / .6f * Mathf.PI)) : 0f;
                var hp = v.headRoot.localPosition;
                hp.y -= nod * NodDepth[i];
                v.headRoot.localPosition = hp;
                v.headRoot.localRotation *= Quaternion.Euler(0f, 0f, -nod * 2.5f);

                // Sonrisa cortés mientras se despiden (sin alterar la expresión de fondo).
                float saved = v.curve;
                v.curve = Mathf.Lerp(saved, Mathf.Max(saved, .35f), polite);
                FillMouth(v);
                v.mouth.SetVertices(v.mouthV);
                v.curve = saved;
            }
        }

        // ---- Construcción (perezosa: solo si la reunión llega a la despedida) -----------------------------------

        void EnsureFarewellProps()
        {
            if (farewellProps) return;
            farewellProps = true;
            leaveTone = MakeLeaveTone();
            Color[] skin = { Skin0, Skin1, Skin2 };
            Color[] sleeve = { new Color(.82f, .30f, .40f), new Color(.26f, .46f, .80f), new Color(.20f, .56f, .40f) };
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                if (v == null || tiles[i] == null) continue;
                var pivot = new GameObject("Mano despedida").transform;
                pivot.SetParent(tiles[i].transform, false);
                pivot.localPosition = new Vector3(v.x + .024f, -.040f, 0f);
                pivot.localRotation = Quaternion.Euler(0f, 0f, LoweredAngle);
                Part(v, MakeQuad("Brazo", pivot, 0f, .0210f, .0085f, .042f, Z(8), sleeve[i]), sleeve[i]);
                Part(v, MakeCircle("Mano", pivot, 0f, .0440f, .0120f, .0130f, Z(8) - .0004f, skin[i]), skin[i]);
                pivot.gameObject.SetActive(false);
                waves[i] = new Wave { pivot = pivot };
            }
            BuildEndedNotice();
            BuildEndedHint();
        }

        void BuildEndedNotice()
        {
            const float cx = .088f, cy = .070f, w = .128f, h = .034f;
            endedRoot = new GameObject("Reunion_Finalizada");
            endedRoot.transform.SetParent(transform, false);
            var p = endedRoot.transform;
            MakeQuad("Tarjeta", p, cx, cy, w, h, Z(0), Win);
            AddBlocker(endedRoot, w, h, Z(0), cx, cy);
            var red = new Color(.78f, .22f, .22f);
            MakeQuad("Acento", p, cx - w / 2f + .0025f, cy, .005f, h, Z(1), red);
            MakeCircle("Icono_Fondo", p, cx - w / 2f + .0155f, cy, .016f, .016f, Z(1), red);
            MakeQuad("Icono_Colgar", p, cx - w / 2f + .0155f, cy, .008f, .0025f, Z(2), TextMain);
            endedText = MakeText("Texto", p, ClosingTexts.MeetingEnded, .062f, Ink, TextAlignmentOptions.Left,
                cx - w / 2f + .026f + .049f, cy, .098f, .010f, FontStyles.Bold, Zt(1));
            endedRoot.SetActive(false);
        }

        // Con la tapa cerrada la pantalla no se ve: el aviso flota sobre la laptop, igual que el de la invitación.
        void BuildEndedHint()
        {
            endedHintRoot = new GameObject("Aviso_Reunion_Finalizada");
            MakeQuad("Fondo", endedHintRoot.transform, 0f, 0f, .52f, .08f, .002f, CallBg);
            MakeText("Texto", endedHintRoot.transform, ClosingTexts.MeetingEnded, .30f, TextMain, TextAlignmentOptions.Center, 0f, 0f, .50f, .07f, FontStyles.Bold, -.0005f);
            endedHintRoot.SetActive(false);
        }

        void PlayLeaveTone()
        {
            if (audioSource == null || leaveTone == null) return;
            audioSource.PlayOneShot(leaveTone, chimeVolume * .45f);
        }

        // Tono de salida de la reunión (dos notas descendentes), sintetizado al vuelo como el aviso de la invitación.
        static AudioClip MakeLeaveTone()
        {
            const int rate = 22050;
            const float length = .55f;
            int total = (int)(rate * length);
            var data = new float[total];
            double[] notes = { 659.3, 440.0 };
            for (int i = 0; i < total; i++)
            {
                double t = (double)i / rate;
                int k = t < .16 ? 0 : 1;
                double local = k == 0 ? t : t - .16;
                double env = System.Math.Exp(-local * 7.0) * System.Math.Min(1.0, local / .005);
                data[i] = (float)(System.Math.Sin(2.0 * System.Math.PI * notes[k] * t) * env * .30);
            }
            var clip = AudioClip.Create("Act3_SalidaReunion", total, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
