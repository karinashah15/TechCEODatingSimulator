using System.Collections;
using TechCeoDatingSim.Shared;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// Runs the date conversation: shows the chapter banner, brings up the text board and anger
    /// meter, then walks the <see cref="ConversationScript"/>. Each objective posts its opening line,
    /// you pick one of the questions, she "types" and answers, and her anger moves by that answer's
    /// points before the next objective begins.
    /// </summary>
    public class ConversationController : MonoBehaviour
    {
        [SerializeField] IntroBanner m_Banner;
        [SerializeField] ChatBoard m_Board;
        [Tooltip("Optional: the date's anger meter, shown alongside the board.")]
        [SerializeField] AngerBar m_AngerBar;
        [Tooltip("Optional: her anger. Defaults to the one in the scene.")]
        [SerializeField] DateAnger m_Anger;

        [Tooltip("The conversation to run.")]
        [SerializeField] ConversationScript m_Conversation;

        [Header("After the conversation")]
        [Tooltip("Optional: when the questions are over she says her exit line and goes to the bathroom.")]
        [SerializeField] DateBathroomTrip m_BathroomTrip;

        // her speech bubbles' colour (as in her lines to the waiter)
        static readonly Color k_HerColour = new Color(1f, 0.45f, 0.65f, 1f);
        [Tooltip("The banner shown as she leaves for the bathroom: the next part of the level above, the goal below.")]
        [SerializeField] string m_NextPartKicker = "PART TWO: INFORMATION";
        [SerializeField] string m_NextPartTitle = "Quick! Search her purse!";

        [Header("Pacing (seconds)")]
        [SerializeField] float m_PauseBetweenObjectives = 1f;
        [SerializeField] float m_PauseAfterYou = 0.6f;
        [SerializeField] float m_TypingBase = 0.9f;
        [SerializeField] float m_TypingPerChar = 0.03f;
        [SerializeField] float m_TypingMax = 3f;
        [SerializeField] float m_PauseBeforeOptions = 0.5f;
        [Tooltip("Shortest time between two of her reactions to broken things.")]
        [SerializeField] float m_ReactionCooldown = 3f;

        [SerializeField] UnityEvent m_ConversationEnded = new UnityEvent();

        public UnityEvent conversationEnded => m_ConversationEnded;

        /// <summary>How many answers of each outcome the player has got so far.</summary>
        public int goodAnswers { get; private set; }
        public int neutralAnswers { get; private set; }
        public int badAnswers { get; private set; }

        ChatNode m_Current;
        bool m_Waiting;
        bool m_BoardShown;
        bool m_HerBusy;            // she's mid-message; her lines are posted one at a time
        bool m_ReactionPending;
        float m_LastReaction = float.NegativeInfinity;
        int m_LastReactionIndex = -1;
        bool m_Stopped;
        bool m_Ended;
        bool m_AngerShown;

        /// <summary>True while the conversation (Part One) is still going, so it can be skipped.</summary>
        public bool canSkip => !m_Stopped && !m_Ended && isActiveAndEnabled;

        void OnEnable()
        {
            Breakable.broken += OnSomethingBroke;
            TableProp.hitDate += OnHitHer;
        }

        void OnDisable()
        {
            Breakable.broken -= OnSomethingBroke;
            TableProp.hitDate -= OnHitHer;
        }

        SpeechBubble m_HitBubble;
        int m_LastHitIndex = -1;

        // You hit her with something: she says so out loud, in a bubble over her head (the anger
        // itself is added by TableProp). Not once the date's over.
        void OnHitHer(TableProp prop, bool hard)
        {
            if (m_Stopped || m_BathroomTrip == null || m_Conversation == null)
                return;
            var lines = m_Conversation.hitReactions;
            if (lines == null || lines.Count == 0)
                return;
            int index = Random.Range(0, lines.Count);
            if (lines.Count > 1 && index == m_LastHitIndex)
                index = (index + 1 + Random.Range(0, lines.Count - 1)) % lines.Count;
            m_LastHitIndex = index;
            if (m_HitBubble == null)
            {
                var speaker = string.IsNullOrWhiteSpace(m_Conversation.characterName) ? "Her" : m_Conversation.characterName;
                m_HitBubble = SpeechBubble.Create(speaker, m_BathroomTrip.head, 0.3f, m_Board != null ? m_Board.font : null,
                                                  m_Board != null ? m_Board.worldScale : 4.255f, k_HerColour).Voice(BabbleVoice.Woman);
            }
            m_HitBubble.Say(lines[index], 2.5f);
        }

        DateAnger Anger => m_Anger != null ? m_Anger : DateAnger.instance;

        IEnumerator Start()
        {
            if (m_Banner != null)
                yield return m_Banner.Play();
            ShowAngerBar();
            if (m_Board == null)
                yield break;

            if (m_Conversation == null || m_Conversation.nodes.Count == 0)
            {
                Debug.LogWarning($"{name}: no Conversation Script assigned.", this);
                yield return m_Board.Show();
                yield break;
            }

            m_Board.SetContact(m_Conversation.characterName);
            yield return m_Board.Show();
            m_BoardShown = true;
            yield return RunNode(0, first: true);
        }

        IEnumerator RunNode(int index, bool first = false)
        {
            if (index < 0 || index >= m_Conversation.nodes.Count)
            {
                End();
                yield break;
            }

            if (!first)
                yield return new WaitForSeconds(m_PauseBetweenObjectives);

            m_Current = m_Conversation.nodes[index];

            // Your own opening line is the topic you're raising, and every reply option is already a
            // full question on that topic, so it's shown as a prompt under the objective rather than
            // sent; otherwise you'd ask her two questions in a row.
            bool herOpener = m_Current.openerSpeaker == ChatSpeaker.Her && !string.IsNullOrWhiteSpace(m_Current.opener);
            string prompt = herOpener ? null : m_Current.opener;
            if (!string.IsNullOrWhiteSpace(m_Current.title) || !string.IsNullOrWhiteSpace(prompt))
                m_Board.AddDivider(m_Current.title ?? "", prompt);

            if (herOpener)
                yield return HerMessage(m_Current.opener);

            if (m_Current.choices == null || m_Current.choices.Count == 0)
            {
                yield return RunNode(index + 1);
                yield break;
            }

            yield return new WaitForSeconds(m_PauseBeforeOptions);
            var labels = new List<string>();
            foreach (var choice in m_Current.choices)
                labels.Add(choice.text);
            m_Waiting = true;
            m_Board.SetOptions(labels, OnChosen);
        }

        void OnChosen(int index)
        {
            if (m_Stopped || !m_Waiting || m_Current == null || index < 0 || index >= m_Current.choices.Count)
                return;
            m_Waiting = false;
            StartCoroutine(Respond(m_Current.choices[index]));
        }

        IEnumerator Respond(ChatChoice choice)
        {
            m_Board.AddMessage(ChatSpeaker.You, choice.text);
            yield return new WaitForSeconds(m_PauseAfterYou);
            if (!string.IsNullOrWhiteSpace(choice.reply))
                yield return HerMessage(choice.reply);

            ApplyOutcome(choice);
            yield return RunNode(choice.next);
        }

        void ApplyOutcome(ChatChoice choice)
        {
            switch (choice.outcome)
            {
                case ChatOutcome.Good: goodAnswers++; break;
                case ChatOutcome.Bad: badAnswers++; break;
                default: neutralAnswers++; break;
            }

            var anger = Anger;
            if (anger == null || choice.anger == 0)
                return;
            float amount = Mathf.Abs(choice.anger) * m_Conversation.angerPerPoint;
            if (choice.anger > 0)
                anger.Add(amount);
            else
                anger.Calm(amount);
        }

        IEnumerator HerMessage(string text)
        {
            while (m_HerBusy)
                yield return null;
            m_HerBusy = true;
            m_Board.SetTyping(true);
            yield return new WaitForSeconds(Mathf.Min(m_TypingBase + text.Length * m_TypingPerChar, m_TypingMax));
            m_Board.SetTyping(false);
            m_Board.AddMessage(ChatSpeaker.Her, text);
            // and you hear her say it
            if (m_BathroomTrip != null)
                Babble.Speak(m_BathroomTrip.head, text, BabbleVoice.Woman, m_Board.worldScale);
            m_HerBusy = false;
        }

        // Something got broken: she says one of her reaction lines (several breaks at once get one reaction).
        void OnSomethingBroke(Breakable broken)
        {
            if (m_Stopped || m_ReactionPending || m_Conversation == null || m_Conversation.breakReactions == null || m_Conversation.breakReactions.Count == 0)
                return;
            if (m_BathroomTrip != null && m_BathroomTrip.away)
                return; // she isn't at the table to see it
            m_ReactionPending = true;
            StartCoroutine(React());
        }

        IEnumerator React()
        {
            yield return new WaitForSeconds(0.4f);
            while (!m_BoardShown || Time.time - m_LastReaction < m_ReactionCooldown)
                yield return null;
            m_ReactionPending = false;
            if (m_BathroomTrip != null && m_BathroomTrip.away)
                yield break; // she got up meanwhile
            m_LastReaction = Time.time;

            var lines = m_Conversation.breakReactions;
            int index = Random.Range(0, lines.Count);
            if (lines.Count > 1 && index == m_LastReactionIndex)
                index = (index + 1 + Random.Range(0, lines.Count - 1)) % lines.Count;
            m_LastReactionIndex = index;
            yield return HerMessage(lines[index]);
        }

        /// <summary>Ends the conversation for good (she's had enough): no more replies, messages or reactions.</summary>
        public void StopConversation()
        {
            m_Stopped = true;
            StopAllCoroutines();
            m_Waiting = false;
            m_ReactionPending = false;
            m_HerBusy = false;
            if (m_Board != null)
            {
                m_Board.SetTyping(false);
                m_Board.ClearOptions();
            }
        }

        void ShowAngerBar()
        {
            if (m_AngerShown || m_AngerBar == null)
                return;
            m_AngerShown = true;
            m_AngerBar.Show();
        }

        /// <summary>
        /// For testing: ends the conversation (Part One) where it is and moves straight on to the
        /// next part (she says her exit line and goes to the bathroom).
        /// </summary>
        public void SkipToNextPart()
        {
            if (!canSkip)
                return;
            m_Ended = true;
            StopAllCoroutines();
            m_Waiting = false;
            m_ReactionPending = false;
            m_HerBusy = false;
            m_Current = null;
            if (m_Board != null)
            {
                m_Board.SetTyping(false);
                m_Board.ClearOptions();
            }
            StartCoroutine(Skipped());
        }

        IEnumerator Skipped()
        {
            ShowAngerBar();
            if (m_Board != null && !m_BoardShown)
            {
                if (m_Conversation != null)
                    m_Board.SetContact(m_Conversation.characterName);
                yield return m_Board.Show();
                m_BoardShown = true;
            }
            if (m_Board != null)
                m_Board.AddDivider("Skipped ahead", null);
            m_ConversationEnded.Invoke();
            if (m_BathroomTrip != null)
                yield return ExcuseHerself(quick: true);
        }

        void End()
        {
            m_Ended = true;
            m_Current = null;
            m_Board.ClearOptions();
            m_ConversationEnded.Invoke();
            if (m_BathroomTrip != null)
                StartCoroutine(ExcuseHerself());
        }

        // She says she's off to the bathroom and leaves; once she's away from the table, the next part begins.
        IEnumerator ExcuseHerself(bool quick = false)
        {
            if (!quick)
                yield return new WaitForSeconds(m_PauseBetweenObjectives);
            if (m_Conversation != null && !string.IsNullOrWhiteSpace(m_Conversation.exitLine))
            {
                // said out loud in a bubble over her head (like her lines to the waiter), not in the
                // chat; it follows her as she gets up and goes
                float seconds = quick ? 2.5f : 3.5f;
                var speaker = string.IsNullOrWhiteSpace(m_Conversation.characterName) ? "Her" : m_Conversation.characterName;
                var bubble = SpeechBubble.Create(speaker, m_BathroomTrip.head, 0.3f, m_Board != null ? m_Board.font : null,
                                                 m_Board != null ? m_Board.worldScale : 4.255f, k_HerColour).Voice(BabbleVoice.Woman);
                bubble.Say(m_Conversation.exitLine, seconds);
                Destroy(bubble.gameObject, seconds + 1f);
                if (!quick)
                    yield return new WaitForSeconds(1.5f);
            }
            yield return new WaitForSeconds(quick ? 0.4f : 1f);

            m_BathroomTrip.Go();
            // the banner goes up as she walks away (or after a few seconds whatever happens)
            for (float start = Time.time; m_BathroomTrip.away && !m_BathroomTrip.hasLeftTable && Time.time - start < 6f;)
                yield return null;
            if (m_Banner == null)
            {
                Debug.LogWarning($"{name}: no banner assigned for the next part.", this);
                yield break;
            }
            while (m_Banner.isPlaying)
                yield return null;
            if (!m_Banner.gameObject.activeInHierarchy)
                m_Banner.gameObject.SetActive(true);
            m_Banner.SetText(m_NextPartKicker, m_NextPartTitle);
            yield return m_Banner.Play();
        }
    }
}
