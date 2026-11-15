using UnityEngine;

namespace TechCeoDatingSim.TitleScreen
{
    /// <summary>Rotates a UI element (the crosshair around the logo heart) at a steady rate.</summary>
    public class SlowSpin : MonoBehaviour
    {
        [SerializeField] float m_DegreesPerSecond = -20f;

        void Update() => transform.Rotate(0f, 0f, m_DegreesPerSecond * Time.deltaTime, Space.Self);
    }
}
