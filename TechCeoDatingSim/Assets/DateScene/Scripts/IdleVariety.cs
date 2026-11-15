using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Starts a looping idle at a random point in its cycle and at a slightly different speed,
    /// so several characters sharing the same clip never move in sync.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class IdleVariety : MonoBehaviour
    {
        [SerializeField] Vector2 m_SpeedRange = new Vector2(0.9f, 1.1f);

        void Start()
        {
            var animator = GetComponent<Animator>();
            animator.speed = Random.Range(m_SpeedRange.x, m_SpeedRange.y);
            var state = animator.GetCurrentAnimatorStateInfo(0);
            animator.Play(state.fullPathHash, 0, Random.value);
        }
    }
}
