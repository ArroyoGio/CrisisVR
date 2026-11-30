using UnityEngine;

namespace CrisisVR
{
    public sealed class Act1ProfessorMotion : MonoBehaviour
    {
        [SerializeField] Transform head;
        [SerializeField] Transform torso;

        Quaternion headRest;
        Quaternion torsoRest;
        float motionPhase;
        bool speaking;
        bool atRest;
        CVRSpeechMouth mouth;
        bool mouthResolved;

        void Awake()
        {
            if (head == null) head = transform.Find("Cabeza");
            if (torso == null) torso = transform.Find("Cuerpo");
            if (head != null) headRest = head.localRotation;
            if (torso != null) torsoRest = torso.localRotation;
            ResolveMouth();
        }

        // Boca: delega en CVRSpeechMouth (Shape Keys Viseme_*). Si el personaje tiene cara CVR* y aún no trae el
        // componente, se añade aquí, de modo que Miguel y Rodrigo (cualquier escena/prefab) hablen sin tocar la escena.
        void ResolveMouth()
        {
            if (mouthResolved) return;
            mouthResolved = true;
            mouth = GetComponentInChildren<CVRSpeechMouth>(true);
            if (mouth != null) return;
            var face = GetComponentInChildren<CVRFaceExpressions>(true);
            if (face != null) mouth = face.gameObject.AddComponent<CVRSpeechMouth>();
        }

        public void SetSpeaking(bool value)
        {
            speaking = value;
            ResolveMouth();
            if (mouth != null) mouth.SetSpeaking(value);
        }

        void Update()
        {
            float delta = Time.unscaledDeltaTime;
            motionPhase = speaking ? motionPhase + delta * 3.2f : Mathf.MoveTowards(motionPhase, 0f, delta * 2f);
            if (!speaking)
            {
                // En reposo la pose es la de descanso: se escribe una sola vez y no en cada fotograma.
                if (!atRest) { ApplyNod(0f); atRest = true; }
                return;
            }
            atRest = false;
            ApplyNod(Mathf.Sin(motionPhase) * 3f);
        }

        void ApplyNod(float nod)
        {
            if (head != null) head.localRotation = headRest * Quaternion.Euler(nod, 0f, 0f);
            if (torso != null) torso.localRotation = torsoRest * Quaternion.Euler(0f, 0f, nod * .2f);
        }
    }
}
