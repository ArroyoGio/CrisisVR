using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CrisisVR
{
    /// <summary>
    /// Acto 1 (solo Acto1.unity): escritorio sencillo de la laptop. Con la tapa abierta muestra un escritorio con una carpeta de
    /// documentos (donde está el proyecto entregado, que se puede abrir en un visor de solo lectura), un reproductor de música
    /// opcional (pistas sintetizadas al vuelo, sin archivos de audio) y una barra de tareas.
    ///
    /// No altera la entrega ni la corrección: mientras el acto espera algo de la laptop (Entrega de proyecto, Revisión, Corrección)
    /// esos paneles conservan la pantalla, exactamente como antes. El escritorio queda a un toque en la barra de tareas
    /// («Escritorio») y el panel del acto a otro («Portal académico»). Cada vez que el acto cambia de fase, el panel del acto
    /// vuelve a mostrarse solo. Todo lo demás es opcional.
    /// Cada acción se anota en el registro de eventos de la sesión con el prefijo ACTO1_ESCRITORIO_.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1LaptopDesktop : MonoBehaviour
    {
        // PROPUESTA – VALIDAR CON CLIENTA: todos los textos de este escritorio.
        const string DocumentsName = "Documentos";
        const string MusicName = "Reproductor";
        const string PortalName = "Portal académico";
        const string DesktopName = "Escritorio";
        const string ProjectFile = "proyecto_final.pdf";

        // Colores (misma familia que los paneles existentes: azul = activo, celeste = el rayo lo apunta).
        static readonly Color WallA = new Color(.045f, .085f, .150f);
        static readonly Color WallB = new Color(.060f, .110f, .190f);
        static readonly Color WallLine = new Color(.13f, .36f, .72f);
        static readonly Color IconHover = new Color(.12f, .22f, .38f);
        static readonly Color BarColor = new Color(.025f, .045f, .085f);
        static readonly Color BarButton = new Color(.075f, .110f, .170f);
        static readonly Color BarActive = new Color(.13f, .38f, .78f);
        static readonly Color Win = new Color(.95f, .96f, .98f);
        static readonly Color WinTitle = new Color(.82f, .86f, .91f);
        static readonly Color WinHeader = new Color(.89f, .91f, .94f);
        static readonly Color RowHover = new Color(.78f, .89f, .97f);
        static readonly Color RowSelected = new Color(.84f, .88f, .93f);
        static readonly Color CloseHover = new Color(.86f, .27f, .27f);
        static readonly Color Ink = new Color(.10f, .14f, .20f);
        static readonly Color InkMuted = new Color(.38f, .44f, .52f);
        static readonly Color TextMain = new Color(.93f, .95f, .97f);
        static readonly Color TextDark = new Color(.04f, .09f, .15f);
        static readonly Color Blue = new Color(.13f, .38f, .78f);
        static readonly Color Celeste = new Color(.42f, .76f, .95f);
        static readonly Color Green = new Color(.10f, .55f, .36f);
        static readonly Color Amber = new Color(.96f, .72f, .26f);
        static readonly Color AmberDark = new Color(.82f, .56f, .14f);
        static readonly Color Skeleton = new Color(.78f, .83f, .87f);
        static readonly Color Teal = new Color(.08f, .50f, .58f);
        static readonly Color Red = new Color(.78f, .22f, .22f);
        static readonly Color Disabled = new Color(.55f, .60f, .66f);

        // Capas locales de Laptop_Pantalla (el espectador mira desde -Z). Los paneles del acto llegan hasta ≈ -0,013; el escritorio va delante.
        static float Zq(int layer) => -.0150f - layer * .0015f;
        static float Zt(int layer) => Zq(layer) - .0010f;
        const float ColliderDepth = .012f;
        const float ColliderOffset = -.004f;
        const float Sy = Act1LaptopScreenFit.LayoutStretch;
            const float FontBoost = 1.15f;
            const float WinScale = 1.3f;

        sealed class Btn
        {
            public string id;
            public GameObject root;
            public Renderer background;
            public TextMeshPro label;
            public Color idle, hover, active, labelIdle, labelHover;
            public int hovered;
            public bool isActive;
            public bool disabled;
        }

        sealed class Node
        {
            public string name, kind, type, size;
            public Node parent;
            public readonly List<Node> children = new List<Node>();
            public string[] lines;
            public string Path => parent == null ? name : parent.Path + " > " + name;
        }

        enum Window { None, Files, Viewer, Music, Info }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static Mesh quad, triRight, triLeft;

        [SerializeField] Act1Flow flow;
        [SerializeField] Act1LaptopHingeGrabTransformer hinge;

        Material material;
        MaterialPropertyBlock block;
        Transform lid;
        bool built;

        GameObject desktopRoot, barRoot, filesWin, viewerWin, musicWin, infoWin;
        readonly List<Btn> buttons = new List<Btn>();
        Btn deskButton, portalButton, portalIcon, backButton, viewerClose, viewerBack;
        Renderer portalBadgeBar, portalBadgeIcon;
        TextMeshPro clock, pathText, statusText;
        readonly Btn[] rows = new Btn[4];
        readonly TextMeshPro[] rowType = new TextMeshPro[4];
        readonly TextMeshPro[] rowSize = new TextMeshPro[4];
        readonly GameObject[] rowFolder = new GameObject[4];
        readonly GameObject[] rowDoc = new GameObject[4];
        readonly Renderer[] rowTag = new Renderer[4];

        // Visor
        TextMeshPro viewerTitle, viewerBody, viewerInfoText;
        GameObject viewerProject, viewerTextOnly;
        // Información (Portal sin tareas)
        TextMeshPro infoText;

        // Música
        readonly Btn[] trackRows = new Btn[3];
        Btn playButton, prevButton, nextButton, volDown, volUp;
        GameObject playGlyph, pauseGlyph;
        Renderer progressFill, volumeFill;
        TextMeshPro musicTitle, musicSub, musicTime, musicStatus, volumeText;
        AudioSource audioSource;
        readonly AudioClip[] clips = new AudioClip[3];
        readonly bool[] generating = new bool[3];
        int track;
        bool wantPlay;
        float volume = .4f;
        const float ProgressWidth = .100f;
        const float VolumeWidth = .040f;

        Node root, current, selected;
        Window window = Window.None;
        bool desktopExplicit;
        bool lidWasOpen;
        bool deliveredSeen;
        bool desktopWasVisible;
        int phase = -1;
        int lastClockMinute = -1;

        struct TrackDef
        {
            public string title;
            public int[][] chords;
            public float arpStep, arpDecay, arpGain, padGain, harmonic;
            public int arpPattern;
        }

        static readonly TrackDef[] Tracks =
        {
            new TrackDef { title = "Enfoque suave", arpStep = .5f, arpDecay = 2.6f, arpGain = .16f, padGain = .55f, harmonic = .25f, arpPattern = 1,
                chords = new[] { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 60, 64, 67 }, new[] { 55, 59, 62 } } },
            new TrackDef { title = "Estudio nocturno", arpStep = 1f, arpDecay = 1.4f, arpGain = .13f, padGain = .60f, harmonic = .12f, arpPattern = 2,
                chords = new[] { new[] { 50, 57, 60, 65 }, new[] { 55, 59, 62, 65 }, new[] { 48, 55, 59, 64 }, new[] { 57, 60, 64, 67 } } },
            new TrackDef { title = "Pausa corta", arpStep = .25f, arpDecay = 5.5f, arpGain = .17f, padGain = .45f, harmonic = .35f, arpPattern = 3,
                chords = new[] { new[] { 60, 64, 67 }, new[] { 53, 57, 62 }, new[] { 60, 64, 69 }, new[] { 55, 62, 67 } } },
        };

        public bool DesktopVisible => built && desktopRoot.activeInHierarchy;
        public bool TaskbarVisible => built && barRoot.activeInHierarchy;
        public bool FlowOwnsScreen => phase > 0;
        public bool MusicPlaying => audioSource != null && audioSource.isPlaying;
        public int TrackIndex => track;
        public bool ProjectOpen => window == Window.Viewer && viewerTitle != null && viewerTitle.text.Contains(ProjectFile);
        public string CurrentPath => current != null ? current.Path : string.Empty;
        public string OpenWindow => window.ToString();
        public bool MusicReady(int index) => index >= 0 && index < clips.Length && clips[index] != null;

        void Awake()
        {
            if (flow == null) flow = FindAnyObjectByType<Act1Flow>();
            if (hinge != null) lid = hinge.transform;
        }

        void OnEnable()
        {
            if (flow != null) flow.Delivered += OnDelivered;
        }

        void OnDisable()
        {
            if (flow != null) flow.Delivered -= OnDelivered;
            if (desktopRoot != null) desktopRoot.SetActive(false);
            if (barRoot != null) barRoot.SetActive(false);
        }

        void OnDelivered() => deliveredSeen = true;

        void Start()
        {
            if (flow == null || lid == null)
            {
                Debug.LogError("Act1LaptopDesktop necesita Act1Flow y la bisagra de la laptop (Act1LaptopHingeGrabTransformer).", this);
                enabled = false;
                return;
            }
            Build();
        }

        // ---------------------------------------------------------------- estado

        bool IsLidOpen() => Quaternion.Angle(lid.localRotation, Quaternion.identity) > 5f;

        // 0 = el acto no necesita la laptop; 1 = entrega; 2 = entre la entrega y la decisión; 3 = revisión/corrección; 4 = decisión tomada, acto aún en curso.
        int Phase()
        {
            if (!deliveredSeen) return flow.AwaitingDelivery ? 1 : 0;
            if (flow.Finished) return 0;
            if (flow.AwaitingDecision) return 3;
            if (flow.DecisionRegistrada) return 4;
            return 2;
        }

        void Update()
        {
            if (!built) return;

            bool open = IsLidOpen();
            if (open != lidWasOpen)
            {
                lidWasOpen = open;
                if (!open) PauseMusic(false);
            }

            int p = Phase();
            if (p != phase)
            {
                phase = p;
                desktopExplicit = false;   // el panel del acto vuelve a mostrarse solo en cada cambio de fase
                RefreshBadges();
            }

            bool showDesktop = open && (phase == 0 || desktopExplicit);
            if (desktopRoot.activeSelf != showDesktop) desktopRoot.SetActive(showDesktop);
            if (barRoot.activeSelf != open) barRoot.SetActive(open);

            if (showDesktop != desktopWasVisible)
            {
                desktopWasVisible = showDesktop;
                Log(showDesktop ? "ACTO1_ESCRITORIO_MOSTRADO" : "ACTO1_ESCRITORIO_OCULTO", "fase=" + phase + " t=" + Seconds(Time.timeSinceLevelLoad));
            }

            if (open)
            {
                int minute = DateTime.Now.Minute;
                if (minute != lastClockMinute)
                {
                    lastClockMinute = minute;
                    clock.text = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
                }
                portalButton.isActive = !showDesktop;
                deskButton.isActive = showDesktop;
                Apply(portalButton);
                Apply(deskButton);
            }

            if (flow.Finished && audioSource.isPlaying) { PauseMusic(false); }
            if (showDesktop && window == Window.Music) UpdateMusicUi();
        }

        // ---------------------------------------------------------------- acciones (único punto de entrada: el rayo y las pruebas pasan por aquí)

        bool CanAct() => built && !GamePause.IsPaused && barRoot.activeInHierarchy;

        public void ShowDesktop()
        {
            if (!CanAct()) return;
            if (DesktopVisible && window != Window.None)
            {
                window = Window.None;   // como «mostrar escritorio»: minimiza las ventanas
                Log("ACTO1_ESCRITORIO_VENTANAS_MINIMIZADAS", "t=" + Seconds(Time.timeSinceLevelLoad));
            }
            else if (!DesktopVisible)
            {
                desktopExplicit = true;
            }
            RefreshWindows();
        }

        public void ShowPortal()
        {
            if (!CanAct()) return;
            if (phase > 0)
            {
                desktopExplicit = false;
                Log("ACTO1_ESCRITORIO_PORTAL", "fase=" + phase + " t=" + Seconds(Time.timeSinceLevelLoad));
                return;
            }
            desktopExplicit = false;
            OpenInfo(PortalName, "Sin tareas disponibles por ahora.");
        }

        public void OpenApp(string app)
        {
            if (!CanAct() || !DesktopVisible) return;
            if (app == "files")
            {
                window = Window.Files;
                current = current ?? root;
                selected = null;
                Log("ACTO1_ESCRITORIO_APP_ABIERTA", "app=documentos t=" + Seconds(Time.timeSinceLevelLoad));
            }
            else if (app == "music")
            {
                window = Window.Music;
                Log("ACTO1_ESCRITORIO_APP_ABIERTA", "app=reproductor t=" + Seconds(Time.timeSinceLevelLoad));
            }
            RefreshWindows();
        }

        void OpenInfo(string title, string text)
        {
            window = Window.Info;
            infoText.text = "<b>" + title + "</b>\n\n" + text;
            // La ventana de información se muestra sobre el escritorio aunque el acto no use la pantalla.
            RefreshWindows();
        }

        public void CloseWindow()
        {
            if (!CanAct() || window == Window.None) return;
            var closed = window;
            window = closed == Window.Viewer ? Window.Files : Window.None;
            Log("ACTO1_ESCRITORIO_VENTANA_CERRADA", "ventana=" + closed + " t=" + Seconds(Time.timeSinceLevelLoad));
            RefreshWindows();
        }

        public void OpenFolderByName(string name)
        {
            if (current == null) return;
            foreach (var child in current.children)
                if (child.name == name) { SelectNode(child); return; }
        }

        public void GoBack()
        {
            if (!CanAct() || window != Window.Files || current == null || current.parent == null) return;
            current = current.parent;
            selected = null;
            Log("ACTO1_ESCRITORIO_CARPETA", "ruta=" + current.Path + " via=atras t=" + Seconds(Time.timeSinceLevelLoad));
            RefreshFiles();
        }

        void SelectNode(Node node)
        {
            if (!CanAct() || window != Window.Files) return;
            if (node.kind == "folder")
            {
                current = node;
                selected = null;
                Log("ACTO1_ESCRITORIO_CARPETA", "ruta=" + node.Path + " t=" + Seconds(Time.timeSinceLevelLoad));
            }
            else if (node.kind == "pdf" || node.kind == "txt")
            {
                selected = node;
                OpenFile(node);
            }
            else
            {
                selected = node;
                Log("ACTO1_ESCRITORIO_ARCHIVO", "nombre=" + node.name + " accion=seleccionado t=" + Seconds(Time.timeSinceLevelLoad));
            }
            RefreshFiles();
        }

        void OpenFile(Node node)
        {
            window = Window.Viewer;
            bool project = node.name == ProjectFile;
            viewerTitle.text = node.name;
            viewerProject.SetActive(project);
            viewerTextOnly.SetActive(!project);
            if (project)
            {
                viewerInfoText.text = "<b>Proyecto final</b>\nCurso: Ingeniería de Software\nArchivo: " + ProjectFile +
                    "\nEstado: " + (deliveredSeen ? "Entregado" : "Sin entregar");
            }
            else
            {
                viewerBody.text = string.Join("\n", node.lines);
            }
            Log("ACTO1_ESCRITORIO_ARCHIVO", "nombre=" + node.name + " accion=abierto" + (project ? " proyecto=si" : "") +
                " entregado=" + (deliveredSeen ? "si" : "no") + " t=" + Seconds(Time.timeSinceLevelLoad));
            RefreshWindows();
        }

        // ---------------------------------------------------------------- música

        public void MusicToggle()
        {
            if (!CanAct() || window != Window.Music) return;
            if (audioSource.isPlaying) PauseMusic(true);
            else StartTrack(track, true);
        }

        public void MusicNext() => MusicStep(1);
        public void MusicPrevious() => MusicStep(-1);

        void MusicStep(int delta)
        {
            if (!CanAct() || window != Window.Music) return;
            bool resume = audioSource.isPlaying || wantPlay;
            track = (track + delta + Tracks.Length) % Tracks.Length;
            Log("ACTO1_ESCRITORIO_MUSICA", "accion=" + (delta > 0 ? "siguiente" : "anterior") + " pista=" + (track + 1) + " t=" + Seconds(Time.timeSinceLevelLoad));
            StartTrack(track, resume);
        }

        public void MusicSelect(int index)
        {
            if (!CanAct() || window != Window.Music || index < 0 || index >= Tracks.Length) return;
            track = index;
            Log("ACTO1_ESCRITORIO_MUSICA", "accion=elegir pista=" + (track + 1) + " t=" + Seconds(Time.timeSinceLevelLoad));
            StartTrack(track, true);
        }

        public void MusicVolume(int step)
        {
            if (!CanAct() || window != Window.Music) return;
            volume = Mathf.Clamp01(Mathf.Round((volume + step * .1f) * 10f) / 10f);
            audioSource.volume = volume * .6f;
            Log("ACTO1_ESCRITORIO_MUSICA", "accion=volumen valor=" + Mathf.RoundToInt(volume * 100f) + " t=" + Seconds(Time.timeSinceLevelLoad));
            UpdateMusicUi();
        }

        void PauseMusic(bool byPlayer)
        {
            wantPlay = false;
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Pause();
                Log("ACTO1_ESCRITORIO_MUSICA", "accion=" + (byPlayer ? "pausa" : "pausa_automatica") + " pista=" + (track + 1) + " t=" + Seconds(Time.timeSinceLevelLoad));
            }
            if (built) UpdateMusicUi();
        }

        void StartTrack(int index, bool play)
        {
            wantPlay = play;
            if (clips[index] == null)
            {
                if (!generating[index]) StartCoroutine(GenerateTrack(index));
                UpdateMusicUi();
                return;
            }
            if (audioSource.clip != clips[index])
            {
                audioSource.Stop();
                audioSource.clip = clips[index];
            }
            if (play)
            {
                audioSource.volume = volume * .6f;
                audioSource.Play();
                wantPlay = false;
                Log("ACTO1_ESCRITORIO_MUSICA", "accion=reproducir pista=" + (index + 1) + " t=" + Seconds(Time.timeSinceLevelLoad));
            }
            else audioSource.Pause();
            UpdateMusicUi();
        }

        static double Hz(int midi) => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);

        // Síntesis simple (pad + arpegio suave) repartida en varios fotogramas para no producir tirones en el visor.
        IEnumerator GenerateTrack(int index)
        {
            generating[index] = true;
            const int rate = 22050;
            const float segLen = 4f;
            const int segs = 8;
            int total = (int)(segLen * segs * rate);
            var def = Tracks[index];
            var data = new float[total];
            const int perFrame = 11025;
            for (int i = 0; i < total; i++)
            {
                double t = (double)i / rate;
                int seg = Math.Min((int)(t / segLen), segs - 1);
                double local = t - seg * segLen;
                var chord = def.chords[seg % def.chords.Length];

                double env = Math.Min(1.0, local / .9) * Math.Min(1.0, (segLen - local) / 1.4);
                double pad = 0;
                for (int n = 0; n < chord.Length; n++)
                {
                    double ph = 2.0 * Math.PI * Hz(chord[n]) * t;
                    pad += Math.Sin(ph) + def.harmonic * Math.Sin(2.0 * ph);
                }
                pad *= env * def.padGain / chord.Length;

                double arpT = local % def.arpStep;
                int step = (int)(local / def.arpStep);
                int note = chord[(step * def.arpPattern) % chord.Length] + 12;
                double ae = Math.Exp(-arpT * def.arpDecay) * Math.Min(1.0, arpT / .01);
                double arp = Math.Sin(2.0 * Math.PI * Hz(note) * t) * ae * def.arpGain;

                double edge = Math.Min(1.0, Math.Min(t / .03, (total - i) / (rate * .03)));
                data[i] = (float)((pad + arp) * edge * .5);
                if (i % perFrame == perFrame - 1) yield return null;
            }
            var clip = AudioClip.Create("Act1_" + def.title, total, 1, rate, false);
            clip.SetData(data, 0);
            clips[index] = clip;
            generating[index] = false;
            if (wantPlay && track == index && this != null) StartTrack(index, true);
            else if (built) UpdateMusicUi();
        }

        // ---------------------------------------------------------------- estado visual

        void RefreshWindows()
        {
            filesWin.SetActive(window == Window.Files);
            viewerWin.SetActive(window == Window.Viewer);
            musicWin.SetActive(window == Window.Music);
            infoWin.SetActive(window == Window.Info);
            if (window == Window.Files) RefreshFiles();
            if (window == Window.Music) UpdateMusicUi();
            foreach (var b in buttons) if (b.hovered > 0 && !b.root.activeInHierarchy) { b.hovered = 0; Apply(b); }
        }

        void RefreshBadges()
        {
            bool pending = phase == 1 || phase == 3;
            if (portalBadgeBar != null) portalBadgeBar.gameObject.SetActive(pending);
            if (portalBadgeIcon != null) portalBadgeIcon.gameObject.SetActive(pending);
        }

        void RefreshFiles()
        {
            pathText.text = current.Path;
            backButton.disabled = current.parent == null;
            Apply(backButton);
            for (int i = 0; i < rows.Length; i++)
            {
                bool used = i < current.children.Count;
                rows[i].root.SetActive(used);
                if (!used) continue;
                var node = current.children[i];
                rows[i].label.text = node.name;
                rowType[i].text = node.type;
                rowSize[i].text = node.size;
                bool folder = node.kind == "folder";
                rowFolder[i].SetActive(folder);
                rowDoc[i].SetActive(!folder);
                if (!folder) Paint(rowTag[i], node.kind == "pdf" ? Red : node.kind == "zip" ? AmberDark : Blue);
                rows[i].isActive = node == selected;
                Apply(rows[i]);
            }
            if (selected != null)
                statusText.text = selected.name + " · " + selected.type + " · " + selected.size +
                    (selected.name == ProjectFile || selected.name == "proyecto_final.zip" ? " · " + (deliveredSeen ? "Entregado" : "Sin entregar") : string.Empty);
            else
                statusText.text = current.children.Count + (current.children.Count == 1 ? " elemento" : " elementos");
        }

        static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (s / 60).ToString(CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        void UpdateMusicUi()
        {
            var def = Tracks[track];
            musicTitle.text = def.title;
            musicSub.text = "Pista " + (track + 1) + " de " + Tracks.Length;
            bool ready = clips[track] != null;
            bool playing = audioSource.isPlaying;
            float length = ready ? clips[track].length : 32f;
            float pos = ready && audioSource.clip == clips[track] ? audioSource.time : 0f;
            float fraction = Mathf.Clamp01(length > 0f ? pos / length : 0f);
            SetFill(progressFill, ProgressWidth, fraction);
            musicTime.text = FormatTime(pos) + " / " + FormatTime(length);
            playGlyph.SetActive(!playing);
            pauseGlyph.SetActive(playing);
            musicStatus.text = generating[track] ? "Preparando pista..." : playing ? "Reproduciendo" : "En pausa";
            SetFill(volumeFill, VolumeWidth, volume);
            volumeText.text = Mathf.RoundToInt(volume * 100f) + "%";
            for (int i = 0; i < trackRows.Length; i++)
            {
                trackRows[i].isActive = i == track;
                Apply(trackRows[i]);
            }
        }

        static void SetFill(Renderer fill, float fullWidth, float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            var scale = fill.transform.localScale;
            scale.x = Mathf.Max(.0001f, fullWidth * fraction);
            fill.transform.localScale = scale;
            var pos = fill.transform.localPosition;
            pos.x = -fullWidth / 2f + scale.x / 2f;
            fill.transform.localPosition = pos;
        }

        void Apply(Btn b)
        {
            bool hovered = b.hovered > 0 && !b.disabled;
            Color fill = b.disabled ? Disabled : hovered ? b.hover : b.isActive ? b.active : b.idle;
            Paint(b.background, fill);
            if (b.label != null) b.label.color = hovered ? b.labelHover : b.labelIdle;
        }

        void Paint(Renderer target, Color color)
        {
            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            target.SetPropertyBlock(block);
        }

        // ---------------------------------------------------------------- construcción

        void Build()
        {
            material = FindMaterial();
            if (material == null)
            {
                Debug.LogError("Act1LaptopDesktop: no se encontró el material de la pantalla.", this);
                enabled = false;
                return;
            }
            block = new MaterialPropertyBlock();
            root = BuildTree();
            current = root;

            var audioGo = new GameObject("Audio_Reproductor");
            audioGo.transform.SetParent(transform, false);
            audioSource = audioGo.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = true;
            audioSource.spatialBlend = 1f;
            audioSource.minDistance = .4f;
            audioSource.maxDistance = 8f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.volume = volume * .6f;

            desktopRoot = new GameObject("Escritorio");
            desktopRoot.transform.SetParent(transform, false);
            Act1LaptopScreenFit.Apply(desktopRoot.transform);
            barRoot = new GameObject("Barra_Tareas");
            barRoot.transform.SetParent(transform, false);
            Act1LaptopScreenFit.Apply(barRoot.transform);

            BuildWallpaperAndIcons(desktopRoot.transform);
            filesWin = BuildFilesWindow(desktopRoot.transform);
            viewerWin = BuildViewerWindow(desktopRoot.transform);
            musicWin = BuildMusicWindow(desktopRoot.transform);
            infoWin = BuildInfoWindow(desktopRoot.transform);
            BuildTaskbar(barRoot.transform);

            built = true;
            RefreshWindows();
            RefreshBadges();
            desktopRoot.SetActive(false);
            barRoot.SetActive(false);
        }

        static Node Add(Node parent, string name, string kind, string type, string size, params string[] lines)
        {
            var n = new Node { name = name, kind = kind, type = type, size = size, parent = parent, lines = lines };
            parent.children.Add(n);
            return n;
        }

        static Node BuildTree()
        {
            var r = new Node { name = DocumentsName, kind = "folder", type = "Carpeta", size = string.Empty };
            var project = Add(r, "Proyecto final", "folder", "Carpeta", string.Empty);
            Add(project, ProjectFile, "pdf", "Documento PDF", "1,8 MB");
            Add(project, "proyecto_final.zip", "zip", "Archivo comprimido", "2,4 MB");
            var notes = Add(r, "Apuntes", "folder", "Carpeta", string.Empty);
            Add(notes, "notas_de_clase.txt", "txt", "Documento de texto", "4 KB",
                "Notas de clase", "Ingeniería de Software", string.Empty,
                "- Los requisitos orientan el diseño del proyecto.",
                "- Dividir el trabajo en módulos pequeños facilita el avance.",
                "- Las reuniones del equipo se registran en un acta.");
            Add(notes, "referencias.txt", "txt", "Documento de texto", "2 KB",
                "Referencias del curso", string.Empty,
                "1. Sommerville, I. Ingeniería de Software.",
                "2. Pressman, R. Ingeniería del software: un enfoque práctico.",
                "3. Material del curso en el portal académico.");
            return r;
        }

        void BuildWallpaperAndIcons(Transform parent)
        {
            var plate = new GameObject("Fondo").transform;
            plate.SetParent(parent, false);
            MakeQuad("Pared", plate, 0f, 0f, .32f, .20f, Zq(0), WallA);
            MakeQuad("Banda", plate, 0f, -.058f, .32f, .084f, Zq(0) - .0003f, WallB);
            MakeQuad("Linea", plate, 0f, -.016f, .32f, .0015f, Zq(0) - .0006f, WallLine);
            AddBlocker(plate.gameObject, .32f, .20f, Zq(0));

            // Iconos de escritorio (columna izquierda).
            MakeIcon(parent, "Icono_Documentos", -.118f, .060f, DocumentsName, g =>
            {
                MakeQuad("Carpeta_Pestana", g, -.008f, .0125f, .013f, .005f, Zq(1), AmberDark);
                MakeQuad("Carpeta_Fondo", g, 0f, 0f, .032f, .022f, Zq(1) - .0002f, AmberDark);
                MakeQuad("Carpeta_Frente", g, 0f, -.002f, .032f, .018f, Zq(1) - .0004f, Amber);
            }, () => OpenApp("files"));

            MakeIcon(parent, "Icono_Reproductor", -.118f, .008f, MusicName, g =>
            {
                MakeQuad("Musica_Fondo", g, 0f, 0f, .030f, .030f, Zq(1), Teal);
                MakeTri("Musica_Play", g, .001f, 0f, .012f, .014f, Zq(1) - .0004f, TextMain, false);
            }, () => OpenApp("music"));

            var portal = MakeIcon(parent, "Icono_Portal", -.118f, -.044f, PortalName, g =>
            {
                MakeQuad("Portal_Ventana", g, 0f, 0f, .034f, .026f, Zq(1), Win);
                MakeQuad("Portal_Barra", g, 0f, .0095f, .034f, .007f, Zq(1) - .0003f, Blue);
                MakeQuad("Portal_Linea1", g, 0f, -.001f, .024f, .0025f, Zq(1) - .0003f, Skeleton);
                MakeQuad("Portal_Linea2", g, -.003f, -.006f, .018f, .0025f, Zq(1) - .0003f, Skeleton);
                portalBadgeIcon = MakeQuad("Portal_Aviso", g, .0165f, .0125f, .007f, .007f, Zq(1) - .0008f, Red);
            }, ShowPortal);
            portalIcon = portal;
        }

        Btn MakeIcon(Transform parent, string name, float x, float y, string label, Action<Transform> glyph, Action onSelect)
        {
            // El fondo del icono coincide con el del escritorio donde está (pared o banda inferior) para que no se vea un recuadro.
            Color bg = y < -.02f ? WallB : WallA;
            var b = MakeButton(parent, name, x, y, .076f, .046f, string.Empty, .05f, bg, IconHover, bg, Zq(1), onSelect);
            b.active = bg;
            var g = new GameObject("Glifo").transform;
            g.SetParent(b.root.transform, false);
            g.localPosition = new Vector3(0f, .010f, 0f);
            g.localScale = new Vector3(1.25f, 1.25f / Sy, 1f);
            glyph(g);
            MakeText("Etiqueta", b.root.transform, label, .068f, TextMain, TextAlignmentOptions.Center, 0f, -.0175f, .076f, .008f, FontStyles.Normal, false, Zt(2));
            return b;
        }

        void BuildTaskbar(Transform parent)
        {
            MakeQuad("Barra", parent, 0f, -.0927f, .32f, .0150f, Zq(8), BarColor);
            AddBlocker(parent.gameObject, .32f, .0150f, Zq(8), -.0927f);

            deskButton = MakeButton(parent, "Barra_Escritorio", -.1225f, -.0927f, .066f, .0120f, DesktopName, .070f, BarButton, Celeste, TextMain, Zq(9), ShowDesktop);
            deskButton.active = BarActive; deskButton.labelHover = TextDark;
            portalButton = MakeButton(parent, "Barra_Portal", -.0405f, -.0927f, .090f, .0120f, PortalName, .070f, BarButton, Celeste, TextMain, Zq(9), ShowPortal);
            portalButton.active = BarActive; portalButton.labelHover = TextDark;
            portalBadgeBar = MakeQuad("Barra_Aviso", portalButton.root.transform, .040f, .0035f, .0050f, .0050f, Zq(9) - .0006f, Red, true);
            clock = MakeText("Reloj", parent, string.Empty, .070f, TextMain, TextAlignmentOptions.Right, .1385f, -.0927f, .040f, .010f, FontStyles.Normal, false, Zt(9));
        }

        // Ventana base con barra de título y botón de cierre. Devuelve la raíz (centrada en x,y).
        GameObject MakeWindow(Transform parent, string name, string title, float x, float y, float w, float h, out TextMeshPro titleText, Action onClose)
        {
            var win = new GameObject(name).transform;
            win.SetParent(parent, false);
            win.localPosition = new Vector3(x, y * Sy, 0f);
            win.localScale = new Vector3(WinScale, WinScale, 1f);
            MakeQuad("Cuerpo", win, 0f, 0f, w, h, Zq(3), Win);
            AddBlocker(win.gameObject, w, h, Zq(3));
            MakeQuad("Titulo_Fondo", win, 0f, h / 2f - .006f, w, .012f, Zq(4), WinTitle);
            titleText = MakeText("Titulo", win, title, .062f, Ink, TextAlignmentOptions.Left, -w / 2f + .005f + (w - .030f) / 2f, h / 2f - .006f, w - .030f, .010f, FontStyles.Bold, false, Zt(4));
            var close = MakeButton(win, "Cerrar", w / 2f - .0095f, h / 2f - .006f, .017f, .0120f, "×", .09f, WinTitle, CloseHover, Ink, Zq(5), onClose);
            close.labelHover = TextMain;
            return win.gameObject;
        }

        GameObject BuildFilesWindow(Transform parent)
        {
            TextMeshPro title;
            var go = MakeWindow(parent, "Ventana_Documentos", DocumentsName, 0f, .0075f, .232f, .125f, out title, CloseWindow);
            var w = go.transform;

            backButton = MakeButton(w, "Atras", -.094f, .0415f, .034f, .0115f, "Atrás", .060f, WinTitle, RowHover, Ink, Zq(5), GoBack);
            backButton.labelHover = Ink;
            pathText = MakeText("Ruta", w, string.Empty, .062f, Ink, TextAlignmentOptions.Left, -.0765f + .0975f, .0415f, .195f, .010f, FontStyles.Normal, false, Zt(4));

            MakeQuad("Encabezado", w, 0f, .0285f, .224f, .0085f, Zq(4), WinHeader);
            MakeText("Col_Nombre", w, "Nombre", .054f, InkMuted, TextAlignmentOptions.Left, -.040f, .0285f, .098f, .007f, FontStyles.Bold, false, Zt(4));
            MakeText("Col_Tipo", w, "Tipo", .054f, InkMuted, TextAlignmentOptions.Left, .040f, .0285f, .060f, .007f, FontStyles.Bold, false, Zt(4));
            MakeText("Col_Tamano", w, "Tamaño", .054f, InkMuted, TextAlignmentOptions.Right, .084f, .0285f, .056f, .007f, FontStyles.Bold, false, Zt(4));

            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                float y = .0150f - i * .0185f;
                var row = MakeButton(w, "Fila_" + (i + 1), 0f, y, .224f, .0165f, string.Empty, .062f, Win, RowHover, Ink, Zq(4), () =>
                {
                    if (index < current.children.Count) SelectNode(current.children[index]);
                });
                row.active = RowSelected;
                // El texto del nombre va aparte para alinearlo a la izquierda junto al icono.
                row.label.alignment = TextAlignmentOptions.Left;
                row.label.rectTransform.sizeDelta = new Vector2(.098f, .010f);
                row.label.transform.localPosition = new Vector3(-.040f, 0f, Zt(5));
                row.label.fontStyle = FontStyles.Normal;

                var folder = new GameObject("Ico_Carpeta").transform;
                folder.SetParent(row.root.transform, false);
            folder.localScale = new Vector3(1f, 1f / Sy, 1f);
                MakeQuad("Fondo", folder, -.100f, 0f, .014f, .0105f, Zq(5), AmberDark);
                MakeQuad("Frente", folder, -.100f, -.0005f, .014f, .0085f, Zq(5) - .0002f, Amber);
                var doc = new GameObject("Ico_Doc").transform;
                doc.SetParent(row.root.transform, false);
            doc.localScale = new Vector3(1f, 1f / Sy, 1f);
                MakeQuad("Hoja", doc, -.100f, 0f, .010f, .0135f, Zq(5), Skeleton);
                rowTag[i] = MakeQuad("Etiqueta", doc, -.100f, -.0038f, .010f, .0045f, Zq(5) - .0002f, Red);

                rowType[i] = MakeText("Tipo", row.root.transform, string.Empty, .056f, InkMuted, TextAlignmentOptions.Left, .040f, 0f, .060f, .008f, FontStyles.Normal, false, Zt(5));
                rowSize[i] = MakeText("Tamano", row.root.transform, string.Empty, .056f, InkMuted, TextAlignmentOptions.Right, .084f, 0f, .056f, .008f, FontStyles.Normal, false, Zt(5));
                rowFolder[i] = folder.gameObject;
                rowDoc[i] = doc.gameObject;
                rows[i] = row;
            }

            MakeQuad("Estado_Fondo", w, 0f, -.0545f, .224f, .0095f, Zq(4), WinHeader);
            statusText = MakeText("Estado", w, string.Empty, .056f, InkMuted, TextAlignmentOptions.Left, -.1115f + .1045f, -.0545f, .209f, .008f, FontStyles.Normal, false, Zt(4));
            return go;
        }

        GameObject BuildViewerWindow(Transform parent)
        {
            var go = MakeWindow(parent, "Ventana_Visor", "Visor", 0f, .0075f, .232f, .125f, out viewerTitle, CloseWindow);
            var w = go.transform;

            // Modo proyecto: hoja ilustrativa con las cuatro secciones y ficha del proyecto.
            viewerProject = new GameObject("Proyecto");
            viewerProject.transform.SetParent(w, false);
            var p = viewerProject.transform;
            MakeQuad("Hoja", p, -.058f, -.0055f, .108f, .102f, Zq(4), Win == Color.white ? Win : new Color(.99f, .99f, 1f));
            MakeQuad("Hoja_Borde", p, -.058f, -.0055f, .110f, .104f, Zq(4) + .0002f, Skeleton);
            MakeQuad("Hoja_Cuerpo", p, -.058f, -.0055f, .108f, .102f, Zq(4), new Color(.99f, .99f, 1f));
            MakeText("Hoja_Titulo", p, "Proyecto final", .082f, Ink, TextAlignmentOptions.Left, -.058f, .0395f, .098f, .010f, FontStyles.Bold, false, Zt(5));
            MakeQuad("Hoja_Separador", p, -.058f, .0325f, .098f, .0015f, Zq(5), Skeleton);
            string[] sections = { "1. Introducción", "2. Diseño", "3. Implementación", "4. Pruebas" };
            for (int i = 0; i < sections.Length; i++)
            {
                float top = .0255f - i * .0205f;
                MakeText("Seccion_" + (i + 1), p, sections[i], .060f, Ink, TextAlignmentOptions.Left, -.058f, top - .0030f, .098f, .008f, FontStyles.Bold, false, Zt(5));
                MakeQuad("Linea_" + (i + 1) + "a", p, -.058f, top - .0105f, .096f, .0018f, Zq(5), Skeleton);
                MakeQuad("Linea_" + (i + 1) + "b", p, -.068f, top - .0145f, .076f, .0018f, Zq(5), Skeleton);
            }
            MakeQuad("Ficha", p, .0585f, -.0055f, .112f, .102f, Zq(4), WinHeader);
            viewerInfoText = MakeText("Ficha_Texto", p, string.Empty, .062f, Ink, TextAlignmentOptions.TopLeft, .0585f, .020f, .104f, .050f, FontStyles.Normal, true, Zt(5));
            MakeText("Ficha_Nota", p, "Documento ilustrativo del prototipo.", .054f, InkMuted, TextAlignmentOptions.TopLeft, .0585f, -.030f, .104f, .016f, FontStyles.Italic, true, Zt(5));
            viewerBack = MakeButton(p, "Volver", .0585f, -.0485f, .060f, .0125f, "Volver a la carpeta", .056f, Blue, Celeste, TextMain, Zq(5), CloseWindow);
            viewerBack.labelHover = TextDark;

            // Modo texto: cuerpo de un archivo de texto.
            viewerTextOnly = new GameObject("Texto");
            viewerTextOnly.transform.SetParent(w, false);
            viewerBody = MakeText("Cuerpo_Texto", viewerTextOnly.transform, string.Empty, .068f, Ink, TextAlignmentOptions.TopLeft, 0f, -.003f, .210f, .090f, FontStyles.Normal, true, Zt(4));
            return go;
        }

        GameObject BuildInfoWindow(Transform parent)
        {
            TextMeshPro title;
            var go = MakeWindow(parent, "Ventana_Info", PortalName, 0f, .0075f, .160f, .070f, out title, CloseWindow);
            infoText = MakeText("Texto", go.transform, string.Empty, .068f, Ink, TextAlignmentOptions.TopLeft, 0f, -.006f, .146f, .046f, FontStyles.Normal, true, Zt(4));
            return go;
        }

        GameObject BuildMusicWindow(Transform parent)
        {
            TextMeshPro title;
            var go = MakeWindow(parent, "Ventana_Reproductor", MusicName, 0f, .0075f, .232f, .125f, out title, CloseWindow);
            var w = go.transform;

            MakeText("Lista_Titulo", w, "PISTAS", .054f, InkMuted, TextAlignmentOptions.Left, -.062f, .0455f, .104f, .008f, FontStyles.Bold, false, Zt(4));
            for (int i = 0; i < Tracks.Length; i++)
            {
                int index = i;
                var row = MakeButton(w, "Pista_" + (i + 1), -.062f, .030f - i * .0195f, .104f, .0175f, Tracks[i].title, .062f, Win, RowHover, Ink, Zq(4), () => MusicSelect(index));
                row.active = RowSelected;
                row.label.alignment = TextAlignmentOptions.Left;
                row.label.rectTransform.sizeDelta = new Vector2(.080f, .010f);
                row.label.transform.localPosition = new Vector3(-.0115f, 0f, Zt(5));
                trackRows[i] = row;
            }
            MakeQuad("Separador", w, 0f, -.002f, .0015f, .100f, Zq(4), Skeleton);

            musicTitle = MakeText("Titulo_Pista", w, string.Empty, .090f, Ink, TextAlignmentOptions.Left, .0565f, .040f, .104f, .012f, FontStyles.Bold, false, Zt(4));
            musicSub = MakeText("Subtitulo_Pista", w, string.Empty, .056f, InkMuted, TextAlignmentOptions.Left, .0565f, .029f, .104f, .008f, FontStyles.Normal, false, Zt(4));

            MakeQuad("Progreso_Fondo", w, .0565f, .0125f, ProgressWidth, .004f, Zq(4), Skeleton);
            progressFill = MakeQuad("Progreso", w, .0565f - ProgressWidth / 2f, .0125f, .0001f, .004f, Zq(4) - .0003f, Blue);
            musicTime = MakeText("Tiempo", w, string.Empty, .054f, InkMuted, TextAlignmentOptions.Center, .0565f, .0045f, .104f, .008f, FontStyles.Normal, false, Zt(4));

            prevButton = MakeButton(w, "Anterior", .0565f - .030f, -.0155f, .022f, .016f, string.Empty, .05f, WinTitle, RowHover, Ink, Zq(4), MusicPrevious);
            MakeTri("Anterior_Triangulo", prevButton.root.transform, .002f, 0f, .008f, .009f, Zq(5), Ink, true);
            MakeQuad("Anterior_Barra", prevButton.root.transform, -.0055f, 0f, .0018f, .009f, Zq(5), Ink, true);
            playButton = MakeButton(w, "Reproducir", .0565f, -.0155f, .030f, .020f, string.Empty, .05f, Blue, Celeste, TextMain, Zq(4), MusicToggle);
            playGlyph = new GameObject("Glifo_Play");
            playGlyph.transform.SetParent(playButton.root.transform, false);
            MakeTri("Play", playGlyph.transform, .001f, 0f, .010f, .011f, Zq(5), TextMain, false);
            pauseGlyph = new GameObject("Glifo_Pausa");
            pauseGlyph.transform.SetParent(playButton.root.transform, false);
            MakeQuad("Pausa_A", pauseGlyph.transform, -.0030f, 0f, .0030f, .011f, Zq(5), TextMain, true);
            MakeQuad("Pausa_B", pauseGlyph.transform, .0030f, 0f, .0030f, .011f, Zq(5), TextMain, true);
            nextButton = MakeButton(w, "Siguiente", .0565f + .030f, -.0155f, .022f, .016f, string.Empty, .05f, WinTitle, RowHover, Ink, Zq(4), MusicNext);
            MakeTri("Siguiente_Triangulo", nextButton.root.transform, -.002f, 0f, .008f, .009f, Zq(5), Ink, false);
            MakeQuad("Siguiente_Barra", nextButton.root.transform, .0055f, 0f, .0018f, .009f, Zq(5), Ink, true);

            MakeText("Volumen_Etiqueta", w, "Volumen", .054f, InkMuted, TextAlignmentOptions.Left, .0565f - .0415f + .0150f, -.0385f, .030f, .008f, FontStyles.Normal, false, Zt(4));
            volDown = MakeButton(w, "Vol_Menos", .0565f - .0225f, -.0385f, .012f, .0095f, "-", .090f, WinTitle, RowHover, Ink, Zq(4), () => MusicVolume(-1));
            MakeQuad("Vol_Fondo", w, .0565f + .0015f, -.0385f, VolumeWidth, .003f, Zq(4), Skeleton);
            volumeFill = MakeQuad("Vol_Nivel", w, .0565f + .0015f - VolumeWidth / 2f, -.0385f, .0001f, .003f, Zq(4) - .0003f, Blue);
            volUp = MakeButton(w, "Vol_Mas", .0565f + .0255f, -.0385f, .012f, .0095f, "+", .090f, WinTitle, RowHover, Ink, Zq(4), () => MusicVolume(1));
            volumeText = MakeText("Vol_Valor", w, string.Empty, .054f, InkMuted, TextAlignmentOptions.Left, .0565f + .0335f + .011f, -.0385f, .026f, .008f, FontStyles.Normal, false, Zt(4));

            musicStatus = MakeText("Estado_Musica", w, string.Empty, .054f, InkMuted, TextAlignmentOptions.Left, -.062f, -.0545f, .104f, .008f, FontStyles.Normal, false, Zt(4));
            MakeText("Nota_Musica", w, "Pistas generadas para esta simulación.", .050f, InkMuted, TextAlignmentOptions.Left, .0565f, -.0545f, .108f, .008f, FontStyles.Italic, false, Zt(4));
            return go;
        }

        // ---------------------------------------------------------------- primitivas

        // Placa con collider: tapa lo que hay detrás para que el rayo no agarre la tapa ni toque los paneles del acto por debajo.
        void AddBlocker(GameObject target, float w, float h, float z, float y = 0f)
        {
            var go = new GameObject("Bloqueo");
            go.transform.SetParent(target.transform, false);
            var c = go.AddComponent<BoxCollider>();
            c.size = new Vector3(w, h * Sy, .008f);
            c.center = new Vector3(0f, y * Sy, z - .004f);
            go.AddComponent<XRSimpleInteractable>();
        }

        Btn MakeButton(Transform parent, string name, float x, float y, float w, float h, string text, float fontSize, Color idle, Color hover, Color labelColor, float zQuad, Action onSelect)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(x, y * Sy, 0f);

            var b = new Btn { id = name, root = root, idle = idle, hover = hover, active = idle, labelIdle = labelColor, labelHover = labelColor == TextMain ? TextDark : Ink };
            b.background = MakeQuad("Fondo", root.transform, 0f, 0f, w, h, zQuad, idle);
            b.label = MakeText("Texto", root.transform, text, fontSize, labelColor, TextAlignmentOptions.Center, 0f, 0f, w - .002f, h - .001f, FontStyles.Bold, false, zQuad - .0010f);

            // El collider va antes que el interactable: XRI toma los colliders al despertar.
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(Mathf.Max(w, Act1LaptopScreenFit.MinHit), Mathf.Max(h * Sy, Act1LaptopScreenFit.MinHit), ColliderDepth);
            collider.center = new Vector3(0f, 0f, zQuad - .004f);
            var interactable = root.AddComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(_ => { if (!b.disabled) onSelect(); });
            interactable.hoverEntered.AddListener(_ => { b.hovered++; Apply(b); });
            interactable.hoverExited.AddListener(_ => { b.hovered = Mathf.Max(0, b.hovered - 1); Apply(b); });
            buttons.Add(b);
            return b;
        }

        Renderer MakeQuad(string name, Transform parent, float x, float y, float w, float h, float z, Color color, bool keepShape = false)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y * Sy, z);
            go.transform.localScale = new Vector3(w, keepShape ? h : h * Sy, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = Quad();
            return Setup(go.GetComponent<MeshRenderer>(), color);
        }

        Renderer MakeTri(string name, Transform parent, float x, float y, float w, float h, float z, Color color, bool left)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y * Sy, z);
            go.transform.localScale = new Vector3(w, h, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = Triangle(left);
            return Setup(go.GetComponent<MeshRenderer>(), color);
        }

        // Cada capa del escritorio se dibuja en su propia cola de render, de atrás hacia delante, y SÍ escribe profundidad:
        // así el escritorio sigue tapando los paneles del acto que hay detrás (informe, entrega) y su texto.
        // El orden fijo por capa evita el parpadeo (z-fighting) entre quads casi coplanares según el ángulo de visión.
        readonly Dictionary<int, Material> layerMaterials = new Dictionary<int, Material>();

        Material MaterialFor(float z)
        {
            int step = Mathf.Clamp(Mathf.RoundToInt((-.0120f - z) / .0001f), 0, 240);
            int queue = 2200 + step;
            if (layerMaterials.TryGetValue(queue, out var m) && m != null) return m;
            m = new Material(material) { name = material.name + " Escritorio " + queue, renderQueue = queue };
            m.SetOverrideTag("RenderType", "Opaque");
            layerMaterials[queue] = m;
            return m;
        }

        Renderer Setup(MeshRenderer renderer, Color color)
        {
            renderer.sharedMaterial = MaterialFor(renderer.transform.localPosition.z);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Paint(renderer, color);
            return renderer;
        }

        TextMeshPro MakeText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align,
            float x, float y, float w, float h, FontStyles style, bool wrap, float z)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y * Sy, z);
            var label = go.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(w, h * Sy);
            Act1LaptopScreenFit.StyleText(label, size, FontBoost);
            label.color = color;
            label.alignment = align;
            label.fontStyle = style;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.margin = Vector4.zero;
            label.text = text;
            label.ForceMeshUpdate();
            return label;
        }

        Material FindMaterial()
        {
            // Mismo material sin iluminación que el Overlay de la pantalla (así el shader seguro está en el build).
            Transform overlayBackground = transform.parent != null ? transform.parent.Find("Overlay/Fondo") : null;
            if (overlayBackground == null) overlayBackground = transform.Find("Overlay/Fondo");
            var renderer = overlayBackground != null ? overlayBackground.GetComponent<Renderer>() : null;
            if (renderer != null && renderer.sharedMaterial != null) return renderer.sharedMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            return shader != null ? new Material(shader) : null;
        }

        // Quad que mira hacia -Z, como el Quad integrado y el Overlay existente.
        static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "Act1Escritorio_Quad" };
            quad.vertices = new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f), new Vector3(.5f, .5f, 0f), new Vector3(-.5f, .5f, 0f) };
            quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            quad.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            quad.RecalculateBounds();
            return quad;
        }

        static Mesh Triangle(bool left)
        {
            if (!left && triRight != null) return triRight;
            if (left && triLeft != null) return triLeft;
            var m = new Mesh { name = left ? "Act1Escritorio_TriIzq" : "Act1Escritorio_TriDer" };
            if (!left)
            {
                m.vertices = new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, 0f, 0f), new Vector3(-.5f, .5f, 0f) };
                m.triangles = new[] { 0, 2, 1 };
            }
            else
            {
                m.vertices = new[] { new Vector3(.5f, -.5f, 0f), new Vector3(-.5f, 0f, 0f), new Vector3(.5f, .5f, 0f) };
                m.triangles = new[] { 0, 1, 2 };
            }
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back };
            m.RecalculateBounds();
            if (left) triLeft = m; else triRight = m;
            return m;
        }

        static string Seconds(float s) => s.ToString("0.0", CultureInfo.InvariantCulture) + "s";
        static void Log(string eventName, string detail) => SessionRuntime.LogEvent(eventName + " " + detail);
    }
}
