using System;
using System.Collections;
using System.Globalization;
using TechCeoDatingSim.DateScene.UI;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// The date's phone, lying screen-up on the table beside her hand with its lock screen lit
    /// (wallpaper, the current time and date). Most of the time it can't be picked up or pointed
    /// at. While she's distracted (see <see cref="SetAvailable"/>) you can take it: it glows, and
    /// while you hold it her phone opens up in a panel beside you (her messages, email and
    /// photos, from <see cref="m_Contents"/>). Put it back the way you put her purse back.
    /// Taking it never makes her angry; she only notices if it isn't back when she's done ordering.
    /// </summary>
    public class DatePhone : MonoBehaviour
    {
        [SerializeField] Animator m_Date;
        [Tooltip("Optional: exactly where the phone goes. Leave empty to put it on the table beside her hand.")]
        [SerializeField] Transform m_Spot;
        [Tooltip("Font for the lock screen's clock and date.")]
        [SerializeField] TMP_FontAsset m_Font;
        [Tooltip("What's on her phone: her messages, emails and photos.")]
        [SerializeField] PhoneContents m_Contents;
        [Tooltip("Show a small label over it (HER PHONE, and PUT IT BACK once you've taken it).")]
        [SerializeField] bool m_Hints = true;
        [Tooltip("To put her phone back you point the hand holding it at where it was and keep it there this long " +
                 "(seconds) before letting go.")]
        [Range(0f, 3f)]
        [SerializeField] float m_PutBackHoldTime = 0.4f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;

        // the Ignore Raycast layer: the hand rays pass straight over it
        const int k_UnpointableLayer = 2;
        const int k_DefaultLayer = 0;

        PutBack m_PutBack;
        PhoneBrowser m_Browser;
        bool m_WantAvailable;

        /// <summary>Taking it and putting it back (null until the phone's been made).</summary>
        public PutBack putBack => m_PutBack;

        /// <summary>True if it's where she left it: never taken, or put back.</summary>
        public bool isInPlace => m_PutBack == null || m_PutBack.isInPlace;

        /// <summary>
        /// Whether you can take it (only while she's not looking). While you can, it glows and
        /// your hand's ray can point at it.
        /// </summary>
        public void SetAvailable(bool available)
        {
            m_WantAvailable = available;
            if (phone == null || m_PutBack == null)
                return;
            SetLayer(phone.transform, available || m_PutBack.wasTaken ? k_DefaultLayer : k_UnpointableLayer);
            m_PutBack.SetAvailable(available);
            if (!available && m_Browser != null)
                m_Browser.Hide();
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t)
                SetLayer(child, layer);
        }

        TextMeshPro m_Clock;
        TextMeshPro m_DateLine;
        int m_ShownMinute = -1;

        public GameObject phone { get; private set; }

        IEnumerator Start()
        {
            // let her animation pose her hands first
            yield return null;
            yield return null;
            if (phone != null)
                yield break;

            phone = new GameObject("Her Phone") { layer = k_UnpointableLayer };
            phone.transform.localScale = Vector3.one * m_WorldScale;
            phone.AddComponent<MeshFilter>().sharedMesh = PropMeshes.Phone();
            phone.AddComponent<MeshRenderer>().sharedMaterials = PropMeshes.PhoneMaterials();

            var screen = new GameObject("Screen") { layer = k_UnpointableLayer };
            screen.transform.SetParent(phone.transform, false);
            screen.AddComponent<MeshFilter>().sharedMesh = PropMeshes.PhoneScreen();
            var screenRenderer = screen.AddComponent<MeshRenderer>();
            screenRenderer.sharedMaterial = PropMeshes.PhoneScreenMaterial();
            screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // lock screen text, laid flat on the display (sizes in millimetres)
            m_Clock = Label("Clock", 34f, 62f, 19f, FontStyles.Bold, 1f);
            m_DateLine = Label("Date", 22f, 60f, 4.6f, FontStyles.Normal, 0.88f);
            Label("Hint", -60f, 50f, 3.4f, FontStyles.Normal, 0.7f).text = "Swipe up to open";
            UpdateClock();

            Place(phone.transform);
            var box = phone.AddComponent<BoxCollider>();
            box.center = PropMeshes.phoneBounds.center;
            box.size = PropMeshes.phoneBounds.size;
            MakeTakeable();
        }

        // Holdable like the rest of the place setting, but held still where it lies until it's
        // taken, and put back like her purse.
        void MakeTakeable()
        {
            var rb = phone.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            DateScenePhysics.MakeHoldable(phone, m_WorldScale);
            // she's turned away while you have it, so taking it (or brushing her hand with it,
            // putting it back) doesn't make her angry: she only finds out if it isn't back in time
            // (see DateOrder)
            if (phone.TryGetComponent(out TableProp prop))
                prop.PassThroughDate();
            m_PutBack = phone.AddComponent<PutBack>();
            m_PutBack.Setup(m_WorldScale, PropMeshes.phoneBounds.center, m_Font);
            m_PutBack.SetLabels("HER PHONE", "to put it back on the table", "", 0.16f);
            m_PutBack.SetHints(m_Hints);
            m_PutBack.SetPutBackHold(m_PutBackHoldTime);
            m_PutBack.AddGlow(phone.GetComponent<MeshFilter>(), 0.006f);
            m_PutBack.SetHome(phone.transform.position, phone.transform.rotation, true);
            m_PutBack.taken += OnTaken;
            m_PutBack.released += OnReleased;
            m_PutBack.putBack += _ => OnReleased();
            SetAvailable(m_WantAvailable);
        }

        // holding it: her phone opens up beside you
        void OnTaken()
        {
            GameSound.Event("phone_pickup", "her_phone");
            if (m_Browser == null)
                m_Browser = PhoneBrowser.Create(m_Contents, m_Font, m_WorldScale);
            m_Browser.Show();
        }

        void OnReleased()
        {
            if (m_Browser != null)
                m_Browser.Hide();
        }

        void OnDestroy()
        {
            if (m_Browser != null)
                Destroy(m_Browser.gameObject);
        }

        void Update()
        {
            if (m_Clock != null && DateTime.Now.Minute != m_ShownMinute)
                UpdateClock();
        }

        void UpdateClock()
        {
            var now = DateTime.Now;
            m_ShownMinute = now.Minute;
            m_Clock.text = now.ToString("h:mm", CultureInfo.InvariantCulture);
            m_DateLine.text = now.ToString("dddd, MMMM d", CultureInfo.InvariantCulture);
        }

        // A line of text lying on the display, centred across it at 'along' mm from the middle (toward the top).
        TextMeshPro Label(string name, float along, float width, float height, FontStyles style, float alpha)
        {
            var go = new GameObject(name) { layer = k_UnpointableLayer };
            go.transform.SetParent(phone.transform, false);
            // flat on the screen, reading up the phone: 1 unit = 1 mm
            go.transform.localPosition = new Vector3(0f, PropMeshes.phoneScreenHeight + 0.0001f, along * 0.001f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * 0.001f;
            var text = go.AddComponent<TextMeshPro>();
            if (m_Font != null)
                text.font = m_Font;
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 1f;
            text.fontSizeMax = 200f;
            text.fontStyle = style;
            text.color = new Color(1f, 1f, 1f, alpha);
            text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return text;
        }

        void Place(Transform t)
        {
            if (m_Spot != null || m_Date == null)
            {
                var spot = m_Spot != null ? m_Spot : transform;
                t.SetPositionAndRotation(spot.position, spot.rotation);
                return;
            }

            float ws = m_WorldScale;
            var forward = m_Date.transform.forward; // toward the table
            forward.y = 0f;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            // lying with its top pointing away from her, a little askew, as if just put down
            var rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, -14f, 0f);

            var rightHand = m_Date.GetBoneTransform(HumanBodyBones.RightHand);
            var leftHand = m_Date.GetBoneTransform(HumanBodyBones.LeftHand);
            var fallback = m_Date.transform.position + forward * (0.35f * ws);
            var nearRight = rightHand != null ? rightHand.position : fallback + right * (0.2f * ws);
            var nearLeft = leftHand != null ? leftHand.position : fallback - right * (0.2f * ws);

            // beside her right hand if there's room, otherwise the next best spot near her hands
            var candidates = new[]
            {
                nearRight + (right * 0.1f + forward * 0.05f) * ws,
                nearRight + (right * 0.15f + forward * 0.02f) * ws,
                nearRight + (right * 0.04f + forward * 0.16f) * ws,
                nearLeft + (-right * 0.1f + forward * 0.05f) * ws,
                nearLeft + (-right * 0.15f + forward * 0.02f) * ws,
                (nearRight + nearLeft) * 0.5f + forward * (0.17f * ws),
            };
            foreach (var c in candidates)
            {
                if (TryRestOnTable(c, rotation, out var rest))
                {
                    t.SetPositionAndRotation(rest, rotation);
                    return;
                }
            }
            // nowhere clear: next to her right hand, on the table top (never below it)
            float table = TableSurface.Height();
            var onTable = candidates[0];
            if (!float.IsNaN(table))
                onTable.y = table;
            t.SetPositionAndRotation(onTable, rotation);
        }

        // Finds the table top under a point, and checks the phone fits there without touching anything.
        bool TryRestOnTable(Vector3 point, Quaternion rotation, out Vector3 rest)
        {
            rest = default;
            float ws = m_WorldScale;
            var from = point + Vector3.up * (0.3f * ws);
            bool found = false;
            float top = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 0.8f * ws, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // the table itself, not the plates and cutlery on it
                if (hit.collider.attachedRigidbody != null || hit.point.y <= top)
                    continue;
                top = hit.point.y;
                found = true;
            }
            // only the table top itself (not a chair seat, or the floor where there's no table)
            if (!found || !TableSurface.IsTableHeight(top, ws))
                return false;

            rest = new Vector3(point.x, top, point.z);
            var size = PropMeshes.phoneBounds.size * ws;
            var centre = rest + Vector3.up * (size.y * 0.5f + 0.004f * ws);
            var half = new Vector3(size.x * 0.5f + 0.01f * ws, size.y * 0.5f, size.z * 0.5f + 0.01f * ws);
            foreach (var other in Physics.OverlapBox(centre, half, rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                // props on the table, and her hands and arms, are in the way
                if (other.attachedRigidbody != null)
                    return false;
            }
            return true;
        }
    }
}
