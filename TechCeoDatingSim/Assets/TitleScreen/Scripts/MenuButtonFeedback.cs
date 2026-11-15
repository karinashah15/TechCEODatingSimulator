using TechCeoDatingSim.Shared;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TechCeoDatingSim.TitleScreen
{
    /// <summary>
    /// Hover/press feedback for a world-space button: eases its scale up while an XR ray (or
    /// mouse) points at it and plays hover and click sounds. Works with XRUIInputModule.
    /// </summary>
    public class MenuButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] float m_HoverScale = 1.06f;
        [SerializeField] float m_PressScale = 0.97f;
        [SerializeField] float m_Speed = 14f;

        [SerializeField] AudioSource m_AudioSource;
        [SerializeField] AudioClip m_HoverClip;
        [SerializeField] AudioClip m_ClickClip;

        UnityEngine.UI.Selectable m_Selectable;
        Vector3 m_BaseScale;
        bool m_Hovered;
        bool m_Pressed;

        void Awake()
        {
            m_Selectable = GetComponent<UnityEngine.UI.Selectable>();
            m_BaseScale = transform.localScale;
        }

        void OnDisable()
        {
            m_Hovered = m_Pressed = false;
            transform.localScale = m_BaseScale;
        }

        void Update()
        {
            var target = m_Pressed ? m_PressScale : m_Hovered ? m_HoverScale : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, m_BaseScale * target,
                1f - Mathf.Exp(-m_Speed * Time.unscaledDeltaTime));
        }

        bool Interactable => m_Selectable == null || m_Selectable.IsInteractable();

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!Interactable)
                return;
            m_Hovered = true;
            // the scene's Satie sound if it has one, else this button's own clip
            if (GameSound.Has("button_hover"))
                GameSound.Event("button_hover");
            else
                Play(m_HoverClip, 0.6f);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            m_Hovered = false;
            m_Pressed = false;
        }

        public void OnPointerDown(PointerEventData eventData) => m_Pressed = Interactable;

        public void OnPointerUp(PointerEventData eventData) => m_Pressed = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!Interactable)
            {
                // a button that can't be pressed (THIRD DATE: coming soon)
                if (GameSound.Has("button_disabled"))
                    GameSound.Event("button_disabled");
                return;
            }
            // a click: this button's own click sound if it has one (the title menu's), else a made-up one
            if (m_AudioSource != null && m_ClickClip != null)
                Play(m_ClickClip, 1f);
            else
                UiSounds.PlayClick();
        }

        void Play(AudioClip clip, float volume)
        {
            if (m_AudioSource != null && clip != null)
                m_AudioSource.PlayOneShot(clip, volume);
        }
    }
}
