using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Events;
using UnityEngine.Playables;
using TechCeoDatingSim.Shared;
using static TechCeoDatingSim.DateScene.HumanMuscles;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// The date excusing herself to the bathroom: she gets up, steps out from her chair, walks
    /// along a path (out toward the bar, then left up the aisle to the door), goes through the
    /// door, stays away for <see cref="m_AwayTime"/> seconds, then comes back the same way and
    /// sits down again. Getting up, she leaves her purse on her chair, where it can be picked up
    /// and held like any other prop.
    /// <para>Her Animator only knows how to sit, so while she's up this poses her itself through
    /// Unity's humanoid muscles: a blend between her seated pose and a standing one to get up and
    /// sit down, and a walk cycle (hips, knees, ankles, arms, a bob and sway of the body) with a
    /// stride matched to her legs, so her feet don't slide.</para>
    /// </summary>
    public class DateBathroomTrip : MonoBehaviour
    {
        public enum Side { Left, Right }

        [SerializeField] Animator m_Date;
        [Tooltip("A standing pose (humanoid). Only its overall stance is used; arms, legs and head are posed here.")]
        [SerializeField] AnimationClip m_StandingClip;
        [Tooltip("Where she walks after stepping out from her chair, in order; the last point is the door she goes " +
                 "through. She comes back the same way. Move these to change her route.")]
        [SerializeField] Transform[] m_Path = new Transform[0];
        [Tooltip("How long she's gone (from going through the door to coming back out), in seconds.")]
        [SerializeField] float m_AwayTime = 60f;
        [Tooltip("Where she walks when she leaves for good at the end of the date, in order; she goes out of sight at " +
                 "the last point. Leave empty to use the route above (out through the double doors).")]
        [SerializeField] Transform[] m_ExitPath = new Transform[0];

        [Header("Getting up and walking (real-world metres)")]
        [Tooltip("How long getting up (and sitting back down) takes, in seconds.")]
        [SerializeField] float m_StandUpTime = 2f;
        [Tooltip("Which side of her chair she gets out on (her left or right as she sits). Pick the side that's clear.")]
        [SerializeField] Side m_StandUpSide = Side.Left;
        [Tooltip("How far to that side she slides out of her chair as she gets up.")]
        [SerializeField] float m_StepOut = 0.55f;
        [SerializeField] float m_WalkSpeed = 1.3f;
        [Tooltip("Turning speed while walking, in degrees per second.")]
        [SerializeField] float m_TurnSpeed = 150f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        [Header("Her purse")]
        [SerializeField] bool m_LeavePurse = true;
        [Tooltip("Where her purse hangs, all date long: its bottom middle, facing out. It's on the back corner of her " +
                 "chair, up where you can see it over the table. Move this to move it. Leave it empty and she " +
                 "leaves it on her seat when she gets up instead.")]
        [SerializeField] Transform m_PurseSpot;
        [Tooltip("How far back its handle leans while it's hanging there (degrees), hooked over her chair.")]
        [Range(0f, 90f)]
        [SerializeField] float m_PurseHandleTilt = 65f;
        [Tooltip("Show a small label over it (HER PURSE, and PUT IT BACK once you've taken it).")]
        [SerializeField] bool m_PurseHints = true;
        [Tooltip("To put her purse back you point the hand holding it at her chair and keep it there " +
                 "this long (seconds) before letting go. Longer = harder to put back by accident.")]
        [Range(0f, 3f)]
        [SerializeField] float m_PutBackHoldTime = 0.4f;
        [SerializeField] Color m_PurseColor = new Color(0.62f, 0.1f, 0.15f, 1f);
        [Tooltip("What comes out of her purse when you search it, in this order.")]
        [SerializeField] List<PurseSearch.Item> m_PurseContents = new List<PurseSearch.Item>();
        [Tooltip("Font for the writing on the things in her purse (needs the pound sign and accented letters).")]
        [SerializeField] TMPro.TMP_FontAsset m_PurseFont;
        [Tooltip("How much bigger than real life the things from her purse are, so their print is easy to read in the headset.")]
        [Range(1f, 2f)]
        [SerializeField] float m_PurseItemSize = 1.35f;
        [Tooltip("If her purse isn't back on her chair a few seconds (Notice Delay) after she's this far along her walk " +
                 "back (0.5 = halfway, about where you first see her from your seat), she realises and is instantly furious.")]
        [SerializeField] bool m_FuriousIfPurseMissing = true;
        [Range(0f, 1f)]
        [SerializeField] float m_NoticeAt = 0.5f;
        [Tooltip("Once she's that far back, how long before she realises her purse isn't there (seconds): your grace " +
                 "period to get it back after she comes into view.")]
        [Range(0f, 10f)]
        [SerializeField] float m_NoticeDelay = 3f;
        [Tooltip("She noticed her purse wasn't where she left it.")]
        [SerializeField] UnityEvent m_PurseNoticed = new UnityEvent();
        [Tooltip("What she says when she sees her purse is gone (a speech bubble over her head as she storms over to you).")]
        [TextArea(1, 3)]
        [SerializeField] string m_PurseCaughtLine = "Is that my PURSE?! Were you going through my things?!";
        [Tooltip("Ends the date when she catches you. Defaults to the one in the scene.")]
        [SerializeField] UI.DateFailure m_Failure;

        [Header("Events")]
        [Tooltip("She's up and walking away from the table.")]
        [SerializeField] UnityEvent m_LeftTable = new UnityEvent();
        [Tooltip("She's gone through the door.")]
        [SerializeField] UnityEvent m_Gone = new UnityEvent();
        [Tooltip("She's back in her seat.")]
        [SerializeField] UnityEvent m_Returned = new UnityEvent();
        [Tooltip("The date's over and she's walked out.")]
        [SerializeField] UnityEvent m_LeftForGood = new UnityEvent();

        // the hip joint sits about this far above the chair seat (real metres)
        const float k_HipAboveSeat = 0.1f;


        HumanPoseHandler m_PoseHandler;
        HumanPose m_Pose;
        float[] m_SeatMuscles, m_StandMuscles, m_Muscles;
        Vector3 m_SeatHips, m_StandHips;         // hips in her root's space
        Quaternion m_SeatHipsRot, m_StandHipsRot;
        Transform m_Hips;
        Transform m_LeftFoot, m_RightFoot;
        float m_AnkleHeight = -1f;                // her ankles above the floor, feet down (world units)
        bool m_Posing;
        float m_StandWeight;
        float m_Lean;                             // 0-1: the forward lean of getting up / sitting down
        float m_WalkWeight, m_WalkTarget;
        float m_Cycle;                            // 0-1 through the walk cycle
        float m_StepCycle;                        // m_Cycle when the last footstep check ran
        float m_StrideLength;                     // world units per cycle
        float m_Speed;                            // current walking speed, world units per second
        float m_LegLength;                        // world units
        bool m_WasAnimatorEnabled;
        float m_Pace = 1f;                        // walking speed multiplier (she storms when she's angry)
        float m_SlapTime = -1f;                   // seconds into her slap, or -1

        Coroutine m_TripRoutine;
        bool m_Hidden;                            // through the bathroom door, out of sight
        int m_PathIndex = -1;                     // the last point of her route she reached (-1: at her chair)
        bool m_Returning;                         // on her way back from the bathroom
        int m_HeadingIndex = -1;                  // the point she's walking to on the way back (-1: her chair)
        float m_ReturnLength, m_ReturnWalked;     // world units
        bool m_PurseChecked;
        float m_NoticeTime = -1f;                 // when she'll realise her purse is missing (-1: not yet in sight)

        Vector3 m_SeatPosition;
        Quaternion m_SeatRotation;
        Vector3 m_StandPosition;
        GameObject m_Purse;
        GameObject m_SeatSurface;
        readonly List<Renderer> m_HiddenRenderers = new List<Renderer>();

        /// <summary>Where she is in her trip to the bathroom.</summary>
        public enum Stage { AtTable, Leaving, Away, Returning, SittingDown, Confronting, LeavingForGood, Gone }

        // skipping ahead (for testing): she gets where she's going at once / comes straight back out
        bool m_FastForward;
        bool m_EndWait;

        public Stage stage { get; private set; }

        /// <summary>True if <see cref="SkipAhead"/> has something to skip right now.</summary>
        public bool canSkip => stage == Stage.Leaving || stage == Stage.Away || stage == Stage.Returning;

        /// <summary>
        /// For testing. On her way to the bathroom, or in it: she comes straight back out (and walks
        /// back as usual). On her way back: she's back at her chair at once (noticing her purse on
        /// the way, as usual) and sits down.
        /// </summary>
        public void SkipAhead()
        {
            switch (stage)
            {
                case Stage.Leaving:
                    m_FastForward = true;
                    m_EndWait = true;
                    break;
                case Stage.Away:
                    m_EndWait = true;
                    break;
                case Stage.Returning:
                    m_FastForward = true;
                    break;
            }
        }

        /// <summary>True from the moment she starts getting up until she's seated again.</summary>
        public bool away { get; private set; }
        /// <summary>True once she's walked away from the table (until she's back).</summary>
        public bool hasLeftTable { get; private set; }
        /// <summary>True once the date's over and she's getting up to go home (or has gone).</summary>
        public bool leavingForGood => stage == Stage.LeavingForGood || stage == Stage.Gone;
        /// <summary>The purse she left on her chair (null until she gets up).</summary>
        public GameObject purse => m_Purse;
        /// <summary>Her head (where speech bubbles go), or her root if there's no head bone.</summary>
        public Transform head
        {
            get
            {
                var bone = m_Date != null && m_Date.isHuman ? m_Date.GetBoneTransform(HumanBodyBones.Head) : null;
                return bone != null ? bone : m_Date != null ? m_Date.transform : transform;
            }
        }
        public UnityEvent leftTable => m_LeftTable;
        public UnityEvent gone => m_Gone;
        public UnityEvent returned => m_Returned;
        public UnityEvent leftForGood => m_LeftForGood;

        public float awayTime
        {
            get => m_AwayTime;
            set => m_AwayTime = Mathf.Max(0f, value);
        }

        /// <summary>Sends her off to the bathroom (and back again later). Does nothing if she's already away.</summary>
        public void Go()
        {
            if (away || m_Date == null || m_Date.avatar == null || !m_Date.isHuman)
                return;
            m_TripRoutine = StartCoroutine(Trip());
        }

        void OnDestroy() => m_PoseHandler?.Dispose();

        // her purse hangs on her chair from the start (it can't be taken until she's gone)
        void Start()
        {
            if (m_LeavePurse && m_PurseSpot != null && m_Purse == null)
                m_Purse = BuildPurse(m_PurseSpot.position, Flat(m_PurseSpot.forward), true);
        }

        bool PurseInPlace() => m_Purse == null || (m_Purse.TryGetComponent(out PurseSearch search) && search.isInPlace);

        void SetPurseAvailable(bool available)
        {
            if (m_Purse != null && m_Purse.TryGetComponent(out PurseSearch search))
                search.SetAvailable(available);
        }

        // Takes over her pose from her Animator (while she's seated) and works out where she'll
        // stand: she slides out to the side of her chair as she rises, so she ends up clear of it
        // (and a little back from it, so her hips clear the chair as she walks off).
        // Returns where her hips are, seated.
        Vector3 BeginStanding()
        {
            var t = m_Date.transform;
            m_SeatPosition = t.position;
            m_SeatRotation = t.rotation;
            CapturePoses();
            var right = Flat(m_SeatRotation * Vector3.right);
            float side = m_StandUpSide == Side.Right ? 1f : -1f;
            var back = -Flat(m_SeatRotation * Vector3.forward);
            m_StandPosition = m_SeatPosition + (right * (side * m_StepOut) + back * 0.15f) * m_WorldScale;
            return t.TransformPoint(m_SeatHips);
        }

        IEnumerator Trip()
        {
            away = true;
            stage = Stage.Leaving;
            m_FastForward = m_EndWait = false;
            var t = m_Date.transform;
            var seatedHipsWorld = BeginStanding();

            if (m_LeavePurse && m_Purse == null)
                m_Purse = LeavePurse(seatedHipsWorld);

            yield return Rise(m_SeatPosition, m_StandPosition, true);
            hasLeftTable = true;
            SetPurseAvailable(true);
            m_LeftTable.Invoke();

            int final = -1;
            for (int i = 0; i < m_Path.Length; i++)
                if (m_Path[i] != null)
                    final = i;
            int last = -1;
            for (int i = 0; i < m_Path.Length; i++)
            {
                if (m_Path[i] == null)
                    continue;
                yield return WalkTo(m_Path[i].position, stop: i == final);
                last = i;
                m_PathIndex = i;
            }

            // through the door: gone for a while
            yield return Settle();
            SetVisible(false);
            m_Hidden = true;
            stage = Stage.Away;
            m_Gone.Invoke();
            for (float e = 0f; e < m_AwayTime && !m_EndWait; e += Time.deltaTime)
                yield return null;
            m_FastForward = m_EndWait = false;

            // back out of the door, facing back the way she came
            if (last > 0 && m_Path[last - 1] != null)
                t.rotation = Quaternion.LookRotation(Flat(m_Path[last - 1].position - t.position), Vector3.up);
            else
                t.rotation = Quaternion.LookRotation(Flat(m_StandPosition - t.position), Vector3.up);
            SetVisible(true);
            m_Hidden = false;
            // on the way back, partway there, she'll look for her purse
            m_ReturnLength = ReturnLength(last);
            m_ReturnWalked = 0f;
            m_PurseChecked = false;
            m_NoticeTime = -1f;
            m_Returning = true;
            stage = Stage.Returning;
            for (int i = last - 1; i >= 0; i--)
            {
                if (m_Path[i] == null)
                    continue;
                m_HeadingIndex = i;
                yield return WalkTo(m_Path[i].position);
                m_PathIndex = i;
            }
            m_HeadingIndex = -1;
            yield return WalkTo(m_StandPosition, stop: true);
            // (back before she's realised? she does now, once her few seconds are up)
            while (!m_PurseChecked && m_NoticeTime >= 0f && Time.time < m_NoticeTime)
                yield return null;
            if (!m_PurseChecked)
                CheckPurse();
            m_Returning = false;
            GameSound.Signal("suspicion_timer", 0f);
            m_PathIndex = -1;
            stage = Stage.SittingDown;
            yield return TurnTo(m_SeatRotation);
            yield return Settle();
            yield return Rise(m_StandPosition, m_SeatPosition, false);

            t.SetPositionAndRotation(m_SeatPosition, m_SeatRotation);
            StopPosing();
            m_FastForward = false;
            hasLeftTable = false;
            away = false;
            stage = Stage.AtTable;
            m_TripRoutine = null;
            // she's back: hands off her purse
            SetPurseAvailable(false);
            m_Returned.Invoke();
        }

        /// <summary>
        /// The date's over: she gets up, takes her purse (carrying it by the handle), and walks out
        /// along her exit route until she's out of sight. Yield on it to wait until she's gone.
        /// </summary>
        public IEnumerator LeaveForGood()
        {
            if (away || m_Date == null || m_Date.avatar == null || !m_Date.isHuman)
                yield break;
            away = true;
            stage = Stage.LeavingForGood;
            m_FastForward = false;
            BeginStanding();
            CarryPurse(true);
            yield return Rise(m_SeatPosition, m_StandPosition, true);
            hasLeftTable = true;

            var route = new List<Vector3>();
            foreach (var point in m_ExitPath != null && m_ExitPath.Length > 0 ? m_ExitPath : m_Path)
                if (point != null)
                    route.Add(point.position);
            for (int i = 0; i < route.Count; i++)
                yield return WalkTo(route[i], stop: i == route.Count - 1);
            yield return Settle();
            SetVisible(false);
            m_Hidden = true;
            if (m_Purse != null)
                m_Purse.SetActive(false);
            CarryPurse(false);
            m_FastForward = false;
            stage = Stage.Gone;
            m_LeftForGood.Invoke();
        }

        /// <summary>For testing: if she's on her way out, she's out of the door at once.</summary>
        public void HurryOut()
        {
            if (stage == Stage.LeavingForGood)
                m_FastForward = true;
        }

        bool m_CarryingPurse;

        // she takes her purse off her chair and carries it by its handle (see LateUpdate)
        void CarryPurse(bool carry)
        {
            m_CarryingPurse = carry && m_Purse != null;
            if (m_Purse == null)
                return;
            if (m_Purse.TryGetComponent(out PurseSearch search))
            {
                search.SetAvailable(false);
                search.carried = carry;
            }
            foreach (var c in m_Purse.GetComponentsInChildren<Collider>())
                c.enabled = !carry;
            if (carry && m_Purse.TryGetComponent(out Rigidbody rb))
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
            }
        }

        // hanging from her right hand by its handle, its side to the way she's going
        void HoldPurse()
        {
            var hand = m_Date.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null || m_Purse == null)
                return;
            var forward = Flat(m_Date.transform.forward);
            var right = Vector3.Cross(Vector3.up, forward);
            float drop = (PropMeshes.purseHandlePivot.y + PropMeshes.purseHandleTop.y + 0.02f) * m_Purse.transform.lossyScale.y;
            m_Purse.transform.SetPositionAndRotation(hand.position - Vector3.up * drop, Quaternion.LookRotation(right, Vector3.up));
        }

        // how far she has to walk back: from where she is, back along her route, to her chair
        float ReturnLength(int last)
        {
            float length = 0f;
            var at = m_Date.transform.position;
            for (int i = last - 1; i >= 0; i--)
            {
                if (m_Path[i] == null)
                    continue;
                length += Vector3.Distance(Flat3(at), Flat3(m_Path[i].position));
                at = m_Path[i].position;
            }
            return length + Vector3.Distance(Flat3(at), Flat3(m_StandPosition));
        }

        static Vector3 Flat3(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Partway back she's in sight of her chair: a few seconds later she realises if her purse
        // isn't there (see LateUpdate). Skipping ahead, she realises at once.
        void WatchForPurse()
        {
            if (m_PurseChecked || m_NoticeTime >= 0f || m_ReturnWalked < m_ReturnLength * m_NoticeAt)
                return;
            m_NoticeTime = Time.time + (m_FastForward ? 0f : m_NoticeDelay);
        }

        // Is her purse back where she left it? If not, she's had enough.
        void CheckPurse()
        {
            m_PurseChecked = true;
            if (!m_FuriousIfPurseMissing || m_Purse == null)
                return;
            if (m_Purse.TryGetComponent(out PurseSearch search) && search.isInPlace)
                return;
            m_PurseNoticed.Invoke();
            // she says so (see DateFailure.Caught), then her anger's full and the date's over
            // (an alert sounds and her anger bar climbs to full: see DateFailure.Caught)
            var failure = m_Failure != null ? m_Failure : FindAnyObjectByType<UI.DateFailure>();
            if (failure != null)
                failure.Caught(m_PurseCaughtLine);
            else if (DateAnger.instance != null)
                DateAnger.instance.Set(1f);
        }

        /// <summary>
        /// She's had enough: from wherever she is (at the table, on her way to the bathroom, or in
        /// it) she storms over to you, stops beside you and slaps you. <paramref name="onSlap"/> is
        /// called the moment her hand lands. Yield on it to wait for the slap.
        /// </summary>
        public IEnumerator ConfrontAndSlap(Transform[] approach, Action onSlap)
        {
            if (m_Date == null || m_Date.avatar == null || !m_Date.isHuman)
            {
                onSlap?.Invoke();
                yield break;
            }
            if (m_TripRoutine != null)
            {
                StopCoroutine(m_TripRoutine);
                m_TripRoutine = null;
            }
            away = true;
            stage = Stage.Confronting;
            m_FastForward = m_EndWait = false;
            m_Pace = 1.45f;
            var t = m_Date.transform;
            // on her way back she carries straight on toward you; on her way out she turns back
            bool wasReturning = m_Returning;
            m_Returning = false;
            int resumeFrom = wasReturning ? m_HeadingIndex : m_PathIndex;

            if (!m_Posing)
            {
                BeginStanding();
                yield return Rise(m_SeatPosition, m_StandPosition, true);
            }
            else if (m_StandWeight < 0.99f)
            {
                // caught getting up or sitting down: finish standing up
                var from = t.position;
                float weight = m_StandWeight;
                for (float e = 0f; e < 0.6f; e += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, e / 0.6f);
                    m_StandWeight = Mathf.Lerp(weight, 1f, k);
                    m_Lean = 0f;
                    t.position = Vector3.Lerp(from, m_StandPosition, k);
                    yield return null;
                }
                m_StandWeight = 1f;
            }

            if (m_Hidden)
            {
                SetVisible(true);
                m_Hidden = false;
            }
            // back the way she came, then round the table to you
            for (int i = resumeFrom; i >= 0; i--)
                if (i < m_Path.Length && m_Path[i] != null)
                    yield return WalkTo(m_Path[i].position);
            if (resumeFrom >= 0 || wasReturning)
                yield return WalkTo(m_StandPosition);
            m_PathIndex = -1;
            if (approach != null)
                foreach (var point in approach)
                    if (point != null)
                        yield return WalkTo(point.position);

            // right up beside you, facing you
            var cam = Camera.main;
            if (cam != null)
            {
                var head = cam.transform.position;
                var forward = SeatedPlay.instance != null ? SeatedPlay.instance.seatForward : Flat(cam.transform.forward);
                var right = Vector3.Cross(Vector3.up, forward);
                var spot = head + (right * 0.62f - forward * 0.1f) * m_WorldScale;
                spot.y = m_SeatPosition.y;
                yield return WalkTo(spot, stop: true);
                yield return TurnTo(Quaternion.LookRotation(Flat(head - t.position), Vector3.up));
            }
            yield return Settle();
            yield return Slap(onSlap);
        }

        // Winds her right arm back, then swings it across at your face. Returns once the
        // follow-through is done; her arm then relaxes by itself (see LateUpdate).
        IEnumerator Slap(Action onSlap)
        {
            m_SlapTime = 0f;
            bool landed = false;
            while (m_SlapTime >= 0f && m_SlapTime < k_SlapHold)
            {
                if (!landed && m_SlapTime >= k_SlapWindUp + k_SlapStrike)
                {
                    landed = true;
                    onSlap?.Invoke();
                }
                yield return null;
            }
            if (!landed)
                onSlap?.Invoke();
        }

        /// <summary>
        /// After the slap she storms off: she turns her back on you, goes back round the table and
        /// heads out along her route to the door. Starts it and returns straight away.
        /// </summary>
        public void StormOff(Transform[] approach)
        {
            if (m_Posing)
                StartCoroutine(StormOffRoutine(approach));
        }

        IEnumerator StormOffRoutine(Transform[] approach)
        {
            m_Pace = 1.5f;
            if (approach != null)
                for (int i = approach.Length - 1; i >= 0; i--)
                    if (approach[i] != null)
                        yield return WalkTo(approach[i].position);
            yield return WalkTo(m_StandPosition);
            for (int i = 0; i < m_Path.Length; i++)
                if (m_Path[i] != null)
                    yield return WalkTo(m_Path[i].position);
            yield return Settle();
            SetVisible(false);
            m_Hidden = true;
        }

        // wind up, whip through, follow through, a moment's pause; then her arm relaxes
        const float k_SlapWindUp = 0.5f, k_SlapStrike = 0.12f, k_SlapFollow = 0.22f, k_SlapHold = 1.25f, k_SlapRelax = 0.5f;

        // Her slapping arm and upper body, laid over whatever else she's doing.
        void Slapping(float e)
        {
            float weight = 1f - Mathf.SmoothStep(0f, 1f, (e - k_SlapHold) / k_SlapRelax);
            float wind = Mathf.SmoothStep(0f, 1f, e / k_SlapWindUp);
            float strike = Mathf.Clamp01((e - k_SlapWindUp) / k_SlapStrike);
            strike *= strike; // whips through, fastest as it lands
            float follow = Mathf.SmoothStep(0f, 1f, (e - k_SlapWindUp - k_SlapStrike) / k_SlapFollow);

            float armUp = Mathf.Lerp(Mathf.Lerp(-0.78f, -0.02f, wind), -0.3f, strike);
            float armForward = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(-0.08f, 0.55f, wind), -0.7f, strike), -0.82f, follow);
            float forearm = Mathf.Lerp(Mathf.Lerp(0.7f, 0.22f, wind), 0.9f, strike);
            float twist = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0f, 0.3f, wind), -0.3f, strike), -0.38f, follow);

            Blend(m_Muscles, "Right Shoulder Down-Up", 0.35f * wind * (1f - 0.5f * strike), weight);
            Blend(m_Muscles, "Right Arm Down-Up", armUp, weight);
            Blend(m_Muscles, "Right Arm Front-Back", armForward, weight);
            Blend(m_Muscles, "Right Arm Twist In-Out", 0.1f, weight);
            Blend(m_Muscles, "Right Forearm Stretch", forearm, weight);
            Blend(m_Muscles, "Right Hand Down-Up", 0.1f, weight);
            Blend(m_Muscles, "Chest Twist Left-Right", twist, weight);
            Blend(m_Muscles, "Spine Twist Left-Right", twist * 0.6f, weight);
            // looking down at you, seated
            Blend(m_Muscles, "Head Nod Down-Up", -0.25f, weight);
            Blend(m_Muscles, "Left Arm Down-Up", -0.62f, weight);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward;
        }

        // ------------------------------------------------------------------ moving

        // Getting up (or sitting down): the pose blends while she leans forward, and her feet
        // move from a to b. Rising, the lean comes first; sitting, she lowers then settles back.
        IEnumerator Rise(Vector3 a, Vector3 b, bool up)
        {
            // her chair scrapes back as she gets up (or in as she sits down)
            GameSound.Event("chair_scrape", "emily");
            var t = m_Date.transform;
            float duration = Mathf.Max(0.1f, m_StandUpTime);
            for (float e = 0f; e < duration; e += Time.deltaTime * (m_FastForward ? 5f : 1f))
            {
                float u = e / duration;
                float pose = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(up ? 0.15f : 0f, up ? 1f : 0.85f, u));
                m_StandWeight = up ? pose : 1f - pose;
                m_Lean = Mathf.Sin(Mathf.Clamp01(up ? u * 1.15f : u * 1.1f) * Mathf.PI);
                t.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, u));
                yield return null;
            }
            m_StandWeight = up ? 1f : 0f;
            m_Lean = 0f;
            t.position = b;
        }

        // Walks to a point. Along the route she keeps her pace through the corners; where she
        // stops (stop = true) she slows to a halt.
        IEnumerator WalkTo(Vector3 target, bool stop = false)
        {
            var t = m_Date.transform;
            target.y = m_SeatPosition.y;
            float arrive = 0.04f * m_WorldScale;
            float speed = m_WalkSpeed * m_Pace * m_WorldScale;
            while (true)
            {
                var to = target - t.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance <= arrive)
                    break;
                var direction = to / distance;
                if (m_FastForward)
                {
                    // skipping ahead: she's there
                    t.SetPositionAndRotation(new Vector3(target.x, t.position.y, target.z), Quaternion.LookRotation(direction, Vector3.up));
                    if (m_Returning)
                    {
                        m_ReturnWalked += distance;
                        WatchForPurse();
                    }
                    m_Speed = 0f;
                    m_WalkTarget = 0f;
                    yield return null;
                    break;
                }
                var facing = Quaternion.LookRotation(direction, Vector3.up);
                float before = t.eulerAngles.y;
                t.rotation = Quaternion.RotateTowards(t.rotation, facing, m_TurnSpeed * Time.deltaTime);
                float turned = Mathf.Abs(Mathf.DeltaAngle(before, t.eulerAngles.y));

                // ease in and out of walking, slow right down for sharp turns, and halt where she stops
                float off = Quaternion.Angle(t.rotation, facing);
                float wanted = speed * Mathf.Clamp01((100f - off) / 70f);
                if (stop)
                    wanted *= Mathf.Clamp01(distance / (0.4f * m_WorldScale) + 0.2f);
                m_Speed = Mathf.MoveTowards(m_Speed, wanted, speed * 2.2f * Time.deltaTime);
                float step = Mathf.Min(distance, m_Speed * Time.deltaTime);
                t.position += direction * step;
                if (m_Returning)
                {
                    m_ReturnWalked += step;
                    WatchForPurse();
                    // the closer she gets with her purse missing, the more the room falls away
                    GameSound.Signal("suspicion_timer", PurseInPlace() ? 0f : Mathf.Clamp01(m_ReturnWalked / Mathf.Max(0.01f, m_ReturnLength)));
                }

                // the feet keep pace with the ground covered (a turn on the spot takes small steps)
                m_Cycle = Mathf.Repeat(m_Cycle + step / m_StrideLength + turned / 360f, 1f);
                m_WalkTarget = Mathf.Clamp01(m_Speed / speed * 1.6f + (turned > 0.01f ? 0.45f : 0f));
                yield return null;
            }
            if (stop)
            {
                m_Speed = 0f;
                m_WalkTarget = 0f;
            }
        }

        IEnumerator TurnTo(Quaternion rotation)
        {
            var t = m_Date.transform;
            var target = Quaternion.LookRotation(Flat(rotation * Vector3.forward), Vector3.up);
            if (m_FastForward)
                t.rotation = target;
            while (Quaternion.Angle(t.rotation, target) > 0.5f)
            {
                float before = t.eulerAngles.y;
                t.rotation = Quaternion.RotateTowards(t.rotation, target, m_TurnSpeed * Time.deltaTime);
                m_Cycle = Mathf.Repeat(m_Cycle + Mathf.Abs(Mathf.DeltaAngle(before, t.eulerAngles.y)) / 360f, 1f);
                m_WalkTarget = 0.45f;
                yield return null;
            }
            t.rotation = target;
            m_WalkTarget = 0f;
        }

        // let the last step finish before standing still
        IEnumerator Settle()
        {
            m_WalkTarget = 0f;
            while (m_WalkWeight > 0.01f)
                yield return null;
        }

        // ------------------------------------------------------------------ posing

        void CapturePoses()
        {
            var t = m_Date.transform;
            m_Hips = m_Date.GetBoneTransform(HumanBodyBones.Hips);
            m_PoseHandler ??= new HumanPoseHandler(m_Date.avatar, t);

            // seated: exactly as her Animator has her now
            m_PoseHandler.GetHumanPose(ref m_Pose);
            m_SeatMuscles = (float[])m_Pose.muscles.Clone();
            m_SeatHips = t.InverseTransformPoint(m_Hips.position);
            m_SeatHipsRot = Quaternion.Inverse(t.rotation) * m_Hips.rotation;
            // how high her ankles are above the floor with her feet down (seated), so standing and
            // walking can keep them there (see KeepFeetOnFloor)
            m_LeftFoot = m_Date.GetBoneTransform(HumanBodyBones.LeftFoot);
            m_RightFoot = m_Date.GetBoneTransform(HumanBodyBones.RightFoot);
            if (m_LeftFoot != null && m_RightFoot != null)
            {
                float ankle = Mathf.Min(m_LeftFoot.position.y, m_RightFoot.position.y) - t.position.y;
                float min = 0.04f * m_WorldScale, max = 0.14f * m_WorldScale;
                m_AnkleHeight = ankle >= min && ankle <= max ? ankle : 0.08f * m_WorldScale;
            }

            // standing: the stance (hip height, posture) of the standing clip
            if (m_StandingClip != null)
            {
                var graph = PlayableGraph.Create("Date standing pose");
                var output = AnimationPlayableOutput.Create(graph, "Pose", m_Date);
                output.SetSourcePlayable(AnimationClipPlayable.Create(graph, m_StandingClip));
                graph.Evaluate(0f);
                m_PoseHandler.GetHumanPose(ref m_Pose);
                m_StandHips = t.InverseTransformPoint(m_Hips.position);
                m_StandHipsRot = Quaternion.Inverse(t.rotation) * m_Hips.rotation;
                graph.Destroy();
            }
            else
            {
                m_StandHips = new Vector3(0f, m_SeatHips.y * 1.35f, 0f);
                m_StandHipsRot = m_SeatHipsRot;
            }
            m_StandMuscles = (float[])m_Pose.muscles.Clone();
            NeutralStanding(m_StandMuscles);
            m_Muscles = new float[m_SeatMuscles.Length];

            // leg length sets how far one stride carries her
            var thigh = m_Date.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var knee = m_Date.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var foot = m_Date.GetBoneTransform(HumanBodyBones.LeftFoot);
            m_LegLength = thigh != null && knee != null && foot != null
                ? Vector3.Distance(thigh.position, knee.position) + Vector3.Distance(knee.position, foot.position)
                : 0.85f * m_WorldScale;
            // the planted foot travels L(sin strike + sin toe-off) under her during the stance part of the cycle
            m_StrideLength = HumanMuscles.StrideLength(m_LegLength);

            // pose her from here on (her Animator would only put her back in the chair)
            m_WasAnimatorEnabled = m_Date.enabled;
            m_Date.enabled = false;
            m_StandWeight = 0f;
            m_WalkWeight = m_WalkTarget = 0f;
            m_Posing = true;
            ApplyPose();
        }

        void StopPosing()
        {
            m_Posing = false;
            m_Date.enabled = m_WasAnimatorEnabled;
        }


        void LateUpdate()
        {
            // her few seconds' grace are up: has her purse been put back?
            if (m_Returning && !m_PurseChecked && m_NoticeTime >= 0f && Time.time >= m_NoticeTime)
                CheckPurse();
            if (!m_Posing)
                return;
            m_WalkWeight = Mathf.MoveTowards(m_WalkWeight, m_WalkTarget, 3f * Time.deltaTime);
            if (m_SlapTime >= 0f)
            {
                m_SlapTime += Time.deltaTime;
                if (m_SlapTime > k_SlapHold + k_SlapRelax)
                    m_SlapTime = -1f;
            }
            ApplyPose();
            if (m_CarryingPurse)
                HoldPurse();
        }

        void ApplyPose()
        {
            var t = m_Date.transform;
            float stand = m_StandWeight;
            for (int i = 0; i < m_Muscles.Length; i++)
                m_Muscles[i] = Mathf.Lerp(m_SeatMuscles[i], m_StandMuscles[i], stand);

            // getting up / sitting down: lean the upper body forward over the feet
            if (m_Lean > 0f)
            {
                Add(m_Muscles, "Spine Front-Back", -0.35f * m_Lean);
                Add(m_Muscles, "Chest Front-Back", -0.2f * m_Lean);
                Add(m_Muscles, "Head Nod Down-Up", 0.15f * m_Lean);
            }

            var hips = Vector3.Lerp(m_SeatHips, m_StandHips, stand);
            var hipsRot = Quaternion.Slerp(m_SeatHipsRot, m_StandHipsRot, stand);
            if (m_Lean > 0f)
                hips += Vector3.forward * (0.06f * m_LegLength * m_Lean / Mathf.Max(0.01f, t.lossyScale.z));

            float w = m_WalkWeight;
            if (w > 0.001f)
                Walk(ref hips, ref hipsRot, w);
            if (m_SlapTime >= 0f)
                Slapping(m_SlapTime);

            m_Pose.muscles = m_Muscles;
            m_Pose.bodyPosition = Vector3.zero;
            m_Pose.bodyRotation = Quaternion.identity;
            m_PoseHandler.SetHumanPose(ref m_Pose);
            // place the body by its hips in her own space, so it goes wherever she's walked to
            m_Hips.SetPositionAndRotation(t.TransformPoint(hips), t.rotation * hipsRot);
            KeepFeetOnFloor(stand);
        }

        // Standing or walking, her lower foot rests on the floor: the body is lifted (or lowered)
        // until it's at the height her ankles were with her feet on the floor while seated. A
        // standing pose made for one body can otherwise leave another's feet in the floor (or in
        // the air), as legs and hips differ from model to model.
        void KeepFeetOnFloor(float stand)
        {
            if (stand <= 0.01f || m_LeftFoot == null || m_RightFoot == null || m_AnkleHeight < 0f)
                return;
            var t = m_Date.transform;
            float lowest = Mathf.Min(m_LeftFoot.position.y, m_RightFoot.position.y) - t.position.y;
            float off = Mathf.Clamp(m_AnkleHeight - lowest, -0.15f * m_WorldScale, 0.15f * m_WorldScale);
            m_Hips.position += Vector3.up * (off * stand);
        }

        // Lays the walk cycle over the standing pose with weight w.
        void Walk(ref Vector3 hips, ref Quaternion hipsRot, float w)
        {
            HumanMuscles.Walk(m_Muscles, m_Cycle, w, m_LegLength, m_Date.transform.lossyScale.y, ref hips, ref hipsRot);
            // a footstep each time a foot comes down: twice a cycle
            float before = m_StepCycle;
            m_StepCycle = m_Cycle;
            bool footDown = m_Cycle < before || (before < 0.5f && m_Cycle >= 0.5f);
            if (footDown && w > 0.3f && !m_Hidden)
                GameSound.EventAt("footstep", m_Date.transform.position, "tile");
        }


        // ------------------------------------------------------------------ out of sight

        void SetVisible(bool visible)
        {
            if (!visible)
            {
                m_HiddenRenderers.Clear();
                foreach (var r in m_Date.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled)
                        continue;
                    r.enabled = false;
                    m_HiddenRenderers.Add(r);
                }
            }
            else
            {
                foreach (var r in m_HiddenRenderers)
                    if (r != null)
                        r.enabled = true;
                m_HiddenRenderers.Clear();
            }
        }

        // ------------------------------------------------------------------ her purse

        GameObject LeavePurse(Vector3 seatedHips)
        {
            float ws = m_WorldScale;
            var forward = Flat(m_SeatRotation * Vector3.forward);
            var facing = Quaternion.LookRotation(forward, Vector3.up);
            float seatTop = seatedHips.y - k_HipAboveSeat * ws;

            // the chair has no collider of its own: give its seat one, so the purse rests on it
            if (m_SeatSurface == null)
            {
                m_SeatSurface = new GameObject("Her Seat");
                m_SeatSurface.transform.SetPositionAndRotation(
                    new Vector3(seatedHips.x, seatTop, seatedHips.z) - forward * (0.04f * ws), facing);
                var seat = m_SeatSurface.AddComponent<BoxCollider>();
                seat.size = new Vector3(0.44f, 0.04f, 0.42f) * ws;
                seat.center = new Vector3(0f, -0.02f * ws, 0f);
            }

            // standing up on the back of the seat, turned a little, clasp toward the table
            var purse = BuildPurse(new Vector3(seatedHips.x, seatTop + 0.003f * ws, seatedHips.z) - forward * (0.11f * ws),
                Quaternion.Euler(0f, 18f, 0f) * forward, false);
            // she's just left it: it can be taken
            SetPurseAvailable(true);
            return purse;
        }

        // Her purse, at its bottom middle, facing along forward: hanging there by its handle
        // (hung), or resting there. It can't be taken until she's left the table.
        GameObject BuildPurse(Vector3 position, Vector3 forward, bool hung)
        {
            float ws = m_WorldScale;
            var purse = new GameObject("Her Purse");
            purse.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            purse.transform.localScale = Vector3.one * ws;
            purse.AddComponent<MeshFilter>().sharedMesh = PropMeshes.Purse();
            var materials = PropMeshes.PurseMaterials(m_PurseColor);
            purse.AddComponent<MeshRenderer>().sharedMaterials = materials;

            // the flap, hinged along the top back edge
            var flap = new GameObject("Flap");
            flap.transform.SetParent(purse.transform, false);
            flap.transform.localPosition = PropMeshes.purseHinge;
            flap.AddComponent<MeshFilter>().sharedMesh = PropMeshes.PurseFlap();
            flap.AddComponent<MeshRenderer>().sharedMaterials = new[] { materials[1], materials[2] };

            // the handle, which swings on its fittings; you can take hold of it too
            var handle = new GameObject("Handle");
            handle.transform.SetParent(purse.transform, false);
            handle.transform.localPosition = PropMeshes.purseHandlePivot;
            handle.AddComponent<MeshFilter>().sharedMesh = PropMeshes.PurseHandle();
            handle.AddComponent<MeshRenderer>().sharedMaterials = new[] { materials[1] };
            var grip = handle.AddComponent<BoxCollider>();
            grip.center = PropMeshes.purseHandleBounds.center;
            grip.size = PropMeshes.purseHandleBounds.size;

            var body = purse.AddComponent<BoxCollider>();
            body.center = PropMeshes.purseBounds.center;
            body.size = PropMeshes.purseBounds.size;
            var rb = purse.AddComponent<Rigidbody>();
            rb.mass = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.isKinematic = hung;
            DateScenePhysics.MakeHoldable(purse, ws);
            var search = purse.AddComponent<PurseSearch>();
            search.Setup(flap.transform, materials[3], m_PurseContents, ws, m_PurseFont, m_PurseItemSize);
            search.SetHandle(handle.transform, hung ? m_PurseHandleTilt : 0f);
            search.SetHints(m_PurseHints);
            search.SetPutBackHold(m_PutBackHoldTime);
            // where it goes back to: put it back here before she returns
            search.SetHome(purse.transform.position, purse.transform.rotation, hung);
            search.SetAvailable(false);
            return purse;
        }
    }
}
