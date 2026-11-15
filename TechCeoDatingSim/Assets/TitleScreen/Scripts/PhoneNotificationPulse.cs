using System.Collections;
using UnityEngine;

namespace TechCeoDatingSim.TitleScreen
{
    /// <summary>
    /// Her phone, left face-up on the table: every few seconds the screen lights up and the
    /// phone buzzes against the tablecloth. Foreshadows the phone mini-game. The buzz is made
    /// here in code (two short pulses of a vibration motor rattling on wood), played from the phone.
    /// </summary>
    public class PhoneNotificationPulse : MonoBehaviour
    {
        [SerializeField] Renderer m_Screen;
        [SerializeField] Color m_OffColor = new Color(0.02f, 0.02f, 0.04f);
        [SerializeField] Color m_OnColor = new Color(0.55f, 0.75f, 1f);
        [SerializeField] Vector2 m_Interval = new Vector2(3.5f, 6f);
        [SerializeField] float m_BuzzSeconds = 0.45f;
        [SerializeField] float m_GlowSeconds = 2.2f;
        [SerializeField] float m_BuzzAngle = 2.5f;
        [SerializeField, Range(0f, 1f)] float m_BuzzVolume = 0.9f;

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock m_Block;
        Quaternion m_Rest;
        AudioSource m_Audio;
        static AudioClip s_Buzz;

        void Awake()
        {
            m_Block = new MaterialPropertyBlock();
            m_Rest = transform.localRotation;
            SetScreen(m_OffColor);
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0.5f;     // from the phone's side, but not faded by distance much
            m_Audio.minDistance = 1.5f;
            m_Audio.dopplerLevel = 0f;
        }

        void OnEnable() => StartCoroutine(Loop());

        void OnDisable()
        {
            transform.localRotation = m_Rest;
            SetScreen(m_OffColor);
        }

        IEnumerator Loop()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(m_Interval.x, m_Interval.y));

                if (s_Buzz == null)
                    s_Buzz = MakeBuzz(m_BuzzSeconds);
                m_Audio.PlayOneShot(s_Buzz, m_BuzzVolume);
                for (float t = 0f; t < m_GlowSeconds; t += Time.deltaTime)
                {
                    var buzzing = t < m_BuzzSeconds;
                    transform.localRotation = buzzing
                        ? m_Rest * Quaternion.Euler(0f, Mathf.Sin(t * 90f) * m_BuzzAngle, 0f)
                        : m_Rest;

                    var fade = 1f - Mathf.SmoothStep(0f, 1f, (t - m_GlowSeconds * 0.6f) / (m_GlowSeconds * 0.4f));
                    SetScreen(Color.Lerp(m_OffColor, m_OnColor, fade));
                    yield return null;
                }

                transform.localRotation = m_Rest;
                SetScreen(m_OffColor);
            }
        }

        // A phone vibrating on a table: a ~180 Hz motor hum (a little square, so it buzzes) plus the
        // case rattling against the wood (noise ticking at the motor's speed). Two pulses that fit in
        // the shake's time, each spinning up from slightly lower.
        static AudioClip MakeBuzz(float seconds)
        {
            const int rate = 44100;
            seconds = Mathf.Max(0.3f, seconds);
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(7);
            float pulse = seconds * 0.42f, gap = seconds * 0.12f;
            float phase = 0f, noise = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                // which pulse, and how far into it
                float local = t < pulse ? t : t - pulse - gap;
                if (local < 0f || local > pulse)
                {
                    data[i] = 0f;
                    continue;
                }
                float env = Mathf.Clamp01(local / 0.012f) * Mathf.Clamp01((pulse - local) / 0.03f);
                float freq = Mathf.Lerp(150f, 182f, Mathf.Clamp01(local / 0.05f));
                phase += 2f * Mathf.PI * freq / rate;
                float motor = (float)System.Math.Tanh(2.5 * Mathf.Sin(phase)) * 0.55f + Mathf.Sin(2f * phase) * 0.15f;
                // rattle: low-passed noise, loudest once per motor turn
                noise += ((float)rng.NextDouble() * 2f - 1f - noise) * 0.35f;
                float tick = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase), 6f);
                data[i] = (motor + noise * tick * 0.9f) * env * 0.8f;
            }
            var clip = AudioClip.Create("Phone Buzz", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void SetScreen(Color c)
        {
            if (m_Screen == null)
                return;
            m_Screen.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_BaseColor, c);
            m_Screen.SetPropertyBlock(m_Block);
        }
    }
}
