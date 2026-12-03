using System;
using System.Collections;
using System.Collections.Generic;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Searching her purse. Its flap opens by itself as you pick it up (the trigger of the hand
    /// holding it shuts and opens it again): inside is nothing but a black void. Put your other
    /// hand into the opening (the void glows faintly) and pull that hand's trigger, and the next
    /// thing in the purse comes up out of it and hangs there for you to grab; one thing per pull.
    /// It's only searched in your hand, and only one hand can hold it (the other is for reaching
    /// in), so you can pick it up or put it back whenever you like, however much is left in it.
    /// A small label over the purse says what to do while you hold it. What comes out, in order, is the
    /// <see cref="Item"/> list it was set up with; once that's empty, nothing more comes out.
    /// Taking it and putting it back (open or shut: it closes itself as it goes back) is
    /// <see cref="PutBack"/>'s job; once it's back, everything taken out of it disappears.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable), typeof(PutBack))]
    public class PurseSearch : MonoBehaviour
    {
        /// <summary>One thing in her purse.</summary>
        [Serializable]
        public class Item
        {
            [Tooltip("What it is. Pick Prefab to use your own model instead.")]
            public PurseItems.Kind kind = PurseItems.Kind.Prefab;
            [Tooltip("Your own model, when the kind is Prefab (colliders, physics and grabbing are added for you).")]
            public GameObject prefab;
            [Tooltip("Its writing, if it has any: the name on the driver's license, what the note says, the caption under the photo.")]
            [TextArea(1, 4)] public string text;
            [Tooltip("Its weight, in kilograms.")]
            public float mass = 0.05f;
            [Tooltip("Whether it shatters if it's dropped or thrown, like the glasses and plates on the table.")]
            public bool breakable;

            public bool isValid => kind != PurseItems.Kind.Prefab || prefab != null;
        }

        // how close (real metres) your other hand must be to the purse's mouth to reach in
        const float k_Reach = 0.17f;
        const float k_OpenAngle = 125f;
        const float k_OpenTime = 0.35f;
        const float k_EmergeTime = 0.5f;
        // how long something that's come out hangs in the air waiting to be taken (seconds)
        const float k_HangTime = 6f;
        const float k_HandleSwingTime = 0.3f;
        // how far the glowing outline stands out from the purse (real metres)
        const float k_OutlineWidth = 0.01f;

        Transform m_Flap;
        Transform m_Handle;
        float m_HangTilt;
        float m_HandleTilt;
        Material m_Void;
        TMP_FontAsset m_Font;
        float m_ItemSize = 1f;
        readonly List<Item> m_Contents = new List<Item>();
        float m_WorldScale = 4.255f;
        XRGrabInteractable m_Grab;
        PutBack m_PutBack;
        XRBaseInputInteractor[] m_Hands;
        bool m_Open;
        float m_OpenAmount;
        int m_Next;
        bool m_VoidLit;
        bool m_Emerging;
        bool m_Hanging;                 // something's come out and is waiting to be taken
        bool m_HandInside;              // your free hand is in the opening (pull its trigger to take something out)
        float m_EmptyUntil = -1f;       // reached into an empty purse: say so until then
        readonly List<GameObject> m_PulledOut = new List<GameObject>();

        // the label over the purse while you hold it (what to do next)
        GameObject m_Label;
        CanvasGroup m_LabelGroup;
        TextMeshProUGUI m_LabelTitle, m_LabelCaption;
        static readonly Color k_LabelPanel = new Color(0.08f, 0.07f, 0.1f, 0.9f);

        static readonly Color k_VoidColour = Color.black;
        static readonly Color k_VoidHoverColour = new Color(0.1f, 0.02f, 0.16f, 1f);

        public bool isOpen => m_Open;
        /// <summary>Set while she's carrying it by its handle (it stands up).</summary>
        public bool carried { get; set; }
        /// <summary>True once it's been put back where she left it (it's locked there for good).</summary>
        public bool isReturned => m_PutBack.isLocked;
        /// <summary>True if it's where she left it: put back, or never moved.</summary>
        public bool isInPlace => m_PutBack.isInPlace;
        /// <summary>True once it's been picked up.</summary>
        public bool wasTaken => m_PutBack.wasTaken;
        /// <summary>How many things are still in the purse.</summary>
        public int remaining => Mathf.Max(0, m_Contents.Count - m_Next);

        /// <summary>
        /// Called by whatever makes the purse: its flap (hinged on its local x axis), the void's
        /// material, what's inside, and the font for any writing on those things.
        /// </summary>
        public void Setup(Transform flap, Material voidMaterial, IEnumerable<Item> contents, float worldScale, TMP_FontAsset font = null,
                          float itemSize = 1f)
        {
            m_ItemSize = itemSize;
            m_Flap = flap;
            m_Void = voidMaterial;
            m_Font = font;
            m_Contents.Clear();
            if (contents != null)
                foreach (var item in contents)
                    if (item != null && item.isValid)
                        m_Contents.Add(item);
            m_WorldScale = worldScale;
            m_PutBack.Setup(worldScale, PropMeshes.purseBounds.center, font);
            m_PutBack.SetLabels("HER PURSE", "to hang it back on her chair", "", 0.36f);
            // let go of, it's set down on the table (never falls off it); when it has to be moved
            // onto the table, it stands up facing you
            m_PutBack.SetParkFacing(true);
            m_PutBack.SetStayOnTable(true);
            m_PutBack.AddGlow(GetComponent<MeshFilter>(), k_OutlineWidth);
        }

        /// <summary>
        /// Its carry handle (hinged on its local x axis), and how far back it leans while the purse
        /// is hanging where she left it (hooked over the back of her chair), in degrees.
        /// </summary>
        public void SetHandle(Transform handle, float hangTilt)
        {
            m_Handle = handle;
            m_HangTilt = hangTilt;
            m_HandleTilt = m_PutBack.isAtHome ? hangTilt : 0f;
            PoseHandle();
        }

        /// <summary>
        /// Where she left it: putting it back here locks it in place. With <paramref name="hung"/>,
        /// it's held there (hanging on her chair) rather than resting on something, until it's taken.
        /// </summary>
        public void SetHome(Vector3 position, Quaternion rotation, bool hung = false)
        {
            m_PutBack.SetHome(position, rotation, hung);
            if (hung)
            {
                m_HandleTilt = m_HangTilt;
                PoseHandle();
            }
        }

        /// <summary>Whether it can be picked up (only once she's left the table). While it can, it glows.</summary>
        public void SetAvailable(bool available) => m_PutBack.SetAvailable(available);

        /// <summary>Whether to show the little labels (HER PURSE, PUT IT BACK) over where it goes.</summary>
        public void SetHints(bool show) => m_PutBack.SetHints(show);

        /// <summary>
        /// How long (seconds) you have to keep pointing it at her chair before letting go puts it
        /// back. Stops it going back by accident.
        /// </summary>
        public void SetPutBackHold(float seconds) => m_PutBack.SetPutBackHold(seconds);

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_PutBack = GetComponent<PutBack>();
            m_Grab.activated.AddListener(OnActivated);
            m_Grab.selectEntered.AddListener(OnGrabbed);
            // once it's back (it shuts itself as it goes), what was taken out of it is gone
            m_PutBack.putBack += OnPutBack;

            // One hand holds it, the other reaches in: while it's in a hand, no other hand can take
            // hold of it. Otherwise a hand gripping at its mouth for what's coming out (which can't be
            // taken until it's all the way out) takes hold of the purse too, and then letting go with
            // the first hand doesn't put it back or set it down, as the other hand still has it.
            m_Grab.hoverFilters.Add(new XRHoverFilterDelegate((hand, _) => IsFreeFor(hand)));
            m_Grab.selectFilters.Add(new XRSelectFilterDelegate((hand, _) => IsFreeFor(hand)));

            // A hand going for it measures how close it is from its opening, not from its bottom
            // (where its origin is), so it's the purse you pick up, not something taken out of it
            // that's hanging over it or lying on it. (Only for choosing what a hand takes: once
            // taken, it's held wherever it was grabbed.)
            var grabPoint = new GameObject("Grab Point").transform;
            grabPoint.SetParent(transform, false);
            grabPoint.localPosition = PropMeshes.purseOpening;
            m_Grab.attachTransform = grabPoint;
        }

        // nobody's holding it, or this hand already is
        bool IsFreeFor(IXRInteractor hand)
        {
            if (!m_Grab.isSelected)
                return true;
            var holders = m_Grab.interactorsSelecting;
            for (int i = 0; i < holders.Count; i++)
                if (ReferenceEquals(holders[i], hand))
                    return true;
            return false;
        }

        void OnDestroy()
        {
            if (m_Grab != null)
            {
                m_Grab.activated.RemoveListener(OnActivated);
                m_Grab.selectEntered.RemoveListener(OnGrabbed);
            }
            if (m_PutBack != null)
                m_PutBack.putBack -= OnPutBack;
            if (m_Label != null)
                Destroy(m_Label);
        }

        // picking it up opens it: that's what you took it for
        void OnGrabbed(SelectEnterEventArgs args)
        {
            if (!m_Open && !m_PutBack.isLocked && m_PutBack.isAvailable)
                SetOpen(true);
        }

        void OnPutBack(XRBaseInputInteractor hand)
        {
            SetOpen(false);
            SetVoidLit(false);
            foreach (var item in m_PulledOut)
                if (item != null)
                    StartCoroutine(Vanish(item));
            m_PulledOut.Clear();
        }

        // something taken out shrinks away to nothing
        static IEnumerator Vanish(GameObject item)
        {
            foreach (var c in item.GetComponentsInChildren<Collider>())
                c.enabled = false;
            if (item.TryGetComponent(out XRGrabInteractable grab))
                grab.enabled = false;
            if (item.TryGetComponent(out Rigidbody rb))
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
            }
            var scale = item.transform.localScale;
            const float duration = 0.3f;
            for (float t = 0f; t < duration && item != null; t += Time.deltaTime)
            {
                item.transform.localScale = scale * (1f - Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            if (item != null)
                Destroy(item);
        }

        // the trigger of a hand holding the purse opens or closes it
        void OnActivated(ActivateEventArgs args) => SetOpen(!m_Open);

        public void SetOpen(bool open)
        {
            if (open != m_Open)
                GameSound.Event(open ? "purse_open" : "purse_close", "her_purse");
            m_Open = open;
        }

        Vector3 Mouth => transform.TransformPoint(PropMeshes.purseOpening);

        void Update()
        {
            // the flap swings open or shut
            float target = m_Open ? 1f : 0f;
            m_OpenAmount = Mathf.MoveTowards(m_OpenAmount, target, Time.deltaTime / k_OpenTime);
            if (m_Flap != null)
                m_Flap.localRotation = Quaternion.Euler(-k_OpenAngle * Mathf.SmoothStep(0f, 1f, m_OpenAmount), 0f, 0f);

            // the handle stands up to be carried, and leans back over her chair while it hangs there
            bool hanging = m_PutBack.isAtHome && !m_Grab.isSelected && !carried;
            float tilt = hanging ? m_HangTilt : 0f;
            m_HandleTilt = Mathf.MoveTowards(m_HandleTilt, tilt, Mathf.Max(1f, m_HangTilt) / k_HandleSwingTime * Time.deltaTime);
            PoseHandle();
            UpdateLabel();

            // It's searched in your hand. Sitting on her chair or the table, a hand at its mouth is
            // picking it up, not reaching in: its trigger mustn't pop the next thing out (which then
            // hangs right where your hand is, and is what that hand grabs instead of the purse).
            if (m_PutBack.isLocked || !m_PutBack.isAvailable || !m_Grab.isSelected)
            {
                m_HandInside = false;
                SetVoidLit(false);
                return;
            }

            // a hand that isn't holding the purse, put into its mouth, takes the next thing out
            // when its trigger is pulled (one thing per pull)
            m_Hands ??= FindObjectsByType<XRBaseInputInteractor>(FindObjectsInactive.Include);
            var mouth = Mouth;
            float reach = k_Reach * m_WorldScale;
            bool hovered = false, pressed = false;
            foreach (var hand in m_Hands)
            {
                if (hand == null || !hand.isActiveAndEnabled || IsHolding(hand))
                    continue;
                if ((hand.transform.position - mouth).sqrMagnitude > reach * reach)
                    continue;
                hovered = true;
                pressed |= hand.activateInput.ReadWasPerformedThisFrame();
            }
            bool ready = m_Open && m_OpenAmount > 0.9f;
            m_HandInside = hovered && ready;
            if (pressed)
            {
                if (!m_Open)
                    SetOpen(true);
                else if (ready)
                {
                    if (remaining > 0)
                        TakeOut();
                    else
                        m_EmptyUntil = Time.time + 2.5f;
                }
            }
            SetVoidLit(hovered && ready);
        }

        // ------------------------------------------------------------------ the label over it

        void UpdateLabel()
        {
            string title = null, caption = null;
            if (m_Grab.isSelected && m_PutBack.isAvailable && !m_PutBack.isLocked)
            {
                if (!m_Open)
                {
                    title = "OPEN IT";
                    caption = "pull the trigger";
                }
                else if (Time.time < m_EmptyUntil)
                {
                    title = "THAT'S EVERYTHING";
                    caption = "now put it back";
                }
                else if (m_Hanging)
                {
                    title = "TAKE IT";
                    caption = "grab it with your other hand";
                }
                else if (m_HandInside && remaining > 0 && !m_Emerging)
                {
                    title = "PULL THE TRIGGER";
                    caption = "to take something out";
                }
                else if (m_Next == 0 && remaining > 0)
                {
                    title = "REACH IN";
                    caption = "put your other hand inside";
                }
            }

            if (title == null && m_Label == null)
                return;
            if (m_Label == null)
                BuildLabel();
            float alpha = Mathf.MoveTowards(m_LabelGroup.alpha, title != null ? 1f : 0f, Time.deltaTime * 5f);
            m_LabelGroup.alpha = alpha;
            m_Label.SetActive(alpha > 0.001f);
            if (alpha <= 0.001f)
                return;
            if (title != null)
            {
                m_LabelTitle.text = title;
                m_LabelCaption.text = caption ?? "";
            }

            // just over its opening, turned to face you
            var position = Mouth + Vector3.up * (0.09f * m_WorldScale);
            m_Label.transform.position = position;
            var cam = Camera.main;
            if (cam != null)
            {
                var away = position - cam.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 1e-6f)
                    m_Label.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
        }

        void BuildLabel()
        {
            // 1 canvas unit = 1 real millimetre: small, as it's right in front of you
            m_Label = new GameObject($"{name} (what to do)", typeof(RectTransform));
            var root = (RectTransform)m_Label.transform;
            root.sizeDelta = new Vector2(150f, 44f);
            root.pivot = new Vector2(0.5f, 0f);
            root.localScale = Vector3.one * (0.001f * m_WorldScale);
            var canvas = m_Label.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            m_LabelGroup = m_Label.AddComponent<CanvasGroup>();
            m_LabelGroup.alpha = 0f;
            m_LabelGroup.interactable = m_LabelGroup.blocksRaycasts = false;

            var panel = UI.UIFactory.Image("Panel", root, UI.UIShapes.Rounded, k_LabelPanel, 12f).rectTransform;
            UI.UIFactory.Stretch(panel);

            m_LabelTitle = UI.UIFactory.Text("Title", panel, "", m_Font, 18f, new Color(1f, 0.86f, 0.55f), TextAlignmentOptions.Center);
            m_LabelTitle.fontStyle = FontStyles.Bold;
            m_LabelTitle.characterSpacing = 4f;
            m_LabelTitle.textWrappingMode = TextWrappingModes.NoWrap;
            m_LabelTitle.enableAutoSizing = true;
            m_LabelTitle.fontSizeMin = 10f;
            m_LabelTitle.fontSizeMax = 18f;
            var titleRect = m_LabelTitle.rectTransform;
            UI.UIFactory.Stretch(titleRect, 8f, 8f, 3f, 0f);
            titleRect.anchorMin = new Vector2(0f, 0.42f);

            m_LabelCaption = UI.UIFactory.Text("Caption", panel, "", m_Font, 10f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Center);
            m_LabelCaption.textWrappingMode = TextWrappingModes.NoWrap;
            m_LabelCaption.enableAutoSizing = true;
            m_LabelCaption.fontSizeMin = 7f;
            m_LabelCaption.fontSizeMax = 10f;
            var captionRect = m_LabelCaption.rectTransform;
            UI.UIFactory.Stretch(captionRect, 8f, 8f, 0f, 5f);
            captionRect.anchorMax = new Vector2(1f, 0.42f);
        }

        void PoseHandle()
        {
            if (m_Handle != null)
                m_Handle.localRotation = Quaternion.Euler(-m_HandleTilt, 0f, 0f);
        }

        // the hand holding it (any of that hand's interactors, so it can't reach into the purse it's holding)
        bool IsHolding(XRBaseInputInteractor hand)
        {
            var holders = m_Grab.interactorsSelecting;
            for (int i = 0; i < holders.Count; i++)
            {
                if (ReferenceEquals(holders[i], hand))
                    return true;
                if (holders[i].handedness != InteractorHandedness.None && holders[i].handedness == hand.handedness)
                    return true;
            }
            return false;
        }

        void SetVoidLit(bool hovered)
        {
            if (hovered == m_VoidLit || m_Void == null)
                return;
            m_VoidLit = hovered;
            m_Void.color = hovered ? k_VoidHoverColour : k_VoidColour;
            m_Void.SetColor("_BaseColor", m_Void.color);
        }

        void TakeOut()
        {
            if (m_Emerging || m_Next >= m_Contents.Count)
                return;
            StartCoroutine(Emerge(m_Contents[m_Next++]));
        }

        // The item rises up out of the void, growing to full size, then hangs there to be taken.
        IEnumerator Emerge(Item item)
        {
            m_Emerging = true;
            GameSound.Event("purse_item_out", "her_purse");
            GameObject go;
            if (item.kind == PurseItems.Kind.Prefab)
            {
                var facing = Quaternion.LookRotation(Flat(transform.forward), Vector3.up);
                go = Instantiate(item.prefab, Mouth, facing * item.prefab.transform.rotation);
                go.name = $"{item.prefab.name} (from her purse)";
            }
            else
            {
                go = PurseItems.Create(item.kind, item.text, m_WorldScale, m_Font, m_ItemSize);
                if (go == null)
                {
                    m_Emerging = false;
                    yield break;
                }
                // flat things come out standing on edge, face toward you; others upright
                var cam = Camera.main;
                var toYou = Flat(cam != null ? cam.transform.position - Mouth : -transform.forward);
                var rotation = PurseItems.IsFlat(item.kind)
                    ? Quaternion.LookRotation(Vector3.up, toYou)
                    : Quaternion.LookRotation(-toYou, Vector3.up);
                go.transform.SetPositionAndRotation(Mouth, rotation);
            }
            m_PulledOut.Add(go);
            var fullScale = go.transform.localScale;

            var colliders = AddColliders(go);
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null)
                rb = go.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(0.01f, item.mass);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null)
                grab = DateScenePhysics.MakeHoldable(go, m_WorldScale);
            grab.forceGravityOnDetach = true;
            if (item.breakable && !go.TryGetComponent(out Breakable _))
                go.AddComponent<Breakable>();

            // measure it, then shrink it into the mouth
            var bounds = WorldBounds(go);
            var centreOffset = bounds.center - go.transform.position;
            float height = bounds.size.y;
            foreach (var c in colliders)
                c.enabled = false;
            rb.isKinematic = true;

            for (float t = 0f; t < k_EmergeTime && go != null; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / k_EmergeTime);
                float size = Mathf.Lerp(0.12f, 1f, k);
                go.transform.localScale = fullScale * size;
                // its middle rises from inside the purse to a little above the mouth
                var centre = Mouth + transform.up * Mathf.Lerp(-0.2f * height, 0.5f * height + 0.04f * m_WorldScale, k);
                go.transform.position = centre - centreOffset * size;
                yield return null;
            }
            m_Emerging = false;
            if (go == null)
                yield break;
            go.transform.localScale = fullScale;

            // hang in the air (barely drifting) until it's taken, or for a few seconds, then drop
            foreach (var c in colliders)
                c.enabled = true;
            if (go.GetComponent<DropSound>() == null)
                DropSound.AddTo(go, m_WorldScale);
            rb.isKinematic = false;
            rb.useGravity = false;
            rb.linearDamping = 10f;
            rb.angularDamping = 10f;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            bool taken = false;
            void OnTaken(SelectEnterEventArgs _) => taken = true;
            grab.selectEntered.AddListener(OnTaken);
            m_Hanging = true;
            for (float t = 0f; t < k_HangTime && !taken && go != null; t += Time.deltaTime)
                yield return null;
            m_Hanging = false;
            if (grab != null)
                grab.selectEntered.RemoveListener(OnTaken);
            if (rb != null)
            {
                rb.linearDamping = 0f;
                rb.angularDamping = 0.05f;
                if (!taken)
                    rb.useGravity = true;
            }
        }

        // The restaurant's models have no colliders: give each of its meshes one.
        static List<Collider> AddColliders(GameObject go)
        {
            var colliders = new List<Collider>(go.GetComponentsInChildren<Collider>());
            if (colliders.Count > 0)
                return colliders;
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;
                if (mesh.isReadable)
                {
                    var mc = filter.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    mc.convex = true;
                    colliders.Add(mc);
                }
                else
                {
                    var box = filter.gameObject.AddComponent<BoxCollider>();
                    box.center = mesh.bounds.center;
                    box.size = mesh.bounds.size;
                    colliders.Add(box);
                }
            }
            return colliders;
        }

        static Bounds WorldBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers)
                b.Encapsulate(r.bounds);
            return b;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward;
        }
    }
}
