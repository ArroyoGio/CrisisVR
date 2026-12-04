using System.Collections.Generic;
using System.Threading;
using TMPro;
using UnityEngine;
using Yarn.Markup;
using Yarn.Unity;

namespace CrisisVR
{
    /// <summary>
    /// Typewriter por letra compatible con Canvas World Space y ContentSizeFitter.
    /// Fuerza la reconstrucción del layout/malla de TextMeshPro antes de leer el conteo
    /// de caracteres visibles para evitar que la primera línea quede oculta con maxVisibleCharacters = 0.
    /// </summary>
    public sealed class SafeLetterTypewriter : MonoBehaviour, IAsyncTypewriter
    {
        [SerializeField, Min(0f)] float charactersPerSecond = 42f;

        public TMP_Text TextElement { get; set; }
        public List<IActionMarkupHandler> ActionMarkupHandlers { get; set; } = new List<IActionMarkupHandler>();

        public float CharactersPerSecond
        {
            get => charactersPerSecond;
            set => charactersPerSecond = Mathf.Max(0f, value);
        }

        public async YarnTask RunTypewriter(MarkupParseResult line, CancellationToken cancellationToken)
        {
            if (TextElement == null)
            {
                Debug.LogWarning($"No se puede mostrar el texto porque {nameof(TextElement)} es nulo.", this);
            }
            else
            {
                TextElement.maxVisibleCharacters = 0;
                TextElement.text = line.Text;

                foreach (var markupHandler in ActionMarkupHandlers)
                    markupHandler.OnLineDisplayBegin(line, TextElement);

                // Fuerza la actualización del Canvas y de TMP antes de consultar characterCount;
                // cuando el CanvasGroup estaba en alpha 0, GetTextInfo puede devolver 0 en el primer frame.
                Canvas.ForceUpdateCanvases();
                TextElement.ForceMeshUpdate(true, true);
                int visibleCharacterCount = TextElement.textInfo.characterCount;

                if (visibleCharacterCount == 0 && !string.IsNullOrEmpty(line.Text))
                {
                    await YarnTask.Yield();
                    if (cancellationToken.IsCancellationRequested || TextElement == null)
                    {
                        RevealAllAndComplete();
                        return;
                    }
                    Canvas.ForceUpdateCanvases();
                    TextElement.ForceMeshUpdate(true, true);
                    visibleCharacterCount = TextElement.textInfo.characterCount;
                }

                double secondsPerCharacter = charactersPerSecond > 0f ? 1.0 / charactersPerSecond : 0.0;
                double accumulatedDelay = secondsPerCharacter;

                for (int i = 0; i < visibleCharacterCount; i++)
                {
                    while (!cancellationToken.IsCancellationRequested && accumulatedDelay < secondsPerCharacter)
                    {
                        double timeBeforeYield = Time.timeAsDouble;
                        await YarnTask.Yield();
                        double timeAfterYield = Time.timeAsDouble;
                        accumulatedDelay += timeAfterYield - timeBeforeYield;
                    }

                    if (cancellationToken.IsCancellationRequested)
                        break;

                    foreach (var processor in ActionMarkupHandlers)
                    {
                        await processor
                            .OnCharacterWillAppear(i, line, cancellationToken)
                            .SuppressCancellationThrow();
                    }

                    TextElement.maxVisibleCharacters += 1;
                    accumulatedDelay -= secondsPerCharacter;
                }

                TextElement.maxVisibleCharacters = int.MaxValue;
            }

            foreach (var markupHandler in ActionMarkupHandlers)
                markupHandler.OnLineDisplayComplete();
        }

        void RevealAllAndComplete()
        {
            if (TextElement != null)
                TextElement.maxVisibleCharacters = int.MaxValue;
            foreach (var markupHandler in ActionMarkupHandlers)
                markupHandler.OnLineDisplayComplete();
        }

        public void PrepareForContent(MarkupParseResult line)
        {
            if (TextElement == null) return;

            TextElement.maxVisibleCharacters = 0;
            TextElement.text = line.Text;

            foreach (var processor in ActionMarkupHandlers)
                processor.OnPrepareForLine(line, TextElement);
        }

        public void ContentWillDismiss()
        {
            foreach (var processor in ActionMarkupHandlers)
                processor.OnLineWillDismiss();
        }

        public void ContentDidDismiss()
        {
            if (TextElement == null) return;
            TextElement.maxVisibleCharacters = 0;
        }
    }
}
