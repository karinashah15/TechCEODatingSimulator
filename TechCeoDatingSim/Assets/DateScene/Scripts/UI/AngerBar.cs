using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// The date's anger meter, floating up and to the left of the player's seat. Fills (and
    /// shudders) as she gets angrier; pulses red once she's furious.
    /// </summary>
    public class AngerBar : MonoBehaviour
    {
        const float k_Width = 420f;
        const float k_Height = 104f;
        const float k_Pad = 22f;
        const float k_TrackHeight = 20f;

        [SerializeField] DateAnger m_Anger;
        [SerializeField] TMP_FontAsset m_Font;
        [SerializeField] string m_Label = "HER ANGER";

        [Header("Colours")]
        [SerializeField] Color m_Panel = new Color(0.075f, 0.07f, 0.09f, 0.92f);
        [SerializeField] Color m_Low = new Color(1f, 0.72f, 0.3f, 1f);
        [SerializeField] Color m_High = new Color(1f, 0.16f, 0.24f, 1f);

        [Header("Placement (real-world metres, relative to your head and seat facing)")]
        [SerializeField] float m_WidthMetres = 0.24f;
        [SerializeField] float m_Forward = 0.75f;
        [SerializeField] float m_Right = -0.46f;
        [SerializeField] float m_Up = 0.2f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;
        [SerializeField] float m_FadeDuration = 0.6f;

        Canvas m_Canvas;
        CanvasGroup m_Group;
        RectTransform m_Body;
        RectTransform m_Fill;
        Image m_FillImage;
        Image m_Glow;
        TextMeshProUGUI m_Status;
        float m_Shown;      // value currently drawn
        float m_Target;     // value it's animating toward
        float m_Shake;
        bool m_Visible;

        void Awake()
        {
            if (m_Anger == null)
                m_Anger = GetComponent<DateAnger>();
            Build();
            SetAlpha(0f);
        }

        void OnEnable()
        {
            if (m_Anger != null)
                m_Anger.changed += OnAngerChanged;
        }

        void OnDisable()
        {
            if (m_Anger != null)
                m_Anger.changed -= OnAngerChanged;
        }

        void Start()
        {
            m_Shown = m_Target = m_Anger != null ? m_Anger.anger : 0f;
            Draw();
        }

        /// <summary>Places the bar beside the player and fades it in. Yield on it to wait.</summary>
        public Coroutine Show()
        {
            UIFactory.PlaceBesideSeat(transform, m_Canvas, m_Forward, m_Right, m_Up, m_WorldScale);
            m_Visible = true;
            return StartCoroutine(Fade(1f));
        }

        /// <summary>Fades the bar out (the date's over). Yield on it to wait.</summary>
        public Coroutine Hide()
        {
            m_Visible = false;
            return StartCoroutine(Fade(0f));
        }

        void OnAngerChanged(float previous, float current)
        {
            m_Target = current;
            if (current > previous)
                m_Shake = 1f;
        }

        void Update()
        {
            if (!m_Visible)
                return;

            // ease the fill toward the new value
            m_Shown = Mathf.MoveTowards(m_Shown, m_Target, Time.deltaTime * 1.5f);
            Draw();

            // shudder when she gets angrier
            if (m_Shake > 0f)
            {
                m_Shake = Mathf.Max(0f, m_Shake - Time.deltaTime * 3f);
                float x = Mathf.Sin(Time.time * 70f) * 7f * m_Shake;
                m_Body.anchoredPosition = new Vector2(x, 0f);
                m_Body.localScale = Vector3.one * (1f + 0.06f * m_Shake);
            }
            else
            {
                m_Body.anchoredPosition = Vector2.zero;
                m_Body.localScale = Vector3.one;
            }

            // furious: the whole meter throbs red
            bool furious = m_Target >= 0.999f;
            float pulse = furious ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 0f;
            var glow = m_High;
            glow.a = furious ? Mathf.Lerp(0.25f, 0.7f, pulse) : Mathf.Lerp(0f, 0.2f, m_Shake);
            m_Glow.color = glow;
            if (furious)
                m_FillImage.color = Color.Lerp(m_High, Color.white, 0.25f * pulse);
        }

        void Draw()
        {
            float trackWidth = k_Width - 2f * k_Pad;
            bool any = m_Shown > 0.001f;
            m_Fill.gameObject.SetActive(any);
            if (any)
                m_Fill.sizeDelta = new Vector2(Mathf.Lerp(k_TrackHeight, trackWidth, m_Shown), k_TrackHeight);
            m_FillImage.color = Color.Lerp(m_Low, m_High, m_Shown);
            m_Status.text = Mood(m_Target);
            m_Status.color = m_Target > 0.001f ? Color.Lerp(m_Low, m_High, m_Target) : new Color(1f, 1f, 1f, 0.55f);
        }

        // On a ten-point bar: at 7 she gets defensive, at 9 she ends the date.
        static string Mood(float anger) =>
            anger >= 0.899f ? "FURIOUS" :
            anger >= 0.699f ? "Defensive" :
            anger >= 0.399f ? "Annoyed" :
            anger > 0.001f ? "Irritated" : "Calm";

        IEnumerator Fade(float target)
        {
            float from = m_Group.alpha;
            m_Canvas.enabled = true;
            for (float t = 0f; t < m_FadeDuration; t += Time.deltaTime)
            {
                SetAlpha(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / m_FadeDuration)));
                yield return null;
            }
            SetAlpha(target);
        }

        void SetAlpha(float a)
        {
            m_Group.alpha = a;
            m_Canvas.enabled = a > 0.001f;
        }

        void Build()
        {
            m_Canvas = GetComponent<Canvas>();
            if (m_Canvas == null)
                m_Canvas = gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.worldCamera = Camera.main;
            m_Group = GetComponent<CanvasGroup>();
            if (m_Group == null)
                m_Group = gameObject.AddComponent<CanvasGroup>();
            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;

            var root = (RectTransform)transform;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(k_Width, k_Height);
            root.localScale = Vector3.one * (m_WidthMetres * m_WorldScale / k_Width);

            m_Body = UIFactory.Rect("Body", root);
            UIFactory.Stretch(m_Body);

            m_Glow = UIFactory.Image("Glow", m_Body, UIShapes.Rounded, Color.clear, 30f);
            UIFactory.Stretch(m_Glow.rectTransform, -10f, -10f, -10f, -10f);

            var panel = UIFactory.Image("Panel", m_Body, UIShapes.Rounded, m_Panel, 24f);
            UIFactory.Stretch(panel.rectTransform);

            var label = UIFactory.Text("Label", panel.rectTransform, m_Label, m_Font, 19f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.MidlineLeft);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 16f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.TopBar(label.rectTransform, 14f, 30f, k_Pad);

            m_Status = UIFactory.Text("Status", panel.rectTransform, "Calm", m_Font, 20f, Color.white, TextAlignmentOptions.MidlineRight);
            m_Status.fontStyle = FontStyles.Bold;
            m_Status.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.TopBar(m_Status.rectTransform, 14f, 30f, k_Pad);

            var track = UIFactory.Image("Track", panel.rectTransform, UIShapes.Rounded, new Color(1f, 1f, 1f, 0.1f), k_TrackHeight * 0.5f);
            var trt = track.rectTransform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0.5f, 0f);
            trt.anchoredPosition = new Vector2(0f, k_Pad);
            trt.sizeDelta = new Vector2(-2f * k_Pad, k_TrackHeight);

            m_FillImage = UIFactory.Image("Fill", trt, UIShapes.Rounded, m_Low, k_TrackHeight * 0.5f);
            m_Fill = m_FillImage.rectTransform;
            m_Fill.anchorMin = m_Fill.anchorMax = m_Fill.pivot = new Vector2(0f, 0.5f);
            m_Fill.anchoredPosition = Vector2.zero;
        }
    }
}
