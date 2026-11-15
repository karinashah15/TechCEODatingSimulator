using System;
using System.Collections;
using TechCeoDatingSim.Shared;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// After she gets back from the bathroom: the text board goes away, and a waiter comes over to
    /// take her order. While she's turned to him you can take her phone (a banner says so), and
    /// while you hold it her phone opens up beside you. She finishes ordering after
    /// <see cref="m_OrderTime"/> seconds; if her phone isn't back where she left it by then, she
    /// notices, and the date is lost.
    /// </summary>
    public class DateOrder : MonoBehaviour
    {
        public enum Speaker { Waiter, Her }

        [Serializable]
        public class Line
        {
            public Speaker speaker;
            [TextArea(1, 3)] public string text;

            public Line() { }
            public Line(Speaker speaker, string text)
            {
                this.speaker = speaker;
                this.text = text;
            }
        }

        public enum Stage { NotYet, WaiterComing, Ordering, Done }

        [SerializeField] DateBathroomTrip m_Trip;
        [Tooltip("The date herself (she turns to look at the waiter).")]
        [SerializeField] Animator m_Date;
        [Tooltip("Her name, over what she says.")]
        [SerializeField] string m_DateName = "Emily";
        [Tooltip("The text message board: it goes away when she gets back from the bathroom.")]
        [SerializeField] ChatBoard m_Board;
        [SerializeField] IntroBanner m_Banner;
        [SerializeField] string m_BannerKicker = "PART TWO: INFORMATION";
        [SerializeField] string m_BannerTitle = "Check her phone!";
        [SerializeField] DatePhone m_Phone;
        [SerializeField] DateFailure m_Failure;

        [Header("The waiter")]
        [Tooltip("The waiter's character (any humanoid model).")]
        [SerializeField] GameObject m_WaiterPrefab;
        [Tooltip("The character's humanoid avatar (needed if the model has no Animator of its own).")]
        [SerializeField] Avatar m_WaiterAvatar;
        [Tooltip("Optional: a standing pose (humanoid), for his posture.")]
        [SerializeField] AnimationClip m_StandingClip;
        [Tooltip("How big the character is made (the other people in the restaurant are 3.95).")]
        [SerializeField] float m_WaiterScale = 3.95f;
        [Tooltip("Where he walks, in order: he appears at the first point (somewhere you can't see), and stands " +
                 "at the last, beside her. He leaves the same way. Move these to change his route.")]
        [SerializeField] Transform[] m_WaiterPath = new Transform[0];
        [Tooltip("How long after she sits back down he sets off, in seconds.")]
        [SerializeField] float m_WaiterDelay = 3f;
        [Tooltip("His walking speed, in real-world metres per second.")]
        [SerializeField] float m_WaiterWalkSpeed = 1.2f;

        [Header("Her order")]
        [Tooltip("How long she takes to order, from when he gets to the table, in seconds. Her phone has to be " +
                 "back by then.")]
        [SerializeField] float m_OrderTime = 40f;
        [Tooltip("What they say while she orders, spread out over the order time.")]
        [SerializeField] List<Line> m_Lines = new List<Line>
        {
            new Line(Speaker.Waiter, "Good evening! Are you ready to order?"),
            new Line(Speaker.Her, "I think so. What would you recommend?"),
            new Line(Speaker.Waiter, "The risotto is excellent tonight."),
            new Line(Speaker.Her, "Hmm. And how is the salmon?"),
            new Line(Speaker.Waiter, "Very popular. It comes with seasonal vegetables."),
            new Line(Speaker.Her, "Then I'll have the salmon, please."),
            new Line(Speaker.Waiter, "And anything else to drink?"),
            new Line(Speaker.Her, "Just water for now, thank you."),
        };
        [Tooltip("What he says as he leaves.")]
        [SerializeField] string m_WaiterLeaving = "Perfect. I'll put that in right away.";
        [Tooltip("What she says when she sees you've got her phone (a speech bubble over her head as she storms over to you).")]
        [TextArea(1, 3)]
        [SerializeField] string m_PhoneCaughtLine = "Is that my PHONE?! Were you reading my messages?!";
        [SerializeField] TMP_FontAsset m_Font;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        [SerializeField] UnityEvent m_OrderStarted = new UnityEvent();
        [Tooltip("She's done ordering, and her phone was back.")]
        [SerializeField] UnityEvent m_OrderFinished = new UnityEvent();
        [Tooltip("She's done ordering, and her phone wasn't back.")]
        [SerializeField] UnityEvent m_PhoneNoticed = new UnityEvent();
        [Tooltip("Her order's taken (her phone was back) and the waiter's walking away.")]
        [SerializeField] UnityEvent m_WaiterLeft = new UnityEvent();

        static readonly Color k_WaiterColour = new Color(0.55f, 0.8f, 1f, 1f);
        static readonly Color k_HerColour = new Color(1f, 0.45f, 0.65f, 1f);

        DateWaiter m_Waiter;
        SpeechBubble m_WaiterBubble, m_HerBubble;
        Coroutine m_Routine;
        bool m_SkipWait;
        bool m_EndOrder;
        float m_Look, m_LookTarget;

        public Stage stage { get; private set; }
        public UnityEvent orderFinished => m_OrderFinished;
        public UnityEvent waiterLeft => m_WaiterLeft;

        /// <summary>True if <see cref="SkipAhead"/> has something to skip right now.</summary>
        public bool canSkip => (stage == Stage.WaiterComing || stage == Stage.Ordering) && !Failed;

        /// <summary>What <see cref="SkipAhead"/> would skip to.</summary>
        public string skipLabel => stage == Stage.Ordering ? "to her finishing her order" : "to the waiter arriving";

        bool Failed => m_Failure != null && m_Failure.hasFailed;

        /// <summary>For testing: the waiter's at the table at once / she's done ordering now.</summary>
        public void SkipAhead()
        {
            if (stage == Stage.WaiterComing)
            {
                m_SkipWait = true;
                if (m_Waiter != null)
                    m_Waiter.fastForward = true;
            }
            else if (stage == Stage.Ordering)
                m_EndOrder = true;
        }

        void OnEnable()
        {
            if (m_Trip != null)
                m_Trip.returned.AddListener(OnReturned);
            if (m_Failure != null)
                m_Failure.failed.AddListener(OnFailed);
        }

        void OnDisable()
        {
            if (m_Trip != null)
                m_Trip.returned.RemoveListener(OnReturned);
            if (m_Failure != null)
                m_Failure.failed.RemoveListener(OnFailed);
        }

        void OnReturned()
        {
            if (stage != Stage.NotYet || Failed)
                return;
            if (m_Board != null)
                m_Board.Hide();
            m_Routine = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            stage = Stage.WaiterComing;
            for (float t = 0f; t < m_WaiterDelay && !m_SkipWait; t += Time.deltaTime)
                yield return null;

            var route = Route();
            if (route.Count == 0)
            {
                Debug.LogWarning($"{name}: no waiter path set.", this);
                stage = Stage.Done;
                yield break;
            }
            var startFacing = route.Count > 1 ? Flat(route[1] - route[0]) : transform.forward;
            m_Waiter = DateWaiter.Spawn(m_WaiterPrefab, m_WaiterAvatar, m_StandingClip, m_WaiterScale, route[0],
                Quaternion.LookRotation(startFacing, Vector3.up), m_WorldScale, m_WaiterWalkSpeed);
            if (m_Waiter != null)
            {
                m_Waiter.fastForward = m_SkipWait;
                m_WaiterBubble = SpeechBubble.Create("Waiter", m_Waiter.head, 0.3f, m_Font, m_WorldScale, k_WaiterColour).Voice(BabbleVoice.Man);
                yield return m_Waiter.WalkPath(route.GetRange(1, route.Count - 1));
                if (m_Date != null)
                    yield return m_Waiter.TurnTowards(DateHead.position);
                m_Waiter.fastForward = false;
            }

            // she turns to him; while she's busy ordering, her phone's there for the taking
            stage = Stage.Ordering;
            m_LookTarget = 1f;
            if (m_Waiter != null)
                m_Waiter.SetTakingOrder(true);
            if (m_Date != null)
                m_HerBubble = SpeechBubble.Create(DateName(), DateHead, 0.3f, m_Font, m_WorldScale, k_HerColour).Voice(BabbleVoice.Woman);
            if (m_Phone != null)
                m_Phone.SetAvailable(true);
            PlayBanner();
            m_OrderStarted.Invoke();

            float time = Mathf.Max(1f, m_OrderTime);
            int next = 0;
            for (float t = 0f; t < time && !m_EndOrder; t += Time.deltaTime)
            {
                // the lines spread out over the order
                if (m_Lines.Count > 0 && next < m_Lines.Count && t >= time * next / m_Lines.Count)
                {
                    Say(m_Lines[next], Mathf.Min(5f, time / m_Lines.Count));
                    next++;
                }
                yield return null;
            }

            // done ordering: is her phone back?
            bool phoneBack = m_Phone == null || m_Phone.isInPlace;
            stage = Stage.Done;
            if (!phoneBack)
            {
                m_PhoneNoticed.Invoke();
                // she says so (see DateFailure.Caught), then her anger's full and the date's over
                // (an alert sounds and her anger bar climbs to full: see DateFailure.Caught)
                var failure = m_Failure != null ? m_Failure : FindAnyObjectByType<DateFailure>();
                if (failure != null)
                    failure.Caught(m_PhoneCaughtLine);
                else if (DateAnger.instance != null)
                    DateAnger.instance.Set(1f);
                // (the date's lost: see OnFailed)
                yield break;
            }
            if (m_Phone != null)
                m_Phone.SetAvailable(false);
            m_LookTarget = 0f;
            m_OrderFinished.Invoke();
            yield return WaiterLeaves(true);
        }

        // He says goodbye (if it went fine), puts his pad away, and walks back the way he came.
        IEnumerator WaiterLeaves(bool sayGoodbye, float pace = 1f)
        {
            if (m_HerBubble != null)
                m_HerBubble.Stop();
            if (m_Waiter == null)
            {
                if (sayGoodbye)
                    m_WaiterLeft.Invoke();
                yield break;
            }
            m_Waiter.SetTakingOrder(false);
            m_Waiter.fastForward = false;
            m_Waiter.pace = pace;
            if (sayGoodbye && !string.IsNullOrWhiteSpace(m_WaiterLeaving))
            {
                m_WaiterBubble.Say(m_WaiterLeaving, 2.5f);
                yield return new WaitForSeconds(1.2f);
            }
            if (sayGoodbye)
                m_WaiterLeft.Invoke();
            var route = Route();
            route.Reverse();
            yield return m_Waiter.WalkPath(route);
            if (m_WaiterBubble != null)
                Destroy(m_WaiterBubble.gameObject);
            m_Waiter.Remove();
            m_Waiter = null;
        }

        // The date's been lost (her phone, or anything else): he gets out of her way, at once.
        void OnFailed()
        {
            m_LookTarget = 0f;
            m_Look = 0f;
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            m_Routine = null;
            stage = Stage.Done;
            if (m_Phone != null)
                m_Phone.SetAvailable(false);
            if (m_Waiter != null)
                StartCoroutine(WaiterLeaves(false, 1.6f));
        }

        void Say(Line line, float seconds)
        {
            var bubble = line.speaker == Speaker.Waiter ? m_WaiterBubble : m_HerBubble;
            var other = line.speaker == Speaker.Waiter ? m_HerBubble : m_WaiterBubble;
            if (other != null)
                other.Stop();
            if (bubble != null && !string.IsNullOrWhiteSpace(line.text))
                bubble.Say(line.text, seconds);
        }

        void PlayBanner()
        {
            if (m_Banner == null || string.IsNullOrWhiteSpace(m_BannerTitle))
                return;
            StartCoroutine(Banner());
        }

        IEnumerator Banner()
        {
            while (m_Banner.isPlaying)
                yield return null;
            if (!m_Banner.gameObject.activeInHierarchy)
                m_Banner.gameObject.SetActive(true);
            m_Banner.SetText(m_BannerKicker, m_BannerTitle);
            yield return m_Banner.Play();
        }

        List<Vector3> Route()
        {
            var route = new List<Vector3>();
            foreach (var point in m_WaiterPath)
                if (point != null)
                    route.Add(point.position);
            return route;
        }

        Transform DateHead
        {
            get
            {
                var head = m_Date != null ? m_Date.GetBoneTransform(HumanBodyBones.Head) : null;
                return head != null ? head : m_Date != null ? m_Date.transform : transform;
            }
        }

        string DateName() => string.IsNullOrWhiteSpace(m_DateName) ? "Her" : m_DateName;

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward;
        }

        // She turns her head (and a little of her body) to look at him. Runs after her Animator.
        void LateUpdate()
        {
            m_Look = Mathf.MoveTowards(m_Look, m_LookTarget, Time.deltaTime / 0.6f);
            if (m_Look <= 0.001f || m_Date == null || m_Waiter == null || !m_Date.enabled)
                return;
            var neck = m_Date.GetBoneTransform(HumanBodyBones.Neck);
            var head = m_Date.GetBoneTransform(HumanBodyBones.Head);
            var chest = m_Date.GetBoneTransform(HumanBodyBones.UpperChest) ?? m_Date.GetBoneTransform(HumanBodyBones.Chest);
            if (head == null)
                return;
            var to = m_Waiter.head.position - head.position;
            var facing = Flat(m_Date.transform.forward);
            float yaw = Mathf.Clamp(Vector3.SignedAngle(facing, Flat(to), Vector3.up), -80f, 80f);
            float pitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -30f, 30f);
            float w = Mathf.SmoothStep(0f, 1f, m_Look);
            var right = Vector3.Cross(Vector3.up, facing);
            void Turn(Transform bone, float share)
            {
                if (bone == null)
                    return;
                var turn = Quaternion.AngleAxis(yaw * share * w, Vector3.up) * Quaternion.AngleAxis(pitch * share * w, right);
                bone.rotation = turn * bone.rotation;
            }
            // a share of the turn at each joint, adding up to the whole
            Turn(chest, 0.2f);
            Turn(neck, 0.35f);
            Turn(head, neck != null ? 0.45f : 0.8f);
        }

        void OnDestroy()
        {
            if (m_WaiterBubble != null)
                Destroy(m_WaiterBubble.gameObject);
            if (m_HerBubble != null)
                Destroy(m_HerBubble.gameObject);
        }
    }
}
