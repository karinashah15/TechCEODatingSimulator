using TechCeoDatingSim.TitleScreen;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// FOR TESTING. A small "SKIP" button floating under her anger meter (point and pull the
    /// trigger, like the answer buttons) that jumps ahead to the next part of the date:
    /// <list type="bullet">
    /// <item>During the conversation (Part One): she says her exit line and goes to the bathroom
    /// (Part Two starts).</item>
    /// <item>While she's on her way to the bathroom, or in it: she comes straight back out and
    /// walks back.</item>
    /// <item>On her way back: she's back at her chair at once and sits down (she still notices if
    /// her purse isn't back).</item>
    /// <item>While the waiter's on his way: he's at the table at once.</item>
    /// <item>While she orders: she's done ordering (she still notices if her phone isn't back).</item>
    /// <item>At the end: her goodbye's over / she's out of the door / the phone rings now.</item>
    /// </list>
    /// Its caption says which. It hides itself when there's nothing to skip. In the Editor the N
    /// key does the same. Untick <see cref="m_Show"/> (or remove this) before the game ships.
    /// </summary>
    public class DateSkipButton : MonoBehaviour
    {
        [Tooltip("Show the skip button. It's for testing: untick this before the game ships.")]
        [SerializeField] bool m_Show = true;
#pragma warning disable CS0414 // only read in the Editor
        [Tooltip("In the Editor, pressing this key skips too (handy with the XR Device Simulator).")]
        [SerializeField] Key m_EditorKey = Key.N;
#pragma warning restore CS0414
        [SerializeField] ConversationController m_Conversation;
        [SerializeField] DateBathroomTrip m_Trip;
        [Tooltip("Optional: the waiter taking her order, after the bathroom.")]
        [SerializeField] DateOrder m_Order;
        [Tooltip("Optional: the end of the date (her goodbye and the phone call).")]
        [SerializeField] DateEnding m_Ending;
        [Tooltip("Optional: no skipping once the date's been lost.")]
        [SerializeField] DateFailure m_Failure;
        [SerializeField] TMP_FontAsset m_Font;

        [Header("Placement (real-world metres, relative to your head and seat facing)")]
        [SerializeField] float m_WidthMetres = 0.15f;
        [SerializeField] float m_Forward = -0.77f;
        [SerializeField] float m_Right = -0.359f;
        [SerializeField] float m_Up = 0.11f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        const float k_Width = 300f;
        const float k_Height = 84f;
        // wait this long before first showing it, so it's placed after your seat has been set up (seconds)
        const float k_FirstShowDelay = 1.5f;
        // if your head's been moved this far (a recentre), it's placed again (real metres)
        const float k_Replace = 0.3f;

        static readonly Color k_Normal = new Color(0.13f, 0.12f, 0.15f, 0.92f);
        static readonly Color k_Accent = new Color(1f, 0.74f, 0.28f, 1f);

        GameObject m_Root;
        Canvas m_Canvas;
        CanvasGroup m_Group;
        TextMeshProUGUI m_Caption;
        Button m_Button;
        int m_PlacedVersion;
        bool m_Placed;

        /// <summary>What a skip would do right now, or null if there's nothing to skip.</summary>
        public string nextPart
        {
            get
            {
                if (m_Failure != null && m_Failure.hasFailed)
                    return null;
                if (m_Conversation != null && m_Conversation.canSkip)
                    return "to Part Two: Information";
                if (m_Trip != null && m_Trip.canSkip)
                    return m_Trip.stage == DateBathroomTrip.Stage.Returning ? "to her sitting back down" : "to her coming back";
                if (m_Order != null && m_Order.canSkip)
                    return m_Order.skipLabel;
                if (m_Ending != null && m_Ending.canSkip)
                    return m_Ending.skipLabel;
                return null;
            }
        }

        void Awake()
        {
            if (m_Conversation == null)
                m_Conversation = FindAnyObjectByType<ConversationController>();
            if (m_Trip == null)
                m_Trip = FindAnyObjectByType<DateBathroomTrip>();
            if (m_Failure == null)
                m_Failure = FindAnyObjectByType<DateFailure>();
            if (m_Order == null)
                m_Order = FindAnyObjectByType<DateOrder>();
            if (m_Ending == null)
                m_Ending = FindAnyObjectByType<DateEnding>();
        }

        void OnDestroy()
        {
            if (m_Root != null)
                Destroy(m_Root);
        }

        /// <summary>Skips ahead to the next part of the date (see the class notes). Does nothing if there's nothing to skip.</summary>
        public void Skip()
        {
            if (m_Failure != null && m_Failure.hasFailed)
                return;
            if (m_Conversation != null && m_Conversation.canSkip)
                m_Conversation.SkipToNextPart();
            else if (m_Trip != null && m_Trip.canSkip)
                m_Trip.SkipAhead();
            else if (m_Order != null && m_Order.canSkip)
                m_Order.SkipAhead();
            else if (m_Ending != null && m_Ending.canSkip)
                m_Ending.SkipAhead();
        }

        void Update()
        {
#if UNITY_EDITOR
            var keyboard = Keyboard.current;
            if (keyboard != null && m_EditorKey != Key.None && keyboard[m_EditorKey].wasPressedThisFrame)
                Skip();
#endif
            var next = m_Show && Time.timeSinceLevelLoad >= k_FirstShowDelay ? nextPart : null;
            if (next == null && m_Root == null)
                return;
            if (m_Root == null)
                Build();

            bool visible = next != null;
            if (visible)
            {
                m_Caption.text = next;
                PlaceIfNeeded();
            }
            m_Group.alpha = Mathf.MoveTowards(m_Group.alpha, visible ? 1f : 0f, Time.deltaTime * 5f);
            m_Group.interactable = m_Group.blocksRaycasts = visible;
            m_Button.interactable = visible;
            m_Canvas.enabled = m_Group.alpha > 0.001f;
        }

        // placed from the same spot as the MENU button beside it, so the two always stay lined up
        void PlaceIfNeeded()
        {
            if (Camera.main == null)
                return;
            if (m_Canvas.worldCamera == null)
                m_Canvas.worldCamera = Camera.main;
            int version = UIFactory.SharedSeatAnchor(m_WorldScale, out var head, k_Replace);
            if (m_Placed && version == m_PlacedVersion)
                return;
            UIFactory.PlaceBesideSeatFrom(m_Root.transform, head, m_Forward, m_Right, m_Up, m_WorldScale);
            m_PlacedVersion = version;
            m_Placed = true;
        }

        void Build()
        {
            m_Root = new GameObject("Skip Button (testing)", typeof(RectTransform));
            var root = (RectTransform)m_Root.transform;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(k_Width, k_Height);
            root.localScale = Vector3.one * (m_WidthMetres * m_WorldScale / k_Width);
            m_Canvas = m_Root.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.worldCamera = Camera.main;
            m_Root.AddComponent<TrackedDeviceGraphicRaycaster>();
            m_Group = m_Root.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;
            m_Canvas.enabled = false;

            var bg = UIFactory.Image("Button", root, UIShapes.Rounded, Color.white, 26f);
            UIFactory.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            m_Button = bg.gameObject.AddComponent<Button>();
            m_Button.targetGraphic = bg;
            m_Button.navigation = new Navigation { mode = Navigation.Mode.None };
            m_Button.colors = new ColorBlock
            {
                normalColor = k_Normal,
                highlightedColor = Color.Lerp(k_Normal, k_Accent, 0.45f),
                pressedColor = k_Accent,
                selectedColor = k_Normal,
                disabledColor = k_Normal,
                colorMultiplier = 1f,
                fadeDuration = 0.12f,
            };
            m_Button.onClick.AddListener(Skip);
            bg.gameObject.AddComponent<MenuButtonFeedback>();

            var title = UIFactory.Text("Title", bg.rectTransform, "SKIP  >>", m_Font, 30f, k_Accent, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 10f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            var trt = title.rectTransform;
            UIFactory.Stretch(trt, 14f, 14f, 8f, 0f);
            trt.anchorMin = new Vector2(0f, 0.42f);

            m_Caption = UIFactory.Text("Caption", bg.rectTransform, "", m_Font, 17f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
            m_Caption.textWrappingMode = TextWrappingModes.NoWrap;
            m_Caption.enableAutoSizing = true;
            m_Caption.fontSizeMin = 11f;
            m_Caption.fontSizeMax = 17f;
            var crt = m_Caption.rectTransform;
            UIFactory.Stretch(crt, 14f, 14f, 0f, 8f);
            crt.anchorMax = new Vector2(1f, 0.42f);

            var tag = UIFactory.Text("Testing", root, "TESTING ONLY", m_Font, 13f, new Color(1f, 1f, 1f, 0.45f), TextAlignmentOptions.Center);
            tag.fontStyle = FontStyles.Bold;
            tag.characterSpacing = 8f;
            tag.textWrappingMode = TextWrappingModes.NoWrap;
            var tagRect = tag.rectTransform;
            tagRect.anchorMin = new Vector2(0f, 0f);
            tagRect.anchorMax = new Vector2(1f, 0f);
            tagRect.pivot = new Vector2(0.5f, 1f);
            tagRect.anchoredPosition = new Vector2(0f, -4f);
            tagRect.sizeDelta = new Vector2(0f, 18f);
        }
    }
}
