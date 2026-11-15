using System.Collections;
using UnityEngine;

namespace TechCeoDatingSim.TitleScreen
{
    /// <summary>
    /// Full-view fade to and from black. Lives on a Screen Space - Camera canvas a few
    /// centimetres in front of the XR camera, so it covers both eyes. The canvas is disabled
    /// while fully clear so it costs no fill rate on Quest.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
    public class ScreenFader : MonoBehaviour
    {
        [SerializeField] float m_Duration = 0.8f;
        [SerializeField] bool m_StartBlack = true;

        Canvas m_Canvas;
        CanvasGroup m_Group;
        Coroutine m_Running;

        void Awake()
        {
            m_Canvas = GetComponent<Canvas>();
            m_Group = GetComponent<CanvasGroup>();
            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;

            if (m_Canvas.renderMode == RenderMode.ScreenSpaceCamera && m_Canvas.worldCamera == null)
                m_Canvas.worldCamera = Camera.main;

            SetAlpha(m_StartBlack ? 1f : 0f);
        }

        public Coroutine FadeIn() => FadeTo(0f);

        public Coroutine FadeOut() => FadeTo(1f);

        public Coroutine FadeTo(float alpha)
        {
            if (m_Running != null)
                StopCoroutine(m_Running);
            m_Running = StartCoroutine(FadeRoutine(alpha));
            return m_Running;
        }

        IEnumerator FadeRoutine(float target)
        {
            var from = m_Group.alpha;
            for (float t = 0f; t < m_Duration; t += Time.unscaledDeltaTime)
            {
                SetAlpha(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / m_Duration)));
                yield return null;
            }

            SetAlpha(target);
            m_Running = null;
        }

        void SetAlpha(float alpha)
        {
            m_Group.alpha = alpha;
            m_Canvas.enabled = alpha > 0.001f;
        }
    }
}
