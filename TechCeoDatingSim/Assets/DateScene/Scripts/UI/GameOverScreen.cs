using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TechCeoDatingSim.TitleScreen;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// The end of a failed date. A veil over your eyes flashes (the slap) and then fades the view
    /// to black; behind it the restaurant is put away, leaving you in darkness facing a newspaper
    /// clipping with the headline, and a button back to the menu. It lives on its own object, so
    /// it carries on after the rest of the scene is switched off.
    /// </summary>
    public class GameOverScreen : MonoBehaviour
    {
        /// <summary>The newspaper's photo, to go with its story.</summary>
        public enum Photo
        {
            /// <summary>The restaurant: him at the table, her storming off.</summary>
            Slap,
            /// <summary>Two agents leading her away, press cameras flashing.</summary>
            SpyCaptured,
            /// <summary>Her walking off with a briefcase, a plane taking off behind her.</summary>
            SpyEscaped,
            /// <summary>The two of you at a candlelit table, raising a toast (an innocent date, trusted).</summary>
            SecondDate,
        }

        TMP_FontAsset m_Font;
        Shader m_OverlayShader;
        float m_WorldScale = 4.255f;
        string m_MenuScene;
        string m_Headline;
        string m_Subheadline;
        Photo m_Photo;
        string m_SecondStory;
        string m_DebriefTitle;
        IList<string> m_Debrief;
        string m_Caption;
        Image m_Veil;
        Canvas m_VeilCanvas;
        Coroutine m_VeilRoutine;
        bool m_Finishing;

        static readonly Color k_Paper = new Color(0.93f, 0.91f, 0.85f, 1f);
        static readonly Color k_Ink = new Color(0.08f, 0.08f, 0.08f, 1f);
        static readonly Color k_Accent = new Color(1f, 0.33f, 0.56f, 1f);

        /// <summary>Makes the screen, ready to flash and fade (nothing shows until then).</summary>
        public static GameOverScreen Create(TMP_FontAsset font, Shader overlayShader, float worldScale,
                                            string menuScene, string headline, string subheadline, Photo photo = Photo.Slap,
                                            string secondStory = null, string caption = null,
                                            string debriefTitle = null, IList<string> debrief = null)
        {
            var go = new GameObject("Game Over");
            var screen = go.AddComponent<GameOverScreen>();
            screen.m_Font = font;
            screen.m_OverlayShader = overlayShader;
            screen.m_WorldScale = worldScale;
            screen.m_MenuScene = menuScene;
            screen.m_Headline = headline;
            screen.m_Subheadline = subheadline;
            screen.m_Photo = photo;
            screen.m_SecondStory = secondStory;
            screen.m_DebriefTitle = debriefTitle;
            screen.m_Debrief = debrief;
            screen.m_Caption = caption;
            screen.BuildVeil();
            return screen;
        }

        // ------------------------------------------------------------------ the veil over your eyes

        void BuildVeil()
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            // just in front of your eyes, big enough to fill your view, drawn over everything
            var go = new GameObject("Veil", typeof(RectTransform));
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            go.transform.localRotation = Quaternion.identity;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(4000f, 4000f);
            rt.localScale = Vector3.one * 0.001f; // the camera's own space is in real metres
            m_VeilCanvas = go.AddComponent<Canvas>();
            m_VeilCanvas.renderMode = RenderMode.WorldSpace;
            m_VeilCanvas.sortingOrder = 1000;
            m_Veil = UIFactory.Image("Black", rt, null, new Color(0f, 0f, 0f, 0f));
            m_Veil.raycastTarget = false;
            UIFactory.Stretch(m_Veil.rectTransform);
            if (m_OverlayShader != null)
                m_Veil.material = new Material(m_OverlayShader);
            m_VeilCanvas.enabled = false;
        }

        void SetVeil(Color c)
        {
            if (m_Veil == null)
                return;
            m_Veil.color = c;
            m_VeilCanvas.enabled = c.a > 0.001f;
        }

        /// <summary>A quick flash of colour over your view (e.g. red, as the slap lands).</summary>
        public void Flash(Color colour, float duration)
        {
            if (m_Finishing)
                return;
            if (m_VeilRoutine != null)
                StopCoroutine(m_VeilRoutine);
            m_VeilRoutine = StartCoroutine(FlashRoutine(colour, duration));
        }

        IEnumerator FlashRoutine(Color colour, float duration)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                var c = colour;
                c.a *= 1f - Mathf.SmoothStep(0f, 1f, t / duration);
                SetVeil(c);
                yield return null;
            }
            SetVeil(Color.clear);
        }

        IEnumerator FadeToBlack(float duration)
        {
            var from = m_Veil != null ? m_Veil.color : Color.clear;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                SetVeil(Color.Lerp(from, Color.black, Mathf.SmoothStep(0f, 1f, t / duration)));
                yield return null;
            }
            SetVeil(Color.black);
        }

        // ------------------------------------------------------------------ the end

        /// <summary>Fades to black, puts the restaurant away and shows the newspaper with the menu button.</summary>
        public void Finish()
        {
            if (m_Finishing)
                return;
            m_Finishing = true;
            // the restaurant's music fades out with the restaurant
            TechCeoDatingSim.Shared.SceneMusic.Duck(0f, 2f);
            if (m_VeilRoutine != null)
                StopCoroutine(m_VeilRoutine);
            StartCoroutine(FinishRoutine());
        }

        IEnumerator FinishRoutine()
        {
            yield return FadeToBlack(1.6f);
            HideWorld();
            yield return new WaitForSeconds(0.8f);
            var paper = BuildNewspaper(out var group);
            // the world's gone and the background is black: lift the veil so your hands and pointer show
            SetVeil(Color.clear);

            // the clipping drops into view
            const float duration = 0.8f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                group.alpha = k;
                paper.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, k);
                paper.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(9f, -1.5f, k));
                yield return null;
            }
            group.alpha = 1f;
            paper.localScale = Vector3.one;
            paper.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            group.interactable = group.blocksRaycasts = true;
        }

        // Switches off everything in the scene except you (the XR rig), the UI input and this screen.
        void HideWorld()
        {
            var keep = new HashSet<GameObject> { gameObject };
            var cam = Camera.main;
            if (cam != null)
                keep.Add(cam.transform.root.gameObject);
            foreach (var manager in FindObjectsByType<XRInteractionManager>(FindObjectsInactive.Exclude))
                keep.Add(manager.transform.root.gameObject);
            foreach (var events in FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude))
                keep.Add(events.transform.root.gameObject);
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (!keep.Contains(root))
                    root.SetActive(false);

            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }
            RenderSettings.fog = false;

            // a soft light, so your hands aren't pitch black
            var light = gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.8f;
            transform.rotation = Quaternion.Euler(40f, -30f, 0f);

            // a hand that was holding something may have had its pointer line hidden
            foreach (var line in FindObjectsByType<CurveVisualController>(FindObjectsInactive.Include))
                line.enabled = true;
        }

        // ------------------------------------------------------------------ the newspaper

        RectTransform BuildNewspaper(out CanvasGroup group)
        {
            var cam = Camera.main;
            var head = cam != null ? cam.transform : transform;
            var forward = head.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;

            // 1 canvas unit = 1 real millimetre
            var go = new GameObject("Newspaper", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(head.position + (forward * 0.85f + Vector3.down * 0.05f) * m_WorldScale,
                Quaternion.LookRotation(forward, Vector3.up));
            var root = (RectTransform)go.transform;
            root.sizeDelta = new Vector2(480f, 660f);
            root.localScale = Vector3.one * (0.001f * m_WorldScale);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            group = go.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;

            // the clipping itself (its pivot in the middle, so it can settle as it drops in)
            var paper = UIFactory.Rect("Clipping", root);
            paper.anchorMin = paper.anchorMax = new Vector2(0.5f, 1f);
            paper.pivot = new Vector2(0.5f, 0.5f);
            paper.sizeDelta = new Vector2(420f, 540f);
            paper.anchoredPosition = new Vector2(0f, -280f);

            var shadow = UIFactory.Image("Shadow", paper, null, new Color(0f, 0f, 0f, 0.45f));
            UIFactory.Stretch(shadow.rectTransform, 10f, -6f, 10f, -6f); // offset down and to the right
            var sheet = UIFactory.Image("Paper", paper, null, k_Paper);
            UIFactory.Stretch(sheet.rectTransform);

            var masthead = Label(paper, "THE DAILY LEDGER", 14f, 52f, 40f, FontStyles.Bold, TextAlignmentOptions.Center, 20f);
            masthead.characterSpacing = 4f;
            Rule(paper, 68f, 3f);
            Rule(paper, 74f, 1f);
            // the date on the left, the edition on the right, each in its own half so they can't overlap
            var date = DateTime.Now.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
            var dateLabel = Label(paper, date, 79f, 15f, 11f, FontStyles.Bold, TextAlignmentOptions.Left, 22f);
            dateLabel.rectTransform.offsetMax = new Vector2(-170f, dateLabel.rectTransform.offsetMax.y);
            var edition = Label(paper, "LATE EDITION", 79f, 15f, 11f, FontStyles.Bold, TextAlignmentOptions.Right, 22f);
            edition.rectTransform.offsetMin = new Vector2(270f, edition.rectTransform.offsetMin.y);
            Rule(paper, 97f, 1f);

            var headline = Label(paper, m_Headline, 106f, 136f, 64f, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Center, 20f);
            headline.textWrappingMode = TextWrappingModes.Normal;
            headline.fontSizeMin = 24f;
            headline.lineSpacing = -10f;
            var sub = Label(paper, m_Subheadline, 246f, 42f, 17f, FontStyles.Italic, TextAlignmentOptions.Center, 30f);
            sub.color = new Color(0.25f, 0.25f, 0.25f);
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.fontSizeMin = 10f;
            Rule(paper, 292f, 1f);

            // a grainy photo of what happened (with its caption), and columns of print
            var photo = UIFactory.Image("Photo", paper, Halftone(m_Photo), Color.white);
            Place(photo.rectTransform, 22f, 304f, 196f, 136f);
            var caption = UIFactory.Text("Caption", paper, string.IsNullOrWhiteSpace(m_Caption) ? Caption(m_Photo) : m_Caption, m_Font, 9f, new Color(0.25f, 0.25f, 0.25f), TextAlignmentOptions.TopLeft);
            caption.fontStyle = FontStyles.Italic;
            caption.textWrappingMode = TextWrappingModes.Normal;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 6f;
            caption.fontSizeMax = 9f;
            caption.overflowMode = TextOverflowModes.Truncate;
            Place(caption.rectTransform, 22f, 442f, 196f, 20f);
            var rng = new System.Random(11);
            Column(paper, 232f, 304f, 166f, 148f, rng);
            if (string.IsNullOrWhiteSpace(m_SecondStory))
            {
                Column(paper, 22f, 466f, 182f, 58f, rng);
                Column(paper, 216f, 466f, 182f, 58f, rng);
            }
            else
            {
                // a second, smaller story along the bottom (e.g. what happened next)
                Rule(paper, 465f, 1f);
                var second = Label(paper, m_SecondStory, 469f, 22f, 16f, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Center, 22f);
                second.characterSpacing = 1f;
                Column(paper, 22f, 495f, 182f, 32f, rng);
                Column(paper, 216f, 495f, 182f, 32f, rng);
            }

            // what you missed (when she got away): a card just to the right of the clipping
            if (m_Debrief != null && m_Debrief.Count > 0)
                BuildDebrief(root);

            // and the way out
            var bg = UIFactory.Image("Back to Menu", root, UIShapes.Rounded, Color.white, 22f);
            var brt = bg.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(280f, 66f);
            brt.anchoredPosition = new Vector2(0f, 46f);
            bg.raycastTarget = true;
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var normal = new Color(0.13f, 0.12f, 0.15f, 0.96f);
            button.colors = new ColorBlock
            {
                normalColor = normal,
                highlightedColor = Color.Lerp(normal, k_Accent, 0.55f),
                pressedColor = k_Accent,
                selectedColor = normal,
                disabledColor = normal,
                colorMultiplier = 1f,
                fadeDuration = 0.12f,
            };
            button.onClick.AddListener(BackToMenu);
            bg.gameObject.AddComponent<MenuButtonFeedback>();
            var label = UIFactory.Text("Label", brt, "BACK TO MENU", m_Font, 26f, Color.white, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 8f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMax = 26f;
            label.fontSizeMin = 14f;
            UIFactory.Stretch(label.rectTransform, 16f, 16f, 6f, 6f);
            return paper;
        }

        // A dark card beside the newspaper: a heading, then a line for each clue.
        void BuildDebrief(RectTransform root)
        {
            const float width = 300f, height = 470f;
            var card = UIFactory.Rect("Why", root);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 1f);
            card.pivot = new Vector2(0f, 1f);
            card.sizeDelta = new Vector2(width, height);
            card.anchoredPosition = new Vector2(232f, -45f);   // just right of the clipping (420 wide, centred)
            card.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            var shadow = UIFactory.Image("Shadow", card, UIShapes.Rounded, new Color(0f, 0f, 0f, 0.45f), 16f);
            UIFactory.Stretch(shadow.rectTransform, 8f, -6f, 8f, -6f);
            var panel = UIFactory.Image("Panel", card, UIShapes.Rounded, new Color(0.1f, 0.09f, 0.12f, 0.97f), 16f);
            UIFactory.Stretch(panel.rectTransform);

            var title = UIFactory.Text("Title", card, (m_DebriefTitle ?? "").ToUpperInvariant(), m_Font, 22f, k_Accent, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 4f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.enableAutoSizing = true;
            title.fontSizeMin = 12f;
            title.fontSizeMax = 22f;
            UIFactory.TopBar(title.rectTransform, 16f, 30f, 16f);
            var rule = UIFactory.Image("Rule", card, null, new Color(1f, 0.33f, 0.56f, 0.6f));
            UIFactory.TopBar(rule.rectTransform, 52f, 2f, 20f);

            var lines = new System.Text.StringBuilder();
            foreach (var clue in m_Debrief)
                if (!string.IsNullOrWhiteSpace(clue))
                    lines.Append("- ").Append(clue.Trim()).Append("\n");
            var body = UIFactory.Text("Clues", card, lines.ToString().TrimEnd(), m_Font, 15f, new Color(1f, 1f, 1f, 0.9f), TextAlignmentOptions.TopLeft);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.enableAutoSizing = true;
            body.fontSizeMin = 8f;
            body.fontSizeMax = 15f;
            body.paragraphSpacing = 6f;
            body.overflowMode = TextOverflowModes.Truncate;
            UIFactory.Stretch(body.rectTransform, 20f, 18f, 66f, 18f);
        }

        void BackToMenu()
        {
            Time.timeScale = 1f;
            if (!string.IsNullOrEmpty(m_MenuScene))
                SceneManager.LoadScene(m_MenuScene);
        }

        TextMeshProUGUI Label(RectTransform paper, string text, float top, float height, float size, FontStyles style,
                              TextAlignmentOptions align, float inset = 16f)
        {
            var t = UIFactory.Text("Text", paper, text, m_Font, size, k_Ink, align);
            t.fontStyle = style;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            // shrink to fit rather than run off the paper (where black print on the black void vanishes)
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = size * 0.4f;
            t.overflowMode = TextOverflowModes.Truncate;
            UIFactory.TopBar(t.rectTransform, top, height, inset);
            return t;
        }

        static void Rule(RectTransform paper, float top, float thickness)
        {
            var line = UIFactory.Image("Rule", paper, null, k_Ink);
            UIFactory.TopBar(line.rectTransform, top, thickness, 16f);
        }

        static void Place(RectTransform rt, float left, float top, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(left, -top);
            rt.sizeDelta = new Vector2(width, height);
        }

        // lines of tiny print, suggested by grey bars
        static void Column(RectTransform paper, float left, float top, float width, float height, System.Random rng)
        {
            const float pitch = 10f;
            int lines = Mathf.FloorToInt(height / pitch);
            for (int i = 0; i < lines; i++)
            {
                bool paragraphEnd = rng.NextDouble() < 0.14;
                float w = width * (paragraphEnd ? 0.35f + 0.4f * (float)rng.NextDouble() : 0.9f + 0.1f * (float)rng.NextDouble());
                var bar = UIFactory.Image("Print", paper, null, new Color(0.35f, 0.35f, 0.35f, 0.75f));
                Place(bar.rectTransform, left, top + i * pitch, w, 4.5f);
            }
        }

        static string Caption(Photo photo)
        {
            switch (photo)
            {
                case Photo.SpyCaptured: return "Agents lead the woman known as \"Emily Smith\" away after a tip-off.";
                case Photo.SpyEscaped: return "\"Emily Smith\" was last seen boarding a flight to Sicily.";
                case Photo.SecondDate: return "The couple were seen toasting their second date.";
                default: return "The restaurant moments after the date came to a sudden end.";
            }
        }

        // A grainy black-and-white photo of what happened (see Photo).
        static Sprite Halftone(Photo photo)
        {
            const int w = 196, h = 136;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Newspaper Photo", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            var rng = new System.Random(5);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                float tone = Scene(photo, u, v);
                tone += ((float)rng.NextDouble() - 0.5f) * 0.12f;                      // film grain
                // printed as a dot screen
                float cell = 4f;
                float cx = (x % cell) - cell * 0.5f, cy = (y % cell) - cell * 0.5f;
                float dot = Mathf.Sqrt(cx * cx + cy * cy) / (cell * 0.72f);
                float ink = dot < 1f - tone ? 0.12f : 0.92f;
                byte b = (byte)(Mathf.Clamp01(ink) * 255f);
                px[y * w + x] = new Color32(b, b, (byte)(b * 0.97f), 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        // How light the photo is at (u, v): 0 black, 1 white; v runs from the bottom up.
        static float Scene(Photo photo, float u, float v)
        {
            float tone;
            switch (photo)
            {
                case Photo.SpyCaptured:
                    // outside at night, by flashbulb: a wall, the pavement, two big agents in dark
                    // suits leading her between them, and the press cameras' flashes
                    tone = 0.34f - 0.08f * v;                                            // dark wall
                    if (v < 0.16f) tone = 0.24f;                                          // pavement
                    float her = Figure(u, v, 0.5f, 0.04f, 0.92f, 0.8f);                    // her light coat, lit up
                    if (her < 1f) tone = her;
                    tone = Mathf.Min(tone, Figure(u, v, 0.2f, 0.04f, 1.05f, 0f));          // agent
                    tone = Mathf.Min(tone, Figure(u, v, 0.8f, 0.04f, 1.05f, 0f));          // agent
                    tone = Mathf.Max(tone, Flash(u, v, 0.1f, 0.86f, 0.15f));
                    tone = Mathf.Max(tone, Flash(u, v, 0.9f, 0.82f, 0.17f));
                    tone = Mathf.Max(tone, Flash(u, v, 0.62f, 0.95f, 0.1f));
                    return tone;
                case Photo.SpyEscaped:
                    // an airfield at dusk: a pale sky, the tarmac, her walking away with a briefcase,
                    // and a plane climbing away
                    tone = 0.82f - 0.25f * v;
                    if (v < 0.3f) tone = 0.42f;
                    if (v < 0.3f && v > 0.14f && Mathf.Abs(v - 0.22f) < 0.012f && Mathf.Repeat(u * 9f, 1f) < 0.55f)
                        tone = 0.8f;                                                        // runway markings
                    tone = Mathf.Min(tone, Figure(u, v, 0.32f, 0.08f, 1f, 0.1f));
                    tone = Mathf.Min(tone, Box(u, v, 0.52f, 0.26f, 0.05f, 0.011f, 0.1f));  // her arm
                    tone = Mathf.Min(tone, Box(u, v, 0.58f, 0.245f, 0.022f, 0.006f, 0.1f)); // the handle
                    tone = Mathf.Min(tone, Box(u, v, 0.58f, 0.19f, 0.06f, 0.05f, 0.1f));   // her briefcase
                    tone = Mathf.Min(tone, Plane(u, v, 0.73f, 0.72f));
                    return tone;
                case Photo.SecondDate:
                    // a candlelit table for two: the pair seated facing each other, glasses raised
                    tone = 0.5f - 0.2f * v;                                                  // dim restaurant wall
                    if (v < 0.34f) tone = 0.72f;                                              // white table cloth
                    if (v > 0.3f && v < 0.36f) tone = 0.3f;                                   // table edge
                    tone = Mathf.Min(tone, Figure(u, v, 0.24f, 0.3f, 0.95f));                 // him
                    tone = Mathf.Min(tone, Figure(u, v, 0.76f, 0.3f, 0.95f, 0.2f));           // her
                    tone = Mathf.Min(tone, Box(u, v, 0.43f, 0.6f, 0.012f, 0.06f, 0.15f));    // his glass, raised
                    tone = Mathf.Min(tone, Box(u, v, 0.57f, 0.6f, 0.012f, 0.06f, 0.15f));    // hers
                    if (Box(u, v, 0.5f, 0.42f, 0.012f, 0.07f, 0f) < 1f) tone = 0.85f;         // the candle (pale)
                    tone = Mathf.Max(tone, Flash(u, v, 0.5f, 0.52f, 0.08f));                  // its flame
                    return tone;
                default:
                    // the restaurant: him seated at the table, her standing, turned away
                    tone = 0.62f - 0.25f * v;                                                // wall, darker up high
                    if (v < 0.34f) tone = 0.45f;                                              // table cloth
                    if (v > 0.3f && v < 0.36f) tone = 0.25f;                                  // table edge
                    tone = Mathf.Min(tone, Figure(u, v, 0.28f, 0.3f, 0.95f));                 // seated diner
                    tone = Mathf.Min(tone, Figure(u, v, 0.72f, 0.12f, 1.35f));                // standing, turned away
                    return tone;
            }
        }

        // darkness of a head-and-shoulders figure standing on (cu, v0), scaled by s
        static float Figure(float u, float v, float cu, float v0, float s, float dark = 0.12f)
        {
            float du = (u - cu) / (0.11f * s), dv = (v - (v0 + 0.36f * s)) / (0.1f * s);
            bool head = du * du + dv * dv < 1f;
            float bu = (u - cu) / (0.2f * s), bv = (v - v0) / (0.3f * s);
            bool body = bv > 0f && bv < 1f && Mathf.Abs(bu) < 1f - 0.35f * bv;
            return head || body ? dark : 1f;
        }

        // a solid box centred on (cu, cv), half-sizes (hu, hv)
        static float Box(float u, float v, float cu, float cv, float hu, float hv, float dark)
            => Mathf.Abs(u - cu) < hu && Mathf.Abs(v - cv) < hv ? dark : 1f;

        // a camera flash: a bright burst fading out from (cu, cv)
        static float Flash(float u, float v, float cu, float cv, float r)
        {
            float d = new Vector2((u - cu) * 1.4f, v - cv).magnitude / r;
            return d < 1f ? Mathf.Lerp(1f, 0f, d) : 0f;
        }

        // a small airliner climbing away to the right: its body, wings and tail
        static float Plane(float u, float v, float cu, float cv)
        {
            const float tilt = 0.25f;
            float along = (u - cu) + (v - cv) * tilt, across = (v - cv) - (u - cu) * tilt;
            bool body = (along / 0.17f) * (along / 0.17f) + (across / 0.025f) * (across / 0.025f) < 1f;
            bool wing = Mathf.Abs(across) < 0.11f && Mathf.Abs(along + 0.01f + across * 0.35f) < 0.022f;
            bool tail = along < -0.12f && along > -0.17f && across > 0f && across < 0.07f + (along + 0.12f) * 0.6f;
            return body || wing || tail ? 0.1f : 1f;
        }
    }
}
