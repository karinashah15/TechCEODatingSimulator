using System;
using System.Collections;
using System.Collections.Generic;
using TechCeoDatingSim.TitleScreen;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    public enum ChatSpeaker
    {
        Her,
        You,
    }

    /// <summary>
    /// A floating text-message thread beside the player's seat, with up to four reply buttons
    /// (A-D) under it. It only displays things; <see cref="ConversationController"/> decides what is said.
    /// </summary>
    public class ChatBoard : MonoBehaviour
    {
        const int k_MaxOptions = 4;

        // Layout, in canvas units (1 unit ≈ 0.6 real mm at the default width).
        const float k_Width = 560f;
        const float k_BoardHeight = 600f;
        const float k_HeaderHeight = 88f;
        const float k_Gap = 18f;
        const float k_CaptionHeight = 34f;
        const float k_OptionHeight = 68f;
        const float k_OptionSpacing = 8f;
        const float k_ListPadding = 18f;
        const float k_BubblePadX = 20f;
        const float k_BubblePadY = 13f;
        const float k_MessageSize = 25f;

        [SerializeField] string m_ContactName = "Your Date";
        [SerializeField] string m_ContactStatus = "across the table";
        [SerializeField] TMP_FontAsset m_Font;

        [Header("Colours")]
        [SerializeField] Color m_Accent = new Color(1f, 0.33f, 0.56f, 1f);
        [SerializeField] Color m_Panel = new Color(0.075f, 0.07f, 0.09f, 0.94f);
        [SerializeField] Color m_HerBubble = new Color(0.19f, 0.18f, 0.22f, 1f);
        [SerializeField] Color m_YourBubble = new Color(1f, 0.33f, 0.56f, 1f);

        [Header("Placement (real-world metres, relative to your head and seat facing)")]
        [SerializeField] float m_WidthMetres = 0.34f;
        [SerializeField] float m_Forward = 0.55f;
        [SerializeField] float m_Right = 0.5f;
        [SerializeField] float m_Up = -0.04f;
        [Tooltip("If the board would dip into the table, it's raised until its bottom is this far above the tabletop (real metres).")]
        [SerializeField] float m_TableClearance = 0.13f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;
        [SerializeField] float m_FadeDuration = 0.6f;

        Canvas m_Canvas;
        CanvasGroup m_Group;
        ScrollRect m_Scroll;
        RectTransform m_List;
        CanvasGroup m_OptionsGroup;
        readonly List<Button> m_Buttons = new List<Button>();
        readonly List<TextMeshProUGUI> m_ButtonLabels = new List<TextMeshProUGUI>();
        Action<int> m_OnChosen;
        GameObject m_TypingRow;
        TextMeshProUGUI m_NameText;
        TextMeshProUGUI m_InitialText;
        TextMeshProUGUI m_StatusText;
        Coroutine m_ScrollRoutine;
        bool m_Built;

        float ListWidth => k_Width - 2f * k_ListPadding;
        float MaxBubbleWidth => ListWidth * 0.78f;

        void Awake()
        {
            EnsureEventSystem();
            Build();
            SetAlpha(0f);
        }

        // ---------------------------------------------------------------- public API

        /// <summary>Places the board beside the player and fades it in. Yield on it to wait.</summary>
        public Coroutine Show()
        {
            UIFactory.PlaceBesideSeat(transform, m_Canvas, m_Forward, m_Right, m_Up, m_WorldScale);
            // up off the table, so the plates and the table edge don't cut into it
            UIFactory.KeepAboveTable(transform, m_TableClearance, m_WorldScale);
            return StartCoroutine(Fade(1f));
        }

        public Coroutine Hide() => StartCoroutine(Fade(0f));

        /// <summary>Adds a message bubble to the thread and scrolls to it.</summary>
        public void AddMessage(ChatSpeaker speaker, string text)
        {
            var row = CreateBubbleRow(speaker, text, out _);
            if (m_TypingRow != null)
                m_TypingRow.transform.SetAsLastSibling();
            StartCoroutine(PopIn(row));
            ScrollToBottom();
        }

        /// <summary>
        /// Adds a small centred caption across the thread (e.g. the current objective), with an
        /// optional prompt line under it (e.g. the topic you're about to raise).
        /// </summary>
        public void AddDivider(string text, string subtitle = null)
        {
            const float pad = 11f, gap = 5f, inset = 10f;
            float width = ListWidth - 2f * inset;

            var row = UIFactory.Rect("Divider", m_List);
            row.gameObject.AddComponent<CanvasGroup>();
            var label = UIFactory.Text("Text", row, text.ToUpperInvariant(), m_Font, 16f, new Color(1f, 1f, 1f, 0.5f), TextAlignmentOptions.Top);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 12f;
            float titleHeight = label.GetPreferredValues(label.text, width, 0f).y;
            UIFactory.TopBar(label.rectTransform, pad, titleHeight, inset);
            float height = pad + titleHeight + pad;

            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                var prompt = UIFactory.Text("Prompt", row, subtitle, m_Font, 20f, new Color(1f, 1f, 1f, 0.72f), TextAlignmentOptions.Top);
                prompt.fontStyle = FontStyles.Italic;
                float promptHeight = prompt.GetPreferredValues(subtitle, width, 0f).y;
                UIFactory.TopBar(prompt.rectTransform, pad + titleHeight + gap, promptHeight, inset);
                height += gap + promptHeight;
            }

            var layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = layout.minHeight = height;
            if (m_TypingRow != null)
                m_TypingRow.transform.SetAsLastSibling();
            StartCoroutine(PopIn(row));
            ScrollToBottom();
        }

        /// <summary>The board's font (for other text that should match it).</summary>
        public TMP_FontAsset font => m_Font;
        /// <summary>World units per real-world metre.</summary>
        public float worldScale => m_WorldScale;

        /// <summary>Sets the name and status shown in the board's header.</summary>
        public void SetContact(string contactName, string status = null)
        {
            m_ContactName = contactName;
            if (status != null)
                m_ContactStatus = status;
            if (m_NameText != null)
                m_NameText.text = m_ContactName;
            if (m_InitialText != null)
                m_InitialText.text = string.IsNullOrEmpty(m_ContactName) ? "?" : m_ContactName.Substring(0, 1).ToUpperInvariant();
            if (m_StatusText != null)
                m_StatusText.text = m_ContactStatus;
        }

        /// <summary>Shows or hides her "typing…" bubble at the bottom of the thread.</summary>
        public void SetTyping(bool typing)
        {
            if (typing && m_TypingRow == null)
            {
                var row = CreateTypingRow(out var dots);
                m_TypingRow = row.gameObject;
                StartCoroutine(PopIn(row));
                StartCoroutine(AnimateTyping(dots, m_TypingRow));
                ScrollToBottom();
            }
            else if (!typing && m_TypingRow != null)
            {
                Destroy(m_TypingRow);
                m_TypingRow = null;
            }
        }

        /// <summary>
        /// Shows up to four reply buttons, lettered A-D. <paramref name="onChosen"/> receives the index of the
        /// one pressed; the buttons lock as soon as one is chosen.
        /// </summary>
        public void SetOptions(IReadOnlyList<string> options, Action<int> onChosen)
        {
            m_OnChosen = onChosen;
            int count = options != null ? Mathf.Min(options.Count, k_MaxOptions) : 0;
            for (int i = 0; i < k_MaxOptions; i++)
            {
                bool used = i < count;
                m_Buttons[i].gameObject.SetActive(used);
                m_Buttons[i].interactable = used;
                if (used)
                    m_ButtonLabels[i].text = $"<color=#{ColorUtility.ToHtmlStringRGB(m_Accent)}><b>{(char)('A' + i)}</b></color>   {options[i]}";
            }
            SetOptionsVisible(count > 0);
        }

        /// <summary>Takes the reply buttons away entirely (e.g. when the conversation is over).</summary>
        public void ClearOptions()
        {
            m_OnChosen = null;
            foreach (var b in m_Buttons)
            {
                b.interactable = false;
                b.gameObject.SetActive(false);
            }
            SetOptionsVisible(false);
            m_OptionsGroup.alpha = 0f;
        }

        /// <summary>Removes every message from the thread.</summary>
        public void ClearThread()
        {
            SetTyping(false);
            for (int i = m_List.childCount - 1; i >= 0; i--)
                Destroy(m_List.GetChild(i).gameObject);
        }

        // ---------------------------------------------------------------- placement & fading

        IEnumerator Fade(float target)
        {
            float from = m_Group.alpha;
            if (target > 0f)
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
            m_Group.interactable = a > 0.99f;
            m_Group.blocksRaycasts = a > 0.01f;
            m_Canvas.enabled = a > 0.001f;
        }

        void SetOptionsVisible(bool visible)
        {
            m_OptionsGroup.alpha = visible ? 1f : 0.35f;
            m_OptionsGroup.interactable = visible;
            m_OptionsGroup.blocksRaycasts = visible;
        }

        // ---------------------------------------------------------------- messages

        RectTransform CreateBubbleRow(ChatSpeaker speaker, string text, out TextMeshProUGUI label)
        {
            bool mine = speaker == ChatSpeaker.You;

            var row = UIFactory.Rect(mine ? "You" : "Her", m_List);
            row.gameObject.AddComponent<CanvasGroup>();

            var bubble = UIFactory.Image("Bubble", row, UIShapes.Rounded, mine ? m_YourBubble : m_HerBubble, 22f);
            var brt = bubble.rectTransform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(mine ? 1f : 0f, 1f);
            brt.anchoredPosition = Vector2.zero;

            label = UIFactory.Text("Text", brt, text, m_Font, k_MessageSize, Color.white, TextAlignmentOptions.TopLeft);
            UIFactory.Stretch(label.rectTransform, k_BubblePadX, k_BubblePadX, k_BubblePadY, k_BubblePadY);

            // size the bubble to the wrapped text, capped at the max bubble width
            float maxText = MaxBubbleWidth - 2f * k_BubblePadX;
            float width = Mathf.Min(label.GetPreferredValues(text).x, maxText);
            width = Mathf.Max(width, 24f);
            float height = label.GetPreferredValues(text, width, 0f).y;
            var size = new Vector2(width + 2f * k_BubblePadX + 2f, height + 2f * k_BubblePadY);
            brt.sizeDelta = size;

            var layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = size.y;
            layout.minHeight = size.y;
            return row;
        }

        IEnumerator PopIn(RectTransform row)
        {
            var group = row.GetComponent<CanvasGroup>();
            var bubble = row.GetChild(0);
            const float duration = 0.2f;
            for (float t = 0f; t < duration && row != null; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                group.alpha = k;
                bubble.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, k);
                yield return null;
            }
            if (row != null)
            {
                group.alpha = 1f;
                bubble.localScale = Vector3.one;
            }
        }

        // Her "typing" bubble: three dots drawn as shapes (the UI font has no bullet glyph).
        RectTransform CreateTypingRow(out RectTransform[] dots)
        {
            var row = UIFactory.Rect("Typing", m_List);
            row.gameObject.AddComponent<CanvasGroup>();
            var size = new Vector2(92f, 25f + 2f * k_BubblePadY + 4f);
            var bubble = UIFactory.Image("Bubble", row, UIShapes.Rounded, m_HerBubble, 22f);
            var brt = bubble.rectTransform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0f, 1f);
            brt.anchoredPosition = Vector2.zero;
            brt.sizeDelta = size;

            dots = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                var dot = UIFactory.Image($"Dot {i + 1}", brt, UIShapes.Rounded, Color.white, 6f).rectTransform;
                dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(0.5f, 0.5f);
                dot.anchoredPosition = new Vector2((i - 1) * 20f, 0f);
                dot.sizeDelta = new Vector2(12f, 12f);
                dots[i] = dot;
            }

            var layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = layout.minHeight = size.y;
            return row;
        }

        static IEnumerator AnimateTyping(RectTransform[] dots, GameObject row)
        {
            var images = new Image[dots.Length];
            for (int i = 0; i < dots.Length; i++)
                images[i] = dots[i].GetComponent<Image>();
            while (row != null)
            {
                float t = Time.time * 5f;
                for (int i = 0; i < dots.Length; i++)
                {
                    float k = Mathf.Clamp01(Mathf.Sin(t - i * 0.9f) * 0.5f + 0.5f);
                    images[i].color = new Color(1f, 1f, 1f, 0.35f + 0.65f * k);
                    dots[i].anchoredPosition = new Vector2((i - 1) * 20f, 4f * k);
                }
                yield return null;
            }
        }

        void ScrollToBottom()
        {
            if (m_ScrollRoutine != null)
                StopCoroutine(m_ScrollRoutine);
            m_ScrollRoutine = StartCoroutine(ScrollRoutine());
        }

        IEnumerator ScrollRoutine()
        {
            yield return null; // let the layout settle
            LayoutRebuilder.ForceRebuildLayoutImmediate(m_List);
            float from = m_Scroll.verticalNormalizedPosition;
            const float duration = 0.25f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                m_Scroll.verticalNormalizedPosition = Mathf.Lerp(from, 0f, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            m_Scroll.verticalNormalizedPosition = 0f;
            m_ScrollRoutine = null;
        }

        void Choose(int index)
        {
            var callback = m_OnChosen;
            ClearOptions();
            callback?.Invoke(index);
        }

        // ---------------------------------------------------------------- construction

        static void EnsureEventSystem()
        {
            // XR rays and pokes only reach uGUI through an EventSystem with the XR UI input module.
            if (FindAnyObjectByType<EventSystem>() != null)
                return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
        }

        void Build()
        {
            if (m_Built)
                return;
            m_Built = true;

            m_Canvas = GetComponent<Canvas>();
            if (m_Canvas == null)
                m_Canvas = gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.worldCamera = Camera.main;
            if (GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            m_Group = GetComponent<CanvasGroup>();
            if (m_Group == null)
                m_Group = gameObject.AddComponent<CanvasGroup>();

            float optionsHeight = k_CaptionHeight + k_MaxOptions * k_OptionHeight + (k_MaxOptions - 1) * k_OptionSpacing;
            var root = (RectTransform)transform;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(k_Width, k_BoardHeight + k_Gap + optionsHeight);
            root.localScale = Vector3.one * (m_WidthMetres * m_WorldScale / k_Width);

            BuildThread(root);
            BuildOptions(root, k_BoardHeight + k_Gap, optionsHeight);
        }

        void BuildThread(RectTransform root)
        {
            var panel = UIFactory.Image("Thread", root, UIShapes.Rounded, m_Panel, 36f);
            UIFactory.TopBar(panel.rectTransform, 0f, k_BoardHeight);

            // header: avatar, name, status, divider
            var header = UIFactory.Rect("Header", panel.rectTransform);
            UIFactory.TopBar(header, 0f, k_HeaderHeight);

            var avatar = UIFactory.Image("Avatar", header, UIShapes.Rounded, m_Accent, 26f);
            var art = avatar.rectTransform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 0.5f);
            art.anchoredPosition = new Vector2(24f, 0f);
            art.sizeDelta = new Vector2(52f, 52f);
            var initial = m_InitialText = UIFactory.Text("Initial", art, string.IsNullOrEmpty(m_ContactName) ? "?" : m_ContactName.Substring(0, 1).ToUpperInvariant(),
                m_Font, 26f, Color.white, TextAlignmentOptions.Center);
            initial.fontStyle = FontStyles.Bold;
            UIFactory.Stretch(initial.rectTransform);

            var nameText = m_NameText = UIFactory.Text("Name", header, m_ContactName, m_Font, 26f, Color.white, TextAlignmentOptions.BottomLeft);
            nameText.fontStyle = FontStyles.Bold;
            var nrt = nameText.rectTransform;
            UIFactory.Stretch(nrt, 92f, 24f, 14f, k_HeaderHeight * 0.5f);

            var statusText = m_StatusText = UIFactory.Text("Status", header, m_ContactStatus, m_Font, 19f, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.TopLeft);
            UIFactory.Stretch(statusText.rectTransform, 92f, 24f, k_HeaderHeight * 0.5f + 2f, 8f);

            var divider = UIFactory.Image("Divider", panel.rectTransform, null, new Color(1f, 1f, 1f, 0.08f));
            UIFactory.TopBar(divider.rectTransform, k_HeaderHeight, 2f);

            // scrolling message list
            var scrollRt = UIFactory.Rect("Messages", panel.rectTransform);
            UIFactory.Stretch(scrollRt, 0f, 0f, k_HeaderHeight + 2f, 10f);
            m_Scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            m_Scroll.horizontal = false;
            m_Scroll.movementType = ScrollRect.MovementType.Clamped;
            m_Scroll.scrollSensitivity = 20f;

            var viewport = UIFactory.Rect("Viewport", scrollRt);
            UIFactory.Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            // transparent graphic so the whole area can be dragged to scroll
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;

            m_List = UIFactory.Rect("List", viewport);
            m_List.anchorMin = new Vector2(0f, 1f);
            m_List.anchorMax = new Vector2(1f, 1f);
            m_List.pivot = new Vector2(0.5f, 1f);
            m_List.anchoredPosition = Vector2.zero;
            m_List.sizeDelta = Vector2.zero;
            var vlg = m_List.gameObject.AddComponent<VerticalLayoutGroup>();
            int pad = (int)k_ListPadding;
            vlg.padding = new RectOffset(pad, pad, pad, pad);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = m_List.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            m_Scroll.viewport = viewport;
            m_Scroll.content = m_List;
        }

        void BuildOptions(RectTransform root, float top, float height)
        {
            var options = UIFactory.Rect("Replies", root);
            UIFactory.TopBar(options, top, height);
            m_OptionsGroup = options.gameObject.AddComponent<CanvasGroup>();

            var caption = UIFactory.Text("Caption", options, "CHOOSE YOUR REPLY", m_Font, 17f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Left);
            caption.characterSpacing = 18f;
            caption.fontStyle = FontStyles.Bold;
            UIFactory.TopBar(caption.rectTransform, 0f, k_CaptionHeight, 10f);

            for (int i = 0; i < k_MaxOptions; i++)
            {
                float y = k_CaptionHeight + i * (k_OptionHeight + k_OptionSpacing);
                var bg = UIFactory.Image($"Reply {i + 1}", options, UIShapes.Rounded, Color.white, 22f);
                bg.raycastTarget = true;
                UIFactory.TopBar(bg.rectTransform, y, k_OptionHeight);
                // keep the pivot centred so the hover scale grows from the middle
                var brt = bg.rectTransform;
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = new Vector2(0f, -y - k_OptionHeight * 0.5f);

                var button = bg.gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.colors = new ColorBlock
                {
                    normalColor = new Color(0.13f, 0.12f, 0.15f, 0.96f),
                    highlightedColor = Color.Lerp(new Color(0.13f, 0.12f, 0.15f, 0.96f), m_Accent, 0.45f),
                    pressedColor = m_Accent,
                    selectedColor = new Color(0.13f, 0.12f, 0.15f, 0.96f),
                    disabledColor = new Color(0.13f, 0.12f, 0.15f, 0.6f),
                    colorMultiplier = 1f,
                    fadeDuration = 0.12f,
                };
                int index = i;
                button.onClick.AddListener(() => Choose(index));
                bg.gameObject.AddComponent<MenuButtonFeedback>();

                var accent = UIFactory.Image("Accent", brt, UIShapes.Rounded, m_Accent, 3f);
                var art = accent.rectTransform;
                art.anchorMin = new Vector2(0f, 0.5f);
                art.anchorMax = new Vector2(0f, 0.5f);
                art.pivot = new Vector2(0f, 0.5f);
                art.anchoredPosition = new Vector2(16f, 0f);
                art.sizeDelta = new Vector2(5f, k_OptionHeight - 34f);

                var label = UIFactory.Text("Label", brt, string.Empty, m_Font, 22f, Color.white, TextAlignmentOptions.MidlineLeft);
                label.textWrappingMode = TextWrappingModes.Normal;
                label.enableAutoSizing = true;
                label.fontSizeMin = 16f;
                label.fontSizeMax = 22f;
                UIFactory.Stretch(label.rectTransform, 38f, 20f, 6f, 6f);

                m_Buttons.Add(button);
                m_ButtonLabels.Add(label);
            }

            ClearOptions();
        }
    }
}
