using System;
using TechCeoDatingSim.Shared;
using UnityEngine;
using UnityEngine.Events;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// How annoyed the date is with you, from 0 (calm) to 1 (furious). Breaking things adds to it
    /// (see <see cref="Breakable"/>); later systems such as the conversation can add or calm it too.
    /// </summary>
    public class DateAnger : MonoBehaviour
    {
        [Range(0f, 1f)]
        [SerializeField] float m_Anger;
        [Tooltip("Invoked with the new anger (0-1) whenever it changes.")]
        [SerializeField] UnityEvent<float> m_AngerChanged = new UnityEvent<float>();
        [Tooltip("Invoked once when the bar fills up completely.")]
        [SerializeField] UnityEvent m_Furious = new UnityEvent();

        public static DateAnger instance { get; private set; }

        bool m_Locked;

        /// <summary>Current anger, 0 (calm) to 1 (furious).</summary>
        public float anger => m_Anger;
        public bool isFurious => m_Anger >= 0.999f;
        /// <summary>True once the date's over: her anger no longer changes (see <see cref="Lock"/>).</summary>
        public bool isLocked => m_Locked;

        /// <summary>
        /// The date's over and she's going home: from now on nothing changes her anger (breaking
        /// things after she's gone doesn't count).
        /// </summary>
        public void Lock() => m_Locked = true;

        /// <summary>Raised with (previous, current) anger whenever it changes.</summary>
        public event Action<float, float> changed;

        public UnityEvent<float> angerChanged => m_AngerChanged;
        public UnityEvent furious => m_Furious;

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        /// <summary>Adds to her anger (fraction of the full bar).</summary>
        public void Add(float amount)
        {
            if (amount > 0f)
                Set(m_Anger + amount);
        }

        /// <summary>Calms her down by a fraction of the full bar.</summary>
        public void Calm(float amount)
        {
            if (amount > 0f)
                Set(m_Anger - amount);
        }

        public void Set(float value)
        {
            if (m_Locked)
                return;
            float previous = m_Anger;
            bool wasFurious = isFurious;
            m_Anger = Mathf.Clamp01(value);
            if (Mathf.Approximately(previous, m_Anger))
                return;
            changed?.Invoke(previous, m_Anger);
            m_AngerChanged.Invoke(m_Anger);
            GameSound.Signal("anger", m_Anger);
            if (!wasFurious && isFurious)
                m_Furious.Invoke();
        }

        /// <summary>Adds anger if there's a date in the scene.</summary>
        public static void Report(float amount)
        {
            if (instance != null)
                instance.Add(amount);
        }
    }
}
