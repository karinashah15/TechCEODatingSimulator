using System.Collections;
using System.Collections.Generic;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// The end of the date. Once the waiter's taken her order and walked off, she thanks you for
    /// the evening, picks up her things and leaves. Then a phone on the table in front of you
    /// rings: it's the CIA, and they want your verdict. Is she a spy, or is she innocent (and you'll
    /// see her again)? Get it right and the newspaper says the spy's been caught (and your company is
    /// now the most valuable in the world); get it wrong and it's the bad headline.
    /// </summary>
    public class DateEnding : MonoBehaviour
    {
        public enum Stage { NotYet, Goodbye, Leaving, WaitingForCall, Ringing, OnTheCall, Verdict }

        [SerializeField] DateOrder m_Order;
        [SerializeField] DateBathroomTrip m_Trip;
        [Tooltip("The date herself (her goodbye floats over her head).")]
        [SerializeField] Animator m_Date;
        [SerializeField] string m_DateName = "Emily";
        [Tooltip("Her phone on the table: she takes it with her.")]
        [SerializeField] DatePhone m_Phone;
        [SerializeField] AngerBar m_AngerBar;
        [SerializeField] DateFailure m_Failure;

        [Header("Her goodbye")]
        [Tooltip("How long after the waiter walks off she says goodbye, in seconds.")]
        [SerializeField] float m_GoodbyeDelay = 1f;
        [SerializeField] string m_Goodbye = "Thank you for tonight. I had a really lovely time.";

        [Header("The call")]
        [Tooltip("How long after she gets up to leave the phone rings, in seconds (she's still walking out).")]
        [SerializeField] float m_CallDelay = 4f;
        [SerializeField] string m_Caller = "CIA";
        [SerializeField] string m_CallerLine = "Secure line";
        [SerializeField] string m_Agent = "Agent Hayes, CIA";
        [TextArea(2, 6)]
        [SerializeField] string m_Briefing = "We've had eyes on your date all evening. We need your call, and we need it now. " +
                                             "Is Emily Smith a foreign spy? If you say she's clean, we stand down and you can " +
                                             "see her again.";
        [SerializeField] string m_SpyChoice = "SHE'S A SPY";
        [SerializeField] string m_SpyDetail = "bring her in";
        [SerializeField] string m_InnocentChoice = "SHE'S INNOCENT";
        [SerializeField] string m_InnocentDetail = "I'm going on a second date";
        [SerializeField] string m_SpyReply = "Understood. Our team is moving in now. Good work.";
        [SerializeField] string m_InnocentReply = "Understood. We're standing down. Enjoy your second date.";
        [Tooltip("The right answer: is she really a spy?")]
        [SerializeField] bool m_SheIsASpy = true;

        [Header("The newspaper")]
        [SerializeField] string m_WinHeadline = "Spy captured!";
        [SerializeField] string m_WinSubheadline = "A tech CEO's tip-off brings down a foreign agent, and his company is now the most valuable in the world";
        [SerializeField] string m_LoseHeadline = "Tech CEO caught cheating!!!";
        [SerializeField] string m_LoseSubheadline = "His dinner date was a foreign spy, and she got away with his company's secrets";
        [Tooltip("A smaller second headline further down the losing page. Leave empty for none.")]
        [SerializeField] string m_LoseSecondStory = "Tech CEO resigns amid public scrutiny";
        [Tooltip("Caption under the winning page's photo. Leave empty for the standard one.")]
        [SerializeField] string m_WinCaption = "";
        [Tooltip("Caption under the losing page's photo. Leave empty for the standard one.")]
        [SerializeField] string m_LoseCaption = "";
        [Tooltip("When she was a spy and you said she was innocent: a panel beside the newspaper with this heading, listing the clues you missed (below).")]
        [SerializeField] string m_CluesTitle = "Why she was a spy";
        [SerializeField] List<string> m_Clues = new List<string>
        {
            "Her licence says she was born on 16 June 1998. She told you 14 June.",
            "The photo in her purse says \"Home - Geneva\". She said she grew up in Manchester.",
            "The note in her purse is Italian for \"Meeting Thursday at 21:00. Tell no one.\"",
            "Her flight to Sicily is booked under another name: Elena Rossi.",
            "She answers Italian messages fluently, but said she only speaks English and a little French.",
            "Her mom texts her from Geneva.",
            "Her company only welcomed her 3 weeks ago. She said she'd worked there 4 years.",
            "Her contacts are all initials, and A.V. was booked at your restaurant at the same time as your date.",
            "She flies abroad every few weeks, not a couple of times a year.",
        };
        [Tooltip("The scene the newspaper's button goes back to.")]
        [SerializeField] string m_MenuScene = "TitleScene";
        [SerializeField] TMP_FontAsset m_Font;
        [Tooltip("UI shader that draws over the scene (TechCeoDatingSim/UI Overlay), for the fade to black.")]
        [SerializeField] Shader m_OverlayShader;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        [Tooltip("You said she's a spy / innocent (whether or not that was right).")]
        [SerializeField] UnityEvent m_ChoseSpy = new UnityEvent();
        [SerializeField] UnityEvent m_ChoseInnocent = new UnityEvent();

        static readonly Color k_Panel = new Color(0.05f, 0.07f, 0.1f, 0.96f);
        static readonly Color k_Green = new Color(0.45f, 1f, 0.6f, 1f);
        static readonly Color k_Spy = new Color(0.85f, 0.2f, 0.25f, 1f);
        static readonly Color k_Innocent = new Color(0.25f, 0.45f, 0.8f, 1f);
        static readonly Color k_HerColour = new Color(1f, 0.45f, 0.65f, 1f);

        const float k_PanelWidth = 600f;
        const float k_PanelHeight = 460f;

        bool m_Skip;
        CiaPhone m_CallPhone;
        GameObject m_CallPanel;
        CanvasGroup m_CallGroup;
        TextMeshProUGUI m_CallText, m_CallTimer;
        GameObject m_Choices;
        int m_Choice = -1;   // 0 = spy, 1 = innocent
        float m_CallStart;

        public Stage stage { get; private set; }

        /// <summary>True if <see cref="SkipAhead"/> has something to skip right now.</summary>
        public bool canSkip => stage == Stage.Goodbye || stage == Stage.Leaving || stage == Stage.WaitingForCall;

        public string skipLabel => stage == Stage.Goodbye ? "to her leaving" : "to the phone ringing";

        bool Failed => m_Failure != null && m_Failure.hasFailed;

        /// <summary>For testing: her goodbye's over / the phone rings now (and she's out of the door).</summary>
        public void SkipAhead()
        {
            if (stage == Stage.Leaving && m_Trip != null)
                m_Trip.HurryOut();
            m_Skip = true;
        }

        void OnEnable()
        {
            if (m_Order != null)
                m_Order.waiterLeft.AddListener(OnWaiterLeft);
        }

        void OnDisable()
        {
            if (m_Order != null)
                m_Order.waiterLeft.RemoveListener(OnWaiterLeft);
        }

        void OnWaiterLeft()
        {
            if (stage != Stage.NotYet || Failed)
                return;
            StartCoroutine(Run());
        }

        IEnumerator Wait(float seconds)
        {
            m_Skip = false;
            for (float t = 0f; t < seconds && !m_Skip; t += Time.deltaTime)
                yield return null;
            m_Skip = false;
        }

        IEnumerator Run()
        {
            // she thanks you for the evening...
            stage = Stage.Goodbye;
            yield return Wait(m_GoodbyeDelay);
            SpeechBubble bubble = null;
            if (m_Date != null && !string.IsNullOrWhiteSpace(m_Goodbye))
            {
                var head = m_Date.GetBoneTransform(HumanBodyBones.Head);
                bubble = SpeechBubble.Create(m_DateName, head != null ? head : m_Date.transform, 0.3f, m_Font, m_WorldScale, k_HerColour).Voice(BabbleVoice.Woman);
                bubble.Say(m_Goodbye, 3f);
                yield return Wait(2.5f);
            }

            // ...takes her things and goes (in her own time: the phone doesn't wait for her to be
            // out of the door)
            stage = Stage.Leaving;
            // the date's over: nothing you do from here makes her angry (DateFailure also ignores
            // anger once she's getting up to go, so she never turns back to slap you)
            if (DateAnger.instance != null)
                DateAnger.instance.Lock();
            if (m_AngerBar != null)
                m_AngerBar.Hide();
            if (m_Phone != null && m_Phone.phone != null)
                m_Phone.phone.SetActive(false);
            if (m_Trip != null)
                StartCoroutine(m_Trip.LeaveForGood());
            if (bubble != null)
                Destroy(bubble.gameObject, 2f);

            // and while she's walking away, your phone rings
            yield return Wait(m_CallDelay);
            if (Failed)
                yield break;
            stage = Stage.Ringing;
            m_CallPhone = CiaPhone.Create(m_Font, m_WorldScale, m_Caller, m_CallerLine);
            while (!m_CallPhone.isAnswered)
                yield return null;

            // it's the CIA
            stage = Stage.OnTheCall;
            BuildCallPanel();
            yield return Fade(m_CallGroup, 1f, 0.3f);
            yield return Type(m_Briefing);
            m_Choices.SetActive(true);
            m_CallGroup.interactable = m_CallGroup.blocksRaycasts = true;
            while (m_Choice < 0)
                yield return null;

            // your verdict
            stage = Stage.Verdict;
            m_Choices.SetActive(false);
            bool saidSpy = m_Choice == 0;
            if (saidSpy)
                m_ChoseSpy.Invoke();
            else
                m_ChoseInnocent.Invoke();
            yield return Type(saidSpy ? m_SpyReply : m_InnocentReply);
            yield return new WaitForSeconds(2.5f);

            bool right = saidSpy == m_SheIsASpy;
            GameSound.State("newspaper");
            GameSound.Event(right ? "verdict_win" : "verdict_lose");
            // The photo shows what really happened: a spy is led away (right) or gets away (wrong);
            // an innocent date gets her second date (right) or is led away by mistake (wrong).
            var winPhoto = m_SheIsASpy ? GameOverScreen.Photo.SpyCaptured : GameOverScreen.Photo.SecondDate;
            var losePhoto = m_SheIsASpy ? GameOverScreen.Photo.SpyEscaped : GameOverScreen.Photo.SpyCaptured;
            var screen = right
                ? GameOverScreen.Create(m_Font, m_OverlayShader, m_WorldScale, m_MenuScene, m_WinHeadline, m_WinSubheadline,
                                        winPhoto, null, m_WinCaption)
                : GameOverScreen.Create(m_Font, m_OverlayShader, m_WorldScale, m_MenuScene, m_LoseHeadline, m_LoseSubheadline,
                                        losePhoto, m_LoseSecondStory, m_LoseCaption,
                                        m_SheIsASpy ? m_CluesTitle : null, m_SheIsASpy ? m_Clues : null);
            screen.Finish();
        }

        void Update()
        {
            if (m_CallTimer != null && stage >= Stage.OnTheCall)
            {
                int seconds = Mathf.FloorToInt(Time.time - m_CallStart);
                m_CallTimer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }
        }

        // the words appear a few at a time, as if being said
        IEnumerator Type(string text)
        {
            m_CallText.text = text;
            m_CallText.maxVisibleCharacters = 0;
            m_CallText.ForceMeshUpdate();
            int total = m_CallText.textInfo.characterCount;
            for (float shown = 0f; shown < total; shown += Time.deltaTime * 45f)
            {
                m_CallText.maxVisibleCharacters = Mathf.FloorToInt(shown);
                yield return null;
            }
            m_CallText.maxVisibleCharacters = total;
        }

        static IEnumerator Fade(CanvasGroup group, float target, float duration)
        {
            float from = group.alpha;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                group.alpha = Mathf.Lerp(from, target, t / duration);
                yield return null;
            }
            group.alpha = target;
        }

        // ------------------------------------------------------------------ the call panel

        void BuildCallPanel()
        {
            m_CallStart = Time.time;
            m_CallPanel = new GameObject("CIA Call", typeof(RectTransform));
            var root = (RectTransform)m_CallPanel.transform;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(k_PanelWidth, k_PanelHeight);
            root.localScale = Vector3.one * (0.36f * m_WorldScale / k_PanelWidth);
            var canvas = m_CallPanel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            m_CallPanel.AddComponent<TrackedDeviceGraphicRaycaster>();
            m_CallGroup = m_CallPanel.AddComponent<CanvasGroup>();
            m_CallGroup.alpha = 0f;
            m_CallGroup.interactable = m_CallGroup.blocksRaycasts = false;
            UIFactory.PlaceBesideSeat(root, canvas, 0.6f, 0.05f, 0.06f, m_WorldScale);
            UIFactory.KeepAboveTable(root, 0.13f, m_WorldScale);

            var panel = UIFactory.Image("Panel", root, UIShapes.Rounded, k_Panel, 30f).rectTransform;
            UIFactory.Stretch(panel);

            // who's on the line
            var line = UIFactory.Text("Line", panel, $"{m_Caller}  -  {m_CallerLine}".ToUpperInvariant(),
                m_Font, 17f, k_Green, TextAlignmentOptions.MidlineLeft);
            line.fontStyle = FontStyles.Bold;
            line.characterSpacing = 10f;
            line.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.TopBar(line.rectTransform, 22f, 24f, 32f);
            m_CallTimer = UIFactory.Text("Timer", panel, "00:00", m_Font, 17f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.MidlineRight);
            m_CallTimer.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.TopBar(m_CallTimer.rectTransform, 22f, 24f, 32f);
            var agent = UIFactory.Text("Agent", panel, m_Agent, m_Font, 30f, Color.white, TextAlignmentOptions.MidlineLeft);
            agent.fontStyle = FontStyles.Bold;
            agent.textWrappingMode = TextWrappingModes.NoWrap;
            agent.enableAutoSizing = true;
            agent.fontSizeMin = 18f;
            agent.fontSizeMax = 30f;
            UIFactory.TopBar(agent.rectTransform, 52f, 40f, 32f);

            // what they say
            m_CallText = UIFactory.Text("Message", panel, "", m_Font, 23f, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.TopLeft);
            m_CallText.enableAutoSizing = true;
            m_CallText.fontSizeMin = 15f;
            m_CallText.fontSizeMax = 23f;
            UIFactory.Stretch(m_CallText.rectTransform, 32f, 32f, 106f, 150f);

            // your answer
            var choices = UIFactory.Rect("Choices", panel);
            choices.anchorMin = new Vector2(0f, 0f);
            choices.anchorMax = new Vector2(1f, 0f);
            choices.pivot = new Vector2(0.5f, 0f);
            choices.offsetMin = new Vector2(28f, 26f);
            choices.offsetMax = new Vector2(-28f, 26f + 104f);
            Choice(choices, 0, m_SpyChoice, m_SpyDetail, k_Spy);
            Choice(choices, 1, m_InnocentChoice, m_InnocentDetail, k_Innocent);
            m_Choices = choices.gameObject;
            m_Choices.SetActive(false);
        }

        void Choice(RectTransform parent, int index, string title, string detail, Color colour)
        {
            var bg = UIFactory.Image(title, parent, UIShapes.Rounded, Color.white, 22f);
            var rt = bg.rectTransform;
            rt.anchorMin = new Vector2(index * 0.5f, 0f);
            rt.anchorMax = new Vector2(index * 0.5f + 0.5f, 1f);
            rt.offsetMin = new Vector2(index == 0 ? 0f : 8f, 0f);
            rt.offsetMax = new Vector2(index == 0 ? -8f : 0f, 0f);
            bg.raycastTarget = true;
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.colors = new ColorBlock
            {
                normalColor = colour,
                highlightedColor = Color.Lerp(colour, Color.white, 0.3f),
                pressedColor = Color.Lerp(colour, Color.white, 0.55f),
                selectedColor = colour,
                disabledColor = colour,
                colorMultiplier = 1f,
                fadeDuration = 0.1f,
            };
            button.onClick.AddListener(() =>
            {
                if (m_Choice < 0)
                    m_Choice = index;
            });
            bg.gameObject.AddComponent<TitleScreen.MenuButtonFeedback>();
            var label = UIFactory.Text("Title", rt, title, m_Font, 26f, Color.white, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 4f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 26f;
            UIFactory.Stretch(label.rectTransform, 12f, 12f, 14f, 44f);
            var small = UIFactory.Text("Detail", rt, detail, m_Font, 16f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Center);
            small.textWrappingMode = TextWrappingModes.NoWrap;
            small.enableAutoSizing = true;
            small.fontSizeMin = 10f;
            small.fontSizeMax = 16f;
            UIFactory.Stretch(small.rectTransform, 12f, 12f, 62f, 14f);
        }

        void OnDestroy()
        {
            if (m_CallPanel != null)
                Destroy(m_CallPanel);
            if (m_CallPhone != null)
                Destroy(m_CallPhone.gameObject);
        }
    }
}
