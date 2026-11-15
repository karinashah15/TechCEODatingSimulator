using System.Collections;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// A line of speech floating over someone's head (turned to face you), fading in and out.
    /// Made with <see cref="Create"/>; <see cref="Say"/> shows a line for a while.
    /// </summary>
    public class SpeechBubble : MonoBehaviour
    {
        const float k_MaxWidth = 520f;     // canvas units (millimetres)
        const float k_PadX = 22f, k_PadY = 14f;
        const float k_FadeTime = 0.25f;

        Transform m_Over;
        float m_Height;
        float m_WorldScale;
        bool m_Talks;
        BabbleVoice m_Voice;
        CanvasGroup m_Group;
        RectTransform m_Panel;
        TextMeshProUGUI m_Name, m_Text;
        Coroutine m_Showing;

        /// <summary>A bubble that floats <paramref name="height"/> real metres over <paramref name="over"/>.</summary>
        public static SpeechBubble Create(string speaker, Transform over, float height, TMP_FontAsset font, float worldScale, Color accent)
        {
            var go = new GameObject($"{speaker} (speech)", typeof(RectTransform));
            var bubble = go.AddComponent<SpeechBubble>();
            bubble.m_Over = over;
            bubble.m_Height = height;
            bubble.m_WorldScale = worldScale;
            bubble.Build(speaker, font, accent);
            return bubble;
        }

        void Build(string speaker, TMP_FontAsset font, Color accent)
        {
            var root = (RectTransform)transform;
            root.sizeDelta = new Vector2(k_MaxWidth, 200f);
            root.pivot = new Vector2(0.5f, 0f);
            root.localScale = Vector3.one * (0.001f * m_WorldScale);
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            m_Group = gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;
            m_Group.interactable = m_Group.blocksRaycasts = false;

            var panel = UIFactory.Image("Bubble", root, UIShapes.Rounded, new Color(0.08f, 0.07f, 0.1f, 0.88f), 22f);
            m_Panel = panel.rectTransform;
            m_Panel.anchorMin = m_Panel.anchorMax = new Vector2(0.5f, 0f);
            m_Panel.pivot = new Vector2(0.5f, 0f);

            m_Name = UIFactory.Text("Speaker", m_Panel, speaker.ToUpperInvariant(), font, 15f, accent, TextAlignmentOptions.TopLeft);
            m_Name.fontStyle = FontStyles.Bold;
            m_Name.characterSpacing = 8f;
            m_Name.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.TopBar(m_Name.rectTransform, k_PadY, 20f, k_PadX);

            m_Text = UIFactory.Text("Line", m_Panel, "", font, 24f, Color.white, TextAlignmentOptions.TopLeft);
            m_Text.textWrappingMode = TextWrappingModes.Normal;
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Gives it a voice: each line it says is also "spoken" from whoever it's over (made-up
        /// talking syllables, see <see cref="Babble"/>). Returns the bubble.
        /// </summary>
        public SpeechBubble Voice(BabbleVoice voice)
        {
            m_Talks = true;
            m_Voice = voice;
            return this;
        }

        /// <summary>Shows a line for <paramref name="seconds"/>, replacing whatever it was saying.</summary>
        public void Say(string text, float seconds)
        {
            if (m_Talks)
                Babble.Speak(m_Over, text, m_Voice, m_WorldScale);
            gameObject.SetActive(true);
            if (m_Showing != null)
                StopCoroutine(m_Showing);
            // fit the bubble around the line
            float maxText = k_MaxWidth - 2f * k_PadX;
            var size = m_Text.GetPreferredValues(text, maxText, 0f);
            float width = Mathf.Clamp(Mathf.Max(size.x, m_Name.preferredWidth) + 2f * k_PadX, 160f, k_MaxWidth);
            float height = k_PadY + 24f + size.y + k_PadY;
            m_Panel.sizeDelta = new Vector2(width, height);
            m_Text.text = text;
            UIFactory.Stretch(m_Text.rectTransform, k_PadX, k_PadX, k_PadY + 24f, k_PadY);
            m_Showing = StartCoroutine(Showing(seconds));
        }

        /// <summary>Fades out whatever it's saying.</summary>
        public void Stop()
        {
            if (!gameObject.activeSelf)
                return;
            if (m_Showing != null)
                StopCoroutine(m_Showing);
            m_Showing = StartCoroutine(FadeOut());
        }

        IEnumerator Showing(float seconds)
        {
            for (float t = m_Group.alpha * k_FadeTime; t < k_FadeTime; t += Time.deltaTime)
            {
                m_Group.alpha = t / k_FadeTime;
                yield return null;
            }
            m_Group.alpha = 1f;
            yield return new WaitForSeconds(seconds);
            yield return FadeOut();
        }

        IEnumerator FadeOut()
        {
            for (float a = m_Group.alpha; a > 0f; a -= Time.deltaTime / k_FadeTime)
            {
                m_Group.alpha = a;
                yield return null;
            }
            m_Group.alpha = 0f;
            m_Showing = null;
            gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (m_Over == null)
                return;
            var position = m_Over.position + Vector3.up * (m_Height * m_WorldScale);
            transform.position = position;
            var cam = Camera.main;
            if (cam != null)
            {
                var away = position - cam.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 1e-6f)
                    transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
        }
    }
}
