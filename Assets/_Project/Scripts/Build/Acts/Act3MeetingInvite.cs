using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Yarn.Unity;

namespace CrisisVR
{
    /// <summary>
    /// Transición Acto 2 → Acto 3 dentro de Acto1.unity, sobre la laptop del participante (mismo aula, mismo asiento, sin tarjeta negra):
    ///  1) Rodrigo ya terminó y volvió a su asiento; pasados unos segundos suena una notificación y llega a la laptop una invitación
    ///     a una reunión virtual (si la tapa está cerrada, un aviso flotante pide abrirla; el sonido se repite).
    ///  2) El participante selecciona «Unirse» en la propia pantalla (rayo XR, igual que el escritorio de la laptop).
    ///  3) La pantalla pasa a una videollamada: «Conectando…» y luego aparecen Lucía, Andrés y Mateo. El borde del recuadro se enciende
    ///     en quien habla (SpeakerPresenter).
    /// No define diálogos ni opciones: los nodos y las opciones del Acto 3 son los que ya estaban (Act3Flow).
    /// Si el participante no se une en <see cref="autoJoinAfter"/> segundos, la reunión se abre sola para que ningún paso bloquee el avance.
    /// Se dibuja por delante del escritorio (Act1LaptopDesktop) y con su propio bloqueo de rayo, sin tocar sus paneles.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class Act3MeetingInvite : MonoBehaviour
    {
        public enum Stage { Idle, WaitingLid, Invited, Joining, InCall, Ended }

        // PROPUESTA – VALIDAR CON CLIENTA: textos de la invitación y de la videollamada.
        const string ToastTitle = "Invitación a reunión virtual";
        const string ToastBody = "Coordinación del trabajo grupal";
        const string JoinLabel = "Unirse";
        const string HintText = "<b>Nueva notificación en tu laptop</b>\nAbre la tapa para verla";
        const string CallTitle = "Reunión de equipo · Trabajo final";
        const string ConnectingText = "Conectando a la reunión…";
        public static readonly string[] Participants = { "Lucía", "Andrés", "Mateo" };

        static readonly Color CallBg = new Color(.030f, .040f, .060f);
        static readonly Color CallBar = new Color(.060f, .075f, .105f);
        static readonly Color Win = new Color(.95f, .96f, .98f);
        static readonly Color Ink = new Color(.10f, .14f, .20f);
        static readonly Color InkMuted = new Color(.38f, .44f, .52f);
        static readonly Color TextMain = new Color(.93f, .95f, .97f);
        static readonly Color Blue = new Color(.13f, .38f, .78f);
        static readonly Color Celeste = new Color(.42f, .76f, .95f);
        static readonly Color Green = new Color(.10f, .55f, .36f);
        static readonly Color GreenHover = new Color(.20f, .72f, .48f);
        static readonly Color Silhouette = new Color(.45f, .52f, .62f);
        static readonly Color[] TileColors =
        {
            new Color(.12f, .17f, .26f), new Color(.17f, .15f, .25f), new Color(.12f, .22f, .22f),
        };

        static float Z(int layer) => -.0340f - layer * .0015f;
        static float Zt(int layer) => Z(layer) - .0010f;
        const float ColliderDepth = .012f;
        const float ScreenW = .32f, ScreenH = .20f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static Mesh quad, circle;

        sealed class Btn
        {
            public Renderer background;
            public TextMeshPro label;
            public Color idle, hover;
            public int hovered;
        }

        [SerializeField] Act1LaptopHingeGrabTransformer hinge;
        [Tooltip("Segundos hasta que la reunión se abre sola si el participante no la selecciona (evita bloquear el avance).")]
        [SerializeField, Min(5f)] float autoJoinAfter = 120f;
        [SerializeField, Min(.2f)] float connectingSeconds = 1.6f;
        [SerializeField, Min(.1f)] float tileStagger = .55f;
        [SerializeField, Range(0f, 1f)] float chimeVolume = .7f;
        [SerializeField, Min(2f)] float reminderEvery = 8f;

        Stage stage;
        Transform lid;
        Material material;
        MaterialPropertyBlock block;
        bool built;
        bool autoJoined;
        GameObject toastRoot, callRoot, connectingRoot, hintRoot;
        Btn joinButton;
        readonly GameObject[] tiles = new GameObject[3];
        readonly GameObject[] speakingBorders = new GameObject[3];
        readonly Dictionary<int, Material> layerMaterials = new Dictionary<int, Material>();
        AudioSource audioSource;
        AudioClip chime;
        SpeakerPresenter speaker;
        string currentSpeaker;

        public Stage CurrentStage => stage;
        public bool InvitationVisible => built && toastRoot != null && toastRoot.activeInHierarchy;
        public bool CallVisible => built && callRoot != null && callRoot.activeInHierarchy;
        public bool ConnectingVisible => built && connectingRoot != null && connectingRoot.activeInHierarchy;
        public bool HintVisible => built && hintRoot != null && hintRoot.activeInHierarchy;
        public bool AutoJoined => autoJoined;
        public string CurrentSpeaker => currentSpeaker;
        public int VisibleParticipants
        {
            get
            {
                int n = 0;
                foreach (var t in tiles) if (t != null && t.activeInHierarchy) n++;
                return n;
            }
        }

        /// <summary>True si la laptop y su material están disponibles: si no, Act2Flow/Act3Flow usan el flujo anterior (tarjeta de transición).</summary>
        public bool IsReady
        {
            get
            {
                if (hinge == null) return false;
                if (material == null) material = FindMaterial();
                return material != null;
            }
        }

        void Awake()
        {
            if (hinge == null) hinge = FindAnyObjectByType<Act1LaptopHingeGrabTransformer>(FindObjectsInactive.Include);
            if (hinge != null) lid = hinge.transform;
        }

        void OnEnable()
        {
            speaker = FindAnyObjectByType<SpeakerPresenter>(FindObjectsInactive.Include);
            if (speaker != null) speaker.SpeakerChanged += SetSpeaker;
        }

        void OnDisable()
        {
            if (speaker != null) speaker.SpeakerChanged -= SetSpeaker;
            speaker = null;
        }

        bool IsLidOpen() => lid != null && Quaternion.Angle(lid.localRotation, Quaternion.identity) > 5f;

        // ---- Secuencia -------------------------------------------------------------------------------------------

        /// <summary>Notificación + invitación en la laptop. Termina cuando el participante selecciona «Unirse» (o vence la espera).</summary>
        public async YarnTask PlayInvitation()
        {
            if (stage != Stage.Idle || !IsReady) return;
            Build();
            PlayChime();
            stage = IsLidOpen() ? Stage.Invited : Stage.WaitingLid;
            float waited = 0f, sinceChime = 0f;
            while (this != null && stage != Stage.Joining)
            {
                bool open = IsLidOpen();
                if (!open && stage == Stage.Invited) stage = Stage.WaitingLid;
                else if (open && stage == Stage.WaitingLid) { stage = Stage.Invited; PlayChime(); sinceChime = 0f; }
                toastRoot.SetActive(stage == Stage.Invited);
                hintRoot.SetActive(stage == Stage.WaitingLid);
                if (stage == Stage.WaitingLid) FaceViewer(hintRoot.transform);

                if (!GamePause.IsPaused)
                {
                    waited += Time.deltaTime;
                    sinceChime += Time.deltaTime;
                }
                if (stage == Stage.WaitingLid && sinceChime >= reminderEvery) { PlayChime(); sinceChime = 0f; }
                if (waited >= autoJoinAfter)
                {
                    autoJoined = true;
                    SessionRuntime.LogEvent("ACTO3_REUNION_UNIDO_AUTOMATICO");
                    stage = Stage.Joining;
                    break;
                }
                await YarnTask.Yield();
            }
            if (this == null) return;
            toastRoot.SetActive(false);
            hintRoot.SetActive(false);
        }

        /// <summary>El participante selecciona «Unirse» (rayo XR) o lo hacen las pruebas.</summary>
        public void Join()
        {
            if (GamePause.IsPaused || stage != Stage.Invited) return;
            stage = Stage.Joining;
        }

        /// <summary>Pantalla de videollamada: «Conectando…» y, después, aparecen Lucía, Andrés y Mateo uno tras otro.</summary>
        public async YarnTask ShowCall()
        {
            if (!IsReady) return;
            Build();
            stage = Stage.Joining;
            toastRoot.SetActive(false);
            hintRoot.SetActive(false);
            ResetParticipants();
            callRoot.SetActive(true);
            connectingRoot.SetActive(true);
            foreach (var t in tiles) if (t != null) t.SetActive(false);
            await Pause(connectingSeconds);
            if (this == null) return;
            connectingRoot.SetActive(false);
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i].SetActive(true);
                if (audioSource != null && chime != null) audioSource.PlayOneShot(chime, chimeVolume * .35f);
                await Pause(tileStagger);
                if (this == null) return;
            }
            stage = Stage.InCall;
        }

        public void EndCall()
        {
            if (!built) return;
            SetSpeaker(null);
            callRoot.SetActive(false);
            stage = Stage.Ended;
        }

        public void SetSpeaker(string characterName)
        {
            currentSpeaker = characterName;
            for (int i = 0; i < speakingBorders.Length; i++)
            {
                if (speakingBorders[i] == null) continue;
                bool speaking = !string.IsNullOrEmpty(characterName) && string.Equals(Participants[i], characterName, StringComparison.OrdinalIgnoreCase);
                speakingBorders[i].SetActive(speaking);
            }
        }

        static async YarnTask PauseFor(Func<bool> stop, float seconds)
        {
            float t = 0f;
            while (t < seconds && !stop())
            {
                if (!GamePause.IsPaused) t += Time.deltaTime;
                await YarnTask.Yield();
            }
        }

        YarnTask Pause(float seconds) => PauseFor(() => this == null, seconds);

        void FaceViewer(Transform t)
        {
            var cam = Camera.main;
            if (cam == null || lid == null) return;
            t.position = lid.position + Vector3.up * .26f;
            Vector3 d = t.position - cam.transform.position;
            if (d.sqrMagnitude > .0001f) t.rotation = Quaternion.LookRotation(d, Vector3.up);
        }

        void PlayChime()
        {
            if (audioSource == null || chime == null) return;
            audioSource.PlayOneShot(chime, chimeVolume);
        }

        // ---- Construcción ----------------------------------------------------------------------------------------

        void Build()
        {
            if (built) return;
            if (material == null) material = FindMaterial();
            block = new MaterialPropertyBlock();

            var audioGo = new GameObject("Audio_Notificacion");
            audioGo.transform.SetParent(transform, false);
            audioSource = audioGo.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.minDistance = .5f;
            audioSource.maxDistance = 10f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            chime = MakeChime();

            toastRoot = new GameObject("Reunion_Notificacion");
            toastRoot.transform.SetParent(transform, false);
            BuildToast(toastRoot.transform);

            callRoot = new GameObject("Reunion_Videollamada");
            callRoot.transform.SetParent(transform, false);
            BuildCall(callRoot.transform);

            BuildHint();

            toastRoot.SetActive(false);
            callRoot.SetActive(false);
            hintRoot.SetActive(false);
            built = true;
        }

        void BuildToast(Transform parent)
        {
            const float cx = .088f, cy = .070f, w = .128f, h = .050f;
            MakeQuad("Tarjeta", parent, cx, cy, w, h, Z(0), Win);
            AddBlocker(parent.gameObject, w, h, Z(0), cx, cy);
            MakeQuad("Acento", parent, cx - w / 2f + .0025f, cy, .005f, h, Z(1), Blue);
            // Icono de videollamada: cuadro azul con una «cámara» clara.
            MakeQuad("Icono_Fondo", parent, cx - w / 2f + .0155f, cy + .0075f, .016f, .016f, Z(1), Blue);
            MakeQuad("Icono_Camara", parent, cx - w / 2f + .0148f, cy + .0075f, .008f, .006f, Z(2), TextMain);
            MakeText("Titulo", parent, ToastTitle, .060f, Ink, TextAlignmentOptions.Left, cx - w / 2f + .026f + .049f, cy + .0135f, .098f, .009f, FontStyles.Bold, Zt(1));
            MakeText("Cuerpo", parent, ToastBody, .052f, InkMuted, TextAlignmentOptions.Left, cx - w / 2f + .026f + .049f, cy + .0035f, .098f, .008f, FontStyles.Normal, Zt(1));
            joinButton = MakeButton(parent, "Unirse", cx + .030f, cy - .0155f, .040f, .0115f, JoinLabel, .062f, Green, GreenHover, TextMain, Z(1), Join);
        }

        void BuildCall(Transform parent)
        {
            MakeQuad("Fondo", parent, 0f, 0f, ScreenW, ScreenH, Z(0), CallBg);
            AddBlocker(parent.gameObject, ScreenW, ScreenH, Z(0), 0f, 0f);
            MakeQuad("Barra", parent, 0f, .0885f, ScreenW, .023f, Z(1), CallBar);
            MakeText("Titulo", parent, CallTitle, .066f, TextMain, TextAlignmentOptions.Left, -.152f + .090f, .0885f, .180f, .010f, FontStyles.Bold, Zt(2));

            connectingRoot = new GameObject("Conectando");
            connectingRoot.transform.SetParent(parent, false);
            MakeText("Texto", connectingRoot.transform, ConnectingText, .090f, TextMain, TextAlignmentOptions.Center, 0f, -.002f, .200f, .014f, FontStyles.Normal, Zt(2));

            for (int i = 0; i < Participants.Length; i++) BuildParticipantTile(parent, i);
            BuildTuChip(parent);
        }

        void BuildHint()
        {
            hintRoot = new GameObject("Aviso_Laptop_Cerrada");
            MakeQuad("Fondo", hintRoot.transform, 0f, 0f, .52f, .12f, .002f, CallBg);
            var text = MakeText("Texto", hintRoot.transform, HintText, .26f, TextMain, TextAlignmentOptions.Center, 0f, 0f, .50f, .11f, FontStyles.Normal, -.0005f);
            text.textWrappingMode = TextWrappingModes.Normal;
        }

        // ---- Primitivas (mismo estilo que Act1LaptopDesktop: sin iluminación, capas con orden fijo) ----------------

        void AddBlocker(GameObject target, float w, float h, float z, float x, float y)
        {
            var go = new GameObject("Bloqueo");
            go.transform.SetParent(target.transform, false);
            var c = go.AddComponent<BoxCollider>();
            c.size = new Vector3(w, h, .008f);
            c.center = new Vector3(x, y, z - .004f);
            go.AddComponent<XRSimpleInteractable>();
        }

        Btn MakeButton(Transform parent, string name, float x, float y, float w, float h, string text, float fontSize, Color idle, Color hover, Color labelColor, float zQuad, Action onSelect)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(x, y, 0f);
            var b = new Btn { idle = idle, hover = hover };
            b.background = MakeQuad("Fondo", root.transform, 0f, 0f, w, h, zQuad, idle);
            b.label = MakeText("Texto", root.transform, text, fontSize, labelColor, TextAlignmentOptions.Center, 0f, 0f, w - .002f, h - .001f, FontStyles.Bold, zQuad - .0010f);
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(w, h, ColliderDepth);
            collider.center = new Vector3(0f, 0f, zQuad - .004f);
            var interactable = root.AddComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(_ => onSelect());
            interactable.hoverEntered.AddListener(_ => { b.hovered++; Paint(b.background, b.hovered > 0 ? b.hover : b.idle); });
            interactable.hoverExited.AddListener(_ => { b.hovered = Mathf.Max(0, b.hovered - 1); Paint(b.background, b.hovered > 0 ? b.hover : b.idle); });
            return b;
        }

        Renderer MakeQuad(string name, Transform parent, float x, float y, float w, float h, float z, Color color)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, z);
            go.transform.localScale = new Vector3(w, h, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = Quad();
            return Setup(go.GetComponent<MeshRenderer>(), color);
        }

        Renderer MakeCircle(string name, Transform parent, float x, float y, float w, float h, float z, Color color)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, z);
            go.transform.localScale = new Vector3(w, h, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = Circle();
            return Setup(go.GetComponent<MeshRenderer>(), color);
        }

        Material MaterialFor(float z)
        {
            // Cola de render por capa (de atrás hacia delante) dentro del rango opaco, por encima de las capas del escritorio.
            int step = Mathf.Clamp(Mathf.RoundToInt((-.0300f - z) / .0001f), 0, 140);
            int queue = 2300 + step;
            if (layerMaterials.TryGetValue(queue, out var m) && m != null) return m;
            m = new Material(material) { name = material.name + " Reunion " + queue, renderQueue = queue };
            m.SetOverrideTag("RenderType", "Opaque");
            layerMaterials[queue] = m;
            return m;
        }

        Renderer Setup(MeshRenderer renderer, Color color)
        {
            // Las piezas del aviso flotante (z ≈ 0) usan el material base; las de la pantalla, el material de su capa.
            renderer.sharedMaterial = renderer.transform.localPosition.z < -.02f ? MaterialFor(renderer.transform.localPosition.z) : material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Paint(renderer, color);
            return renderer;
        }

        void Paint(Renderer target, Color color)
        {
            if (block == null) block = new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            target.SetPropertyBlock(block);
        }

        TextMeshPro MakeText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align,
            float x, float y, float w, float h, FontStyles style, float z)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, z);
            var label = go.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(w, h);
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.fontStyle = style;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.margin = Vector4.zero;
            label.text = text;
            label.ForceMeshUpdate();
            return label;
        }

        Material FindMaterial()
        {
            // Mismo material sin iluminación que el Overlay de la pantalla (así el shader seguro está en el build).
            Transform overlayBackground = transform.Find("Overlay/Fondo");
            if (overlayBackground == null && transform.parent != null) overlayBackground = transform.parent.Find("Overlay/Fondo");
            var renderer = overlayBackground != null ? overlayBackground.GetComponent<Renderer>() : null;
            if (renderer != null && renderer.sharedMaterial != null) return renderer.sharedMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            return shader != null ? new Material(shader) : null;
        }

        static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "Act3Reunion_Quad" };
            quad.vertices = new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f), new Vector3(.5f, .5f, 0f), new Vector3(-.5f, .5f, 0f) };
            quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            quad.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            quad.RecalculateBounds();
            return quad;
        }

        static Mesh Circle()
        {
            if (circle != null) return circle;
            const int seg = 28;
            var v = new Vector3[seg + 1];
            var n = new Vector3[seg + 1];
            var tri = new int[seg * 3];
            v[0] = Vector3.zero;
            n[0] = Vector3.back;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v[i + 1] = new Vector3(Mathf.Cos(a) * .5f, Mathf.Sin(a) * .5f, 0f);
                n[i + 1] = Vector3.back;
                tri[i * 3] = 0;
                tri[i * 3 + 1] = (i + 1) % seg + 1;
                tri[i * 3 + 2] = i + 1;
            }
            circle = new Mesh { name = "Act3Reunion_Circulo", vertices = v, normals = n, triangles = tri };
            circle.RecalculateBounds();
            return circle;
        }

        // Aviso de notificación sintetizado al vuelo (dos notas), sin archivos de audio.
        static AudioClip MakeChime()
        {
            const int rate = 22050;
            const float length = .9f;
            int total = (int)(rate * length);
            var data = new float[total];
            double[] notes = { 880.0, 1318.5 };
            for (int i = 0; i < total; i++)
            {
                double t = (double)i / rate;
                int k = t < .22 ? 0 : 1;
                double local = k == 0 ? t : t - .22;
                double env = Math.Exp(-local * 6.0) * Math.Min(1.0, local / .006);
                double tone = Math.Sin(2.0 * Math.PI * notes[k] * t) + .3 * Math.Sin(4.0 * Math.PI * notes[k] * t);
                data[i] = (float)(tone * env * .35);
            }
            var clip = AudioClip.Create("Act3_Notificacion", total, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
