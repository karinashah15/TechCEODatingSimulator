using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Simple models, built in code, for props the restaurant pack doesn't have: her purse and her
    /// phone. Sizes are in real-world metres with the pivot at the bottom centre, so scale the
    /// object by the world scale (4.255) to fit the restaurant.
    /// </summary>
    public static class PropMeshes
    {
        // ------------------------------------------------------------------ purse

        const float k_PurseBottomWidth = 0.27f, k_PurseTopWidth = 0.23f;
        const float k_PurseBottomDepth = 0.095f, k_PurseTopDepth = 0.075f;
        const float k_PurseHeight = 0.17f;

        static Mesh s_Purse;
        static Mesh s_Phone;
        static Shader s_Lit;

        /// <summary>Bounds of the purse's body (the handle sticks up above it), for its collider.</summary>
        public static Bounds purseBounds => new Bounds(new Vector3(0f, k_PurseHeight * 0.5f, 0f),
            new Vector3(k_PurseBottomWidth, k_PurseHeight, k_PurseBottomDepth));

        // the flap is a little narrower than the bag, and reaches this far down the front
        const float k_FlapHalfWidth = 0.109f, k_FlapDrop = 0.068f;
        // the handle rises from the bag's sides, just below the top, and arches over
        const float k_HandleSpan = 0.122f, k_HandleBase = 0.025f, k_HandleRise = 0.1f;

        static Mesh s_PurseFlap;

        /// <summary>The middle of the purse's mouth (its top), in the purse's own space (metres).</summary>
        public static Vector3 purseOpening => new Vector3(0f, k_PurseHeight, 0f);

        /// <summary>Where the flap's hinge sits (the top back edge), in the purse's own space.</summary>
        public static Vector3 purseHinge => new Vector3(0f, k_PurseHeight, -k_PurseTopDepth * 0.5f);

        /// <summary>
        /// A structured handbag without its flap (see <see cref="PurseFlap"/>): leather body, its
        /// mouth (a black void across the top), and a carry handle with metal fittings
        /// (4 submeshes: leather, trim, metal, void).
        /// </summary>
        public static Mesh Purse()
        {
            if (s_Purse != null)
                return s_Purse;
            var b = new Builder(4);

            // body: slightly narrower and shallower at the top
            float bw = k_PurseBottomWidth * 0.5f, tw = k_PurseTopWidth * 0.5f;
            float bd = k_PurseBottomDepth * 0.5f, td = k_PurseTopDepth * 0.5f, h = k_PurseHeight;
            b.Hull(0,
                new Vector3(-bw, 0f, -bd), new Vector3(bw, 0f, -bd), new Vector3(bw, 0f, bd), new Vector3(-bw, 0f, bd),
                new Vector3(-tw, h, -td), new Vector3(tw, h, -td), new Vector3(tw, h, td), new Vector3(-tw, h, td));

            // the mouth: nothing but black inside a thin leather rim
            const float rim = 0.008f;
            b.Face(3, Vector3.up, new[]
            {
                new Vector3(-tw + rim, h + 0.0003f, -td + rim), new Vector3(tw - rim, h + 0.0003f, -td + rim),
                new Vector3(tw - rim, h + 0.0003f, td - rim), new Vector3(-tw + rim, h + 0.0003f, td - rim),
            });

            // the fittings the handle (see PurseHandle) swings on
            float baseY = h - k_HandleBase;
            b.Box(2, new Vector3(-k_HandleSpan + 0.001f, baseY, 0f), new Vector3(0.007f, 0.015f, 0.017f));
            b.Box(2, new Vector3(k_HandleSpan - 0.001f, baseY, 0f), new Vector3(0.007f, 0.015f, 0.017f));

            s_Purse = b.Build("Her Purse");
            return s_Purse;
        }

        static Mesh s_PurseHandle;
        const float k_HandleTube = 0.0065f;

        /// <summary>Where the handle swings (through its two fittings), in the purse's own space.</summary>
        public static Vector3 purseHandlePivot => new Vector3(0f, k_PurseHeight - k_HandleBase, 0f);

        /// <summary>The middle of the top of the handle, in the handle's own space (around its pivot).</summary>
        public static Vector3 purseHandleTop => new Vector3(0f, k_HandleBase + k_HandleRise, 0f);

        /// <summary>A generous box around the handle, in its own space, for its collider (easy to take hold of).</summary>
        public static Bounds purseHandleBounds => new Bounds(new Vector3(0f, (k_HandleBase + k_HandleRise) * 0.5f + 0.01f, 0f),
            new Vector3(2f * k_HandleSpan + 0.02f, k_HandleBase + k_HandleRise + 0.01f, 0.05f));

        /// <summary>
        /// The purse's carry handle, built around its pivot (see <see cref="purseHandlePivot"/>) so
        /// it can swing back and forth: up for carrying, or hooked over the back of a chair.
        /// One submesh (trim leather).
        /// </summary>
        public static Mesh PurseHandle()
        {
            if (s_PurseHandle != null)
                return s_PurseHandle;
            var b = new Builder(1);
            // rises from the sides and arches over, clear of the flap when it's open
            const int segments = 18, sides = 8;
            var centres = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * i / segments;
                centres[i] = new Vector3(-k_HandleSpan * Mathf.Cos(a), (k_HandleBase + k_HandleRise) * Mathf.Sin(a), 0f);
            }
            b.Tube(0, centres, k_HandleTube, sides);
            s_PurseHandle = b.Build("Her Purse Handle");
            return s_PurseHandle;
        }

        /// <summary>
        /// A flat colour drawn only on the far side of a mesh. Put it on a slightly enlarged copy of
        /// a model and it shows as a glowing outline around it.
        /// </summary>
        public static Material Outline(Color color)
        {
            var m = Unlit(color);
            // URP Unlit's "Render Face" setting: draw back faces only
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
            return m;
        }

        /// <summary>
        /// The purse's flap, built around its hinge (the top back edge) so it opens by turning
        /// about its local x axis: a top panel over the mouth, a front panel down the face, and
        /// a gold clasp (2 submeshes: trim, metal).
        /// </summary>
        public static Mesh PurseFlap()
        {
            if (s_PurseFlap != null)
                return s_PurseFlap;
            var b = new Builder(2);
            float bd = k_PurseBottomDepth * 0.5f, td = k_PurseTopDepth * 0.5f, h = k_PurseHeight;
            const float thick = 0.004f, lift = 0.0007f;
            float fw = k_FlapHalfWidth;
            // the front of the bag, measured from the hinge (z) at a height below the top (y <= 0)
            float FrontZ(float y) => Mathf.Lerp(bd, td, (h + y) / h) + td;
            float front = FrontZ(0f) + lift + thick;

            // top panel, lying over the mouth
            b.Hull(0,
                new Vector3(-fw, lift, -0.002f), new Vector3(fw, lift, -0.002f), new Vector3(fw, lift, front), new Vector3(-fw, lift, front),
                new Vector3(-fw, lift + thick, -0.002f), new Vector3(fw, lift + thick, -0.002f), new Vector3(fw, lift + thick, front), new Vector3(-fw, lift + thick, front));

            // front panel, following the slope of the bag's face
            float y0 = lift + thick, y1 = -k_FlapDrop;
            float z0 = FrontZ(0f) + lift, z1 = FrontZ(y1) + lift;
            b.Hull(0,
                new Vector3(-fw, y1, z1), new Vector3(fw, y1, z1), new Vector3(fw, y1, z1 + thick), new Vector3(-fw, y1, z1 + thick),
                new Vector3(-fw, y0, z0), new Vector3(fw, y0, z0), new Vector3(fw, y0, z0 + thick), new Vector3(-fw, y0, z0 + thick));

            // clasp near the bottom of the flap
            b.Box(1, new Vector3(0f, y1 + 0.011f, z1 + thick + 0.003f), new Vector3(0.032f, 0.02f, 0.006f));

            s_PurseFlap = b.Build("Her Purse Flap");
            return s_PurseFlap;
        }

        /// <summary>Materials for <see cref="Purse"/>: leather, trim, metal, and the black of its mouth.</summary>
        public static Material[] PurseMaterials(Color leather)
        {
            Color.RGBToHSV(leather, out float hue, out float sat, out float val);
            var trim = Color.HSVToRGB(hue, sat, val * 0.62f);
            return new[]
            {
                Lit(leather, 0.42f, 0f),
                Lit(trim, 0.5f, 0f),
                Lit(new Color(0.86f, 0.68f, 0.32f), 0.78f, 1f),
                Unlit(Color.black),
            };
        }

        /// <summary>Materials for <see cref="PurseFlap"/>: trim leather and metal.</summary>
        public static Material[] PurseFlapMaterials(Color leather)
        {
            var body = PurseMaterials(leather);
            return new[] { body[1], body[2] };
        }

        /// <summary>A flat, unlit colour (no shading at all, e.g. a black void).</summary>
        public static Material Unlit(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                return Lit(color, 0f, 0f);
            var m = new Material(shader) { color = color };
            m.SetColor("_BaseColor", color);
            return m;
        }

        // ------------------------------------------------------------------ phone

        const float k_PhoneWidth = 0.0715f, k_PhoneLength = 0.1475f, k_PhoneThickness = 0.0083f;
        const float k_PhoneCorner = 0.0105f, k_PhoneBevel = 0.0009f, k_Bezel = 0.0019f;
        const int k_CornerSteps = 6;

        static Mesh s_PhoneScreen;

        /// <summary>Bounds of the phone, for its collider.</summary>
        public static Bounds phoneBounds => new Bounds(new Vector3(0f, k_PhoneThickness * 0.5f, 0f),
            new Vector3(k_PhoneWidth, k_PhoneThickness, k_PhoneLength));

        /// <summary>Size of the phone's display (x across, z along), in metres.</summary>
        public static Vector2 phoneScreenSize => new Vector2(k_PhoneWidth - 2f * k_Bezel, k_PhoneLength - 2f * k_Bezel);

        /// <summary>Height of the display's surface above the bottom of the phone, in metres.</summary>
        public static float phoneScreenHeight => k_PhoneThickness + 0.00012f;

        /// <summary>
        /// A smartphone lying screen-up with its top toward +z: rounded corners, softened edges,
        /// a metal frame band with side buttons, and a glass front (3 submeshes: frame, back, glass).
        /// Pair it with <see cref="PhoneScreen"/> for the display.
        /// </summary>
        public static Mesh Phone()
        {
            if (s_Phone != null)
                return s_Phone;
            var b = new Builder(3); // 0 frame, 1 back, 2 glass front
            float hx = k_PhoneWidth * 0.5f, hz = k_PhoneLength * 0.5f, h = k_PhoneThickness, bev = k_PhoneBevel;
            var inner = RoundedRect(hx - bev, hz - bev, k_PhoneCorner - bev, k_CornerSteps);
            var outer = RoundedRect(hx, hz, k_PhoneCorner, k_CornerSteps);

            b.Cap(1, inner, 0f, up: false);                 // back
            b.Loft(1, inner, 0f, outer, bev);               // back edge, softened
            b.Loft(0, outer, bev, outer, h - bev);          // metal band around the sides
            b.Loft(2, outer, h - bev, inner, h);            // front edge of the glass
            b.Cap(2, inner, h, up: true);                   // glass front (the display sits on it)

            // side buttons: power on the right, volume on the left
            b.Box(0, new Vector3(hx + 0.0005f, h * 0.5f, 0.022f), new Vector3(0.0012f, 0.0033f, 0.017f));
            b.Box(0, new Vector3(-hx - 0.0005f, h * 0.5f, 0.036f), new Vector3(0.0012f, 0.0033f, 0.011f));
            b.Box(0, new Vector3(-hx - 0.0005f, h * 0.5f, 0.021f), new Vector3(0.0012f, 0.0033f, 0.011f));

            s_Phone = b.Build("Her Phone");
            return s_Phone;
        }

        /// <summary>The phone's display: a rounded panel just above the glass, UV-mapped 0-1 across it (u right, v toward the top).</summary>
        public static Mesh PhoneScreen()
        {
            if (s_PhoneScreen != null)
                return s_PhoneScreen;
            var size = phoneScreenSize;
            var b = new Builder(1);
            b.Cap(0, RoundedRect(size.x * 0.5f, size.y * 0.5f, k_PhoneCorner - k_Bezel, k_CornerSteps), phoneScreenHeight, up: true);
            s_PhoneScreen = b.Build("Her Phone Screen", planarUV: true);
            return s_PhoneScreen;
        }

        public static Material[] PhoneMaterials() => new[]
        {
            Lit(new Color(0.55f, 0.53f, 0.56f), 0.82f, 1f),       // brushed metal frame
            Lit(new Color(0.16f, 0.15f, 0.2f), 0.75f, 0.1f),      // back glass
            Lit(new Color(0.01f, 0.01f, 0.012f), 0.96f, 0f),      // front glass
        };

        /// <summary>
        /// A lit display material showing a lock screen (wallpaper, camera cut-out, status icons
        /// and home bar); the time and date are drawn over it as text.
        /// </summary>
        public static Material PhoneScreenMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = shader != null ? new Material(shader) : Lit(Color.white, 0.9f, 0f);
            var texture = LockScreenTexture();
            m.mainTexture = texture;
            m.SetTexture("_BaseMap", texture);
            m.color = Color.white;
            m.SetColor("_BaseColor", Color.white);
            return m;
        }

        static Texture2D s_LockScreen;

        static Texture2D LockScreenTexture()
        {
            if (s_LockScreen != null)
                return s_LockScreen;
            const int w = 270, h = 560; // about the display's proportions
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Lock Screen", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            var top = new Color(0.13f, 0.08f, 0.32f);
            var mid = new Color(0.58f, 0.2f, 0.5f);
            var low = new Color(0.98f, 0.5f, 0.36f);
            for (int y = 0; y < h; y++)
            {
                float v = y / (h - 1f);
                var c = v > 0.5f ? Color.Lerp(mid, top, (v - 0.5f) * 2f) : Color.Lerp(low, mid, v * 2f);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (w - 1f);
                    // soft glows give the wallpaper some depth
                    float g1 = Glow(u, v, 0.25f, 0.68f, 0.32f) * 0.22f;
                    float g2 = Glow(u, v, 0.8f, 0.3f, 0.38f) * 0.18f;
                    var p = c + new Color(g1 + g2 * 0.9f, g1 * 0.5f + g2 * 0.6f, g1 * 0.9f + g2 * 0.3f);
                    px[y * w + x] = (Color32)p;
                }
            }
            float aspect = (float)h / w;
            // front camera cut-out
            Disc(px, w, h, 0.5f, 0.965f, 0.026f, aspect, new Color(0f, 0f, 0f, 1f));
            // status bar: signal bars on the left, battery on the right
            for (int i = 0; i < 4; i++)
                Rect(px, w, h, 0.09f + i * 0.028f, 0.958f, 0.016f, 0.004f + i * 0.0028f, new Color(1f, 1f, 1f, 0.92f), bottomAligned: true);
            Rect(px, w, h, 0.84f, 0.962f, 0.075f, 0.0125f, new Color(1f, 1f, 1f, 0.92f));
            Rect(px, w, h, 0.884f, 0.962f, 0.008f, 0.006f, new Color(1f, 1f, 1f, 0.7f));
            // home bar
            Rect(px, w, h, 0.5f, 0.022f, 0.34f, 0.0075f, new Color(1f, 1f, 1f, 0.9f));
            tex.SetPixels32(px);
            tex.Apply(true, true);
            s_LockScreen = tex;
            return tex;
        }

        static float Glow(float u, float v, float cu, float cv, float r)
        {
            float d = Mathf.Sqrt((u - cu) * (u - cu) + (v - cv) * (v - cv) * 0.5f) / r;
            return Mathf.Clamp01(1f - d * d);
        }

        // filled circle (radius in widths), anti-aliased over a pixel
        static void Disc(Color32[] px, int w, int h, float cu, float cv, float r, float aspect, Color col)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float du = x / (w - 1f) - cu, dv = (y / (h - 1f) - cv) * aspect;
                float d = (Mathf.Sqrt(du * du + dv * dv) - r) * w;
                if (d < 1f)
                    Over(px, y * w + x, col, Mathf.Clamp01(1f - d));
            }
        }

        // filled rectangle centred on (cu, cv), or standing on cv when bottomAligned; sizes in 0-1 of width / height
        static void Rect(Color32[] px, int w, int h, float cu, float cv, float sw, float sh, Color col, bool bottomAligned = false)
        {
            int x0 = Mathf.RoundToInt((cu - sw * 0.5f) * w), x1 = Mathf.RoundToInt((cu + sw * 0.5f) * w);
            int y0 = Mathf.RoundToInt((bottomAligned ? cv - 0.006f : cv - sh * 0.5f) * h);
            int y1 = Mathf.RoundToInt((bottomAligned ? cv - 0.006f + sh : cv + sh * 0.5f) * h);
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
            for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++)
                Over(px, y * w + x, col, 1f);
        }

        static void Over(Color32[] px, int i, Color col, float coverage)
        {
            Color under = px[i];
            float a = col.a * coverage;
            px[i] = (Color32)new Color(Mathf.Lerp(under.r, col.r, a), Mathf.Lerp(under.g, col.g, a), Mathf.Lerp(under.b, col.b, a), 1f);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>A plain lit material in the project's render pipeline (URP).</summary>
        public static Material Lit(Color color, float smoothness, float metallic)
        {
            if (s_Lit == null)
                s_Lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(s_Lit) { color = color };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        // corner points of a rounded rectangle in the XZ plane, going around clockwise seen from above
        internal static List<Vector2> RoundedRect(float halfX, float halfZ, float radius, int cornerSteps)
        {
            var points = new List<Vector2>();
            var corners = new[]
            {
                new Vector2(halfX - radius, halfZ - radius), new Vector2(halfX - radius, -halfZ + radius),
                new Vector2(-halfX + radius, -halfZ + radius), new Vector2(-halfX + radius, halfZ - radius),
            };
            for (int c = 0; c < 4; c++)
            {
                float start = Mathf.PI * 0.5f - c * Mathf.PI * 0.5f;
                for (int i = 0; i <= cornerSteps; i++)
                {
                    float a = start - Mathf.PI * 0.5f * i / cornerSteps;
                    points.Add(corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            }
            return points;
        }

        /// <summary>
        /// Collects flat-shaded faces into submeshes. Every face is turned to face outward from a
        /// reference point, so no face ends up inside-out.
        /// </summary>
        internal class Builder
        {
            readonly List<Vector3> m_Vertices = new List<Vector3>();
            readonly List<List<int>> m_Submeshes = new List<List<int>>();

            public Builder(int submeshes)
            {
                for (int i = 0; i < submeshes; i++)
                    m_Submeshes.Add(new List<int>());
            }

            /// <summary>A flat polygon, turned so its front faces along <paramref name="outward"/>.</summary>
            public void Face(int submesh, Vector3 outward, IList<Vector3> corners)
            {
                // Newell's method: a reliable normal for any polygon, even with near-straight runs
                var normal = Vector3.zero;
                for (int i = 0; i < corners.Count; i++)
                {
                    var a = corners[i];
                    var c = corners[(i + 1) % corners.Count];
                    normal += new Vector3((a.y - c.y) * (a.z + c.z), (a.z - c.z) * (a.x + c.x), (a.x - c.x) * (a.y + c.y));
                }
                // this points the same way as cross(b - a, c - a), the normal Unity gives a front face
                bool flip = Vector3.Dot(normal, outward) < 0f;
                int start = m_Vertices.Count;
                for (int i = 0; i < corners.Count; i++)
                    m_Vertices.Add(corners[flip ? corners.Count - 1 - i : i]);
                var tris = m_Submeshes[submesh];
                for (int i = 1; i + 1 < corners.Count; i++)
                {
                    tris.Add(start);
                    tris.Add(start + i);
                    tris.Add(start + i + 1);
                }
            }

            /// <summary>A six-sided solid from 4 bottom corners then the 4 matching top corners.</summary>
            public void Hull(int submesh, params Vector3[] c)
            {
                var centre = Vector3.zero;
                foreach (var p in c)
                    centre += p;
                centre /= c.Length;
                int[][] faces =
                {
                    new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 },
                    new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 },
                };
                foreach (var f in faces)
                {
                    var quad = new[] { c[f[0]], c[f[1]], c[f[2]], c[f[3]] };
                    var faceCentre = (quad[0] + quad[1] + quad[2] + quad[3]) * 0.25f;
                    Face(submesh, faceCentre - centre, quad);
                }
            }

            public void Box(int submesh, Vector3 centre, Vector3 size)
            {
                var e = size * 0.5f;
                Hull(submesh,
                    centre + new Vector3(-e.x, -e.y, -e.z), centre + new Vector3(e.x, -e.y, -e.z),
                    centre + new Vector3(e.x, -e.y, e.z), centre + new Vector3(-e.x, -e.y, e.z),
                    centre + new Vector3(-e.x, e.y, -e.z), centre + new Vector3(e.x, e.y, -e.z),
                    centre + new Vector3(e.x, e.y, e.z), centre + new Vector3(-e.x, e.y, e.z));
            }

            /// <summary>A round tube following a path of centre points.</summary>
            public void Tube(int submesh, IList<Vector3> path, float radius, int sides)
            {
                var rings = new Vector3[path.Count][];
                for (int i = 0; i < path.Count; i++)
                {
                    var along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    var side = Vector3.Cross(along, Vector3.forward).normalized;
                    if (side.sqrMagnitude < 1e-6f)
                        side = Vector3.Cross(along, Vector3.up).normalized;
                    var up = Vector3.Cross(side, along);
                    rings[i] = new Vector3[sides];
                    for (int s = 0; s < sides; s++)
                    {
                        float a = Mathf.PI * 2f * s / sides;
                        rings[i][s] = path[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius;
                    }
                }
                for (int i = 0; i + 1 < path.Count; i++)
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    var quad = new[] { rings[i][s], rings[i][n], rings[i + 1][n], rings[i + 1][s] };
                    var mid = (path[i] + path[i + 1]) * 0.5f;
                    Face(submesh, (quad[0] + quad[1] + quad[2] + quad[3]) * 0.25f - mid, quad);
                }
            }

            /// <summary>A flat cap over an outline in the XZ plane at height <paramref name="y"/>.</summary>
            public void Cap(int submesh, IList<Vector2> outline, float y, bool up)
            {
                var corners = new Vector3[outline.Count];
                for (int i = 0; i < outline.Count; i++)
                    corners[i] = new Vector3(outline[i].x, y, outline[i].y);
                Face(submesh, up ? Vector3.up : Vector3.down, corners);
            }

            /// <summary>
            /// The band joining outline <paramref name="a"/> at height <paramref name="ya"/> to outline
            /// <paramref name="b"/> at <paramref name="yb"/> (same number of points), facing outward.
            /// </summary>
            public void Loft(int submesh, IList<Vector2> a, float ya, IList<Vector2> b, float yb)
            {
                for (int i = 0; i < a.Count; i++)
                {
                    int j = (i + 1) % a.Count;
                    var quad = new[] { new Vector3(a[i].x, ya, a[i].y), new Vector3(a[j].x, ya, a[j].y), new Vector3(b[j].x, yb, b[j].y), new Vector3(b[i].x, yb, b[i].y) };
                    var mid = (a[i] + a[j] + b[i] + b[j]) * 0.25f;
                    Face(submesh, new Vector3(mid.x, 0f, mid.y), quad);
                }
            }

            public Mesh Build(string name, bool planarUV = false)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(m_Vertices);
                if (planarUV && m_Vertices.Count > 0)
                {
                    // map x and z across the mesh's extent to 0-1
                    var min = m_Vertices[0];
                    var max = m_Vertices[0];
                    foreach (var v in m_Vertices)
                    {
                        min = Vector3.Min(min, v);
                        max = Vector3.Max(max, v);
                    }
                    var uv = new List<Vector2>(m_Vertices.Count);
                    foreach (var v in m_Vertices)
                        uv.Add(new Vector2(Mathf.InverseLerp(min.x, max.x, v.x), Mathf.InverseLerp(min.z, max.z, v.z)));
                    mesh.SetUVs(0, uv);
                }
                mesh.subMeshCount = m_Submeshes.Count;
                for (int i = 0; i < m_Submeshes.Count; i++)
                    mesh.SetTriangles(m_Submeshes[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
