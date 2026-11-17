using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// A prop laid out around the date. It's a normal physics object (gravity, knocks, falls), but
    /// it ignores the date's body until the player first picks it up, so her animated arms resting
    /// on the table can't shove the place setting onto the floor. After a pickup it collides with
    /// her again, but only once it's clear of her (so it doesn't pop out of her arm or snag on it
    /// on the way to your hand). Her body can only ever nudge it gently, never launch it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TableProp : MonoBehaviour
    {
        // fastest her animated body can push a prop out of the way, in real m/s (breaking takes 2.2)
        const float k_MaxPushSpeed = 0.4f;

        Rigidbody m_Rigidbody;
        XRGrabInteractable m_Grab;
        readonly List<Collider> m_Own = new List<Collider>();
        readonly List<Collider> m_Ignored = new List<Collider>();
        bool m_Initialized;
        bool m_Grabbed;
        bool m_Restoring;
        bool m_PassThroughDate;

        void Awake() => Init();

        // Also run from the public calls: they can arrive before Awake on an inactive object.
        void Init()
        {
            if (m_Initialized)
                return;
            m_Initialized = true;
            m_Rigidbody = GetComponent<Rigidbody>();
            m_Rigidbody.isKinematic = false;
            float scale = DateScenePhysics.instance != null ? DateScenePhysics.instance.worldScale : 4.255f;
            m_Rigidbody.maxDepenetrationVelocity = Mathf.Min(m_Rigidbody.maxDepenetrationVelocity, k_MaxPushSpeed * scale);
            GetComponentsInChildren(true, m_Own);
            if (TryGetComponent(out m_Grab))
                m_Grab.selectEntered.AddListener(OnGrabbed);
            // it knocks when it's set down, bumped or dropped (her purse and phone have their own sounds)
            if (!TryGetComponent(out PutBack _))
                DropSound.AddTo(gameObject, scale, TryGetComponent(out DropSound _) ? null : DropSound.MaterialOf(gameObject));
            // bottles pour, glasses fill (not the shards of a broken one)
            string lower = name.ToLowerInvariant();
            if (!lower.Contains("shard"))
            {
                if (lower.Contains("bottle") && !TryGetComponent(out Pourer _))
                    gameObject.AddComponent<Pourer>().Setup(scale);
                else if (lower.Contains("glass") && !TryGetComponent(out DrinkGlass _))
                    gameObject.AddComponent<DrinkGlass>().Setup(scale);
            }
        }

        // Unity forgets ignored collision pairs whenever a collider is deactivated, so apply them again.
        void OnEnable() => SetIgnored(true);

        void OnDestroy()
        {
            if (m_Grab != null)
                m_Grab.selectEntered.RemoveListener(OnGrabbed);
        }

        /// <summary>Stops this prop colliding with <paramref name="others"/> until it's picked up and clear of them.</summary>
        public void IgnoreUntilGrabbed(IEnumerable<Collider> others)
        {
            Init();
            if (others == null)
                return;
            foreach (var other in others)
                if (other != null && !m_Ignored.Contains(other))
                    m_Ignored.Add(other);
            SetIgnored(true);
        }

        /// <summary>
        /// Keeps passing through the date even after it's picked up, and never counts as hitting
        /// her (her phone: she isn't looking while you have it, and it goes back right beside her hand).
        /// </summary>
        public void PassThroughDate()
        {
            Init();
            m_PassThroughDate = true;
            m_Restoring = false;
            SetIgnored(true);
        }

        /// <summary>Carries on where the prop this came from (e.g. the plate it fell off) left off.</summary>
        public void ContinueFrom(TableProp source)
        {
            if (source == null)
                return;
            IgnoreUntilGrabbed(source.m_Ignored);
            if (source.m_Grabbed)
            {
                m_Grabbed = true;
                m_Restoring = m_Ignored.Count > 0;
            }
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            m_Grabbed = true;
            if (m_PassThroughDate)
            {
                // again, in case its colliders were switched off and on since (e.g. flying back home)
                SetIgnored(true);
                return;
            }
            m_Restoring = m_Ignored.Count > 0;
        }

        // ------------------------------------------------------------------ hitting her with it

        // how hard it has to hit her to count (real m/s), and to count double
        const float k_HitSpeed = 0.9f;
        const float k_HardHitSpeed = 2.5f;
        static float s_NextHit;

        /// <summary>Something you've handled hit her: the prop, and whether it was a hard hit.</summary>
        public static event System.Action<TableProp, bool> hitDate;

        // Thrown at her or swung into her (once you've had it in your hand): she gets angrier, a
        // point for a hit and two for a hard one, and says something (see ConversationController).
        void OnCollisionEnter(Collision collision)
        {
            if (!m_Grabbed || m_PassThroughDate || Time.time < s_NextHit)
                return;
            var physics = DateScenePhysics.instance;
            if (physics == null)
                return;
            bool hers = false;
            foreach (var part in physics.dateBodyColliders)
                if (part == collision.collider)
                {
                    hers = true;
                    break;
                }
            if (!hers)
                return;
            float speed = collision.relativeVelocity.magnitude / physics.worldScale;
            if (speed < k_HitSpeed)
                return;
            s_NextHit = Time.time + 1f;
            bool hard = speed >= k_HardHitSpeed;
            DateAnger.Report(hard ? 0.2f : 0.1f);
            hitDate?.Invoke(this, hard);
        }

        void FixedUpdate()
        {
            if (!m_Restoring || OverlapsIgnored())
                return;
            SetIgnored(false);
            m_Ignored.Clear();
            m_Restoring = false;
        }

        bool OverlapsIgnored()
        {
            foreach (var own in m_Own)
            {
                if (!Usable(own) || own.isTrigger)
                    continue;
                var bounds = own.bounds;
                foreach (var other in m_Ignored)
                {
                    if (!Usable(other) || !bounds.Intersects(other.bounds))
                        continue;
                    if (Physics.ComputePenetration(own, own.transform.position, own.transform.rotation,
                                                   other, other.transform.position, other.transform.rotation, out _, out _))
                        return true;
                }
            }
            return false;
        }

        void SetIgnored(bool ignore)
        {
            if (!m_Initialized)
                return;
            foreach (var other in m_Ignored)
            {
                if (!Usable(other))
                    continue;
                foreach (var own in m_Own)
                    if (Usable(own))
                        Physics.IgnoreCollision(own, other, ignore);
            }
        }

        // ignore states can only be set on active, enabled colliders
        static bool Usable(Collider c) => c != null && c.enabled && c.gameObject.activeInHierarchy;
    }
}
