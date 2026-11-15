using System.Collections;
using System.Collections.Generic;
using Satie.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TechCeoDatingSim.Shared
{
    /// <summary>
    /// Each scene's sound, made with Satie (see Satie/Restaurant/README.md; "Sound by Satie" goes in
    /// the credits). When a scene listed below loads, this starts that scene's compiled Satie sound
    /// from Resources/SatieCore/&lt;folder&gt;. Nothing has to be added to a scene.
    ///
    /// Satie works in real metres, but the restaurant is built at 4.255 units per metre (the XR rig is
    /// scaled up). So Satie gets its own copies of the listener and the sounding objects, positioned
    /// at scene position / units-per-metre, and does its own stereo mix from them.
    ///
    /// Game code tells the sound what happened through the static methods, for example
    /// GameSound.Event("purse_open", "her_purse") or GameSound.EventAt("footstep", foot, "tile").
    /// Event, state and host names are the ones in Satie/&lt;scene&gt;/README.md.
    /// </summary>
    public static class GameSound
    {
        sealed class SceneSound
        {
            public string Folder;
            public float UnitsPerMetre = 1f;
            public string StartState;
            /// Satie host id -> name of the Unity object it follows. Hosts not listed stay at the
            /// position Satie was given for them (fine for things that never move).
            public readonly Dictionary<string, string> Follows = new Dictionary<string, string>();
            /// Satie sound id -> volume change in dB (negative = quieter, -40 to +12). The ids are the
            /// source_id lines in Satie/&lt;scene&gt;/scene.satie.
            public readonly Dictionary<string, float> Volume = new Dictionary<string, float>();
        }

        static readonly Dictionary<string, SceneSound> k_Scenes = new Dictionary<string, SceneSound>
        {
            ["FirstSceneRestarurant"] = new SceneSound
            {
                Folder = "Restaurant",
                UnitsPerMetre = 4.255f,
                StartState = "date",
                Follows =
                {
                    ["emily"] = "woman 1 - Seated_Date",
                    ["her_purse"] = "Her Purse",
                    ["her_phone"] = "Her Phone",
                    ["cia_phone"] = "Your Phone (ringing)",
                },
                Volume =
                {
                    // the diners' chatter (two layers): kept well down, just a hum under everything
                    ["dining_murmur"] = -24f,
                    ["dining_murmur_x"] = -24f,
                },
            },
            // Jessica's date (character 2): a copy of the same restaurant, so the same sound
            ["Jessica Date"] = new SceneSound
            {
                Folder = "Restaurant",
                UnitsPerMetre = 4.255f,
                StartState = "date",
                Follows =
                {
                    ["emily"] = "woman 4 - Seated_Date (Jessica)",
                    ["her_purse"] = "Her Purse",
                    ["her_phone"] = "Her Phone",
                    ["cia_phone"] = "Your Phone (ringing)",
                },
                Volume =
                {
                    ["dining_murmur"] = -24f,
                    ["dining_murmur_x"] = -24f,
                },
            },
            ["TitleScene"] = new SceneSound
            {
                Folder = "Title",
                StartState = "menu",
                Volume =
                {
                    ["dining_context"] = -24f,
                },
            },
        };

        /// True while this scene's Satie sound is playing (so callers can fall back to their own sounds).
        public static bool IsActive => s_Current != null && s_Current.Ready;

        static Runner s_Current;

        /// True if this scene's Satie sound has this event (no warning if not: for code shared by scenes).
        public static bool Has(string name) => s_Current != null && s_Current.Ready && s_Current.Has(name);

        // Each returns false when this scene has no Satie sound (or no such event), so callers can
        // play their own sound instead.

        /// A sound with no place of its own (UI, stings, the slap): heard at the player's ears.
        public static bool Event(string name)
        {
            if (s_Current == null || !s_Current.Knows(name)) return false;
            SatieCore.Fire(name, s_Current.EarsPosition);
            return true;
        }

        /// A sound made by one of the scene's Satie hosts ("her_purse", "emily"...), wherever it is now.
        public static bool Event(string name, string host, string surface = null)
        {
            if (s_Current == null || !s_Current.Knows(name)) return false;
            SatieCore.HostEvent(host, name, surface);
            return true;
        }

        /// A sound at a point in the scene (scene units, as transform.position gives them).
        public static bool EventAt(string name, Vector3 scenePosition, string surface = null)
        {
            if (s_Current == null || !s_Current.Knows(name)) return false;
            SatieCore.Fire(name, scenePosition / s_Current.Scale, surface);
            return true;
        }

        /// Switch the scene's sound mode (restaurant: date, cia_ringing, call, newspaper; title: menu, leaving).
        public static void State(string name)
        {
            if (s_Current != null) SatieCore.State(name);
        }

        /// Publish a continuous value (restaurant: anger 0-1, suspicion_timer 0-1).
        public static void Signal(string name, float value)
        {
            if (s_Current != null) SatieCore.Signal(name, value);
        }

        /// Make a Satie host follow this object (for objects whose name differs from the table above).
        public static void Follow(string host, Transform target)
        {
            if (s_Current != null) s_Current.Follow(host, target);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !k_Scenes.TryGetValue(scene.name, out SceneSound sound))
                return;
            var go = new GameObject("Scene Sound (Satie)");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<Runner>().Begin(sound);
        }

        // Runs before SatieCoreBehaviour so the copies are in place when it reads them each frame.
        [DefaultExecutionOrder(-100)]
        sealed class Runner : MonoBehaviour
        {
            public float Scale { get; private set; } = 1f;
            public bool Ready => m_Core != null && m_Core.Session != null;
            public Vector3 EarsPosition => m_Ears != null ? m_Ears.position : Vector3.zero;

            SceneSound m_Sound;
            SatieCoreBehaviour m_Core;
            Transform m_Space, m_Ears, m_EarsSource;
            readonly Dictionary<string, Transform> m_Copies = new Dictionary<string, Transform>();
            readonly Dictionary<string, Transform> m_Targets = new Dictionary<string, Transform>();
            readonly HashSet<string> m_Events = new HashSet<string>();
            readonly HashSet<string> m_Warned = new HashSet<string>();
            float m_NextFind;

            public void Begin(SceneSound sound)
            {
                m_Sound = sound;
                Scale = sound.UnitsPerMetre;
                s_Current = this;
                StartCoroutine(Load());
            }

            public bool Has(string eventName) => m_Events.Contains(eventName);

            public bool Knows(string eventName)
            {
                if (m_Core == null || m_Core.Session == null) return false;
                if (m_Events.Contains(eventName)) return true;
                if (m_Warned.Add(eventName))
                    Debug.LogWarning($"GameSound: the {m_Sound.Folder} sound has no event '{eventName}'.");
                return false;
            }

            public void Follow(string host, Transform target)
            {
                if (target != null) m_Targets[host] = target;
            }

            IEnumerator Load()
            {
                // The last scene's Satie is still shutting down until its objects are destroyed.
                while (SatieCoreBehaviour.Instance != null) yield return null;

                string folder = "SatieCore/" + m_Sound.Folder + "/";
                var bundle = Resources.Load<TextAsset>(folder + "scene.satp");
                var manifest = Resources.Load<TextAsset>(folder + "scene.manifest");
                if (bundle == null || manifest == null)
                {
                    Debug.LogWarning($"GameSound: no compiled Satie sound in Resources/{folder}.");
                    yield break;
                }

                m_Space = new GameObject("Satie Space (metres)").transform;
                m_Space.SetParent(transform, false);
                m_Ears = new GameObject("Ears").transform;
                m_Ears.SetParent(m_Space, false);

                var go = new GameObject("Satie");
                go.SetActive(false);
                go.transform.SetParent(transform, false);
                m_Core = go.AddComponent<SatieCoreBehaviour>();
                // Satie pans everything itself, in metres. (Per-voice AudioSources would be placed in
                // Satie's metres while Unity's listener is in scene units.) No spatializer plugin is set
                // in this project, so this sounds the same as Unity's own panning.
                m_Core.output = SatieOutput.StereoMix;
                m_Core.bundle = bundle;
                m_Core.manifestJson = manifest;
                m_Core.listener = m_Ears;
                FindTargets();
                MoveCopies();
                go.SetActive(true);
                if (m_Core.Session == null) yield break;

                foreach (SatieEventEntry e in m_Core.Session.Manifest.eventList) m_Events.Add(e.name);
                foreach (SatieHostEntry h in m_Core.Session.Manifest.hostList)
                {
                    var copy = new GameObject(h.id).transform;
                    copy.SetParent(m_Space, false);
                    if (h.hasPosition && h.position != null && h.position.Length == 3)
                        copy.position = new Vector3(h.position[0], h.position[1], h.position[2]);
                    m_Copies[h.id] = copy;
                    SatieCore.Bind(h.id, copy);
                }
                MoveCopies();

                SatieSourceEntry[] sources = m_Core.Session.Manifest.sources;
                foreach (KeyValuePair<string, float> pair in m_Sound.Volume)
                    for (int i = 0; i < sources.Length; i++)
                        if (sources[i].id == pair.Key)
                            m_Core.SetTrimDb(i, pair.Value);
                if (m_Sound.Volume.Count > 0 && !m_Core.Session.CanMonitor)
                    Debug.LogWarning("GameSound: this Satie library can't change volumes; the Volume table is ignored.");

                if (!string.IsNullOrEmpty(m_Sound.StartState)) SatieCore.State(m_Sound.StartState);
            }

            void Update()
            {
                if (m_Core == null) return;
                if (Time.unscaledTime >= m_NextFind)
                {
                    m_NextFind = Time.unscaledTime + 0.5f;
                    FindTargets();
                }
                MoveCopies();
            }

            void FindTargets()
            {
                if (m_EarsSource == null)
                {
                    var heard = FindAnyObjectByType<AudioListener>();
                    m_EarsSource = heard != null ? heard.transform : Camera.main != null ? Camera.main.transform : null;
                }
                foreach (KeyValuePair<string, string> pair in m_Sound.Follows)
                {
                    if (m_Targets.TryGetValue(pair.Key, out Transform t) && t != null) continue;
                    GameObject found = GameObject.Find(pair.Value);
                    if (found != null) m_Targets[pair.Key] = found.transform;
                }
            }

            void MoveCopies()
            {
                if (m_EarsSource != null)
                    m_Ears.SetPositionAndRotation(m_EarsSource.position / Scale, m_EarsSource.rotation);
                foreach (KeyValuePair<string, Transform> pair in m_Targets)
                    if (pair.Value != null && m_Copies.TryGetValue(pair.Key, out Transform copy))
                        copy.position = pair.Value.position / Scale;
            }

            void OnDestroy()
            {
                if (s_Current == this) s_Current = null;
            }
        }
    }
}
