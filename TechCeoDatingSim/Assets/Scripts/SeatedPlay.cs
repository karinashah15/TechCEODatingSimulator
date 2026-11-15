using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace TechCeoDatingSim
{
    /// <summary>
    /// Sets the game up to be played sitting down. Once tracking is running, your view is lined
    /// up over the seat, facing the table, at seated eye level (level with your date's eyes when
    /// one is assigned), wherever you are in your real room and however tall you are. It
    /// re-lines up when you recentre the headset (or press a controller's menu button).
    /// Teleporting is switched off: you stay in your seat.
    /// </summary>
    public class SeatedPlay : MonoBehaviour
    {
        [Tooltip("The XR Origin to seat. Defaults to the one in the scene.")]
        [SerializeField] XROrigin m_Origin;
        [Tooltip("Optional seat: a point on the floor where you sit, facing the way you should look. " +
                 "Defaults to where the XR Origin starts.")]
        [SerializeField] Transform m_Seat;
        [Tooltip("Optional: your date, seated across the table. Your eyes are put level with hers.")]
        [SerializeField] Animator m_EyeLevelOf;
        [Tooltip("Raise (+) or lower (-) your view from your date's eye level, in real-world metres.")]
        [SerializeField] float m_EyeLevelOffset;
        [Tooltip("Eye height above the seat's floor when there's no date to match, in real-world metres.")]
        [SerializeField] float m_EyeHeight = 1.2f;
        [Tooltip("Longest to wait for the headset to start tracking before lining up anyway, in seconds.")]
        [SerializeField] float m_TrackingTimeout = 3f;
        [Tooltip("Let the controllers' menu buttons re-centre your seat.")]
        [SerializeField] bool m_RecenterWithMenuButton = true;

        // seated eye heights outside this range (real-world metres above the floor) can't be right
        const float k_MinEyeHeight = 0.9f;
        const float k_MaxEyeHeight = 1.4f;

        static readonly List<XRInputSubsystem> s_Subsystems = new List<XRInputSubsystem>();

        Vector3 m_SeatPosition;
        Vector3 m_SeatForward;
        bool m_Ready;
        bool m_RealignQueued;
        bool m_AlignedWithoutTracking;
        XRBaseInteractor[] m_Interactors;
        // her eye height above the seat's floor, measured while she's seated (she may get up later)
        float m_DateEyeAboveFloor = float.NaN;

        public static SeatedPlay instance { get; private set; }

        /// <summary>The way the seat faces (horizontal). Use this, not the XR Origin's forward, to place things around the player.</summary>
        public Vector3 seatForward => m_SeatForward;

        // world units per real-world metre (the rig is scaled up to match the restaurant)
        float WorldScale => m_Origin != null ? Mathf.Max(0.01f, m_Origin.transform.lossyScale.y) : 1f;

        void Awake()
        {
            instance = this;
            if (m_Origin == null)
                m_Origin = FindAnyObjectByType<XROrigin>();
            if (m_Origin == null)
            {
                enabled = false;
                return;
            }

            var seat = m_Seat != null ? m_Seat : m_Origin.transform;
            m_SeatPosition = seat.position;
            m_SeatForward = Vector3.ProjectOnPlane(seat.forward, Vector3.up).normalized;

            // track from eye level rather than the floor; Align() sets the final height
            m_Origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            m_Origin.CameraYOffset = m_EyeHeight;

            DisableTeleporting();
        }

        // The starter controller setup shows a teleport arc while the thumbstick is pushed forward
        // (red, as there's nowhere to land) and hides the grab ray meanwhile, which drops anything
        // pulled in from a distance. Pushing forward is also how you push a held object away, so
        // keep teleport mode off for good and remove the teleport arcs.
        static void DisableTeleporting()
        {
            // in "smooth motion" mode the manager leaves its teleport-mode input switched off;
            // the movement and turning that mode would use are disabled in the scene
            foreach (var manager in FindObjectsByType<ControllerInputActionManager>(FindObjectsInactive.Include))
                manager.smoothMotionEnabled = true;

            foreach (var ray in FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include))
            {
                if (ray.lineType != XRRayInteractor.LineType.StraightLine || ray.name.Contains("Teleport"))
                    Destroy(ray.gameObject);
            }
        }

        void OnEnable()
        {
            SubsystemManager.GetSubsystems(s_Subsystems);
            foreach (var s in s_Subsystems)
                s.trackingOriginUpdated += OnTrackingOriginUpdated;
        }

        void OnDisable()
        {
            foreach (var s in s_Subsystems)
                s.trackingOriginUpdated -= OnTrackingOriginUpdated;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        IEnumerator Start()
        {
            // wait for the rig to finish setting up tracking (and the head to report a pose);
            // this also lets the date's animation pose her before her eye level is read
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < m_TrackingTimeout && !HeadTracked())
                yield return null;
            yield return null;
            Align();
            m_Ready = true;
        }

        // The headset reports a pose once it's tracking (the XR Origin's own tracking-mode value
        // isn't reliable for this: it isn't updated when the eye-level mode is applied).
        bool HeadTracked() => m_Origin.Camera != null && m_Origin.Camera.transform.localPosition != Vector3.zero;

        // Moving the rig while you hold something would whip the object across with your hand.
        bool Holding()
        {
            m_Interactors ??= m_Origin.GetComponentsInChildren<XRBaseInteractor>(true);
            foreach (var interactor in m_Interactors)
                if (interactor != null && interactor.hasSelection)
                    return true;
            return false;
        }

        void OnTrackingOriginUpdated(XRInputSubsystem subsystem) => m_RealignQueued = true;

        void Update()
        {
            if (!m_Ready)
                return;
            // lined up before the headset was tracking: line up again once it is
            if (m_AlignedWithoutTracking && HeadTracked())
                m_RealignQueued = true;
            if (m_RecenterWithMenuButton && (MenuPressed(UnityEngine.InputSystem.XR.XRController.leftHand) ||
                                             MenuPressed(UnityEngine.InputSystem.XR.XRController.rightHand)))
                m_RealignQueued = true;
        }

        void LateUpdate()
        {
            // wait until your hands are empty before moving you
            if (m_RealignQueued && m_Ready && !Holding())
            {
                m_RealignQueued = false;
                Align();
            }
        }

        /// <summary>Turns you to face the table and puts your head over the seat at seated eye level.</summary>
        public void Align()
        {
            if (m_Origin == null || m_Origin.Camera == null)
                return;
            m_AlignedWithoutTracking = !HeadTracked();

            var origin = m_Origin.transform;
            m_Origin.MatchOriginUpCameraForward(Vector3.up, m_SeatForward);

            // Move the rig so the head lands exactly where it should. Working from where the head
            // actually is (not from the tracking mode's assumed height) means the height can't be
            // applied twice, whichever tracking mode the headset ends up in.
            var head = m_Origin.Camera.transform.position;
            var target = new Vector3(m_SeatPosition.x, TargetEyeHeight(), m_SeatPosition.z);
            origin.position += target - head;
        }

        float TargetEyeHeight()
        {
            float scale = WorldScale;
            float floor = m_SeatPosition.y;
            if (float.IsNaN(m_DateEyeAboveFloor) && TryGetDateEyeHeight(scale, out float dateEye))
                m_DateEyeAboveFloor = dateEye - floor;
            float eye = !float.IsNaN(m_DateEyeAboveFloor)
                ? floor + m_DateEyeAboveFloor + m_EyeLevelOffset * scale
                : floor + m_EyeHeight * scale;
            return Mathf.Clamp(eye, floor + k_MinEyeHeight * scale, floor + k_MaxEyeHeight * scale);
        }

        bool TryGetDateEyeHeight(float scale, out float eyeHeight)
        {
            eyeHeight = 0f;
            if (m_EyeLevelOf == null || !m_EyeLevelOf.isHuman)
                return false;
            var head = m_EyeLevelOf.GetBoneTransform(HumanBodyBones.Head);
            if (head == null)
                return false;

            // eyes sit a little above the head joint (the top of the neck)
            eyeHeight = head.position.y + 0.08f * scale;
            var left = m_EyeLevelOf.GetBoneTransform(HumanBodyBones.LeftEye);
            var right = m_EyeLevelOf.GetBoneTransform(HumanBodyBones.RightEye);
            if (left != null && right != null)
            {
                float eyes = (left.position.y + right.position.y) * 0.5f;
                // only trust the eye bones if they're plausibly placed in the head
                if (eyes > head.position.y && eyes < head.position.y + 0.25f * scale)
                    eyeHeight = eyes;
            }
            return true;
        }

        static bool MenuPressed(UnityEngine.InputSystem.InputDevice device)
        {
            if (device == null)
                return false;
            var button = device.TryGetChildControl<ButtonControl>("{MenuButton}")
                         ?? device.TryGetChildControl<ButtonControl>("menu");
            return button != null && button.wasPressedThisFrame;
        }
    }
}
