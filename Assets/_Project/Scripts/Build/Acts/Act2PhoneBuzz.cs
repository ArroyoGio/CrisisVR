using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CrisisVR
{
    // Celular del estudiante sobre la mesa: al llegar el aviso vibra (traqueteo discreto + háptica + sonido suave)
    // y muestra la notificación iluminada y legible en pantalla para poder agarrarlo y leerlo.
    public sealed class Act2PhoneBuzz : MonoBehaviour
    {
        [SerializeField] Renderer screen;
        [SerializeField] Color glowColor = new Color(0.25f, 0.55f, 0.90f, 1f);
        [SerializeField] float glowIntensity = 0.65f;
        [SerializeField] float buzzDuration = 1.1f;
        [SerializeField] float buzzMove = 0.0035f;     // metros
        [SerializeField] float buzzTwist = 2.0f;       // grados

        [Header("Notificación en pantalla")]
        [SerializeField] AudioClip buzzClip;
        [SerializeField, Range(0f, 1f)] float buzzVolume = 0.32f;
        [SerializeField] string notificationTitle = "AVISO ACADÉMICO";
        [SerializeField, TextArea] string notificationBody = "La práctica de hoy pasa a modalidad virtual.\n\nLos grupos de trabajo han sido reorganizados.";

        Vector3 restPosition;
        Quaternion restRotation;
        Material screenMaterial;
        TMP_Text screenText;
        AudioSource audioSource;
        XRGrabInteractable grab;
        Coroutine routine;
        bool hasNotification;

        void Awake()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            if (screen == null)
            {
                var p = transform.Find("Pantalla");
                if (p != null) screen = p.GetComponent<Renderer>();
            }
            if (screen != null) screenMaterial = screen.material;
            grab = GetComponent<XRGrabInteractable>();
            EnsureAudio();
            EnsureScreenText();
            Settle();
        }

        void EnsureAudio()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.minDistance = 0.4f;
            audioSource.maxDistance = 6f;
            if (buzzClip == null) buzzClip = BuildDiscreteBuzzClip();
        }

        void EnsureScreenText()
        {
            var existing = transform.Find("Notificacion_Texto");
            if (existing != null)
            {
                screenText = existing.GetComponent<TMP_Text>();
                return;
            }

            var go = new GameObject("Notificacion_Texto");
            go.transform.SetParent(transform, false);
            // Compensar escala no uniforme del cuerpo del celular (0.075, 0.010, 0.155) para texto nítido 1 unidad = 1 cm
            Vector3 ps = transform.localScale;
            float sx = Mathf.Abs(ps.x) > 0.001f ? Mathf.Abs(ps.x) : 0.075f;
            float sz = Mathf.Abs(ps.z) > 0.001f ? Mathf.Abs(ps.z) : 0.155f;
            go.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(0.01f / sx, 0.01f / sz, 1f);

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(6.2f, 12.6f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 4.5f;
            tmp.fontSizeMax = 7.5f;
            tmp.color = new Color(0.07f, 0.11f, 0.17f, 1f);
            tmp.text = "<color=#0A4D8C><b>" + notificationTitle + "</b></color>\n\n" + notificationBody;
            screenText = tmp;
        }

        // Deja el celular en una posición del mundo (p. ej. el pupitre) y la toma como nueva posición de reposo.
        public void PlaceAt(Vector3 worldPosition, Quaternion worldRotation)
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            transform.SetPositionAndRotation(worldPosition, worldRotation);
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            var ret = GetComponent<Act2PhoneReturn>();
            if (ret != null) ret.SetRestPose(restPosition, restRotation);
        }

        void OnDisable()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            Settle();
        }

        public void Ring()
        {
            hasNotification = true;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Buzz());
        }

        // Detiene el movimiento de vibración sin apagar la pantalla ni ocultar el mensaje.
        public void StopBuzzOnly()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            if (grab == null || !grab.isSelected)
            {
                transform.localPosition = restPosition;
                transform.localRotation = restRotation;
            }
        }

        // Vuelve a estado de reposo: quieto, pantalla apagada y mensaje oculto.
        public void Settle()
        {
            hasNotification = false;
            if (grab == null || !grab.isSelected)
            {
                transform.localPosition = restPosition;
                transform.localRotation = restRotation;
            }
            SetGlow(0f);
            if (screenText != null) screenText.gameObject.SetActive(false);
        }

        IEnumerator Buzz()
        {
            SetGlow(1f);
            if (screenText != null) screenText.gameObject.SetActive(true);
            if (audioSource != null && buzzClip != null) audioSource.PlayOneShot(buzzClip, buzzVolume);
            SendHapticPulse(0.25f, 0.12f);

            float t = 0f;
            bool secondPulse = false;
            while (t < buzzDuration)
            {
                t += Time.unscaledDeltaTime;
                if (!secondPulse && t >= 0.35f)
                {
                    secondPulse = true;
                    SendHapticPulse(0.22f, 0.10f);
                }

                // Si el estudiante ya lo agarró para leerlo, no vibrar sobre su mano
                if (grab == null || !grab.isSelected)
                {
                    float fade = 1f - Mathf.Clamp01(t / buzzDuration);
                    float burst = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f * 1.8f));
                    float shake = Mathf.Sin(t * 90f) * burst * fade;
                    transform.localPosition = restPosition + new Vector3(shake * buzzMove, 0f, shake * buzzMove * 0.5f);
                    transform.localRotation = restRotation * Quaternion.Euler(0f, shake * buzzTwist, 0f);
                }
                yield return null;
            }

            if (grab == null || !grab.isSelected)
            {
                transform.localPosition = restPosition;
                transform.localRotation = restRotation;
            }
            routine = null;
            // La pantalla y el mensaje permanecen encendidos mientras dure el Acto 2 para poder leerlo al agarrarlo.
            if (hasNotification) SetGlow(1f);
        }

        void SetGlow(float k)
        {
            if (screenMaterial == null) return;
            screenMaterial.EnableKeyword("_EMISSION");
            screenMaterial.SetColor("_EmissionColor", glowColor * (glowIntensity * k));
            screenMaterial.color = Color.Lerp(new Color(0.02f, 0.02f, 0.03f, 1f), new Color(0.04f, 0.09f, 0.17f, 1f), k);
        }

        static void SendHapticPulse(float amplitude, float duration)
        {
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (left.isValid) left.SendHapticImpulse(0u, amplitude, duration);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (right.isValid) right.SendHapticImpulse(0u, amplitude, duration);
        }

        // Sonido discreto de doble vibración suave sobre madera (sin depender de assets externos).
        static AudioClip BuildDiscreteBuzzClip()
        {
            const int rate = 22050;
            const float length = 0.65f;
            int samples = (int)(rate * length);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)rate;
                bool pulse1 = time >= 0.0f && time <= 0.18f;
                bool pulse2 = time >= 0.28f && time <= 0.48f;
                if (!pulse1 && !pulse2) continue;

                float localT = pulse1 ? time / 0.18f : (time - 0.28f) / 0.20f;
                float env = Mathf.Sin(Mathf.PI * localT);
                float buzz = Mathf.Sin(2f * Mathf.PI * 145f * time) * 0.6f + Mathf.Sin(2f * Mathf.PI * 290f * time) * 0.25f;
                data[i] = buzz * env * 0.35f;
            }
            var clip = AudioClip.Create("Act2PhoneDiscreteBuzz", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
