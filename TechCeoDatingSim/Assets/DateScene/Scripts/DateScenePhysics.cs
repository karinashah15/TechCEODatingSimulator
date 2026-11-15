using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Scene-level physics setup for the date: gives the date a solid body (which her own place
    /// setting ignores until you pick things up), lets everything be held with both hands,
    /// and limits how far you can hold things (with a small thumbstick push/pull). It also hides
    /// the hand's ray line while that hand is holding something, so no curved line is drawn
    /// out to the held object; the ray is still there for pointing at buttons.
    /// </summary>
    public class DateScenePhysics : MonoBehaviour
    {
        [SerializeField] Animator m_Date;
        [Tooltip("Furthest a held object can be from your head, in real-world metres.")]
        [Range(0.5f, 1f)]
        [SerializeField] float m_MaxHoldDistance = 0.8f;
        [Tooltip("How far the holding controller's thumbstick can push a held object out from / pull it in toward your hand, in real-world metres.")]
        [Range(0f, 0.3f)]
        [SerializeField] float m_HoldAdjustRange = 0.2f;
        [Tooltip("Closest the thumbstick can pull a held object to your head, in real-world metres.")]
        [Range(0.15f, 0.4f)]
        [SerializeField] float m_MinHoldDistance = 0.25f;
        [Tooltip("Thumbstick push/pull speed, in real-world metres per second.")]
        [Range(0.3f, 1.5f)]
        [SerializeField] float m_HoldAdjustSpeed = 0.7f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        DateBodyColliders m_Body;
        readonly List<(CurveVisualController visual, IXRSelectInteractor interactor)> m_RayLines =
            new List<(CurveVisualController, IXRSelectInteractor)>();

        public static DateScenePhysics instance { get; private set; }
        public float maxHoldDistance => m_MaxHoldDistance;
        public float worldScale => m_WorldScale;
        public float holdAdjustRange => m_HoldAdjustRange;
        public float minHoldDistance => m_MinHoldDistance;
        public float holdAdjustSpeed => m_HoldAdjustSpeed;

        void Awake()
        {
            instance = this;

            if (m_Date != null && !m_Date.TryGetComponent(out m_Body))
                m_Body = m_Date.gameObject.AddComponent<DateBodyColliders>();

            var grabbables = FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include);
            foreach (var grab in grabbables)
            {
                grab.selectMode = InteractableSelectMode.Multiple;
                GrabDistanceLimit.Apply(grab, this, m_WorldScale);
                if (grab.TryGetComponent(out Rigidbody rb))
                {
                    if (!grab.TryGetComponent(out TableProp prop))
                        prop = grab.gameObject.AddComponent<TableProp>();
                    if (m_Body != null)
                        prop.IgnoreUntilGrabbed(m_Body.bodyColliders);
                    // the place setting starts at rest, so nothing drifts or tips before you touch it
                    rb.Sleep();
                }
            }
        }

        /// <summary>The date's body colliders (empty if there's no date).</summary>
        public IReadOnlyList<Collider> dateBodyColliders =>
            m_Body != null ? m_Body.bodyColliders : (IReadOnlyList<Collider>)System.Array.Empty<Collider>();

        /// <summary>
        /// Sets up an object made during play (e.g. her purse) like the rest of the place setting:
        /// holdable with either or both hands, kept within reach, and passing through the date
        /// until it's picked up.
        /// </summary>
        public static XRGrabInteractable MakeHoldable(GameObject go, float fallbackWorldScale)
        {
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.selectMode = InteractableSelectMode.Multiple;
            grab.useDynamicAttach = true;
            GrabDistanceLimit.Apply(grab, instance, fallbackWorldScale);
            var prop = go.AddComponent<TableProp>();
            if (instance != null)
                prop.IgnoreUntilGrabbed(instance.dateBodyColliders);
            return grab;
        }

        void Start()
        {
            foreach (var visual in FindObjectsByType<CurveVisualController>(FindObjectsInactive.Include))
            {
                var interactor = visual.GetComponentInParent<IXRSelectInteractor>(true);
                if (interactor != null)
                    m_RayLines.Add((visual, interactor));
            }
        }

        void LateUpdate()
        {
            foreach (var (visual, interactor) in m_RayLines)
            {
                if (visual == null || (interactor as Object) == null)
                    continue;
                bool holding = interactor.hasSelection;
                if (visual.enabled == holding)
                {
                    visual.enabled = !holding;
                    if (holding && visual.lineRenderer != null)
                        visual.lineRenderer.enabled = false;
                }
            }
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
