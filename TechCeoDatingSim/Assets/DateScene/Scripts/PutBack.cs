using System;
using System.Collections;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Something of hers you can take while she isn't looking, and have to put back where it was
    /// (her purse, her phone).
    /// <list type="bullet">
    /// <item>It can only be picked up while it's available (she's not watching).</item>
    /// <item>While it can be taken and isn't in your hand, it glows, with a label over it
    /// (e.g. HER PURSE) until it's first picked up.</item>
    /// <item>To put it back: point the hand holding it at where it was, keep it there a moment,
    /// then let go (or let go right on the spot). It flies back and locks there for good.</item>
    /// <item>Let go anywhere else and it drops (it can't be thrown). If it ends up off the table
    /// (on the floor, on a chair), it floats back onto the table in front of you.</item>
    /// </list>
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class PutBack : MonoBehaviour
    {
        // let go of it within this distance of where it was (real metres) and it goes back;
        // hold it this close and it locks back in by itself
        const float k_ReturnRadius = 0.25f;
        const float k_LockRadius = 0.07f;
        // or point the hand holding it at where it goes (within this many degrees), hold it there
        // for a moment (putBackHold), then let go; once it's ready, it stays ready while you point
        // within the wider angle (so letting go doesn't knock it off target)
        const float k_ReturnAim = 8f;
        const float k_ReturnAimKeep = 12f;
        // a moment's wobble off target doesn't start the hold over (seconds)
        const float k_AimGrace = 0.15f;
        // (once it's actually in your hand: within this distance of it, real metres)
        const float k_InHand = 0.35f;
        const float k_SnapTime = 0.22f;

        static readonly Color k_Glow = new Color(1f, 0.74f, 0.28f, 1f);
        static readonly Color k_GlowHover = new Color(1f, 0.96f, 0.8f, 1f);
        static readonly Color k_HintPanel = new Color(0.08f, 0.07f, 0.1f, 0.9f);
        static readonly Color k_HintLit = new Color(1f, 0.74f, 0.28f, 0.97f);
        static AudioClip s_Click;

        XRGrabInteractable m_Grab;
        float m_WorldScale = 4.255f;
        Vector3 m_LocalCentre;
        Vector3 m_HomePosition;
        Quaternion m_HomeRotation;
        bool m_HasHome;
        bool m_AtHome;          // resting where it was, held there (not falling)
        bool m_HasLeftHome;     // carried away from where it was at least once
        bool m_EverTaken;
        bool m_Available = true;
        bool m_Locked;
        bool m_InReturnZone;
        bool m_AimedHome;       // ready: letting go now puts it back
        float m_AimHeld;        // how long it's been pointed at where it goes (seconds)
        float m_AimLostFor;
        float m_PutBackHold = 0.4f;
        bool m_ShowHints = true;
        float m_HintHeight = 0.36f;
        string m_Name = "HERS";
        string m_PutBackCaption = "to put it back";
        string m_BlockedCaption = "";
        TMP_FontAsset m_Font;
        bool m_Watching;        // dropped: keep it on the table
        bool m_FacesYou;        // put back on the table facing you (or with its top pointing away)
        float m_TableTop = float.NaN;
        Renderer[] m_Outlines = new Renderer[0];
        Material m_OutlineMaterial;

        /// <summary>
        /// Optional: whether it can be put back right now (e.g. only once the purse is shut).
        /// While it can't, the label says <see cref="SetLabels"/>'s blocked caption.
        /// </summary>
        public Func<bool> canPutBack;

        /// <summary>It's on its way back where it was, locked there for good (the hand that let go of it, if any).</summary>
        public event Action<XRBaseInputInteractor> putBack;
        /// <summary>It's been picked up / let go of.</summary>
        public event Action taken;
        public event Action released;

        public XRGrabInteractable grab => m_Grab;
        /// <summary>True once it's been put back where it was (it's locked there for good).</summary>
        public bool isLocked => m_Locked;
        /// <summary>True while it's resting where it was (never taken, or put back).</summary>
        public bool isAtHome => m_AtHome || m_Locked;
        public bool isHeld => m_Grab != null && m_Grab.isSelected;
        /// <summary>True if it's where it was: put back, or never moved.</summary>
        public bool isInPlace => m_Locked || !m_HasHome || (!isHeld && (m_AtHome || Near(k_ReturnRadius)));
        /// <summary>True once it's been picked up.</summary>
        public bool wasTaken => m_EverTaken;
        public bool isAvailable => m_Available;
        public float worldScale => m_WorldScale;

        /// <summary>
        /// The world scale, and the middle of the object in its own space (what you point at to put it back).
        /// </summary>
        public void Setup(float worldScale, Vector3 localCentre, TMP_FontAsset font = null)
        {
            m_WorldScale = worldScale;
            m_LocalCentre = localCentre;
            m_Font = font;
        }

        /// <summary>
        /// The label's words: its name (shown until it's first taken), the caption once you're ready
        /// to let go (e.g. "to put it back on the table"), and the caption while it can't be put
        /// back (see <see cref="canPutBack"/>). Also how high over where it goes the label floats (real metres).
        /// </summary>
        public void SetLabels(string name, string putBackCaption, string blockedCaption = "", float height = 0.36f)
        {
            m_Name = name;
            m_PutBackCaption = putBackCaption;
            m_BlockedCaption = blockedCaption;
            m_HintHeight = height;
        }

        /// <summary>
        /// Where it goes back to. With <paramref name="hold"/>, it's held there (hanging on her
        /// chair, lying on the table) rather than left to physics, until it's taken.
        /// </summary>
        public void SetHome(Vector3 position, Quaternion rotation, bool hold = false)
        {
            m_HomePosition = position;
            m_HomeRotation = rotation;
            m_HasHome = true;
            if (hold)
            {
                transform.SetPositionAndRotation(position, rotation);
                if (TryGetComponent(out Rigidbody rb))
                    rb.isKinematic = true;
                m_AtHome = true;
            }
        }

        /// <summary>Whether it can be picked up (only while she isn't watching). While it can, it glows.</summary>
        public void SetAvailable(bool available)
        {
            m_Available = available;
            if (!m_Locked && m_Grab != null)
                m_Grab.enabled = available;
        }

        /// <summary>Whether to show the little labels (its name, PUT IT BACK) over where it goes.</summary>
        public void SetHints(bool show) => m_ShowHints = show;

        /// <summary>
        /// If it falls off the table and floats back in front of you, whether it faces you (like a
        /// bag standing up) or lies with its top pointing away from you (like a phone).
        /// </summary>
        public void SetParkFacing(bool facesYou) => m_FacesYou = facesYou;

        bool m_StayOnTable;

        /// <summary>
        /// Let go of it (anywhere but where it goes back), and it never falls: it settles straight
        /// down onto the table where you let go, or onto the table in front of you if you let go
        /// off the table, and stays put there (nothing can knock it off) until it's picked up again.
        /// </summary>
        public void SetStayOnTable(bool stay) => m_StayOnTable = stay;

        /// <summary>
        /// How long (seconds) you have to keep pointing it at where it goes before letting go puts
        /// it back. Stops it going back by accident.
        /// </summary>
        public void SetPutBackHold(float seconds) => m_PutBackHold = Mathf.Max(0f, seconds);

        /// <summary>
        /// Gives it a glowing outline: a slightly bigger copy of <paramref name="source"/>'s mesh,
        /// drawn only on its far side. <paramref name="width"/> is how far it stands out (real metres).
        /// </summary>
        public void AddGlow(MeshFilter source, float width = 0.01f)
        {
            m_OutlineMaterial ??= PropMeshes.Outline(k_Glow);
            var renderer = MakeGlow(source, width, m_WorldScale, m_OutlineMaterial);
            if (renderer == null)
                return;
            var list = new Renderer[m_Outlines.Length + 1];
            m_Outlines.CopyTo(list, 0);
            list[m_Outlines.Length] = renderer;
            m_Outlines = list;
        }

        /// <summary>
        /// A glowing outline for any mesh: a slightly bigger copy of it (by <paramref name="width"/>
        /// real metres on each side), drawn only on its far side with <paramref name="material"/>
        /// (see <see cref="PropMeshes.Outline"/>). Starts switched off.
        /// </summary>
        public static Renderer MakeGlow(MeshFilter source, float width, float worldScale, Material material)
        {
            if (source == null || source.sharedMesh == null)
                return null;
            var mesh = source.sharedMesh;
            var go = new GameObject("Glow");
            go.layer = source.gameObject.layer;
            go.transform.SetParent(source.transform, false);
            // grown about its middle, by about the same amount on every side
            var bounds = mesh.bounds;
            var lossy = source.transform.lossyScale / Mathf.Max(0.0001f, worldScale);
            var size = Vector3.Scale(bounds.size, lossy);
            Vector3 scale;
            scale.x = 1f + 2f * Mathf.Min(width, size.x * 0.5f) / Mathf.Max(1e-4f, size.x);
            scale.y = 1f + 2f * Mathf.Min(width, size.y * 0.5f) / Mathf.Max(1e-4f, size.y);
            scale.z = 1f + 2f * Mathf.Min(width, size.z * 0.5f) / Mathf.Max(1e-4f, size.z);
            go.transform.localPosition = bounds.center - Vector3.Scale(bounds.center, scale);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = material;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            // letting go just drops it: no throwing it across the restaurant
            m_Grab.throwOnDetach = false;
            m_Grab.selectEntered.AddListener(OnGrabbed);
            m_Grab.selectExited.AddListener(OnReleased);
            m_Grab.hoverEntered.AddListener(OnHoverEntered);
        }

        void OnDestroy()
        {
            if (m_Grab != null)
            {
                m_Grab.selectEntered.RemoveListener(OnGrabbed);
                m_Grab.selectExited.RemoveListener(OnReleased);
                m_Grab.hoverEntered.RemoveListener(OnHoverEntered);
            }
            if (m_Hint != null)
                Destroy(m_Hint);
        }

        bool Near(float radius)
        {
            float r = radius * m_WorldScale;
            return m_HasHome && (transform.position - m_HomePosition).sqrMagnitude < r * r;
        }

        bool CanPutBack => canPutBack == null || canPutBack();

        // the middle of it, where it is now / where it goes back to
        Vector3 Centre => transform.TransformPoint(m_LocalCentre);
        Vector3 HomeCentre => m_HomePosition + m_HomeRotation * Vector3.Scale(m_LocalCentre, transform.lossyScale);

        void OnGrabbed(SelectEnterEventArgs args)
        {
            m_EverTaken = true;
            m_Watching = false;
            taken?.Invoke();
        }

        // a little tick in the hand that's pointing at it, so you know you've got it
        void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (!m_Grab.isSelected && args.interactorObject is XRBaseInputInteractor hand)
                hand.SendHapticImpulse(0.15f, 0.03f);
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (m_Locked || m_Grab.isSelected)
                return;
            released?.Invoke();
            var hand = args.interactorObject as XRBaseInputInteractor;
            // let go before it really left: it just goes back where it was
            if (!m_HasLeftHome)
            {
                StartCoroutine(SnapHome(hand, false));
                return;
            }
            // let go right where it was, or pointing at it (held there): it goes back in
            if ((Near(k_ReturnRadius) && CanPutBack) || m_AimedHome)
            {
                Lock(hand);
                return;
            }
            // let go anywhere else: it drops (and if it goes off the table, it comes back onto it),
            // or, if it stays on the table, it's set down on it
            m_AtHome = false;
            ResetAim();
            if (m_StayOnTable)
            {
                StartCoroutine(SetDownOnTable());
                return;
            }
            if (TryGetComponent(out Rigidbody rb))
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.WakeUp();
            }
            m_Watching = true;
        }

        /// <summary>
        /// Puts it back exactly where it was and locks it there (it can't be picked up again).
        /// </summary>
        public void Lock(XRBaseInputInteractor hand = null)
        {
            if (m_Locked || !m_HasHome)
                return;
            m_Locked = true;
            ResetAim();
            // switching off its interactable makes any hand still holding it let go
            if (m_Grab.isSelected)
                m_Grab.enabled = false;
            StartCoroutine(SnapHome(hand, true));
            putBack?.Invoke(hand);
        }

        // It flies back to where it was (in a little arc, over anything in the way) and settles
        // there; locking in, it clicks.
        IEnumerator SnapHome(XRBaseInputInteractor hand, bool lockIn)
        {
            // let the hand finish letting go (it hands physics back to the object)
            yield return null;
            if (lockIn)
                m_Grab.enabled = false;
            m_AtHome = true;
            yield return FlyTo(m_HomePosition, m_HomeRotation);
            if (!lockIn)
                yield break;
            // the click of it locking back in (the scene's Satie sound, else the made-up click)
            if (!GameSound.EventAt("put_back", m_HomePosition))
                AudioSource.PlayClipAtPoint(Click(), m_HomePosition, 0.8f);
            if (hand != null)
                hand.SendHapticImpulse(0.6f, 0.08f);
        }

        // Glides to a spot (in a little arc, passing through anything in the way) and is held still there.
        IEnumerator FlyTo(Vector3 to, Quaternion toRotation)
        {
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
            }
            var colliders = GetComponentsInChildren<Collider>();
            foreach (var c in colliders)
                c.enabled = false;
            var fromPosition = transform.position;
            var fromRotation = transform.rotation;
            float distance = Vector3.Distance(fromPosition, to) / m_WorldScale;
            float duration = Mathf.Lerp(k_SnapTime, 0.75f, Mathf.Clamp01(distance / 1.5f));
            float arc = Mathf.Min(0.25f, distance * 0.2f) * m_WorldScale;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                var position = Vector3.Lerp(fromPosition, to, k) + Vector3.up * (arc * Mathf.Sin(k * Mathf.PI));
                transform.SetPositionAndRotation(position, Quaternion.Slerp(fromRotation, toRotation, k));
                yield return null;
            }
            transform.SetPositionAndRotation(to, toRotation);
            foreach (var c in colliders)
                if (c != null)
                    c.enabled = true;
        }

        // ------------------------------------------------------------------ keeping it on the table

        // Dropped: if it falls below the tabletop (off the edge, onto a chair or the floor), it
        // floats back onto the table in front of you and stays there until you pick it up again.
        void WatchDropped()
        {
            if (!m_Watching || m_Locked || m_Grab.isSelected)
                return;
            float top = TableTop();
            if (float.IsNaN(top))
            {
                m_Watching = false;
                return;
            }
            if (transform.position.y < top - 0.08f * m_WorldScale)
            {
                m_Watching = false;
                StartCoroutine(BackOntoTable());
            }
        }

        IEnumerator BackOntoTable()
        {
            FindTableSpot(out var position, out var rotation);
            yield return FlyTo(position, rotation);
            GameSound.EventAt("item_drop", position, "wood");
        }

        // Let go (with SetStayOnTable): straight down onto the table under it, upright and turned
        // the way it was, if that's the table and there's room; otherwise a clear spot on the table
        // in front of you. It's held still there, so nothing can push it off.
        IEnumerator SetDownOnTable()
        {
            // let the hand finish letting go (it hands physics back to the object)
            yield return null;
            var facing = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            var rotation = facing.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(facing.normalized, Vector3.up) : transform.rotation;
            float top = TableTop();
            var box = GetComponent<BoxCollider>();
            var own = GetComponentsInChildren<Collider>();
            Vector3 position;
            if (!float.IsNaN(top) && RestOnTable(transform.position, out var rest) && Mathf.Abs(rest.y - top) < 0.05f * m_WorldScale
                && (box == null || IsClear(rest, rotation, box, own)))
                position = rest;
            else
                FindTableSpot(out position, out rotation);
            yield return FlyTo(position, rotation);
            GameSound.EventAt("item_drop", position, "wood");
        }

        // the height of the table in front of you (NaN if there isn't one)
        float TableTop()
        {
            if (!float.IsNaN(m_TableTop))
                return m_TableTop;
            if (!YourFront(out var head, out var forward, out _))
                return float.NaN;
            var point = head + forward * (0.35f * m_WorldScale);
            if (RestOnTable(point, out var rest))
                m_TableTop = rest.y;
            return m_TableTop;
        }

        bool YourFront(out Vector3 head, out Vector3 forward, out Vector3 right)
        {
            var cam = Camera.main;
            head = cam != null ? cam.transform.position : Vector3.zero;
            forward = SeatedPlay.instance != null && SeatedPlay.instance.seatForward.sqrMagnitude > 0.5f
                ? SeatedPlay.instance.seatForward
                : (cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward);
            right = Vector3.Cross(Vector3.up, forward);
            return cam != null;
        }

        // the table top straight under a point (the table itself, not what's on it, and not you)
        bool RestOnTable(Vector3 point, out Vector3 rest)
        {
            rest = point;
            var cam = Camera.main;
            var you = cam != null ? cam.transform.root : null;
            float best = float.NegativeInfinity;
            var from = new Vector3(point.x, (cam != null ? cam.transform.position.y : point.y), point.z);
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 1.5f * m_WorldScale, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.attachedRigidbody != null || (you != null && hit.collider.transform.root == you))
                    continue;
                best = Mathf.Max(best, hit.point.y);
            }
            if (float.IsNegativeInfinity(best))
                return false;
            rest = new Vector3(point.x, best, point.z);
            return true;
        }

        // A clear spot on the table just in front of you, to one side of your plate.
        void FindTableSpot(out Vector3 position, out Quaternion rotation)
        {
            YourFront(out var head, out var forward, out var right);
            rotation = Quaternion.LookRotation(m_FacesYou ? -forward : forward, Vector3.up);
            float ws = m_WorldScale;
            var candidates = new[]
            {
                head + (forward * 0.3f + right * 0.16f) * ws,
                head + (forward * 0.3f - right * 0.16f) * ws,
                head + (forward * 0.34f + right * 0.3f) * ws,
                head + (forward * 0.34f - right * 0.3f) * ws,
                head + forward * (0.3f * ws),
            };
            var box = GetComponent<BoxCollider>();
            var own = GetComponentsInChildren<Collider>();
            Vector3 fallback = candidates[0] - Vector3.up * (0.45f * ws);
            bool haveFallback = false;
            foreach (var c in candidates)
            {
                if (!RestOnTable(c, out var rest))
                    continue;
                if (!haveFallback)
                {
                    fallback = rest;
                    haveFallback = true;
                }
                if (box == null || IsClear(rest, rotation, box, own))
                {
                    position = rest;
                    return;
                }
            }
            position = fallback;
        }

        bool IsClear(Vector3 rest, Quaternion rotation, BoxCollider box, Collider[] own)
        {
            var scale = transform.lossyScale;
            var centre = rest + rotation * Vector3.Scale(box.center, scale) + Vector3.up * (0.005f * m_WorldScale);
            var half = Vector3.Scale(box.size, scale) * 0.5f + Vector3.one * (0.01f * m_WorldScale);
            foreach (var other in Physics.OverlapBox(centre, half, rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (System.Array.IndexOf(own, other) >= 0)
                    continue;
                // props on the table are in the way (the table itself isn't)
                if (other.attachedRigidbody != null)
                    return false;
            }
            return true;
        }

        void Update()
        {
            if (!m_Locked && m_Grab.isSelected && m_HasHome)
                Carried();
            WatchDropped();
            UpdateGlow();
            UpdateHint();
        }

        // While you're carrying it: a tick as it comes back within reach of where it was, and
        // right on the spot it locks in. Pointing the hand that's holding it at that spot (once it's
        // in your hand) and keeping it there means letting go puts it back; ticks tell you when
        // you're on target and when it's ready.
        void Carried()
        {
            bool inZone = Near(k_ReturnRadius);
            if (!m_HasLeftHome)
            {
                if (inZone)
                    return; // still on its way to your hand
                m_HasLeftHome = true;
                m_AtHome = false;
                m_InReturnZone = false;
            }
            if (inZone && !m_InReturnZone)
                Buzz(0.25f, 0.05f);
            m_InReturnZone = inZone;
            if (Near(k_LockRadius) && CanPutBack)
            {
                var holder = m_Grab.interactorsSelecting.Count > 0 ? m_Grab.interactorsSelecting[0] as XRBaseInputInteractor : null;
                Lock(holder);
                return;
            }

            bool aimed = false;
            if (CanPutBack)
            {
                var centre = Centre;
                var home = HomeCentre;
                float inHand = k_InHand * m_WorldScale;
                float cone = m_AimedHome ? k_ReturnAimKeep : k_ReturnAim;
                foreach (var holder in m_Grab.interactorsSelecting)
                {
                    if ((centre - holder.transform.position).sqrMagnitude > inHand * inHand)
                        continue;
                    // the way the controller points (where its ray comes from)
                    var pointer = holder is NearFarInteractor nearFar && nearFar.curveOrigin != null ? nearFar.curveOrigin : holder.transform;
                    if (Vector3.Angle(pointer.forward, home - pointer.position) < cone)
                        aimed = true;
                }
            }
            if (aimed)
            {
                if (m_AimHeld <= 0f)
                    Buzz(0.12f, 0.03f);
                m_AimLostFor = 0f;
                m_AimHeld += Time.deltaTime;
                if (!m_AimedHome && m_AimHeld >= m_PutBackHold)
                {
                    m_AimedHome = true;
                    Buzz(0.45f, 0.08f);
                }
            }
            else if (m_AimHeld > 0f && (m_AimLostFor += Time.deltaTime) > k_AimGrace)
                ResetAim();
        }

        void ResetAim()
        {
            m_AimedHome = false;
            m_AimHeld = 0f;
            m_AimLostFor = 0f;
        }

        // 0-1 through holding it on target (1 = ready to let go)
        float AimProgress => m_AimedHome ? 1f : m_PutBackHold <= 0f ? 0f : Mathf.Clamp01(m_AimHeld / m_PutBackHold);

        void Buzz(float amplitude, float duration)
        {
            foreach (var holder in m_Grab.interactorsSelecting)
                if (holder is XRBaseInputInteractor input)
                    input.SendHapticImpulse(amplitude, duration);
        }

        // Glows (a slow pulse) whenever it can be taken and isn't in your hand, so it's easy to
        // spot; bright and steady while a hand is pointing at it.
        void UpdateGlow()
        {
            if (m_Outlines.Length == 0)
                return;
            bool show = m_Available && !m_Locked && !m_Grab.isSelected && m_Grab.isActiveAndEnabled;
            foreach (var outline in m_Outlines)
                if (outline != null)
                    outline.enabled = show;
            if (!show)
                return;
            Color colour;
            if (m_Grab.isHovered)
                colour = k_GlowHover;
            else
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
                colour = Color.Lerp(k_Glow * 0.45f, k_Glow, pulse);
            }
            colour.a = 1f;
            m_OutlineMaterial.color = colour;
            m_OutlineMaterial.SetColor("_BaseColor", colour);
        }

        // a short, crisp double click, made on the spot
        static AudioClip Click()
        {
            if (s_Click != null)
                return s_Click;
            const int rate = 44100;
            int count = (int)(rate * 0.08f);
            var data = new float[count];
            var rng = new System.Random(9);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float a = Mathf.Exp(-t * 900f) + 0.7f * (t > 0.028f ? Mathf.Exp(-(t - 0.028f) * 1100f) : 0f);
                float tone = Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.5f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f;
                data[i] = Mathf.Clamp(tone * a, -1f, 1f);
            }
            s_Click = AudioClip.Create("Put Back Click", count, 1, rate, false);
            s_Click.SetData(data, 0);
            return s_Click;
        }

        // ------------------------------------------------------------------ the label over where it goes

        GameObject m_Hint;
        CanvasGroup m_HintGroup;
        TextMeshProUGUI m_HintTitle, m_HintCaption;
        UnityEngine.UI.Image m_HintPanel, m_HintTail, m_HintBar;

        // Its name over it until you first pick it up; then, while it's not back where it was,
        // "PUT IT BACK" over that spot ("HOLD STEADY" while you're pointing it there, then lit up,
        // "LET GO", once it's ready).
        void UpdateHint()
        {
            string title = null, caption = null;
            bool lit = false;
            if (m_ShowHints && m_Available && m_HasHome && !m_Locked)
            {
                if (m_Grab.isSelected)
                {
                    if (m_HasLeftHome)
                    {
                        lit = m_AimedHome;
                        if (lit)
                        {
                            title = "LET GO";
                            caption = m_PutBackCaption;
                        }
                        else if (m_AimHeld > 0f)
                        {
                            title = "HOLD STEADY";
                            caption = "keep pointing here";
                        }
                        else
                        {
                            title = "PUT IT BACK";
                            caption = CanPutBack || string.IsNullOrEmpty(m_BlockedCaption) ? "point here, hold, then let go" : m_BlockedCaption;
                        }
                    }
                }
                else if (!m_EverTaken)
                    title = m_Name;
                else if (!m_AtHome)
                {
                    title = "PUT IT BACK";
                    caption = "before she sees";
                }
            }

            if (title == null && m_Hint == null)
                return;
            if (m_Hint == null)
                BuildHint();
            float alpha = Mathf.MoveTowards(m_HintGroup.alpha, title != null ? 1f : 0f, Time.deltaTime * 4f);
            m_HintGroup.alpha = alpha;
            m_Hint.SetActive(alpha > 0.001f);
            if (alpha <= 0.001f)
                return;
            if (title != null)
            {
                m_HintTitle.text = title;
                m_HintCaption.text = caption ?? "";
                bool twoLines = !string.IsNullOrEmpty(caption);
                var titleRect = m_HintTitle.rectTransform;
                titleRect.anchorMin = new Vector2(0f, twoLines ? 0.42f : 0f);
                titleRect.offsetMin = new Vector2(12f, twoLines ? 0f : 4f);
                titleRect.offsetMax = new Vector2(-12f, -4f);
                m_HintCaption.gameObject.SetActive(twoLines);
                var panel = lit ? k_HintLit : k_HintPanel;
                m_HintPanel.color = panel;
                m_HintTail.color = panel;
                m_HintTitle.color = lit ? new Color(0.1f, 0.07f, 0.04f) : new Color(1f, 0.86f, 0.55f);
                m_HintCaption.color = lit ? new Color(0.1f, 0.07f, 0.04f, 0.85f) : new Color(1f, 1f, 1f, 0.75f);
            }
            // filling up while you hold it on target
            float progress = m_Grab.isSelected && !lit ? AimProgress : 0f;
            m_HintBar.gameObject.SetActive(progress > 0f);
            m_HintBar.rectTransform.anchorMax = new Vector2(progress, 1f);

            // just over where it goes, bobbing gently, turned to face you
            var cam = Camera.main;
            var position = m_HomePosition + Vector3.up * ((m_HintHeight + 0.012f * Mathf.Sin(Time.time * 2.4f)) * m_WorldScale);
            m_Hint.transform.position = position;
            if (cam != null)
            {
                var away = position - cam.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 1e-6f)
                    m_Hint.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
        }

        void BuildHint()
        {
            // 1 canvas unit = 1 real millimetre
            m_Hint = new GameObject($"{name} (label)", typeof(RectTransform));
            var root = (RectTransform)m_Hint.transform;
            root.sizeDelta = new Vector2(230f, 74f);
            root.pivot = new Vector2(0.5f, 0f);
            root.localScale = Vector3.one * (0.001f * m_WorldScale);
            var canvas = m_Hint.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            m_HintGroup = m_Hint.AddComponent<CanvasGroup>();
            m_HintGroup.alpha = 0f;
            m_HintGroup.interactable = m_HintGroup.blocksRaycasts = false;

            // a pill, with a little point underneath toward the thing
            m_HintTail = UI.UIFactory.Image("Point", root, null, k_HintPanel);
            var tail = m_HintTail.rectTransform;
            tail.anchorMin = tail.anchorMax = new Vector2(0.5f, 0f);
            tail.sizeDelta = new Vector2(20f, 20f);
            tail.anchoredPosition = new Vector2(0f, 2f);
            tail.localRotation = Quaternion.Euler(0f, 0f, 45f);
            m_HintPanel = UI.UIFactory.Image("Panel", root, UI.UIShapes.Rounded, k_HintPanel, 18f);
            var panel = m_HintPanel.rectTransform;
            UI.UIFactory.Stretch(panel, 0f, 0f, 0f, 10f);

            // a bar along the bottom that fills while you hold it on target
            var track = UI.UIFactory.Rect("Hold", panel);
            track.anchorMin = new Vector2(0f, 0f);
            track.anchorMax = new Vector2(1f, 0f);
            track.pivot = new Vector2(0.5f, 0f);
            track.offsetMin = new Vector2(16f, 5f);
            track.offsetMax = new Vector2(-16f, 10f);
            m_HintBar = UI.UIFactory.Image("Fill", track, null, k_HintLit);
            var bar = m_HintBar.rectTransform;
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(0f, 1f);
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            m_HintBar.gameObject.SetActive(false);

            m_HintTitle = UI.UIFactory.Text("Title", panel, "", m_Font, 30f, Color.white, TextAlignmentOptions.Center);
            m_HintTitle.fontStyle = FontStyles.Bold;
            m_HintTitle.characterSpacing = 6f;
            m_HintTitle.textWrappingMode = TextWrappingModes.NoWrap;
            m_HintTitle.enableAutoSizing = true;
            m_HintTitle.fontSizeMin = 16f;
            m_HintTitle.fontSizeMax = 30f;
            UI.UIFactory.Stretch(m_HintTitle.rectTransform);

            m_HintCaption = UI.UIFactory.Text("Caption", panel, "", m_Font, 15f, Color.white, TextAlignmentOptions.Center);
            m_HintCaption.textWrappingMode = TextWrappingModes.NoWrap;
            m_HintCaption.enableAutoSizing = true;
            m_HintCaption.fontSizeMin = 10f;
            m_HintCaption.fontSizeMax = 15f;
            var captionRect = m_HintCaption.rectTransform;
            UI.UIFactory.Stretch(captionRect, 12f, 12f, 0f, 11f);
            captionRect.anchorMax = new Vector2(1f, 0.42f);
        }
    }
}
