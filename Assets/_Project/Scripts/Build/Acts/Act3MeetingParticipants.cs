using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Presentación de Lucía, Andrés y Mateo en la videollamada del Acto 3 (parte de Act3MeetingInvite):
    ///  - Cada uno tiene un avatar propio (peinado, accesorio, ropa, tono de piel y color de acento) para distinguirlos de un vistazo, también sin color.
    ///  - Quien habla se destaca: borde pulsante en su color, placa del nombre encendida, ecualizador y los demás recuadros atenuados.
    ///  - Animación: respiración, parpadeo, boca que se abre al hablar, cabeceo al hablar y asentimiento al escuchar algo positivo.
    ///  - Expresiones: dependen de la fase (antes del conflicto, conflicto) y, tras elegir, de la respuesta A–D del estudiante (SetReaction).
    /// No define diálogos: sigue a SpeakerPresenter (SetSpeaker) y no cambia el orden ni el texto de Act3.yarn.
    /// </summary>
    public sealed partial class Act3MeetingInvite
    {
        // PROPUESTA – VALIDAR CON CLIENTA: aspecto de los avatares y expresiones asociadas a cada respuesta.
        readonly struct Face
        {
            public readonly string name;
            public readonly float brow, browY, curve, width, eye, gaze, tilt;

            public Face(string name, float brow, float browY, float curve, float width, float eye, float gaze, float tilt)
            {
                this.name = name; this.brow = brow; this.browY = browY; this.curve = curve;
                this.width = width; this.eye = eye; this.gaze = gaze; this.tilt = tilt;
            }
        }

        //                                    nombre        ceja°  cejaY  sonrisa ancho  ojo   mirada inclin°
        static readonly Face Neutral = new Face("Neutral", 0f, 0f, .10f, 1.00f, 1.00f, 0f, 0f);
        static readonly Face Content = new Face("Content", 0f, .2f, .45f, 1.05f, .95f, 0f, 0f);
        static readonly Face Smile = new Face("Smile", -2f, .6f, .95f, 1.15f, .80f, 0f, 0f);
        static readonly Face Relieved = new Face("Relieved", 6f, .4f, .70f, 1.10f, .85f, 0f, 1.5f);
        static readonly Face Concerned = new Face("Concerned", 14f, .4f, -.35f, .90f, 1.00f, 0f, 0f);
        static readonly Face Annoyed = new Face("Annoyed", -16f, -.2f, -.60f, .95f, .78f, 0f, 0f);
        static readonly Face Firm = new Face("Firm", -6f, 0f, -.10f, 1.00f, 1.00f, 0f, 0f);
        static readonly Face Resigned = new Face("Resigned", 4f, -.1f, -.25f, .90f, .80f, -.15f, -1f);
        static readonly Face Sad = new Face("Sad", 20f, .3f, -.90f, .85f, .80f, -.45f, -3f);
        static readonly Face Embarrassed = new Face("Embarrassed", 12f, .3f, -.20f, .90f, .90f, -.35f, -2f);
        static readonly Face Subdued = new Face("Subdued", 6f, .1f, -.10f, .95f, .90f, -.20f, -1f);

        // Índice = participante (Lucía, Andrés, Mateo).
        static readonly Face[] BeforeTalk = { Content, Neutral, Neutral };
        static readonly Face[] Conflict = { Concerned, Annoyed, Embarrassed };
        static readonly Face[][] ReactionFaces =
        {
            null,
            new[] { Smile, Content, Relieved },     // A: plan conjunto con fechas por persona
            new[] { Smile, Content, Subdued },      // B: ayudar a Lucía con la presentación
            new[] { Concerned, Firm, Sad },         // C: seguir sin Mateo
            new[] { Firm, Resigned, Subdued },      // D: esperar a que decidan otros
        };

        sealed class PView
        {
            public float x;
            public Color accent;
            public Color plateIdle = new Color(.08f, .10f, .15f);
            public Transform headRoot, bodyRoot, browL, browR, eyeL, eyeR;
            public Mesh mouth;
            public readonly Vector3[] mouthV = new Vector3[18];
            public Renderer border, plate;
            public readonly Renderer[] bars = new Renderer[3];
            public readonly List<Renderer> parts = new List<Renderer>();
            public readonly List<Color> partColors = new List<Color>();
            public float brow, browY, curve = .1f, width = 1f, eye = 1f, gaze, tilt, open, dim = 1f, paintedDim = -1f, speakAmt;
            public float blinkT, nextBlink = 2f;
            public bool shown;
        }

        const float HeadY = .014f;
        const float MouthBaseY = -.0082f;
        static readonly Color Dark = new Color(.10f, .09f, .12f);
        static readonly Color Skin0 = new Color(.96f, .80f, .68f);
        static readonly Color Skin1 = new Color(.80f, .60f, .46f);
        static readonly Color Skin2 = new Color(.65f, .45f, .34f);

        readonly PView[] views = new PView[3];
        readonly CharacterVoice[] voices = new CharacterVoice[3];
        Renderer tuChip;
        TextMeshPro tuLabel;
        float tuLit;
        float animTime;
        int reaction;
        bool conversationStarted;
        static Mesh ring;

        /// <summary>Respuesta elegida por el estudiante (1 A … 4 D); 0 = todavía ninguna. Cambia las expresiones de los tres.</summary>
        public int Reaction => reaction;

        public void SetReaction(int teamCode) => reaction = Mathf.Clamp(teamCode, 0, 4);

        /// <summary>Nombre de la expresión actual de un participante (para pruebas y registro).</summary>
        public string ExpressionOf(string participant)
        {
            int i = IndexOf(participant);
            return i < 0 ? null : CurrentFaces()[i].name;
        }

        public bool SpeakerBorderVisible(string participant)
        {
            int i = IndexOf(participant);
            return i >= 0 && speakingBorders[i] != null && speakingBorders[i].activeSelf;
        }

        public float Brightness(string participant)
        {
            int i = IndexOf(participant);
            return i >= 0 && views[i] != null ? views[i].dim : 0f;
        }

        public float MouthOpen(string participant)
        {
            int i = IndexOf(participant);
            return i >= 0 && views[i] != null ? views[i].open : 0f;
        }

        public bool TuIndicatorLit => tuLit > .5f;

        static int IndexOf(string participant)
        {
            if (string.IsNullOrEmpty(participant)) return -1;
            for (int i = 0; i < Participants.Length; i++)
                if (string.Equals(Participants[i], participant, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        Face[] CurrentFaces()
        {
            if (reaction >= 1 && reaction <= 4) return ReactionFaces[reaction];
            return conversationStarted ? Conflict : BeforeTalk;
        }

        void ResetParticipants()
        {
            reaction = 0;
            conversationStarted = false;
            tuLit = 0f;
            foreach (var v in views)
            {
                if (v == null) continue;
                v.shown = false;
                v.dim = 1f;
                v.paintedDim = -1f;
                v.speakAmt = 0f;
                v.open = 0f;
            }
        }

        // ---- Construcción ----------------------------------------------------------------------------------------

        Renderer MakeRing(string name, Transform parent, float x, float y, float w, float h, float z, Color color)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, z);
            go.transform.localScale = new Vector3(w, h, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = Ring();
            return Setup(go.GetComponent<MeshRenderer>(), color);
        }

        static Mesh Ring()
        {
            if (ring != null) return ring;
            const int seg = 28;
            const float inner = .70f;
            var v = new Vector3[seg * 2];
            var n = new Vector3[seg * 2];
            var tri = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v[i * 2] = new Vector3(Mathf.Cos(a) * .5f, Mathf.Sin(a) * .5f, 0f);
                v[i * 2 + 1] = new Vector3(Mathf.Cos(a) * .5f * inner, Mathf.Sin(a) * .5f * inner, 0f);
                n[i * 2] = n[i * 2 + 1] = Vector3.back;
                int o0 = i * 2, i0 = i * 2 + 1, o1 = ((i + 1) % seg) * 2, i1 = ((i + 1) % seg) * 2 + 1;
                int t = i * 6;
                tri[t] = o0; tri[t + 1] = i1; tri[t + 2] = o1;
                tri[t + 3] = o0; tri[t + 4] = i0; tri[t + 5] = i1;
            }
            ring = new Mesh { name = "Act3Reunion_Anillo", vertices = v, normals = n, triangles = tri };
            ring.RecalculateBounds();
            return ring;
        }

        Renderer Part(PView v, Renderer r, Color c)
        {
            v.parts.Add(r);
            v.partColors.Add(c);
            return r;
        }

        // Recuadro de un participante: deja la raíz en tiles[i] y el borde de «habla» en speakingBorders[i].
        void BuildParticipantTile(Transform parent, int i)
        {
            var v = new PView { x = (i - 1) * .104f };
            views[i] = v;
            Color bg, skin, hair, body, accent;
            switch (i)
            {
                case 0: // Lucía: pelo largo castaño, blusa coral.
                    bg = new Color(.25f, .15f, .22f); skin = Skin0; hair = new Color(.32f, .17f, .11f);
                    body = new Color(.82f, .30f, .40f); accent = new Color(1f, .48f, .56f); break;
                case 1: // Andrés: pelo corto negro, lentes, camisa azul.
                    bg = new Color(.09f, .16f, .30f); skin = Skin1; hair = new Color(.09f, .08f, .08f);
                    body = new Color(.26f, .46f, .80f); accent = new Color(.36f, .68f, 1f); break;
                default: // Mateo: gorro ámbar y sudadera verde.
                    bg = new Color(.09f, .22f, .17f); skin = Skin2; hair = new Color(.20f, .12f, .08f);
                    body = new Color(.20f, .56f, .40f); accent = new Color(1f, .78f, .24f); break;
            }
            v.accent = accent;

            var tile = new GameObject("Recuadro " + Participants[i]).transform;
            tile.SetParent(parent, false);
            float x = v.x;

            // Voz IA del participante: no es un personaje 3D, así que suena desde su recuadro en la laptop. Cuelga de la raíz de la
            // llamada (no del recuadro) para seguir activa aunque el recuadro aún no haya aparecido; al terminar la llamada se corta sola.
            var voiceGo = new GameObject("Voz " + Participants[i]);
            voiceGo.transform.SetParent(parent, false);
            voiceGo.transform.localPosition = new Vector3(x, 0f, Z(0));
            voices[i] = voiceGo.AddComponent<CharacterVoice>();
            voices[i].Configure(Participants[i]);

            var border = MakeQuad("Borde (habla)", tile, x, -.004f, .101f, .117f, Z(1), accent);
            border.gameObject.SetActive(false);
            v.border = border;
            Part(v, MakeQuad("Fondo", tile, x, -.004f, .096f, .112f, Z(2), bg), bg);

            // Cuerpo (respira).
            v.bodyRoot = new GameObject("Cuerpo").transform;
            v.bodyRoot.SetParent(tile, false);
            v.bodyRoot.localPosition = new Vector3(x, -.032f, 0f);
            Part(v, MakeCircle("Hombros", v.bodyRoot, 0f, 0f, .062f, .042f, Z(3), body), body);

            // Cabeza y rasgos (cabecea, se inclina).
            v.headRoot = new GameObject("Cabeza").transform;
            v.headRoot.SetParent(tile, false);
            v.headRoot.localPosition = new Vector3(x, HeadY, 0f);
            var h = v.headRoot;

            if (i == 0)
            {
                Part(v, MakeCircle("Pelo largo", h, 0f, -.0055f, .041f, .047f, Z(4), hair), hair);
                Part(v, MakeQuad("Mechón izquierdo", h, -.0185f, -.0255f, .0075f, .024f, Z(4), hair), hair);
                Part(v, MakeQuad("Mechón derecho", h, .0185f, -.0255f, .0075f, .024f, Z(4), hair), hair);
            }
            else if (i == 2)
            {
                var hood = new Color(.14f, .42f, .30f);
                Part(v, MakeCircle("Capucha", h, 0f, -.0085f, .040f, .032f, Z(4), hood), hood);
            }

            Part(v, MakeCircle("Cabeza", h, 0f, 0f, .029f, .031f, Z(5), skin), skin);

            // Pelo / gorro por delante.
            if (i == 0) Part(v, MakeCircle("Flequillo", h, 0f, .0125f, .0315f, .0115f, Z(6), hair), hair);
            else if (i == 1) Part(v, MakeCircle("Pelo corto", h, 0f, .0128f, .0305f, .0120f, Z(6), hair), hair);
            else
            {
                var beanie = new Color(1f, .74f, .20f);
                var cuff = new Color(.86f, .55f, .10f);
                Part(v, MakeCircle("Gorro", h, 0f, .0138f, .0335f, .0170f, Z(6), beanie), beanie);
                Part(v, MakeQuad("Doblez del gorro", h, 0f, .0090f, .0320f, .0034f, Z(7), cuff), cuff);
            }

            // Lentes de Andrés.
            if (i == 1)
            {
                var frame = new Color(.88f, .90f, .96f);
                Part(v, MakeRing("Lente izquierdo", h, -.0068f, .0018f, .0100f, .0100f, Z(6), frame), frame);
                Part(v, MakeRing("Lente derecho", h, .0068f, .0018f, .0100f, .0100f, Z(6), frame), frame);
                Part(v, MakeQuad("Puente", h, 0f, .0022f, .0030f, .0009f, Z(6), frame), frame);
            }

            // Ojos, cejas y boca.
            var browColor = i == 2 ? new Color(.22f, .13f, .09f) : hair;
            v.eyeL = Part(v, MakeCircle("Ojo izquierdo", h, -.0068f, .0018f, .0046f, .0054f, Z(6), Dark), Dark).transform;
            v.eyeR = Part(v, MakeCircle("Ojo derecho", h, .0068f, .0018f, .0046f, .0054f, Z(6), Dark), Dark).transform;
            v.browL = Part(v, MakeQuad("Ceja izquierda", h, -.0068f, .0074f, .0086f, .0013f, Z(6), browColor), browColor).transform;
            v.browR = Part(v, MakeQuad("Ceja derecha", h, .0068f, .0074f, .0086f, .0013f, Z(6), browColor), browColor).transform;

            var mouthGo = new GameObject("Boca", typeof(MeshFilter), typeof(MeshRenderer));
            mouthGo.transform.SetParent(h, false);
            mouthGo.transform.localPosition = new Vector3(0f, 0f, Z(6));
            v.mouth = new Mesh { name = "Act3Reunion_Boca" };
            v.mouth.MarkDynamic();
            var tri = new int[8 * 6];
            for (int s = 0; s < 8; s++)
            {
                int a = s * 2, b = s * 2 + 1, c = s * 2 + 2, d = s * 2 + 3, t = s * 6;
                tri[t] = a; tri[t + 1] = c; tri[t + 2] = b;
                tri[t + 3] = b; tri[t + 4] = c; tri[t + 5] = d;
            }
            var normals = new Vector3[18];
            for (int n = 0; n < normals.Length; n++) normals[n] = Vector3.back;
            FillMouth(v);
            v.mouth.vertices = v.mouthV;
            v.mouth.normals = normals;
            v.mouth.triangles = tri;
            v.mouth.RecalculateBounds();
            mouthGo.GetComponent<MeshFilter>().sharedMesh = v.mouth;
            var mouthColor = new Color(.42f, .12f, .16f);
            Part(v, Setup(mouthGo.GetComponent<MeshRenderer>(), mouthColor), mouthColor);

            // Placa con el nombre y ecualizador (solo se enciende al hablar).
            v.plate = MakeQuad("Placa", tile, x, -.0500f, .090f, .0125f, Z(4), v.plateIdle);
            MakeText("Texto", tile, Participants[i], .066f, TextMain, TextAlignmentOptions.Center, x - .004f, -.0500f, .074f, .010f, FontStyles.Bold, Zt(4));
            for (int b = 0; b < 3; b++)
                v.bars[b] = MakeQuad("Barra " + b, tile, x + .034f + b * .0043f, -.0500f, .0022f, .0025f, Z(5), TextMain);

            tiles[i] = tile.gameObject;
            speakingBorders[i] = border.gameObject;
            tile.gameObject.SetActive(false);
        }

        // Indicador «Tú» en la barra superior: se enciende cuando habla el estudiante (reacciones del Acto 3).
        void BuildTuChip(Transform parent)
        {
            tuChip = MakeQuad("Indicador Tú", parent, .128f, .0885f, .030f, .0125f, Z(2), new Color(.14f, .17f, .24f));
            tuLabel = MakeText("Texto Tú", parent, "Tú", .062f, TextMain, TextAlignmentOptions.Center, .128f, .0885f, .028f, .010f, FontStyles.Bold, Zt(2));
        }

        // ---- Animación ------------------------------------------------------------------------------------------

        void Update()
        {
            if (!built || callRoot == null || !callRoot.activeInHierarchy || views[0] == null) return;
            float dt = GamePause.IsPaused ? 0f : Time.deltaTime;
            animTime += dt;

            int speakerIndex = IndexOf(currentSpeaker);
            bool tuSpeaking = string.Equals(currentSpeaker, "Tú", StringComparison.OrdinalIgnoreCase);
            if (speakerIndex >= 0) conversationStarted = true;
            var faces = CurrentFaces();
            float k = Mathf.Min(1f, dt * 6f);

            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                if (v == null || tiles[i] == null || !tiles[i].activeInHierarchy) continue;
                if (!v.shown) { v.shown = true; v.dim = .15f; v.nextBlink = UnityEngine.Random.Range(1.2f, 3.5f); }

                bool speaking = i == speakerIndex;
                float dimTarget = speakerIndex >= 0 ? (speaking ? 1f : .5f) : (tuSpeaking ? .7f : 1f);
                v.dim = Mathf.MoveTowards(v.dim, dimTarget, dt * 4f);
                if (!Mathf.Approximately(v.dim, v.paintedDim)) Repaint(v);
                v.speakAmt = Mathf.MoveTowards(v.speakAmt, speaking ? 1f : 0f, dt * 6f);

                var f = faces[i];
                v.brow = Mathf.Lerp(v.brow, f.brow, k);
                v.browY = Mathf.Lerp(v.browY, f.browY, k);
                v.curve = Mathf.Lerp(v.curve, f.curve, k);
                v.width = Mathf.Lerp(v.width, f.width, k);
                v.eye = Mathf.Lerp(v.eye, f.eye, k);
                v.gaze = Mathf.Lerp(v.gaze, f.gaze, k);
                v.tilt = Mathf.Lerp(v.tilt, f.tilt, k);

                // Parpadeo.
                v.nextBlink -= dt;
                if (v.blinkT > 0f) v.blinkT -= dt;
                if (v.nextBlink <= 0f) { v.blinkT = .12f; v.nextBlink = UnityEngine.Random.Range(2.2f, 5f); }
                float blink = v.blinkT > 0f ? Mathf.Abs(v.blinkT / .12f * 2f - 1f) : 1f;

                float eyeH = Mathf.Max(.0004f, .0054f * v.eye * blink);
                float eyeY = .0018f + v.gaze * .0016f;
                v.eyeL.localScale = new Vector3(.0046f, eyeH, 1f);
                v.eyeR.localScale = new Vector3(.0046f, eyeH, 1f);
                v.eyeL.localPosition = new Vector3(-.0068f, eyeY, v.eyeL.localPosition.z);
                v.eyeR.localPosition = new Vector3(.0068f, eyeY, v.eyeR.localPosition.z);

                float browY = .0074f + v.browY * .0012f;
                v.browL.localPosition = new Vector3(-.0068f, browY, v.browL.localPosition.z);
                v.browR.localPosition = new Vector3(.0068f, browY, v.browR.localPosition.z);
                v.browL.localRotation = Quaternion.Euler(0f, 0f, v.brow);
                v.browR.localRotation = Quaternion.Euler(0f, 0f, -v.brow);

                // Boca: se abre y cierra al hablar.
                // Con voz IA la boca sigue la amplitud del audio; sin audio, el habla procedural de siempre.
                var tileVoice = voices[i];
                float openTarget = !speaking ? 0f
                    : tileVoice != null && tileVoice.IsGuided ? Mathf.Clamp01(.05f + tileVoice.Level)
                    : .2f + .8f * Mathf.PerlinNoise(animTime * 9f + i * 13f, .37f);
                v.open = Mathf.Lerp(v.open, openTarget, Mathf.Min(1f, dt * 20f));
                FillMouth(v);
                v.mouth.SetVertices(v.mouthV);
                v.mouth.RecalculateBounds();

                // Cabeceo al hablar; asiente al escuchar algo positivo; respira siempre.
                float bob = 0f;
                if (speaking) bob = Mathf.Sin(animTime * 7f + i * 1.7f) * .0007f;
                else if (speakerIndex >= 0 && f.curve > .35f) bob = -Mathf.Max(0f, Mathf.Sin(animTime * 2.2f + i)) * .0006f;
                float tilt = v.tilt + (speaking ? Mathf.Sin(animTime * 2.7f + i) * 1.6f : Mathf.Sin(animTime * .8f + i) * .4f);
                v.headRoot.localPosition = new Vector3(v.x, HeadY + bob + v.gaze * .0010f, 0f);
                v.headRoot.localRotation = Quaternion.Euler(0f, 0f, tilt);
                v.bodyRoot.localScale = new Vector3(1f, 1f + Mathf.Sin(animTime * 1.4f + i) * .012f, 1f);

                // Destacado de quien habla: borde pulsante, placa y ecualizador.
                if (v.border != null && v.border.gameObject.activeSelf)
                {
                    float pulse = 1f + .04f * (.5f + .5f * Mathf.Sin(animTime * 8f));
                    v.border.transform.localScale = new Vector3(.101f * pulse, .117f * pulse, 1f);
                }
                Paint(v.plate, Color.Lerp(v.plateIdle, v.accent, v.speakAmt));
                for (int b = 0; b < v.bars.Length; b++)
                {
                    float bar = speaking ? .003f + .008f * Mathf.PerlinNoise(animTime * 10f + b * 5f + i * 3f, .6f) : .0025f;
                    v.bars[b].transform.localScale = new Vector3(.0022f, bar, 1f);
                    Paint(v.bars[b], Color.Lerp(new Color(.45f, .50f, .58f), Color.white, v.speakAmt));
                }
            }

            if (tuChip != null)
            {
                tuLit = Mathf.MoveTowards(tuLit, tuSpeaking ? 1f : 0f, dt * 6f);
                Paint(tuChip, Color.Lerp(new Color(.14f, .17f, .24f), Celeste, tuLit));
                if (tuLabel != null) tuLabel.color = Color.Lerp(TextMain, Ink, tuLit);
            }
        }

        void Repaint(PView v)
        {
            for (int k = 0; k < v.parts.Count; k++)
            {
                var c = v.partColors[k];
                Paint(v.parts[k], new Color(c.r * v.dim, c.g * v.dim, c.b * v.dim, 1f));
            }
            v.paintedDim = v.dim;
        }

        // Boca como una tira curva: curvatura = sonrisa/ceño; grosor = apertura al hablar.
        static void FillMouth(PView v)
        {
            float w = .0115f * v.width;
            float thickness = .0018f + v.open * .0058f;
            float baseY = MouthBaseY - v.open * .0016f;
            for (int p = 0; p < 9; p++)
            {
                float u = p / 4f - 1f;
                float y = baseY - v.curve * .0035f * (1f - u * u);
                v.mouthV[p * 2] = new Vector3(u * w * .5f, y + thickness * .5f, 0f);
                v.mouthV[p * 2 + 1] = new Vector3(u * w * .5f, y - thickness * .5f, 0f);
            }
        }
    }
}
