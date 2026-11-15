using System;
using System.Collections;
using System.Collections.Generic;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TechCeoDatingSim.TitleScreen
{
    /// <summary>
    /// Drives the title screen: fades the menu in, then handles the date buttons (each fades to
    /// black and loads its date's scene) and Quit. A date with no scene yet is shown as coming soon.
    /// </summary>
    public class TitleScreenController : MonoBehaviour
    {
        /// <summary>One of the dates you can pick on the title screen.</summary>
        [Serializable]
        public class DateChoice
        {
            public UnityEngine.UI.Button button;
            [Tooltip("The scene this date starts. It must be in the Build Profile's scene list. Leave it empty if " +
                     "the date isn't made yet: its button is greyed out and says it's coming soon.")]
            public string scene;
        }

        [Tooltip("The dates on the menu, each with its button and scene.")]
        [SerializeField] List<DateChoice> m_Dates = new List<DateChoice>();
        [Tooltip("Shown under a date's name while it has no scene yet.")]
        [SerializeField] string m_ComingSoon = "COMING SOON";

        [Tooltip("Only used if there are no dates above: the scene the Start button loads.")]
        [SerializeField] string m_FirstSceneName = "SampleScene";

        [SerializeField] CanvasGroup m_MenuGroup;
        [Tooltip("Only used if there are no dates above.")]
        [SerializeField] UnityEngine.UI.Button m_StartButton;
        [SerializeField] UnityEngine.UI.Button m_QuitButton;
        [SerializeField] ScreenFader m_Fader;

        [Header("Intro")]
        [SerializeField] float m_MenuDelay = 0.6f;
        [SerializeField] float m_MenuFadeDuration = 1.2f;
        [SerializeField] float m_MenuRiseDistance = 0.06f;

        bool m_Busy;

        public string FirstSceneName
        {
            get => m_FirstSceneName;
            set => m_FirstSceneName = value;
        }

        void Awake()
        {
            if (m_Dates.Count == 0)
            {
                if (m_StartButton != null)
                    m_StartButton.onClick.AddListener(StartGame);
            }
            foreach (var date in m_Dates)
            {
                if (date == null || date.button == null)
                    continue;
                if (string.IsNullOrWhiteSpace(date.scene))
                {
                    // not made yet
                    date.button.interactable = false;
                    var label = date.button.GetComponentInChildren<TMP_Text>();
                    if (label != null && !string.IsNullOrEmpty(m_ComingSoon))
                        label.text = $"{label.text}\n<size=50%>{m_ComingSoon}</size>";
                    continue;
                }
                var scene = date.scene;
                date.button.onClick.AddListener(() => StartDate(scene));
            }
            if (m_QuitButton != null)
                m_QuitButton.onClick.AddListener(QuitGame);
        }

        void OnDestroy()
        {
            if (m_StartButton != null)
                m_StartButton.onClick.RemoveListener(StartGame);
            foreach (var date in m_Dates)
                if (date != null && date.button != null)
                    date.button.onClick.RemoveAllListeners();
            if (m_QuitButton != null)
                m_QuitButton.onClick.RemoveListener(QuitGame);
        }

        IEnumerator Start()
        {
            if (m_Fader != null)
                m_Fader.FadeIn();

            if (m_MenuGroup == null)
                yield break;

            var menu = m_MenuGroup.transform;
            var restPosition = menu.localPosition;
            var rise = Vector3.up * m_MenuRiseDistance;
            var startPosition = restPosition - (menu.parent != null ? menu.parent.InverseTransformVector(rise) : rise);

            SetMenuInteractable(false);
            m_MenuGroup.alpha = 0f;
            menu.localPosition = startPosition;

            yield return new WaitForSeconds(m_MenuDelay);

            for (float t = 0f; t < m_MenuFadeDuration; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / m_MenuFadeDuration);
                m_MenuGroup.alpha = k;
                menu.localPosition = Vector3.LerpUnclamped(startPosition, restPosition, k);
                yield return null;
            }

            m_MenuGroup.alpha = 1f;
            menu.localPosition = restPosition;
            SetMenuInteractable(true);
        }

        /// <summary>Fades to black and loads the first gameplay scene.</summary>
        public void StartGame() => StartDate(m_Dates.Count > 0 && m_Dates[0] != null ? m_Dates[0].scene : m_FirstSceneName);

        /// <summary>Fades to black and loads a date's scene.</summary>
        public void StartDate(string scene)
        {
            if (m_Busy || string.IsNullOrWhiteSpace(scene))
                return;

            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"[TitleScreen] Scene '{scene}' is not in the build scene list. " +
                               "Add it under File > Build Profiles, or change the scene for that date on " + name + ".", this);
                return;
            }

            StartCoroutine(StartGameRoutine(scene));
        }

        /// <summary>Quits the app (or leaves Play mode in the Editor).</summary>
        public void QuitGame()
        {
            if (m_Busy)
                return;

            StartCoroutine(QuitRoutine());
        }

        IEnumerator StartGameRoutine(string scene)
        {
            m_Busy = true;
            SetMenuInteractable(false);
            // the case file snaps shut as the screen fades (the sound stops with the scene)
            GameSound.Event("start_date");
            // and the music fades with the picture
            SceneMusic.Duck(0f, 0.8f);

            var load = SceneManager.LoadSceneAsync(scene);
            load.allowSceneActivation = false;

            if (m_Fader != null)
                yield return m_Fader.FadeOut();

            load.allowSceneActivation = true;
        }

        IEnumerator QuitRoutine()
        {
            m_Busy = true;
            SetMenuInteractable(false);

            if (m_Fader != null)
                yield return m_Fader.FadeOut();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void SetMenuInteractable(bool interactable)
        {
            if (m_MenuGroup == null)
                return;

            m_MenuGroup.interactable = interactable;
            m_MenuGroup.blocksRaycasts = interactable;
        }
    }
}
