using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// The restaurant is built at the asset pack's native scale (about 4.26x real size) and the
    /// XR Origin is scaled up to match. Real gravity would make thrown props fall in slow motion
    /// in that world, so this scales gravity by the same factor while the scene is loaded and
    /// restores it afterwards.
    /// </summary>
    public class WorldScaleGravity : MonoBehaviour
    {
        [Tooltip("World units per real-world metre. Match the XR Origin's scale.")]
        [SerializeField] float m_WorldScale = 4.255f;

        Vector3 m_PreviousGravity;

        void OnEnable()
        {
            m_PreviousGravity = Physics.gravity;
            Physics.gravity = new Vector3(0f, -9.81f * m_WorldScale, 0f);
        }

        void OnDisable() => Physics.gravity = m_PreviousGravity;
    }
}
