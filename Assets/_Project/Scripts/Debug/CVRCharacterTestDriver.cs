using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// SOLO PRUEBAS: recorre los 4 estados de animacion del personaje base y barre las expresiones faciales
    /// sin necesitar entrada de usuario. No usar en los actos; se elimina al integrar el personaje.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CVRCharacterTestDriver : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private CVRFaceExpressions expressions;
        [SerializeField] private bool autoCycle = true;
        [SerializeField, Min(0.5f)] private float secondsPerState = 4f;
        [SerializeField] private bool sweepExpressions = true;
        [SerializeField] private string[] states = { "AN_Idle_Stand", "AN_Walk", "AN_Wave_Greet", "AN_Idle_Sit" };
        [SerializeField] private string[] expressionKeys = { "Exp_Happy", "Exp_Sad", "Exp_Angry", "Exp_Surprise", "Exp_Fear", "Exp_Worry", "Exp_Blink" };

        private float timer;
        private int stateIndex = -1;

        private void Reset()
        {
            animator = GetComponentInChildren<Animator>();
            expressions = GetComponentInChildren<CVRFaceExpressions>();
        }

        private void Update()
        {
            if (animator == null) return;
            if (autoCycle)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    timer = secondsPerState;
                    stateIndex = (stateIndex + 1) % states.Length;
                    animator.CrossFadeInFixedTime(states[stateIndex], 0.25f);
                }
            }
            if (sweepExpressions && expressions != null && expressionKeys.Length > 0)
            {
                float t = Time.time / 2f;
                int active = Mathf.FloorToInt(t) % expressionKeys.Length;
                float w = Mathf.PingPong(t * 2f, 1f);
                for (int i = 0; i < expressionKeys.Length; i++)
                    expressions.TrySetWeight(expressionKeys[i], i == active ? w : 0f);
            }
        }
    }
}
