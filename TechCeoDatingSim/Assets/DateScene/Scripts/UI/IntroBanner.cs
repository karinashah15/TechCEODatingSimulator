using System.Collections;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// Chapter card shown when a part of the level begins ("Introductions"): fades in in front
    /// of the player, drifts gently with their head, holds, then fades away.
    /// </summary>
    public class IntroBanner : MonoBehaviour
    {
        [SerializeField] string m_Kicker = "PART ONE";
        [SerializeField] string m_Title = "Introductions";
        [SerializeField] TMP_FontAsset m_Font;
        [Tooltip("Optional glow material for the title (e.g. the title screen's).")]
        [SerializeField] Material m_TitleMaterial;
        [SerializeField] Color m_Accent = new Color(1f, 0.33f, 0.56f, 1f);

        [Header("Timing (seconds)")]
        [SerializeField] float m_StartDelay = 0.6f;
        [SerializeField] float m_FadeIn = 1.1f;
        [SerializeField] float m_Hold = 2.2f;
        [SerializeField] float m_FadeOut = 1.2f;

        [Header("Drawing on top")]
        [Tooltip("UI shader that draws over the scene (TechCeoDatingSim/UI Overlay), so walls and furniture can't hide the banner.")]
        [SerializeField] Shader m_OverlayShader;
        [Tooltip("Text shader that draws over the scene (TextMeshPro/Distance Field Overlay).")]
        [SerializeField] Shader m_OverlayTextShader;

        [Header("Placement (real-world metres)")]
        [SerializeField] float m_Distance = 1.4f;
        [SerializeField] float m_HeightOffset = 0.05f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        Canvas m_Canvas;
        CanvasGroup m_Group;
        RectTransform m_Content;
        TextMeshProUGUI m_TitleText;
        TextMeshProUGUI m_KickerText;
        Transform m_Head;

        public bool isPlaying { get; private set; }

        void Awake()
        {
            Build();
            SetAlpha(0f);
        }

        /// <summary>Plays the banner once. Yield on the result to wait until it has faded out.</summary>
        public Coroutine Play() => StartCoroutine(PlayRoutine());

        public void SetText(string kicker, string title)
        {
            m_Kicker = kicker;
            m_Title = title;
            if (m_KickerText != null) m_KickerText.text = kicker;
            if (m_TitleText != null) m_TitleText.text = title;
        }

        IEnumerator PlayRoutine()
        {
            isPlaying = true;
            yield return new WaitForSeconds(m_StartDelay);

            m_Head = Camera.main != null ? Camera.main.transform : null;
            m_Canvas.worldCamera = Camera.main;
            SnapToHead();
            // a short tense sting as the banner comes up (PART ONE, PART TWO...)
            GameSound.Event("part_two_banner");

            // fade in: rise slightly while the letters settle together
            for (float t = 0f; t < m_FadeIn; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / m_FadeIn);
                SetAlpha(k);
                m_TitleText.characterSpacing = Mathf.Lerp(22f, 6f, k);
                m_Content.anchoredPosition = new Vector2(0f, Mathf.Lerp(-18f, 0f, k));
                Follow();
                yield return null;
            }
            SetAlpha(1f);
            m_TitleText.characterSpacing = 6f;
            m_Content.anchoredPosition = Vector2.zero;

            for (float t = 0f; t < m_Hold; t += Time.deltaTime)
            {
                Follow();
                yield return null;
            }

            for (float t = 0f; t < m_FadeOut; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / m_FadeOut);
                SetAlpha(1f - k);
                m_Content.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 12f, k));
                Follow();
                yield return null;
            }
            SetAlpha(0f);
            isPlaying = false;
        }

        bool TargetPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;
            if (m_Head == null)
                return false;
            var forward = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.ProjectOnPlane(m_Head.up, Vector3.up);
            forward.Normalize();
            position = m_Head.position + (forward * m_Distance + Vector3.up * m_HeightOffset) * m_WorldScale;
            rotation = Quaternion.LookRotation(forward, Vector3.up);
            return true;
        }

        void SnapToHead()
        {
            if (TargetPose(out var p, out var r))
                transform.SetPositionAndRotation(p, r);
        }

        void Follow()
        {
            if (!TargetPose(out var p, out var r))
                return;
            float k = 1f - Mathf.Exp(-2.5f * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, p, k), Quaternion.Slerp(transform.rotation, r, k));
        }

        void SetAlpha(float a)
        {
            m_Group.alpha = a;
            m_Canvas.enabled = a > 0.001f;
        }

        void Build()
        {
            // 1 canvas unit = 1 real millimetre
            m_Canvas = gameObject.GetComponent<Canvas>();
            if (m_Canvas == null)
                m_Canvas = gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.sortingOrder = 10;
            m_Group = gameObject.GetComponent<CanvasGroup>();
            if (m_Group == null)
                m_Group = gameObject.AddComponent<CanvasGroup>();
            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;

            var root = (RectTransform)transform;
            root.sizeDelta = new Vector2(1400f, 420f);
            root.localScale = Vector3.one * (0.001f * m_WorldScale);

            var band = UIFactory.Image("Backdrop", root, UIShapes.SoftBand, new Color(0.04f, 0.03f, 0.06f, 0.78f));
            UIFactory.Stretch(band.rectTransform);

            m_Content = UIFactory.Rect("Content", root);
            UIFactory.Stretch(m_Content);

            m_KickerText = UIFactory.Text("Kicker", m_Content, m_Kicker, m_Font, 30f, m_Accent, TextAlignmentOptions.Center);
            m_KickerText.fontStyle = FontStyles.Bold;
            m_KickerText.characterSpacing = 40f;
            Place(m_KickerText.rectTransform, 92f, 1000f, 44f);

            var rule = UIFactory.Image("Rule", m_Content, null, new Color(m_Accent.r, m_Accent.g, m_Accent.b, 0.7f));
            Place(rule.rectTransform, 56f, 180f, 3f);

            m_TitleText = UIFactory.Text("Title", m_Content, m_Title, m_Font, 112f, Color.white, TextAlignmentOptions.Center);
            m_TitleText.fontStyle = FontStyles.Bold;
            // longer titles ("Quick! Search her purse!") shrink to stay on one line
            m_TitleText.textWrappingMode = TextWrappingModes.NoWrap;
            m_TitleText.enableAutoSizing = true;
            m_TitleText.fontSizeMax = 112f;
            m_TitleText.fontSizeMin = 56f;
            if (m_TitleMaterial != null)
                m_TitleText.fontSharedMaterial = m_TitleMaterial;
            Place(m_TitleText.rectTransform, -40f, 1300f, 150f);

            DrawOnTop(gameObject, m_OverlayShader, m_OverlayTextShader);
        }

        /// <summary>Switches a world-space panel's images and text to shaders that draw over the scene.</summary>
        public static void DrawOnTop(GameObject panel, Shader imageShader, Shader textShader)
        {
            if (imageShader != null)
            {
                var material = new Material(imageShader);
                foreach (var image in panel.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    image.material = material;
            }
            if (textShader != null)
            {
                foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(true))
                    text.fontSharedMaterial = new Material(text.fontSharedMaterial) { shader = textShader };
            }
        }

        static void Place(RectTransform rt, float y, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(width, height);
        }
    }
}
