using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Keeps a held object within arm's reach of the player's head, and lets the player nudge it
    /// a little farther out or back in along where the controller points, with its thumbstick.
    /// Runs after the normal grab transformer, so ray/far grabs pull the object in instead of
    /// letting it float across the room. While a grabbed object is flying in to your hand it
    /// passes through other props, so reaching across the table doesn't bulldoze the place
    /// setting. It also tracks how fast the holding hand moves, so <see cref="Breakable"/> can
    /// tell a slam from setting something down.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class GrabDistanceLimit : XRBaseGrabTransformer
    {
        [Tooltip("Furthest a held object can be from your head, in real-world metres.")]
        [SerializeField] float m_MaxDistance = 0.8f;
        [Tooltip("How far the thumbstick can push a held object out or pull it in from your hand, in real-world metres.")]
        [SerializeField] float m_AdjustRange = 0.2f;
        [Tooltip("Closest the thumbstick can pull an object to your head, in real-world metres.")]
        [SerializeField] float m_MinDistance = 0.25f;
        [Tooltip("Push/pull speed at full thumbstick, in real-world metres per second.")]
        [SerializeField] float m_AdjustSpeed = 0.7f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        const float k_StickDeadZone = 0.2f;
        // the object counts as "in your hand" once it's this close to where the hand wants it (real metres)
        const float k_ArriveDistance = 0.08f;
        const float k_MaxPullInTime = 1f;
        // how quickly the remembered peak hand speed fades (real m/s per second)
        const float k_HandSpeedDecay = 6f;
        // faster than any real swing (real m/s): a tracking glitch, not the player
        const float k_MaxHandSpeed = 8f;

        static readonly List<GrabDistanceLimit> s_All = new List<GrabDistanceLimit>();

        Transform m_Head;
        Transform m_Rig;
        float m_Offset; // real metres along the controller's pointing direction, + = farther out
        XRGrabInteractable m_Interactable;
        Collider[] m_Colliders;
        readonly List<(Collider, Collider)> m_PullIgnored = new List<(Collider, Collider)>();
        bool m_PullingIn;
        float m_PullStart;
        Vector3 m_LastHand;
        int m_LastHandCount;
        float m_HandSpeed;

        /// <summary>Recent peak speed of the hand(s) holding this, in real m/s; 0 when not held.</summary>
        public float handSpeed => m_Interactable != null && m_Interactable.isSelected ? m_HandSpeed : 0f;

        Collider[] Colliders => m_Colliders ??= GetComponentsInChildren<Collider>();

        // Registered by hand in Start so the default transformer is guaranteed to run first.
        protected override RegistrationMode registrationMode => RegistrationMode.None;

        public static GrabDistanceLimit Apply(XRGrabInteractable interactable, float maxDistance, float worldScale)
        {
            if (!interactable.TryGetComponent(out GrabDistanceLimit limit))
                limit = interactable.gameObject.AddComponent<GrabDistanceLimit>();
            limit.m_MaxDistance = maxDistance;
            limit.m_WorldScale = worldScale;
            return limit;
        }

        public static void Apply(XRGrabInteractable interactable, DateScenePhysics settings, float fallbackWorldScale)
        {
            var limit = Apply(interactable,
                settings != null ? settings.maxHoldDistance : 0.8f,
                settings != null ? settings.worldScale : fallbackWorldScale);
            if (settings != null)
            {
                limit.m_AdjustRange = settings.holdAdjustRange;
                limit.m_MinDistance = settings.minHoldDistance;
                limit.m_AdjustSpeed = settings.holdAdjustSpeed;
            }
        }

        void OnEnable() => s_All.Add(this);

        void OnDisable()
        {
            s_All.Remove(this);
            EndPullIn();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (m_Interactable != null)
                m_Interactable.selectExited.RemoveListener(OnReleased);
        }

        protected override void Start()
        {
            var interactable = m_Interactable = GetComponent<XRGrabInteractable>();
            interactable.selectExited.AddListener(OnReleased);
            // Adding any transformer stops XRI from adding its default one, so add it explicitly, ahead of this one.
            if (!TryGetComponent(out XRGeneralGrabTransformer general))
                general = gameObject.AddComponent<XRGeneralGrabTransformer>();
            interactable.AddSingleGrabTransformer(general);
            interactable.AddMultipleGrabTransformer(general);
            interactable.AddSingleGrabTransformer(this);
            interactable.AddMultipleGrabTransformer(this);
        }

        public override void OnGrab(XRGrabInteractable grabInteractable)
        {
            base.OnGrab(grabInteractable);
            // each pickup starts at the hand; a second hand joining keeps the current nudge
            if (grabInteractable.interactorsSelecting.Count <= 1)
            {
                m_Offset = 0f;
                m_HandSpeed = 0f;
                m_LastHandCount = 0;
                BeginPullIn();
            }
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (m_Interactable.isSelected)
                return;
            EndPullIn();
            m_HandSpeed = 0f;
            m_LastHandCount = 0;
        }

        void BeginPullIn()
        {
            EndPullIn();
            m_PullingIn = true;
            m_PullStart = Time.time;
            var own = Colliders;
            foreach (var other in s_All)
            {
                if (other == this)
                    continue;
                foreach (var b in other.Colliders)
                {
                    if (b == null)
                        continue;
                    foreach (var a in own)
                    {
                        // leave pairs that were already ignored for other reasons alone
                        if (a == null || Physics.GetIgnoreCollision(a, b))
                            continue;
                        Physics.IgnoreCollision(a, b, true);
                        m_PullIgnored.Add((a, b));
                    }
                }
            }
        }

        void EndPullIn()
        {
            m_PullingIn = false;
            foreach (var (a, b) in m_PullIgnored)
                if (a != null && b != null)
                    Physics.IgnoreCollision(a, b, false);
            m_PullIgnored.Clear();
        }

        void TrackHandSpeed(XRGrabInteractable grabInteractable)
        {
            var selecting = grabInteractable.interactorsSelecting;
            if (selecting.Count == 0)
                return;
            var hand = Vector3.zero;
            for (int i = 0; i < selecting.Count; i++)
                hand += selecting[i].transform.position;
            hand /= selecting.Count;

            // Measure in the rig's own (tracking) space, where a unit is a real metre: re-centring
            // or turning the rig moves the hands through the world, but that isn't a swing.
            float unitsPerMetre = m_WorldScale;
            if (m_Rig == null && m_Head != null)
            {
                var origin = m_Head.GetComponentInParent<XROrigin>();
                if (origin != null)
                    m_Rig = origin.transform;
            }
            if (m_Rig != null)
            {
                hand = m_Rig.InverseTransformPoint(hand);
                unitsPerMetre = 1f;
            }

            // a hand joining or leaving moves the average; don't read that as a swing
            float dt = Time.deltaTime;
            if (selecting.Count == m_LastHandCount && dt > 0.001f)
            {
                float speed = Vector3.Distance(hand, m_LastHand) / dt / unitsPerMetre;
                // tracking pops and frame hitches read as impossible swings; ignore those samples
                if (speed > k_MaxHandSpeed)
                    speed = 0f;
                m_HandSpeed = Mathf.Max(speed, m_HandSpeed - k_HandSpeedDecay * dt);
            }
            m_LastHand = hand;
            m_LastHandCount = selecting.Count;
        }

        public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
        {
            if (m_Head == null)
            {
                var cam = Camera.main;
                if (cam == null)
                    return;
                m_Head = cam.transform;
            }

            var head = m_Head.position;
            var hand = targetPose.position;
            var push = PushDirection(grabInteractable, hand - head);

            bool dynamicPhase = updatePhase == XRInteractionUpdateOrder.UpdatePhase.Dynamic;
            if (dynamicPhase)
            {
                TrackHandSpeed(grabInteractable);
                float stick = StickY(grabInteractable);
                if (stick != 0f)
                {
                    float next = Mathf.Clamp(m_Offset + stick * m_AdjustSpeed * Time.deltaTime, -m_AdjustRange, m_AdjustRange);
                    // stop at the reach limits instead of building up a nudge you can't see
                    float reach = Vector3.Distance(hand + push * (next * m_WorldScale), head) / m_WorldScale;
                    bool blocked = (stick > 0f && reach > m_MaxDistance) || (stick < 0f && reach < m_MinDistance);
                    if (!blocked)
                        m_Offset = next;
                }
            }

            // nudge along where the controller points, then keep it within reach of your head
            var position = hand + push * (m_Offset * m_WorldScale);
            var fromHead = position - head;
            float max = m_MaxDistance * m_WorldScale;
            if (fromHead.sqrMagnitude > max * max)
                position = head + fromHead.normalized * max;
            targetPose.position = position;

            if (dynamicPhase && m_PullingIn)
            {
                float arrive = k_ArriveDistance * m_WorldScale;
                if ((transform.position - position).sqrMagnitude < arrive * arrive || Time.time - m_PullStart > k_MaxPullInTime)
                    EndPullIn();
            }
        }

        // The direction the holding controller(s) point, averaged for two-handed holds.
        static Vector3 PushDirection(XRGrabInteractable grabInteractable, Vector3 fallback)
        {
            var dir = Vector3.zero;
            var selecting = grabInteractable.interactorsSelecting;
            for (int i = 0; i < selecting.Count; i++)
                dir += selecting[i].transform.forward;
            if (dir.sqrMagnitude < 1e-6f)
                dir = fallback;
            return dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.forward;
        }

        // Thumbstick Y of the controller(s) holding the object, summed for two-handed holds.
        static float StickY(XRGrabInteractable grabInteractable)
        {
            float y = 0f;
            var selecting = grabInteractable.interactorsSelecting;
            for (int i = 0; i < selecting.Count; i++)
            {
                var device = selecting[i].handedness switch
                {
                    InteractorHandedness.Left => UnityEngine.InputSystem.XR.XRController.leftHand,
                    InteractorHandedness.Right => UnityEngine.InputSystem.XR.XRController.rightHand,
                    _ => null,
                };
                var stick = Thumbstick(device);
                if (stick == null)
                    continue;
                float v = stick.ReadValue().y;
                if (Mathf.Abs(v) > k_StickDeadZone)
                    y += v;
            }
            return Mathf.Clamp(y, -1f, 1f);
        }

        static Vector2Control Thumbstick(InputDevice device)
        {
            if (device == null)
                return null;
            return device.TryGetChildControl<Vector2Control>("{Primary2DAxis}")
                ?? device.TryGetChildControl<Vector2Control>("thumbstick")
                ?? device.TryGetChildControl<Vector2Control>("joystick");
        }
    }
}
