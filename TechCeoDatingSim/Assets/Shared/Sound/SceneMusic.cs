using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TechCeoDatingSim.Shared
{
    /// <summary>
    /// Background music, by scene: the restaurant's gentle bossa-nova loop
    /// (Resources/Music/Restaurant Music) in the restaurant and on the title screen (louder there,
    /// with nothing else playing). Resources/Music/Title Music, a slow minor-key spy lounge loop, is
    /// spare: put it in k_Music to use it. Each starts by itself in its scenes, fading in, and plays
    /// flat (as if from speakers all round the room). Call <see cref="Duck"/> to bring it down (the
    /// CIA call) or fade it out (leaving the title screen, the newspaper).
    /// </summary>
    public class SceneMusic : MonoBehaviour
    {
        static readonly Dictionary<string, string> k_Music = new Dictionary<string, string>
        {
            ["TitleScene"] = "Music/Restaurant Music",
            ["FirstSceneRestarurant"] = "Music/Restaurant Music",
            ["SecondDate"] = "Music/Restaurant Music",
            ["Jessica Date"] = "Music/Restaurant Music",
        };

        /// <summary>How loud the music is (0-1) when it isn't ducked.</summary>
        public static float volume = 0.22f;

        // scenes where it plays louder than that (0-1)
        static readonly Dictionary<string, float> k_Volume = new Dictionary<string, float>
        {
            ["TitleScene"] = 0.45f,
        };

        static SceneMusic s_Current;

        AudioSource m_Source;
        float m_Volume = -1f;        // this scene's own volume, if it has one (else volume)
        float m_Level = 0f;          // 0-1 of volume, where it is now
        float m_Target = 1f;         // where it's heading
        float m_Speed = 1f / 3f;     // per second (the first fade in takes 3 seconds)

        /// <summary>
        /// Brings the music to <paramref name="level"/> (0 silent, 1 normal) over
        /// <paramref name="seconds"/>.
        /// </summary>
        public static void Duck(float level, float seconds = 1f)
        {
            if (s_Current == null)
                return;
            s_Current.m_Target = Mathf.Clamp01(level);
            s_Current.m_Speed = 1f / Mathf.Max(0.01f, seconds);
        }

        static Fader s_Tension;

        /// <summary>
        /// Horror-film tension (Resources/Music/Slap Tension: a drone, shrill strings, a speeding
        /// heartbeat) over everything, building for a few seconds and then holding; the background
        /// music drops out under it. For her storming over to slap you.
        /// </summary>
        public static void PlayTension(float loudness = 0.6f)
        {
            if (s_Tension != null)
                return;
            var clip = Resources.Load<AudioClip>("Music/Slap Tension");
            if (clip == null)
                return;
            Duck(0f, 0.6f);
            var go = new GameObject("Tension");
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 0f;
            source.volume = loudness;
            source.Play();
            s_Tension = go.AddComponent<Fader>();
            s_Tension.source = source;
        }

        /// <summary>Cuts the tension off (over <paramref name="seconds"/>), e.g. as her hand lands.</summary>
        public static void StopTension(float seconds = 0.12f)
        {
            if (s_Tension == null)
                return;
            s_Tension.FadeOut(seconds);
            s_Tension = null;
        }

        // fades an AudioSource out and then removes it
        sealed class Fader : MonoBehaviour
        {
            public AudioSource source;
            float m_Speed;

            public void FadeOut(float seconds) => m_Speed = source.volume / Mathf.Max(0.01f, seconds);

            void Update()
            {
                if (m_Speed <= 0f || source == null)
                    return;
                source.volume = Mathf.MoveTowards(source.volume, 0f, m_Speed * Time.unscaledDeltaTime);
                if (source.volume <= 0f)
                    Destroy(gameObject);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !k_Music.TryGetValue(scene.name, out var path))
                return;
            var clip = Resources.Load<AudioClip>(path);
            if (clip == null)
            {
                Debug.LogWarning($"SceneMusic: no music at Resources/{path}.");
                return;
            }
            var go = new GameObject("Music");
            SceneManager.MoveGameObjectToScene(go, scene);
            var music = go.AddComponent<SceneMusic>();
            music.m_Source = go.AddComponent<AudioSource>();
            music.m_Source.clip = clip;
            music.m_Source.loop = true;
            music.m_Source.spatialBlend = 0f;
            music.m_Source.volume = 0f;
            music.m_Source.Play();
            if (k_Volume.TryGetValue(scene.name, out float level))
                music.m_Volume = level;
            s_Current = music;
            Debug.Log($"SceneMusic: playing {clip.name} in {scene.name}.");
        }

        void Update()
        {
            m_Level = Mathf.MoveTowards(m_Level, m_Target, m_Speed * Time.unscaledDeltaTime);
            if (m_Source != null)
                m_Source.volume = m_Level * (m_Volume >= 0f ? m_Volume : volume);
        }

        void OnDestroy()
        {
            if (s_Current == this)
                s_Current = null;
        }
    }
}
