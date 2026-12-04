using System.Collections;
using UnityEngine;
using UnityEngine.XR;

namespace CrisisVR
{
    // Hace que el aviso del Acto 2 "llegue" en VR (Quest 3): ping espacial, vibración en ambos controles
    // y entrada suave por escala. Se dispara solo cuando el panel se activa (Act2Flow hace SetActive(true)).
    // No mueve la cámara ni la cabeza del jugador: evita incomodidad en VR.
    [DisallowMultipleComponent]
    public sealed class Act2NoticeArrival : MonoBehaviour
    {
        [Header("Sonido")]
        [SerializeField] AudioClip pingClip;                 // opcional: si está vacío se genera un ping suave
        [SerializeField, Range(0f, 1f)] float pingVolume = 0.6f;

        [Header("Vibración (controles Quest)")]
        [SerializeField, Range(0f, 1f)] float hapticAmplitude = 0.35f;
        [SerializeField] float hapticDuration = 0.15f;
        [SerializeField] float secondHapticDelay = 0.25f;    // segundo pulso corto, como un celular

        [Header("Entrada")]
        [SerializeField] float delayBeforeShow = 0.6f;       // el ping suena primero y el panel aparece después
        [SerializeField] float enterDuration = 0.5f;
        [SerializeField, Range(0.5f, 1f)] float startScale = 0.9f;

        [Header("Celular")]
        [SerializeField] Act2PhoneBuzz phone;                // el celular que vibra sobre la mesa

        AudioSource source;
        Vector3 baseScale;
        Coroutine routine;

        void Awake()
        {
            baseScale = transform.localScale;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;          // sonido 3D: sale del panel
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 12f;
            if (pingClip == null) pingClip = BuildPing();
        }

        void OnEnable()
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Arrive());
        }

        void OnDisable()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            transform.localScale = baseScale;
            if (phone != null) phone.StopBuzzOnly();
        }

        IEnumerator Arrive()
        {
            // El panel queda "plegado" mientras suena el ping y vibran los controles.
            transform.localScale = baseScale * 0.001f;

            source.PlayOneShot(pingClip, pingVolume);
            if (phone != null) phone.Ring();   // el celular vibra y se ilumina
            Vibrate();

            yield return new WaitForSeconds(delayBeforeShow);

            Vibrate();
            // Segundo pulso breve, como un celular real.
            StartCoroutine(SecondPulse());

            float t = 0f;
            while (t < enterDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / enterDuration), 3f); // ease-out cúbico
                transform.localScale = baseScale * Mathf.Lerp(startScale, 1f, k);
                yield return null;
            }
            transform.localScale = baseScale;
            routine = null;
        }

        IEnumerator SecondPulse()
        {
            yield return new WaitForSeconds(secondHapticDelay);
            Vibrate();
        }

        static void Vibrate(XRNode node, float amplitude, float duration)
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid) device.SendHapticImpulse(0u, amplitude, duration);
        }

        void Vibrate()
        {
            Vibrate(XRNode.LeftHand, hapticAmplitude, hapticDuration);
            Vibrate(XRNode.RightHand, hapticAmplitude, hapticDuration);
        }

        // Ping de dos notas (E6 y A6) con decaimiento suave, sin depender de ningún asset de audio.
        static AudioClip BuildPing()
        {
            const int rate = 44100;
            const float length = 0.5f;
            int samples = (int)(rate * length);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)rate;
                float freq = time < 0.14f ? 1318.5f : 1760f;
                float env = Mathf.Exp(-5f * time) * Mathf.Clamp01(time * 200f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * time) * env * 0.5f;
            }
            var clip = AudioClip.Create("Act2NoticePing", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
