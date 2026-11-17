using System.Collections;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// Losing the date. When her anger reaches its limit (9 of 10 points), the conversation stops, she comes over and
    /// slaps you (a red flash, both controllers buzz, a crack) and storms off; as she goes the
    /// screen fades to black, and a newspaper clipping shows the headline with a button back to
    /// the menu.
    /// </summary>
    public class DateFailure : MonoBehaviour
    {
        [Tooltip("Her anger. Defaults to the one in the scene.")]
        [SerializeField] DateAnger m_Anger;
        [Tooltip("How full her anger bar gets before she ends the date (0.9 = 9 of 10 anger points).")]
        [Range(0.1f, 1f)]
        [SerializeField] float m_EndAt = 0.9f;
        [Tooltip("The date herself (she walks over and slaps you).")]
        [SerializeField] DateBathroomTrip m_Date;
        [SerializeField] ConversationController m_Conversation;
        [Tooltip("Where she walks to get round the table to you, in order. She ends up beside you.")]
        [SerializeField] Transform[] m_ApproachPath = new Transform[0];

        [Header("The newspaper")]
        [SerializeField] string m_Headline = "Tech CEO caught cheating!!!";
        [SerializeField] string m_Subheadline = "Dinner date ends with a slap heard across the restaurant";
        [Tooltip("A smaller second headline further down the page. Leave empty for none.")]
        [SerializeField] string m_SecondStory = "Tech CEO resigns amid public scrutiny";
        [Tooltip("The scene the button takes you back to.")]
        [SerializeField] string m_MenuScene = "TitleScene";
        [SerializeField] TMP_FontAsset m_Font;
        [Tooltip("UI shader that draws over the scene (TechCeoDatingSim/UI Overlay), for the fade to black.")]
        [SerializeField] Shader m_OverlayShader;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        [Header("When she catches you (her purse or phone)")]
        [Tooltip("Her name on the speech bubble with what she says.")]
        [SerializeField] string m_DateName = "Emily";
        [Tooltip("The shortest time her line stays up (seconds); it stays until just after the slap if that's longer.")]
        [SerializeField] float m_CaughtLineMinSeconds = 3f;
        [Tooltip("When she catches you, how long her anger bar takes to climb to full (seconds).")]
        [SerializeField] float m_CaughtRiseSeconds = 2f;

        [Tooltip("The date has been lost.")]
        [SerializeField] UnityEvent m_Failed = new UnityEvent();

        static readonly Color k_HerColour = new Color(1f, 0.45f, 0.65f, 1f);

        bool m_Triggered;
        bool m_Slapped;
        string m_CaughtLine;
        GameOverScreen m_Screen;
        static AudioClip s_SlapSound;

        public UnityEvent failed => m_Failed;
        public bool hasFailed => m_Triggered;

        DateAnger Anger => m_Anger != null ? m_Anger : DateAnger.instance;

        // Once she's getting up to go home (the date's over), nothing ends it in failure any more:
        // her anger doesn't matter, and she never turns back to slap you.
        bool DateIsOver => m_Date != null && m_Date.leavingForGood;

        void OnEnable()
        {
            if (Anger != null)
                Anger.furious.AddListener(Fail);
        }

        void OnDisable()
        {
            if (Anger != null)
                Anger.furious.RemoveListener(Fail);
        }

        // she ends the date once her anger reaches the limit (and in case she was already
        // furious before this was listening)
        void Update()
        {
            var anger = Anger;
            if (!m_Triggered && !DateIsOver && anger != null && (anger.isFurious || anger.anger >= m_EndAt - 0.001f))
                Fail();
        }

        /// <summary>Ends the date in failure (called when her anger bar fills). Does nothing once she's left for home.</summary>
        public void Fail()
        {
            if (m_Triggered || DateIsOver)
                return;
            m_Triggered = true;
            // she's ended the date (at 9 of 10 points, or caught you): her bar climbs the rest of the
            // way to full and pulses red (slowly when she's caught you, so you watch it rise)
            var anger = Anger;
            if (anger != null && !anger.isFurious)
                StartCoroutine(RiseToFull(anger, m_CaughtLine != null ? m_CaughtRiseSeconds : 0.4f));
            StartCoroutine(Sequence());
        }

        static IEnumerator RiseToFull(DateAnger anger, float seconds)
        {
            float from = anger.anger;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                anger.Set(Mathf.Lerp(from, 1f, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            anger.Set(1f);
        }

        /// <summary>
        /// She's caught you (her purse or phone wasn't back): she says <paramref name="line"/> in a
        /// speech bubble over her head as she storms over, and the date ends as usual.
        /// </summary>
        public void Caught(string line)
        {
            if (m_Triggered || DateIsOver)
                return;
            m_CaughtLine = line ?? "";
            PropSounds.PlayAlert();
            Fail();
        }

        IEnumerator Sequence()
        {
            // horror-film music as she comes for you (it stops dead when her hand lands)
            SceneMusic.PlayTension();
            m_Failed.Invoke();
            if (m_Conversation != null)
                m_Conversation.StopConversation();
            m_Screen = GameOverScreen.Create(m_Font, m_OverlayShader, m_WorldScale, m_MenuScene, m_Headline, m_Subheadline,
                                             GameOverScreen.Photo.Slap, m_SecondStory);
            if (m_Date != null && !string.IsNullOrWhiteSpace(m_CaughtLine))
                StartCoroutine(SayCaught());

            if (m_Date != null)
            {
                yield return m_Date.ConfrontAndSlap(m_ApproachPath, Slapped);
                // she's done with you: she storms off, and the screen fades as she goes
                m_Date.StormOff(m_ApproachPath);
                yield return new WaitForSeconds(2.2f);
            }
            else
            {
                Slapped();
                yield return new WaitForSeconds(0.7f);
            }
            GameSound.State("newspaper");
            GameSound.Event("verdict_lose");
            m_Screen.Finish();
        }

        // A beat for her to take it in (and for any line she was saying to fade), then she says it,
        // and it stays up until just after the slap.
        IEnumerator SayCaught()
        {
            yield return new WaitForSeconds(0.3f);
            var speaker = string.IsNullOrWhiteSpace(m_DateName) ? "Her" : m_DateName;
            var bubble = SpeechBubble.Create(speaker, m_Date.head, 0.3f, m_Font, m_WorldScale, k_HerColour).Voice(BabbleVoice.Woman);
            bubble.Say(m_CaughtLine, 60f);
            float shown = Time.time;
            while (!m_Slapped)
                yield return null;
            yield return new WaitForSeconds(Mathf.Max(1.5f, m_CaughtLineMinSeconds - (Time.time - shown)));
            if (bubble != null)
            {
                bubble.Stop();
                Destroy(bubble.gameObject, 1f);
            }
        }

        void Slapped()
        {
            m_Slapped = true;
            SceneMusic.StopTension();
            if (m_Screen != null)
                m_Screen.Flash(new Color(0.85f, 0.04f, 0.06f, 0.6f), 0.5f);
            foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand })
            {
                var device = InputDevices.GetDeviceAtXRNode(node);
                if (device.isValid)
                    device.SendHapticImpulse(0u, 1f, 0.3f);
            }
            // the crack of it, right as her hand lands (made on the spot: the recorded slaps start
            // with up to 1.7 s of silence, so they came late)
            var cam = Camera.main;
            if (cam != null)
                AudioSource.PlayClipAtPoint(SlapSound(), cam.transform.position, 1f);
        }

        // A sharp crack with a little body to it, made on the spot (the project has no sound for it).
        static AudioClip SlapSound()
        {
            if (s_SlapSound != null)
                return s_SlapSound;
            const int rate = 44100;
            int count = (int)(rate * 0.25f);
            var data = new float[count];
            var rng = new System.Random(3);
            float soft = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                soft += (noise - soft) * 0.4f;
                float envelope = t < 0.0015f ? t / 0.0015f : Mathf.Exp(-(t - 0.0015f) * 34f);
                float thump = Mathf.Sin(2f * Mathf.PI * 150f * t) * Mathf.Exp(-t * 22f) * 0.45f;
                data[i] = Mathf.Clamp((soft * 0.95f + thump) * envelope, -1f, 1f);
            }
            s_SlapSound = AudioClip.Create("Slap", count, 1, rate, false);
            s_SlapSound.SetData(data, 0);
            return s_SlapSound;
        }
    }
}
