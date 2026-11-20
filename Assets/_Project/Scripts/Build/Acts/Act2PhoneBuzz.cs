using System.Collections;
using UnityEngine;

namespace CrisisVR
{
    // Celular del estudiante sobre la mesa: al llegar el aviso vibra (traqueteo sobre la mesa)
    // y la pantalla se ilumina mientras el aviso está visible.
    public sealed class Act2PhoneBuzz : MonoBehaviour
    {
        [SerializeField] Renderer screen;
        [SerializeField] Color glowColor = new Color(0.35f, 0.7f, 1f, 1f);
        [SerializeField] float glowIntensity = 2.2f;
        [SerializeField] float buzzDuration = 1.1f;
        [SerializeField] float buzzMove = 0.004f;      // metros
        [SerializeField] float buzzTwist = 2.5f;       // grados

        Vector3 restPosition;
        Quaternion restRotation;
        Material screenMaterial;
        Coroutine routine;

        void Awake()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            if (screen != null) screenMaterial = screen.material;
        }


        // Deja el celular en una posición del mundo (p. ej. el pupitre) y la toma como nueva posición de reposo.
        public void PlaceAt(Vector3 worldPosition, Quaternion worldRotation)
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            transform.SetPositionAndRotation(worldPosition, worldRotation);
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
        }
        void OnDisable()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            Settle();
        }

        public void Ring()
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Buzz());
        }

        // Vuelve a estado de reposo: quieto y pantalla apagada.
        public void Settle()
        {
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            SetGlow(0f);
        }

        IEnumerator Buzz()
        {
            SetGlow(1f);
            float t = 0f;
            while (t < buzzDuration)
            {
                t += Time.unscaledDeltaTime;
                float fade = 1f - Mathf.Clamp01(t / buzzDuration);
                // Dos ráfagas cortas, como la vibración real de un celular.
                float burst = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f * 1.8f));
                float shake = Mathf.Sin(t * 90f) * burst * fade;
                transform.localPosition = restPosition + new Vector3(shake * buzzMove, 0f, shake * buzzMove * 0.5f);
                transform.localRotation = restRotation * Quaternion.Euler(0f, shake * buzzTwist, 0f);
                yield return null;
            }
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            routine = null;
            // La pantalla queda encendida hasta que el aviso se cierra (Settle).
        }

        void SetGlow(float k)
        {
            if (screenMaterial == null) return;
            screenMaterial.EnableKeyword("_EMISSION");
            screenMaterial.SetColor("_EmissionColor", glowColor * (glowIntensity * k));
            screenMaterial.color = Color.Lerp(new Color(0.02f, 0.02f, 0.03f, 1f), glowColor * 0.6f, k);
        }
    }
}
