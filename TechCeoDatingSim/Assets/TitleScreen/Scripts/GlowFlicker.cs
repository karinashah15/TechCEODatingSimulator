using UnityEngine;

namespace TechCeoDatingSim.TitleScreen
{
    /// <summary>
    /// Candle-style flicker: jitters the flame's scale, the brightness of its glow halo and,
    /// if assigned, the intensity of a point light, all driven by the same noise.
    /// </summary>
    public class GlowFlicker : MonoBehaviour
    {
        [SerializeField] Transform m_Flame;
        [SerializeField] Renderer m_Glow;
        [SerializeField] Light m_Light;
        [SerializeField] Color m_GlowColor = new Color(1f, 0.62f, 0.25f, 0.55f);
        [SerializeField] float m_Speed = 7f;
        [SerializeField] float m_Amount = 0.18f;

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock m_Block;
        Vector3 m_FlameScale;
        Vector3 m_GlowScale;
        float m_LightIntensity;
        float m_Seed;

        void Awake()
        {
            m_Block = new MaterialPropertyBlock();
            m_Seed = Random.value * 100f;
            if (m_Flame != null)
                m_FlameScale = m_Flame.localScale;
            if (m_Glow != null)
                m_GlowScale = m_Glow.transform.localScale;
            if (m_Light != null)
                m_LightIntensity = m_Light.intensity;
        }

        void Update()
        {
            var t = Time.time * m_Speed + m_Seed;
            var n = Mathf.PerlinNoise(t, m_Seed) * 2f - 1f;          // -1..1, slow wobble
            var spike = Mathf.PerlinNoise(t * 3.1f, m_Seed + 7f) - 0.5f; // fast jitter
            var k = 1f + (n * 0.7f + spike * 0.6f) * m_Amount;

            if (m_Flame != null)
                m_Flame.localScale = new Vector3(m_FlameScale.x * (2f - k), m_FlameScale.y * k, m_FlameScale.z * (2f - k));

            if (m_Glow != null)
            {
                m_Glow.transform.localScale = m_GlowScale * Mathf.Lerp(1f, k, 0.5f);
                var c = m_GlowColor;
                c.a *= Mathf.Clamp01(k);
                m_Glow.GetPropertyBlock(m_Block);
                m_Block.SetColor(k_BaseColor, c);
                m_Glow.SetPropertyBlock(m_Block);
            }

            if (m_Light != null)
                m_Light.intensity = m_LightIntensity * Mathf.Lerp(1f, k, 0.8f);
        }
    }
}
