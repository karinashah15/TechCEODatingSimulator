using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// A bottle you can pour from. Tip it past level and a stream arcs out of its neck, more the
    /// further you tip it, tapering and wobbling a little as it falls. Over a glass
    /// (<see cref="DrinkGlass"/>) it pours in and the glass fills, with a pouring sound that rises
    /// in pitch as it fills; anywhere else it splashes and spills. It holds a few glasses' worth,
    /// then it's empty. Added to the bottles on the table by <see cref="TableProp"/>; what's in it
    /// (its colour) is guessed from its name.
    /// </summary>
    public class Pourer : MonoBehaviour
    {
        // how many glasses it holds, and how fast it pours at full tilt (glasses per second)
        const float k_Glasses = 5f;
        const float k_FlowRate = 0.45f;
        // the neck has to be this far past level before anything comes out (degrees from upright)
        const float k_StartAngle = 95f;
        const float k_FullAngle = 150f;
        const int k_Points = 16;
        const float k_MaxFall = 1.2f;        // seconds of stream at most

        float m_WorldScale = 4.255f;
        float m_Left = k_Glasses;
        Color m_Colour = new Color(0.95f, 0.82f, 0.4f, 0.85f);
        Vector3 m_NeckLocal;
        Collider[] m_Own;
        LineRenderer m_Stream;
        ParticleSystem m_Splash;
        AudioSource m_Audio;
        readonly Vector3[] m_Path = new Vector3[k_Points + 1];

        /// <summary>What's in it.</summary>
        public Color colour => m_Colour;

        public void Setup(float worldScale)
        {
            m_WorldScale = worldScale;
            string n = name.ToLowerInvariant();
            if (n.Contains("absinthe"))
                m_Colour = new Color(0.55f, 0.85f, 0.3f, 0.85f);
            else if (n.Contains("red") || (n.Contains("wine") && !n.Contains("white")))
                m_Colour = new Color(0.5f, 0.04f, 0.12f, 0.9f);
            else if (n.Contains("white") || n.Contains("champagne"))
                m_Colour = new Color(0.97f, 0.86f, 0.45f, 0.8f);
        }

        void Start()
        {
            var bounds = DrinkGlass.LocalBounds(transform);
            m_NeckLocal = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            m_Own = GetComponentsInChildren<Collider>(true);

            // the stream and its splash live outside the bottle, so they never count as part of it
            var stream = new GameObject($"{name} (pouring)");
            m_Stream = stream.AddComponent<LineRenderer>();
            m_Stream.useWorldSpace = true;
            m_Stream.numCapVertices = 3;
            m_Stream.numCornerVertices = 2;
            m_Stream.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Stream.receiveShadows = false;
            m_Stream.material = new Material(Shader.Find("Sprites/Default"));
            var tip = m_Colour;
            tip.a *= 0.75f;
            m_Stream.startColor = m_Colour;
            m_Stream.endColor = tip;
            m_Stream.enabled = false;

            m_Splash = MakeSplash();

            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.clip = PropSounds.PourLoop();
            m_Audio.loop = true;
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 1f;
            m_Audio.dopplerLevel = 0f;
            m_Audio.minDistance = 0.5f * m_WorldScale;
            m_Audio.maxDistance = 20f * m_WorldScale;
        }

        // little droplets thrown up where the stream lands
        ParticleSystem MakeSplash()
        {
            var go = new GameObject($"{name} (splash)");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f * m_WorldScale, 0.55f * m_WorldScale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.003f * m_WorldScale, 0.007f * m_WorldScale);
            main.startColor = m_Colour;
            float g = Mathf.Max(0.01f, Physics.gravity.magnitude);
            main.gravityModifier = 9.81f * m_WorldScale / g;   // falls like a real drop in the scaled-up restaurant
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.004f * m_WorldScale;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Sprites/Default"));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            if (m_Stream != null)
                Destroy(m_Stream.gameObject);
            if (m_Splash != null)
                Destroy(m_Splash.gameObject);
        }

        void Update()
        {
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            float flow = m_Left > 0f ? Mathf.Clamp01((tilt - k_StartAngle) / (k_FullAngle - k_StartAngle)) : 0f;
            if (flow <= 0f)
            {
                StopPouring();
                return;
            }

            // the stream leaves the neck along the bottle, faster the more it's tipped, and falls
            var neck = transform.TransformPoint(m_NeckLocal);
            var v0 = transform.up * ((0.25f + 0.45f * flow) * m_WorldScale);
            float gravity = 9.81f * m_WorldScale;

            // a glass it falls into: the first rim it crosses on the way down
            DrinkGlass glass = null;
            float tEnd = k_MaxFall;
            foreach (var g in DrinkGlass.all)
            {
                if (g == null || !g.upright)
                    continue;
                var rim = g.rimCentre;
                float rise = rim.y - neck.y;
                float disc = v0.y * v0.y - 2f * gravity * rise;
                if (disc < 0f)
                    continue;
                float t = (v0.y + Mathf.Sqrt(disc)) / gravity;
                if (t <= 0f || t >= tEnd)
                    continue;
                var at = neck + v0 * t;
                if (new Vector2(at.x - rim.x, at.z - rim.z).magnitude <= g.rimRadius * 1.2f)
                {
                    glass = g;
                    tEnd = t;
                }
            }

            // the arc, cut short where it hits something (a plate, the table, the floor). The
            // restaurant's table and floor have no colliders, so those are found by their heights.
            int count = 1;
            m_Path[0] = neck;
            Vector3 end = neck;
            bool hitSomething = false;
            float table = TableSurface.Height(), floor = TableSurface.FloorHeight();
            for (int i = 1; i <= k_Points; i++)
            {
                float t = tEnd * i / k_Points;
                var p = neck + v0 * t + 0.5f * gravity * t * t * Vector3.down;
                if (glass == null)
                {
                    var from = m_Path[count - 1];
                    bool landed = Blocked(from, p, out var hit);
                    if (!landed && !float.IsNaN(table) && from.y >= table && p.y < table)
                    {
                        var across = Vector3.Lerp(from, p, (from.y - table) / Mathf.Max(1e-5f, from.y - p.y));
                        if (TableSurface.OverTable(across, m_WorldScale))
                        {
                            hit = across;
                            landed = true;
                        }
                    }
                    if (!landed && from.y >= floor && p.y < floor)
                    {
                        hit = Vector3.Lerp(from, p, (from.y - floor) / Mathf.Max(1e-5f, from.y - p.y));
                        landed = true;
                    }
                    if (landed)
                    {
                        m_Path[count++] = hit;
                        end = hit;
                        hitSomething = true;
                        break;
                    }
                }
                m_Path[count++] = p;
                end = p;
            }
            if (glass != null)
            {
                // over the rim and down to the top of what's in it
                end = glass.Surface();
                if (count <= k_Points)
                    m_Path[count++] = end;
                else
                    m_Path[count - 1] = end;
            }

            float poured = Mathf.Min(m_Left, flow * k_FlowRate * Time.deltaTime);
            m_Left -= poured;
            if (glass != null)
                glass.Fill(poured, m_Colour);

            // draw it: thicker at the neck, thinning as it falls, with a slight wobble
            m_Stream.enabled = true;
            m_Stream.positionCount = count;
            m_Stream.SetPositions(m_Path);
            float width = Mathf.Lerp(0.005f, 0.011f, flow) * m_WorldScale * (1f + 0.08f * Mathf.Sin(Time.time * 37f));
            m_Stream.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.7f), new Keyframe(1f, 0.45f));
            m_Stream.widthMultiplier = width;

            // droplets where it lands: a few in a glass, plenty on the table
            m_Splash.transform.position = end;
            var emission = m_Splash.emission;
            emission.rateOverTime = glass != null ? 12f * flow : hitSomething ? 70f * flow : 0f;

            if (!m_Audio.isPlaying)
                m_Audio.Play();
            m_Audio.volume = Mathf.Lerp(0.25f, 0.7f, flow) * PropSounds.volume;
            m_Audio.pitch = glass != null ? Mathf.Lerp(0.85f, 1.35f, glass.fill) : 0.8f;
        }

        // whether the stream from a to b runs into something (not the bottle itself)
        bool Blocked(Vector3 a, Vector3 b, out Vector3 point)
        {
            point = b;
            var dir = b - a;
            float length = dir.magnitude;
            if (length < 1e-5f)
                return false;
            float nearest = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(a, dir / length, length, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || IsOwn(hit.collider))
                    continue;
                nearest = hit.distance;
                point = hit.point;
            }
            return nearest < float.MaxValue;
        }

        void StopPouring()
        {
            if (m_Stream != null && m_Stream.enabled)
                m_Stream.enabled = false;
            if (m_Splash != null)
            {
                var emission = m_Splash.emission;
                emission.rateOverTime = 0f;
            }
            if (m_Audio != null && m_Audio.isPlaying)
                m_Audio.Stop();
        }

        bool IsOwn(Collider c)
        {
            foreach (var own in m_Own)
                if (own == c)
                    return true;
            return false;
        }
    }
}
