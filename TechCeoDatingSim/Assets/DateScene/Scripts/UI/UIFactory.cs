using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>Small helpers for building uGUI hierarchies from code.</summary>
    public static class UIFactory
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color color, float cornerRadius = 0f)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                img.type = UnityEngine.UI.Image.Type.Sliced;
                if (cornerRadius > 0f)
                    img.pixelsPerUnitMultiplier = UIShapes.CornerMultiplier(cornerRadius);
            }
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, TMP_FontAsset font, float size,
            Color color, TextAlignmentOptions alignment)
        {
            var tmp = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
                tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Anchors to the top edge, full width with side insets, at a fixed height.</summary>
        public static void TopBar(RectTransform rt, float top, float height, float sideInset = 0f)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -top);
            rt.sizeDelta = new Vector2(-2f * sideInset, height);
        }

        /// <summary>
        /// Places a world-space panel relative to the player's head, using the seat's facing (the
        /// XR Origin's forward) so it lands in the same spot however the head is turned, and
        /// angles it to face the head. Offsets are in real-world metres.
        /// </summary>
        public static void PlaceBesideSeat(Transform panel, Canvas canvas, float forward, float right, float up, float worldScale)
        {
            var cam = Camera.main;
            if (canvas != null && canvas.worldCamera == null)
                canvas.worldCamera = cam;
            if (cam == null)
                return;
            PlaceBesideSeatFrom(panel, cam.transform.position, forward, right, up, worldScale);
        }

        static Vector3 s_AnchorHead;
        static bool s_HasAnchor;
        static int s_AnchorVersion;
        static int s_AnchorFrame = -1;

        /// <summary>
        /// Where your head was the last time the panels that share it were placed: it only moves on
        /// once your head has moved more than <paramref name="replace"/> real metres from it. Panels
        /// placed from it (with <see cref="PlaceBesideSeatFrom"/>) stay lined up with each other, as
        /// they all move at once. Returns a number that changes whenever it moves: place again then.
        /// </summary>
        public static int SharedSeatAnchor(float worldScale, out Vector3 head, float replace = 0.3f)
        {
            var cam = Camera.main;
            if (cam != null && Time.frameCount != s_AnchorFrame)
            {
                s_AnchorFrame = Time.frameCount;
                var now = cam.transform.position;
                float limit = replace * worldScale;
                if (!s_HasAnchor || (now - s_AnchorHead).sqrMagnitude > limit * limit)
                {
                    s_AnchorHead = now;
                    s_HasAnchor = true;
                    s_AnchorVersion++;
                }
            }
            head = s_AnchorHead;
            return s_AnchorVersion;
        }

        /// <summary>Like <see cref="PlaceBesideSeat"/>, from a given head position.</summary>
        public static void PlaceBesideSeatFrom(Transform panel, Vector3 head, float forward, float right, float up, float worldScale)
        {
            var cam = Camera.main;
            Vector3 facing;
            var seated = SeatedPlay.instance;
            if (seated != null && seated.seatForward.sqrMagnitude > 0.5f)
            {
                facing = seated.seatForward;
            }
            else
            {
                var origin = Object.FindAnyObjectByType<XROrigin>();
                facing = origin != null ? origin.transform.forward : cam != null ? cam.transform.forward : Vector3.forward;
            }
            facing = Vector3.ProjectOnPlane(facing, Vector3.up).normalized;
            var rightDir = Vector3.Cross(Vector3.up, facing);

            var position = head + (facing * forward + rightDir * right + Vector3.up * up) * worldScale;
            panel.SetPositionAndRotation(position, Quaternion.LookRotation(position - head, Vector3.up));
        }

        /// <summary>
        /// Lifts a world-space panel (e.g. one just placed with <see cref="PlaceBesideSeat"/>) so its
        /// bottom edge is at least <paramref name="clearance"/> real metres above the table under it
        /// (clear of the plates and glasses), turning it to keep facing your head. Panels that aren't
        /// over the table, or are already clear of it, aren't moved. It's never lifted more than
        /// <paramref name="maxLift"/> real metres.
        /// </summary>
        public static void KeepAboveTable(Transform panel, float clearance, float worldScale, float maxLift = 0.35f)
        {
            if (!(panel is RectTransform rt))
                return;
            var cam = Camera.main;
            var you = cam != null ? cam.transform.root : null;
            var corners = new Vector3[4];
            // twice: turning it to face you again moves its bottom edge a little
            for (int pass = 0; pass < 2; pass++)
            {
                rt.GetWorldCorners(corners); // bottom left, top left, top right, bottom right
                float bottom = Mathf.Min(corners[0].y, corners[3].y);
                float above = Mathf.Max(corners[1].y, corners[2].y);
                float surface = float.NegativeInfinity;
                for (int i = 0; i <= 6; i++)
                {
                    var p = Vector3.Lerp(corners[0], corners[3], i / 6f);
                    var from = new Vector3(p.x, above, p.z);
                    foreach (var hit in Physics.RaycastAll(from, Vector3.down, above - bottom + 1.5f * worldScale,
                                                           Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        // the table itself: not the props on it, and not you
                        if (hit.collider.attachedRigidbody != null)
                            continue;
                        if (you != null && hit.collider.transform.root == you)
                            continue;
                        surface = Mathf.Max(surface, hit.point.y);
                    }
                }
                if (float.IsNegativeInfinity(surface))
                    return;
                float lift = Mathf.Min(surface + clearance * worldScale - bottom, maxLift * worldScale);
                if (lift <= 0.001f)
                    return;
                maxLift -= lift / worldScale;
                rt.position += Vector3.up * lift;
                if (cam != null)
                    rt.rotation = Quaternion.LookRotation(rt.position - cam.transform.position, Vector3.up);
            }
        }

        public static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c.a = alpha;
            return c;
        }
    }
}
