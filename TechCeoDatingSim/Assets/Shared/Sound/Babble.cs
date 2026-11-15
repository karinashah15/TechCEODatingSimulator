using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.Shared
{
    /// <summary>Whose voice a <see cref="Babble"/> is.</summary>
    public enum BabbleVoice { Woman, Man }

    /// <summary>
    /// A character "talking": a quick run of made-up syllables (like voices in a cartoon) while a
    /// line of theirs is shown, roughly a syllable or two per word, pausing at commas and full stops,
    /// rising at the end of a question. It comes from the speaker (their head), so you hear who's
    /// talking. A new line from the same speaker cuts off the last one.
    /// The syllables are made on the spot: a voice at the speaker's pitch shaped into a few vowels.
    /// </summary>
    public class Babble : MonoBehaviour
    {
        /// <summary>How loud the talking is (0-1), for each voice.</summary>
        public static float womanVolume = 0.85f;
        public static float manVolume = 0.6f;

        const int k_Rate = 24000;
        const int k_Variants = 14;
        const float k_MaxSeconds = 4.5f;

        static readonly Dictionary<BabbleVoice, AudioClip[]> s_Clips = new Dictionary<BabbleVoice, AudioClip[]>();

        AudioSource m_Source;
        float m_Volume = 0.6f;
        readonly List<(float time, AudioClip clip, float pitch)> m_Plan = new List<(float, AudioClip, float)>();
        int m_Next;
        float m_Clock;

        /// <summary>Talks <paramref name="text"/> from <paramref name="speaker"/> (e.g. their head).</summary>
        public static void Speak(Transform speaker, string text, BabbleVoice voice, float worldScale = 4.255f)
        {
            if (speaker == null || string.IsNullOrWhiteSpace(text))
                return;
            var babble = speaker.GetComponentInChildren<Babble>();
            if (babble == null)
            {
                var go = new GameObject("Voice");
                go.transform.SetParent(speaker, false);
                babble = go.AddComponent<Babble>();
                babble.m_Source = go.AddComponent<AudioSource>();
                babble.m_Source.playOnAwake = false;
                babble.m_Source.spatialBlend = 1f;
                babble.m_Source.dopplerLevel = 0f;
                babble.m_Source.rolloffMode = AudioRolloffMode.Logarithmic;
                babble.m_Source.minDistance = 0.6f * worldScale;
                babble.m_Source.maxDistance = 20f * worldScale;
            }
            babble.m_Volume = voice == BabbleVoice.Woman ? womanVolume : manVolume;
            babble.Plan(text, Clips(voice));
        }

        // a syllable or two per word, a little apart; longer gaps after commas and full stops
        void Plan(string text, AudioClip[] clips)
        {
            m_Plan.Clear();
            m_Next = 0;
            m_Clock = 0f;
            var rng = new System.Random(text.GetHashCode());
            float t = 0f;
            foreach (var word in text.Split(' '))
            {
                int letters = 0;
                foreach (char c in word)
                    if (char.IsLetterOrDigit(c))
                        letters++;
                if (letters == 0)
                    continue;
                int syllables = Mathf.Clamp(Mathf.CeilToInt(letters / 3f), 1, 3);
                for (int s = 0; s < syllables; s++)
                {
                    m_Plan.Add((t, clips[rng.Next(clips.Length)], 0.94f + 0.14f * (float)rng.NextDouble()));
                    t += 0.08f + 0.035f * (float)rng.NextDouble();
                }
                t += 0.03f;
                char last = word[word.Length - 1];
                if (last == ',' || last == ';' || last == ':')
                    t += 0.13f;
                else if (last == '.' || last == '!' || last == '?')
                    t += 0.24f;
                if (t > k_MaxSeconds)
                    break;
            }
            // a question goes up at the end
            if (text.TrimEnd().EndsWith("?") && m_Plan.Count >= 2)
            {
                int n = m_Plan.Count;
                m_Plan[n - 2] = (m_Plan[n - 2].time, m_Plan[n - 2].clip, m_Plan[n - 2].pitch * 1.1f);
                m_Plan[n - 1] = (m_Plan[n - 1].time, m_Plan[n - 1].clip, m_Plan[n - 1].pitch * 1.22f);
            }
        }

        void Update()
        {
            if (m_Next >= m_Plan.Count)
                return;
            m_Clock += Time.deltaTime;
            while (m_Next < m_Plan.Count && m_Plan[m_Next].time <= m_Clock)
            {
                var (_, clip, pitch) = m_Plan[m_Next++];
                m_Source.pitch = pitch;
                m_Source.PlayOneShot(clip, m_Volume);
            }
        }

        static AudioClip[] Clips(BabbleVoice voice)
        {
            if (s_Clips.TryGetValue(voice, out var clips) && clips[0] != null)
                return clips;
            bool woman = voice == BabbleVoice.Woman;
            clips = new AudioClip[k_Variants];
            var rng = new System.Random(woman ? 11 : 23);
            for (int i = 0; i < k_Variants; i++)
            {
                var data = Syllable(rng, woman ? 225f : 120f, woman ? 1.15f : 1f);
                clips[i] = AudioClip.Create($"{voice} syllable {i + 1}", data.Length, 1, k_Rate, false);
                clips[i].SetData(data, 0);
            }
            s_Clips[voice] = clips;
            return clips;
        }

        // the vowels' resonances (Hz): a, e, i, o, u
        static readonly (float f1, float f2)[] k_Vowels = { (750f, 1200f), (450f, 1900f), (320f, 2300f), (520f, 900f), (380f, 850f) };

        // One syllable: maybe a soft consonant tick, then a voice at about f0 sounding a vowel.
        static float[] Syllable(System.Random rng, float f0, float formantScale)
        {
            float seconds = 0.07f + 0.04f * (float)rng.NextDouble();
            var d = new float[(int)(k_Rate * seconds)];
            var (f1, f2) = k_Vowels[rng.Next(k_Vowels.Length)];
            f1 *= formantScale;
            f2 *= formantScale;
            float pitch = f0 * (0.92f + 0.18f * (float)rng.NextDouble());
            float glide = -0.08f + 0.16f * (float)rng.NextDouble();
            float voicedFrom = 0f;
            if (rng.NextDouble() < 0.6)
            {
                // a consonant: a short hiss before the vowel
                voicedFrom = 0.012f;
                float low = 0f;
                for (int i = 0; i < (int)(k_Rate * 0.014f); i++)
                {
                    float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                    low += (x - low) * 0.3f;
                    d[i] += (x - low) * 0.35f * Mathf.Exp(-i / (k_Rate * 0.006f));
                }
            }
            int harmonics = Mathf.Max(1, Mathf.FloorToInt(3800f / pitch));
            var amp = new float[harmonics + 1];
            float phase = 0f;
            for (int i = (int)(voicedFrom * k_Rate); i < d.Length; i++)
            {
                float t = i / (float)k_Rate;
                float u = t / seconds;
                float f = pitch * (1f + glide * u);
                // each harmonic, as loud as the vowel's resonances let it be (the pitch only drifts
                // slowly, so this needn't be worked out every sample)
                if (i % 64 == 0 || i == (int)(voicedFrom * k_Rate))
                    for (int k = 1; k <= harmonics; k++)
                    {
                        float fk = f * k, a = (fk - f1) / 130f, b = (fk - f2) / 210f;
                        amp[k] = (Mathf.Exp(-a * a) + 0.6f * Mathf.Exp(-b * b) + 0.04f) / k;
                    }
                phase += 2f * Mathf.PI * f / k_Rate;
                float s = 0f;
                for (int k = 1; k <= harmonics; k++)
                    s += amp[k] * Mathf.Sin(phase * k);
                float env = Mathf.Min(1f, (t - voicedFrom) / 0.01f) * Mathf.Min(1f, (seconds - t) / 0.025f);
                d[i] += s * Mathf.Max(0f, env);
            }
            float max = 0f;
            foreach (float s in d)
                max = Mathf.Max(max, Mathf.Abs(s));
            if (max > 1e-6f)
                for (int i = 0; i < d.Length; i++)
                    d[i] *= 0.8f / max;
            return d;
        }
    }

    /// <summary>Little interface sounds, made on the spot.</summary>
    public static class UiSounds
    {
        /// <summary>How loud they are (0-1).</summary>
        public static float volume = 0.7f;

        const int k_Rate = 44100;
        static AudioClip s_Click;

        /// <summary>A crisp click, for pressing a button (flat in your ears).</summary>
        public static void PlayClick(float loudness = 1f)
        {
            if (s_Click == null)
            {
                var d = new float[(int)(k_Rate * 0.06f)];
                var rng = new System.Random(3);
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)k_Rate;
                    float tick = Mathf.Sin(2f * Mathf.PI * 2900f * t) * Mathf.Exp(-t * 260f);
                    float body = Mathf.Sin(2f * Mathf.PI * 190f * t) * Mathf.Exp(-t * 70f) * 0.5f;
                    float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 900f) * 0.6f;
                    d[i] = 0.8f * (tick + body + snap) * Mathf.Min(1f, t / 0.0005f);
                }
                s_Click = AudioClip.Create("Click", d.Length, 1, k_Rate, false);
                s_Click.SetData(d, 0);
            }
            var go = new GameObject("Click (sound)");
            var source = go.AddComponent<AudioSource>();
            source.clip = s_Click;
            source.spatialBlend = 0f;
            source.pitch = Random.Range(0.96f, 1.04f);
            source.volume = Mathf.Clamp01(loudness) * volume;
            source.Play();
            Object.Destroy(go, 0.2f);
        }
    }
}
