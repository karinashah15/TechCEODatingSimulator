using System.Collections;
using UnityEngine;

namespace TechCeoDatingSim.TitleScreen
{
    /// <summary>
    /// Shows a line of text where one word sits under a redaction bar, and every few seconds
    /// glitches the bar away to reveal the word ("Discover whether she's a ████... or not.").
    /// </summary>
    [RequireComponent(typeof(TMPro.TMP_Text))]
    public class RedactedWordFlicker : MonoBehaviour
    {
        [SerializeField] string m_Before = "Discover whether she's a ";
        [SerializeField] string m_Word = "spy";
        [SerializeField] string m_After = "... or not.";

        [SerializeField] Color m_RevealColor = new Color(1f, 0.25f, 0.33f);
        [SerializeField] Color m_BarColor = new Color(0.93f, 0.92f, 0.96f);

        [Tooltip("Seconds the word stays hidden between reveals (random range).")]
        [SerializeField] Vector2 m_HiddenSeconds = new Vector2(2.2f, 3.6f);
        [Tooltip("Seconds the word stays revealed.")]
        [SerializeField] float m_RevealSeconds = 1.4f;

        TMPro.TMP_Text m_Text;
        string m_Hidden;
        string m_Shown;

        void Awake()
        {
            m_Text = GetComponent<TMPro.TMP_Text>();
            m_Text.richText = true;

            var bar = "#" + ColorUtility.ToHtmlStringRGBA(m_BarColor);
            var reveal = "#" + ColorUtility.ToHtmlStringRGB(m_RevealColor);

            // The word keeps its width under the bar, so the line never reflows.
            m_Hidden = $"{m_Before}<mark={bar} padding=\"6,6,-4,-4\"><color=#00000000><b>{m_Word}</b></color></mark>{m_After}";
            m_Shown = $"{m_Before}<color={reveal}><b>{m_Word}</b></color>{m_After}";
            m_Text.text = m_Hidden;
        }

        void OnEnable() => StartCoroutine(Loop());

        IEnumerator Loop()
        {
            while (true)
            {
                m_Text.text = m_Hidden;
                yield return new WaitForSeconds(Random.Range(m_HiddenSeconds.x, m_HiddenSeconds.y));

                // A quick glitch before the reveal.
                for (int i = 0; i < 3; i++)
                {
                    m_Text.text = m_Shown;
                    yield return new WaitForSeconds(0.05f);
                    m_Text.text = m_Hidden;
                    yield return new WaitForSeconds(0.07f);
                }

                m_Text.text = m_Shown;
                yield return new WaitForSeconds(m_RevealSeconds);
            }
        }
    }
}
