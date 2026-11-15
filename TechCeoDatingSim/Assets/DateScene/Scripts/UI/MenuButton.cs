using TechCeoDatingSim.TitleScreen;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// A small MENU button floating far to your left during a date (point and pull the trigger,
    /// like the answer buttons). Press it and it asks "SURE?"; press again within a few seconds
    /// and you're back at the title screen. It puts itself into every scene with an XR rig other
    /// than the title screen, so there's nothing to add to a scene.
    /// </summary>
    public class MenuButton : MonoBehaviour
    {
        const string k_MenuScene = "TitleScene";
        // where it floats (real-world metres from your head, relative to your seat): 0.85 m away,
        // behind you, just left of straight back (172 degrees round to your left), beside the SKIP
        // button (at 155 degrees) with a gap between
        const float k_Forward = -0.842f;
        const float k_Right = -0.118f;
        const float k_Up = 0.11f;
        const float k_WidthMetres = 0.12f;
        const float k_Width = 240f;
        const float k_Height = 84f;
        // how long it waits for the second press
        const float k_ConfirmSeconds = 3f;
        // moved again once your head's moved this far (real metres), like the other panels
        const float k_Replace = 0.3f;

        static readonly Color k_Normal = new Color(0.08f, 0.07f, 0.1f, 0.9f);
        static readonly Color k_Accent = new Color(1f, 0.74f, 0.28f, 1f);

        float m_WorldScale = 1f;
        TMP_FontAsset m_Font;
        GameObject m_Root;
        Canvas m_Canvas;
        TextMeshProUGUI m_Title, m_Caption;
        float m_ConfirmUntil = -1f;
        int m_PlacedVersion;
        bool m_Placed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || scene.name == k_MenuScene)
                return;
            var go = new GameObject("Menu Button");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<MenuButton>();
        }

        void Start()
        {
            var origin = FindAnyObjectByType<XROrigin>();
            if (origin == null)
            {
                Destroy(gameObject);
                return;
            }
            // the restaurant is built big (the rig is scaled up to match), so size it by the rig
            m_WorldScale = Mathf.Max(0.01f, origin.transform.lossyScale.y);
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
            // the same font as the game's other buttons (Inter), if it's loaded
            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                if (font.name.StartsWith("Inter"))
                {
                    m_Font = font;
                    break;
                }
            Build();
        }

        void OnDestroy()
        {
            if (m_Root != null)
                Destroy(m_Root);
        }

        void Update()
        {
            if (m_Root == null)
                return;
            PlaceIfNeeded();
            if (m_ConfirmUntil >= 0f && Time.unscaledTime > m_ConfirmUntil)
                SetConfirming(false);
        }

        // placed from the same spot as the SKIP button beside it, so the two always stay lined up
        void PlaceIfNeeded()
        {
            if (Camera.main == null)
                return;
            if (m_Canvas.worldCamera == null)
                m_Canvas.worldCamera = Camera.main;
            int version = UIFactory.SharedSeatAnchor(m_WorldScale, out var head, k_Replace);
            if (m_Placed && version == m_PlacedVersion)
                return;
            UIFactory.PlaceBesideSeatFrom(m_Root.transform, head, k_Forward, k_Right, k_Up, m_WorldScale);
            m_PlacedVersion = version;
            m_Placed = true;
        }

        void Pressed()
        {
            if (m_ConfirmUntil < 0f)
                SetConfirming(true);
            else
                SceneManager.LoadScene(k_MenuScene);
        }

        void SetConfirming(bool confirming)
        {
            m_ConfirmUntil = confirming ? Time.unscaledTime + k_ConfirmSeconds : -1f;
            m_Title.text = confirming ? "SURE?" : "MENU";
            m_Caption.text = confirming ? "press again to leave" : "back to the title screen";
        }

        void Build()
        {
            m_Root = new GameObject("Menu Button (panel)", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(m_Root, gameObject.scene);
            var root = (RectTransform)m_Root.transform;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(k_Width, k_Height);
            root.localScale = Vector3.one * (k_WidthMetres * m_WorldScale / k_Width);
            m_Canvas = m_Root.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.worldCamera = Camera.main;
            m_Root.AddComponent<TrackedDeviceGraphicRaycaster>();

            var bg = UIFactory.Image("Button", root, UIShapes.Rounded, Color.white, 26f);
            UIFactory.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.colors = new ColorBlock
            {
                normalColor = k_Normal,
                highlightedColor = Color.Lerp(k_Normal, k_Accent, 0.45f),
                pressedColor = k_Accent,
                selectedColor = k_Normal,
                disabledColor = k_Normal,
                colorMultiplier = 1f,
                fadeDuration = 0.12f,
            };
            button.onClick.AddListener(Pressed);
            bg.gameObject.AddComponent<MenuButtonFeedback>();

            m_Title = UIFactory.Text("Title", bg.rectTransform, "MENU", m_Font, 30f, k_Accent, TextAlignmentOptions.Center);
            m_Title.fontStyle = FontStyles.Bold;
            m_Title.characterSpacing = 10f;
            m_Title.textWrappingMode = TextWrappingModes.NoWrap;
            var trt = m_Title.rectTransform;
            UIFactory.Stretch(trt, 12f, 12f, 8f, 0f);
            trt.anchorMin = new Vector2(0f, 0.42f);

            m_Caption = UIFactory.Text("Caption", bg.rectTransform, "back to the title screen", m_Font, 16f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
            m_Caption.textWrappingMode = TextWrappingModes.NoWrap;
            m_Caption.enableAutoSizing = true;
            m_Caption.fontSizeMin = 10f;
            m_Caption.fontSizeMax = 16f;
            var crt = m_Caption.rectTransform;
            UIFactory.Stretch(crt, 12f, 12f, 0f, 8f);
            crt.anchorMax = new Vector2(1f, 0.42f);
        }
    }
}
