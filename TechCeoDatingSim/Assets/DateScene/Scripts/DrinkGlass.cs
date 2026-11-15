using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// A glass that can be filled from a <see cref="Pourer"/> bottle. The glass is made clear (a
    /// lightly tinted see-through glass, so you can see what's in it), and what's in it is shaped
    /// to the inside of the glass (its bowl, for a glass on a stem), rising as it fills. Tip it
    /// over and it spills out; tip it at your mouth and you drink it. Added to the glasses on the
    /// table by <see cref="TableProp"/>.
    /// </summary>
    public class DrinkGlass : MonoBehaviour
    {
        // tipped further than this (degrees from upright) and it pours out
        const float k_SpillAngle = 70f;
        // tipped this far near your mouth and you drink
        const float k_DrinkAngle = 30f;
        const float k_DrinkReach = 0.16f;   // real metres from your head
        const float k_DrinkRate = 0.2f;     // of a glass per second
        const float k_SpillRate = 1.5f;
        const int k_Bins = 24;              // the glass's shape, measured in this many slices up its height
        const int k_Sides = 20;

        /// <summary>Every glass in the scene (what a bottle can pour into).</summary>
        public static readonly List<DrinkGlass> all = new List<DrinkGlass>();

        float m_WorldScale = 4.255f;
        float m_Fill;
        float m_ShownFill = -1f;
        Color m_Colour;
        Vector2 m_Centre;                   // the glass's middle, across (x, z in its own space)
        float m_Bottom, m_Top;              // the inside, as heights in the glass's own space
        float m_MinY, m_BinHeight;
        float[] m_Radius;                   // the inside's radius in each slice (its own space)
        Transform m_Drink;
        Mesh m_Mesh;
        bool m_Ready;

        // shared by every glass and never destroyed: a broken glass's shards go on using its material
        static Material s_Glass, s_Drink;

        /// <summary>How full it is, 0 (empty) to 1 (full).</summary>
        public float fill => m_Fill;
        /// <summary>Upright enough to pour into.</summary>
        public bool upright => Vector3.Angle(transform.up, Vector3.up) < 45f;
        /// <summary>The middle of its rim, in the world.</summary>
        public Vector3 rimCentre => transform.TransformPoint(new Vector3(m_Centre.x, m_Top, m_Centre.y));
        /// <summary>How far across its opening a stream still goes in (world units).</summary>
        public float rimRadius => RadiusAt(m_Top) * (transform.lossyScale.x + transform.lossyScale.z) * 0.5f;

        public void Setup(float worldScale) => m_WorldScale = worldScale;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void Start()
        {
            if (!Measure())
                return;
            MakeClear();

            var drink = new GameObject("Drink");
            drink.transform.SetParent(transform, false);
            m_Mesh = new Mesh { name = "Drink" };
            m_Mesh.MarkDynamic();
            drink.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            var renderer = drink.AddComponent<MeshRenderer>();
            if (s_Drink == null)
            {
                // the colour comes from the drink's own mesh; drawn just before the (now see-through)
                // glass, so the glass is seen over it
                s_Drink = new Material(Shader.Find("Sprites/Default")) { name = "Drink" };
                s_Drink.renderQueue = 2999;
            }
            renderer.sharedMaterial = s_Drink;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            m_Drink = drink.transform;
            m_Ready = true;
            Show();
        }

        void OnDestroy()
        {
            if (m_Mesh != null)
                Destroy(m_Mesh);
        }

        // The glass's shape: its radius at each height (from its mesh), and where its inside starts
        // (above the stem, for a glass on a stem) and ends (just under the rim).
        bool Measure()
        {
            var points = new List<Vector3>();
            foreach (var filter in GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || filter.name == "Drink" || !filter.sharedMesh.isReadable)
                    continue;
                foreach (var v in filter.sharedMesh.vertices)
                    points.Add(transform.InverseTransformPoint(filter.transform.TransformPoint(v)));
            }
            if (points.Count < 8)
                return false;
            float minY = float.MaxValue, maxY = float.MinValue;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in points)
            {
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            m_Centre = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);
            m_MinY = minY;
            m_BinHeight = Mathf.Max(1e-5f, (maxY - minY) / k_Bins);
            var outer = new float[k_Bins];
            foreach (var p in points)
            {
                int b = Mathf.Clamp((int)((p.y - minY) / m_BinHeight), 0, k_Bins - 1);
                outer[b] = Mathf.Max(outer[b], new Vector2(p.x - m_Centre.x, p.z - m_Centre.y).magnitude);
            }
            // slices with no points take their neighbours' size
            for (int b = 1; b < k_Bins; b++)
                if (outer[b] <= 0f) outer[b] = outer[b - 1];
            for (int b = k_Bins - 2; b >= 0; b--)
                if (outer[b] <= 0f) outer[b] = outer[b + 1];

            // the bowl: down from the rim, as long as it stays reasonably wide (the stem is narrow)
            float rim = 0f;
            for (int b = k_Bins * 3 / 4; b < k_Bins; b++)
                rim = Mathf.Max(rim, outer[b]);
            int bottom = k_Bins - 1;
            while (bottom > 0 && outer[bottom - 1] >= 0.3f * rim)
                bottom--;
            m_Radius = new float[k_Bins];
            for (int b = 0; b < k_Bins; b++)
                m_Radius[b] = outer[b] * 0.86f;   // inside the glass's wall
            m_Bottom = minY + (bottom + 0.6f) * m_BinHeight;
            m_Top = maxY - 0.04f * (maxY - minY);
            return m_Top > m_Bottom;
        }

        float RadiusAt(float y)
        {
            if (m_Radius == null)
                return 0f;
            float f = Mathf.Clamp((y - m_MinY) / m_BinHeight - 0.5f, 0f, k_Bins - 1);
            int a = Mathf.FloorToInt(f), b = Mathf.Min(k_Bins - 1, a + 1);
            return Mathf.Lerp(m_Radius[a], m_Radius[b], f - a);
        }

        // swap its (solid-looking) glass for a clear, lightly tinted one, so the drink shows through
        void MakeClear()
        {
            var renderer = GetComponent<Renderer>();
            if (renderer == null)
                return;
            if (s_Glass == null)
                s_Glass = ClearGlass();
            if (s_Glass == null)
                return;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                materials[i] = s_Glass;
            renderer.sharedMaterials = materials;
        }

        static Material ClearGlass()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                return null;
            var glass = new Material(shader) { name = "Clear Glass" };
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_Blend", 0f);
            glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            glass.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.SetFloat("_Smoothness", 0.92f);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            glass.SetColor("_BaseColor", new Color(0.86f, 0.93f, 1f, 0.3f));
            return glass;
        }

        /// <summary>Where a stream into it ends: the top of what's in it (or its bottom, if it's empty).</summary>
        public Vector3 Surface()
        {
            return transform.TransformPoint(new Vector3(m_Centre.x, Mathf.Lerp(m_Bottom, m_Top, m_Fill), m_Centre.y));
        }

        /// <summary>Pours some in (in glasses' worth), mixing with what's already there.</summary>
        public void Fill(float glasses, Color colour)
        {
            if (glasses <= 0f)
                return;
            m_Colour = m_Fill <= 0.001f ? colour : Color.Lerp(m_Colour, colour, glasses / (m_Fill + glasses));
            m_Fill = Mathf.Min(1f, m_Fill + glasses);
            Show();
        }

        void Update()
        {
            if (m_Fill <= 0f)
                return;
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            float before = m_Fill;
            if (tilt > k_SpillAngle)
                m_Fill -= k_SpillRate * Time.deltaTime;
            else if (tilt > k_DrinkAngle && NearMouth())
                m_Fill -= k_DrinkRate * Time.deltaTime;
            m_Fill = Mathf.Max(0f, m_Fill);
            if (m_Fill != before)
                Show();
        }

        bool NearMouth()
        {
            var cam = Camera.main;
            if (cam == null)
                return false;
            var mouth = cam.transform.position - cam.transform.up * (0.08f * m_WorldScale);
            return (rimCentre - mouth).sqrMagnitude < k_DrinkReach * k_DrinkReach * m_WorldScale * m_WorldScale;
        }

        // The drink: rings following the inside of the glass from its bottom up to how full it is,
        // with a lighter top where the light catches it.
        void Show()
        {
            if (!m_Ready)
                return;
            bool any = m_Fill > 0.01f;
            m_Drink.gameObject.SetActive(any);
            if (!any || Mathf.Abs(m_Fill - m_ShownFill) < 0.005f)
                return;
            m_ShownFill = m_Fill;
            float level = Mathf.Lerp(m_Bottom, m_Top, m_Fill);
            int rings = Mathf.Clamp(Mathf.CeilToInt((level - m_Bottom) / m_BinHeight) + 1, 2, k_Bins + 1);
            var verts = new List<Vector3>();
            var colours = new List<Color>();
            var tris = new List<int>();
            var side = m_Colour;
            var top = Color.Lerp(m_Colour, Color.white, 0.25f);
            top.a = m_Colour.a;
            for (int r = 0; r < rings; r++)
            {
                float y = Mathf.Lerp(m_Bottom, level, r / (float)(rings - 1));
                float radius = RadiusAt(y);
                for (int s = 0; s < k_Sides; s++)
                {
                    float a = s * Mathf.PI * 2f / k_Sides;
                    verts.Add(new Vector3(m_Centre.x + Mathf.Cos(a) * radius, y, m_Centre.y + Mathf.Sin(a) * radius));
                    colours.Add(side);
                }
            }
            for (int r = 0; r < rings - 1; r++)
                for (int s = 0; s < k_Sides; s++)
                {
                    int a = r * k_Sides + s, b = r * k_Sides + (s + 1) % k_Sides;
                    tris.AddRange(new[] { a, b + k_Sides, b, a, a + k_Sides, b + k_Sides });
                }
            // the top
            int centre = verts.Count;
            verts.Add(new Vector3(m_Centre.x, level, m_Centre.y));
            colours.Add(top);
            int ring = verts.Count;
            float topRadius = RadiusAt(level);
            for (int s = 0; s < k_Sides; s++)
            {
                float a = s * Mathf.PI * 2f / k_Sides;
                verts.Add(new Vector3(m_Centre.x + Mathf.Cos(a) * topRadius, level, m_Centre.y + Mathf.Sin(a) * topRadius));
                colours.Add(top);
            }
            for (int s = 0; s < k_Sides; s++)
                tris.AddRange(new[] { centre, ring + (s + 1) % k_Sides, ring + s });
            m_Mesh.Clear();
            m_Mesh.SetVertices(verts);
            m_Mesh.SetColors(colours);
            m_Mesh.SetTriangles(tris, 0);
            m_Mesh.RecalculateBounds();
        }

        /// <summary>The bounds of everything drawn under <paramref name="root"/>, in its own space.</summary>
        public static Bounds LocalBounds(Transform root)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || filter.name == "Drink")
                    continue;
                var mesh = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mesh.center + Vector3.Scale(mesh.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var p = root.InverseTransformPoint(filter.transform.TransformPoint(corner));
                    if (!any)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        any = true;
                    }
                    else
                        bounds.Encapsulate(p);
                }
            }
            return bounds;
        }
    }
}
