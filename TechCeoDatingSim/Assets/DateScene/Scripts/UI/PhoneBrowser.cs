using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// Her phone, opened up: a phone-shaped panel floating beside you while you hold her phone.
    /// It opens on her home screen: her notifications (tap one to open it) and her apps below
    /// (Messages, Instagram, Mail, Calendar, Photos, Contacts, Notes). Tap a conversation, an
    /// email, a photo or a note to open it, the back arrow to go back, and HOME along the bottom
    /// to get back to the home screen. Point and pull the trigger, like the answer buttons.
    /// What's on it comes from a <see cref="PhoneContents"/>.
    /// </summary>
    public class PhoneBrowser : MonoBehaviour
    {
        enum App { Home, Messages, Instagram, Email, Calendar, Photos, Contacts, Notes }

        // the home screen's app buttons: the app, its name, its colour
        static readonly (App app, string label, Color colour)[] k_Apps =
        {
            (App.Messages, "Messages", new Color(0.2f, 0.72f, 0.36f, 1f)),
            (App.Instagram, "Instagram", new Color(0.78f, 0.24f, 0.55f, 1f)),
            (App.Email, "Mail", new Color(0.22f, 0.5f, 0.92f, 1f)),
            (App.Calendar, "Calendar", new Color(0.88f, 0.27f, 0.25f, 1f)),
            (App.Photos, "Photos", new Color(0.93f, 0.6f, 0.18f, 1f)),
            (App.Contacts, "Contacts", new Color(0.45f, 0.47f, 0.52f, 1f)),
            (App.Notes, "Notes", new Color(0.86f, 0.72f, 0.2f, 1f)),
        };

        // canvas units (the panel is k_Width across)
        const float k_Width = 480f;
        const float k_Height = 820f;
        const float k_Bezel = 14f;
        const float k_StatusHeight = 40f;
        const float k_HeaderHeight = 64f;
        const float k_TabHeight = 84f;
        const float k_Pad = 18f;

        // placement (real-world metres, relative to your head and seat facing)
        const float k_WidthMetres = 0.27f;
        const float k_Forward = 0.55f;
        const float k_Right = 0.42f;
        const float k_Up = 0f;
        const float k_FadeTime = 0.25f;

        static readonly Color k_Body = new Color(0.05f, 0.05f, 0.06f, 0.98f);
        static readonly Color k_Screen = new Color(0.1f, 0.1f, 0.12f, 1f);
        static readonly Color k_Row = new Color(0.15f, 0.15f, 0.18f, 1f);
        static readonly Color k_RowHover = new Color(0.24f, 0.23f, 0.28f, 1f);
        static readonly Color k_Accent = new Color(1f, 0.33f, 0.56f, 1f);
        static readonly Color k_Their = new Color(0.22f, 0.21f, 0.26f, 1f);
        static readonly Color k_Dim = new Color(1f, 1f, 1f, 0.55f);

        PhoneContents m_Contents;
        TMP_FontAsset m_Font;
        float m_WorldScale = 4.255f;
        Canvas m_Canvas;
        CanvasGroup m_Group;
        RectTransform m_Screen;
        RectTransform m_Content;
        TextMeshProUGUI m_Title;
        TextMeshProUGUI m_Clock;
        GameObject m_Back;
        App m_App = App.Home;
        Action m_BackAction;
        Coroutine m_Fade;
        bool m_Shown;
        readonly Dictionary<PhoneContents.Photo, Texture2D> m_Placeholders = new Dictionary<PhoneContents.Photo, Texture2D>();

        public bool isShown => m_Shown;

        /// <summary>Makes the panel (hidden until <see cref="Show"/>).</summary>
        public static PhoneBrowser Create(PhoneContents contents, TMP_FontAsset font, float worldScale)
        {
            var go = new GameObject("Her Phone (screen)", typeof(RectTransform));
            var browser = go.AddComponent<PhoneBrowser>();
            browser.m_Contents = contents != null ? contents : ScriptableObject.CreateInstance<PhoneContents>();
            browser.m_Font = font;
            browser.m_WorldScale = worldScale;
            browser.Build();
            browser.OpenApp(App.Home);
            return browser;
        }

        /// <summary>Opens it beside you.</summary>
        public void Show()
        {
            if (m_Shown)
                return;
            m_Shown = true;
            UIFactory.PlaceBesideSeat(transform, m_Canvas, k_Forward, k_Right, k_Up, m_WorldScale);
            UIFactory.KeepAboveTable(transform, 0.13f, m_WorldScale);
            UpdateClock();
            FadeTo(1f);
        }

        public void Hide()
        {
            if (!m_Shown)
                return;
            m_Shown = false;
            FadeTo(0f);
        }

        void FadeTo(float target)
        {
            if (m_Fade != null)
                StopCoroutine(m_Fade);
            if (isActiveAndEnabled)
                m_Fade = StartCoroutine(Fade(target));
            else
                SetAlpha(target);
        }

        IEnumerator Fade(float target)
        {
            float from = m_Group.alpha;
            if (target > 0f)
                m_Canvas.enabled = true;
            for (float t = 0f; t < k_FadeTime; t += Time.deltaTime)
            {
                SetAlpha(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / k_FadeTime)));
                yield return null;
            }
            SetAlpha(target);
            m_Fade = null;
        }

        void SetAlpha(float a)
        {
            m_Group.alpha = a;
            m_Group.interactable = a > 0.99f;
            m_Group.blocksRaycasts = a > 0.01f;
            m_Canvas.enabled = a > 0.001f;
        }

        void Update()
        {
            if (m_Shown)
                UpdateClock();
        }

        void UpdateClock() => m_Clock.text = DateTime.Now.ToString("h:mm", CultureInfo.InvariantCulture);

        void OnDestroy()
        {
            foreach (var texture in m_Placeholders.Values)
                if (texture != null)
                    Destroy(texture);
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            var root = (RectTransform)transform;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(k_Width, k_Height);
            root.localScale = Vector3.one * (k_WidthMetres * m_WorldScale / k_Width);
            m_Canvas = gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.worldCamera = Camera.main;
            gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            m_Group = gameObject.AddComponent<CanvasGroup>();
            SetAlpha(0f);

            var body = UIFactory.Image("Phone", root, UIShapes.Rounded, k_Body, 56f);
            UIFactory.Stretch(body.rectTransform);
            var screen = UIFactory.Image("Screen", body.rectTransform, UIShapes.Rounded, k_Screen, 44f);
            m_Screen = screen.rectTransform;
            UIFactory.Stretch(m_Screen, k_Bezel, k_Bezel, k_Bezel, k_Bezel);

            // status bar: the time, and whose phone it is
            m_Clock = UIFactory.Text("Clock", m_Screen, "", m_Font, 20f, Color.white, TextAlignmentOptions.MidlineLeft);
            m_Clock.fontStyle = FontStyles.Bold;
            UIFactory.TopBar(m_Clock.rectTransform, 8f, k_StatusHeight - 8f, 30f);
            var owner = UIFactory.Text("Owner", m_Screen, $"{m_Contents.owner}'s phone", m_Font, 16f, k_Dim, TextAlignmentOptions.MidlineRight);
            owner.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.TopBar(owner.rectTransform, 8f, k_StatusHeight - 8f, 30f);

            // header: back arrow and the title of what's open
            m_Title = UIFactory.Text("Title", m_Screen, "", m_Font, 28f, Color.white, TextAlignmentOptions.Center);
            m_Title.fontStyle = FontStyles.Bold;
            m_Title.textWrappingMode = TextWrappingModes.NoWrap;
            m_Title.overflowMode = TextOverflowModes.Ellipsis;
            UIFactory.TopBar(m_Title.rectTransform, k_StatusHeight, k_HeaderHeight, 76f);
            var back = Button(m_Screen, "Back", Color.clear, new Color(1f, 1f, 1f, 0.12f), () => m_BackAction?.Invoke(), 20f);
            var backRect = back.rectTransform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(0f, 1f);
            backRect.pivot = new Vector2(0f, 1f);
            backRect.sizeDelta = new Vector2(64f, k_HeaderHeight - 8f);
            backRect.anchoredPosition = new Vector2(10f, -k_StatusHeight - 4f);
            var arrow = UIFactory.Text("Arrow", backRect, "<", m_Font, 36f, k_Accent, TextAlignmentOptions.Center);
            arrow.fontStyle = FontStyles.Bold;
            UIFactory.Stretch(arrow.rectTransform);
            m_Back = back.gameObject;

            // what's open
            m_Content = UIFactory.Rect("Content", m_Screen);
            UIFactory.Stretch(m_Content, k_Pad, k_Pad, k_StatusHeight + k_HeaderHeight + 4f, k_TabHeight + 6f);

            // the home button along the bottom
            var bar = UIFactory.Rect("Home Bar", m_Screen);
            bar.anchorMin = new Vector2(0.25f, 0f);
            bar.anchorMax = new Vector2(0.75f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.offsetMin = new Vector2(0f, 16f);
            bar.offsetMax = new Vector2(0f, 16f + k_TabHeight - 24f);
            var home = Button(bar, "Home", k_Row, k_RowHover, () => OpenApp(App.Home), 26f).rectTransform;
            UIFactory.Stretch(home);
            var label = UIFactory.Text("Label", home, "HOME", m_Font, 18f, Color.white, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 6f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Stretch(label.rectTransform);
        }

        // A plain button: an image that tints when pointed at.
        Image Button(Transform parent, string name, Color colour, Color hover, Action onClick, float corner)
        {
            var image = UIFactory.Image(name, parent, UIShapes.Rounded, Color.white, corner);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.colors = new ColorBlock
            {
                normalColor = colour,
                highlightedColor = hover,
                pressedColor = Color.Lerp(hover, k_Accent, 0.5f),
                selectedColor = colour,
                disabledColor = colour,
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            button.onClick.AddListener(() =>
            {
                UiSounds.PlayClick(0.7f);
                onClick();
            });
            return image;
        }

        void Clear()
        {
            for (int i = m_Content.childCount - 1; i >= 0; i--)
                Destroy(m_Content.GetChild(i).gameObject);
        }

        float ContentWidth => k_Width - 2f * k_Bezel - 2f * k_Pad;
        float ContentHeight => k_Height - 2f * k_Bezel - (k_StatusHeight + k_HeaderHeight + 4f) - (k_TabHeight + 6f);

        void SetHeader(string title, Action back)
        {
            m_Title.text = title;
            m_BackAction = back;
            m_Back.SetActive(back != null);
        }

        void OpenApp(App app)
        {
            m_App = app;
            switch (app)
            {
                case App.Messages: ShowThreads(m_Contents.threads, "Messages", App.Messages); break;
                case App.Instagram: ShowThreads(m_Contents.instagram, "Instagram", App.Instagram); break;
                case App.Email: ShowInbox(); break;
                case App.Calendar: ShowCalendar(); break;
                case App.Photos: ShowPhotos(); break;
                case App.Contacts: ShowContacts(); break;
                case App.Notes: ShowNotes(); break;
                default: ShowHome(); break;
            }
        }

        // A plain (not tappable) card in a list, at y (from the top of the content), height h.
        RectTransform Card(float y, float h)
        {
            var card = UIFactory.Image("Card", m_Content, UIShapes.Rounded, k_Row, 18f).rectTransform;
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, -y);
            card.sizeDelta = new Vector2(0f, h);
            return card;
        }

        // ------------------------------------------------------------------ home screen

        // Her notifications (tap one to open it), and her apps underneath.
        void ShowHome()
        {
            Clear();
            SetHeader("Notifications", null);
            const int columns = 4;
            const float tileH = 70f, tileGap = 8f, rowH = 55f, rowGap = 5f;
            int appRows = (k_Apps.Length + columns - 1) / columns;
            float appsHeight = appRows * tileH + (appRows - 1) * tileGap;
            float appsTop = ContentHeight - appsHeight;

            float y = 0f;
            foreach (var notification in m_Contents.notifications)
            {
                if (y + rowH > appsTop - 10f)
                    break;
                var n = notification;
                var row = Row(y, rowH, () => OpenNotification(n));
                var app = Line(row, (n.app ?? "").ToUpperInvariant(), 12f, k_Accent, 5f, 17f);
                app.fontStyle = FontStyles.Bold;
                app.characterSpacing = 4f;
                Line(row, n.time, 12f, k_Dim, 5f, 17f, TextAlignmentOptions.TopRight);
                var text = string.IsNullOrEmpty(n.title) ? n.text : $"<b>{n.title}</b>  {n.text}";
                Line(row, text, 16f, Color.white, 24f, 25f);
                y += rowH + rowGap;
            }
            if (m_Contents.notifications.Count == 0)
                Line(m_Content, "No notifications", 18f, k_Dim, 10f, 30f, TextAlignmentOptions.Top);

            // all the same size, every row centred (so a short last row sits in the middle), and one
            // text size for every name: the biggest that fits the longest one
            float tileW = (ContentWidth - (columns - 1) * tileGap) / columns;
            var labels = new List<TextMeshProUGUI>();
            for (int i = 0; i < k_Apps.Length; i++)
            {
                var (target, name, colour) = k_Apps[i];
                int r = i / columns, c = i % columns;
                int inRow = Mathf.Min(columns, k_Apps.Length - r * columns);
                float rowLeft = (ContentWidth - (inRow * tileW + (inRow - 1) * tileGap)) * 0.5f;
                var tile = Button(m_Content, name, colour, Color.Lerp(colour, Color.white, 0.25f), () => OpenApp(target), 16f).rectTransform;
                tile.anchorMin = tile.anchorMax = new Vector2(0f, 1f);
                tile.pivot = new Vector2(0f, 1f);
                tile.anchoredPosition = new Vector2(rowLeft + c * (tileW + tileGap), -(appsTop + r * (tileH + tileGap)));
                tile.sizeDelta = new Vector2(tileW, tileH);
                var label = UIFactory.Text("Label", tile, name, m_Font, 15f, Color.white, TextAlignmentOptions.Center);
                label.fontStyle = FontStyles.Bold;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                UIFactory.Stretch(label.rectTransform, 6f, 6f, 0f, 0f);
                labels.Add(label);
            }
            float size = 15f;
            foreach (var label in labels)
            {
                float wide = label.GetPreferredValues(label.text, 1000f, 0f).x;
                if (wide > tileW - 12f)
                    size = Mathf.Min(size, 15f * (tileW - 12f) / wide);
            }
            foreach (var label in labels)
                label.fontSize = Mathf.Floor(size);
        }

        // Tapping a notification opens what it's about (or at least its app).
        void OpenNotification(PhoneContents.Notification n)
        {
            string app = (n.app ?? "").Trim().ToLowerInvariant();
            if (app == "messages" || app == "instagram")
            {
                var list = app == "messages" ? m_Contents.threads : m_Contents.instagram;
                var which = app == "messages" ? App.Messages : App.Instagram;
                foreach (var thread in list)
                    if (!string.IsNullOrEmpty(n.opens) && thread.contact == n.opens)
                    {
                        m_App = which;
                        ShowThread(thread, which);
                        return;
                    }
                OpenApp(which);
            }
            else if (app == "email" || app == "mail")
            {
                foreach (var email in m_Contents.emails)
                    if (!string.IsNullOrEmpty(n.opens) && email.subject == n.opens)
                    {
                        m_App = App.Email;
                        ShowEmail(email);
                        return;
                    }
                OpenApp(App.Email);
            }
            else if (app == "calendar")
                OpenApp(App.Calendar);
            else if (app == "photos")
                OpenApp(App.Photos);
            else if (app == "notes")
                OpenApp(App.Notes);
            else if (app == "contacts")
                OpenApp(App.Contacts);
        }

        // A tappable row in a list, at y (from the top of the content), height h.
        RectTransform Row(float y, float h, Action onClick)
        {
            var row = Button(m_Content, "Row", k_Row, k_RowHover, onClick, 18f).rectTransform;
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, -y);
            row.sizeDelta = new Vector2(0f, h);
            return row;
        }

        TextMeshProUGUI Line(RectTransform parent, string text, float size, Color colour, float top, float height,
                             TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft, float left = 16f, float right = 16f)
        {
            var label = UIFactory.Text("Text", parent, text, m_Font, size, colour, alignment);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            var rt = label.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2((left - right) * 0.5f, -top);
            rt.sizeDelta = new Vector2(-(left + right), height);
            return label;
        }

        // ------------------------------------------------------------------ messages

        // Her conversations (text messages or Instagram): tap one to open it.
        void ShowThreads(List<PhoneContents.Thread> threads, string title, App app)
        {
            Clear();
            SetHeader(title, () => OpenApp(App.Home));
            const float h = 88f, gap = 8f;
            float y = 0f;
            foreach (var thread in threads)
            {
                if (y + h > ContentHeight)
                    break;
                var t = thread;
                var row = Row(y, h, () => ShowThread(t, app));
                var name = Line(row, t.contact, 23f, Color.white, 12f, 30f);
                name.fontStyle = FontStyles.Bold;
                Line(row, t.time, 15f, k_Dim, 16f, 24f, TextAlignmentOptions.TopRight);
                name.rectTransform.sizeDelta -= new Vector2(110f, 0f);
                name.rectTransform.anchoredPosition -= new Vector2(55f, 0f);
                var last = t.messages != null && t.messages.Count > 0 ? t.messages[t.messages.Count - 1] : null;
                Line(row, last == null ? "" : (last.fromHer ? "You: " : "") + last.text, 18f, k_Dim, 48f, 28f);
                y += h + gap;
            }
        }

        // One conversation: her messages on the right, theirs on the left; the latest that fit.
        void ShowThread(PhoneContents.Thread thread, App app)
        {
            Clear();
            SetHeader(thread.contact, () => OpenApp(app));
            if (thread.messages == null)
                return;
            const float size = 20f, padX = 16f, padY = 10f, gap = 10f;
            float maxWidth = ContentWidth * 0.78f;

            // measure from the newest back, keeping as many as fit
            var measure = UIFactory.Text("Measure", m_Content, "", m_Font, size, Color.white, TextAlignmentOptions.TopLeft);
            var sizes = new List<Vector2>();
            float total = 0f;
            int first = thread.messages.Count;
            for (int i = thread.messages.Count - 1; i >= 0; i--)
            {
                var text = thread.messages[i].text ?? "";
                var natural = measure.GetPreferredValues(text, maxWidth - 2f * padX, 0f);
                var bubble = new Vector2(Mathf.Min(maxWidth, natural.x + 2f * padX), natural.y + 2f * padY);
                if (total + bubble.y > ContentHeight && sizes.Count > 0)
                    break;
                sizes.Insert(0, bubble);
                total += bubble.y + gap;
                first = i;
            }
            DestroyImmediate(measure.gameObject);

            float y = 0f;
            for (int i = first, k = 0; i < thread.messages.Count; i++, k++)
            {
                var message = thread.messages[i];
                var bubbleSize = sizes[k];
                var bubble = UIFactory.Image("Bubble", m_Content, UIShapes.Rounded, message.fromHer ? k_Accent : k_Their, 20f).rectTransform;
                bubble.anchorMin = bubble.anchorMax = new Vector2(message.fromHer ? 1f : 0f, 1f);
                bubble.pivot = new Vector2(message.fromHer ? 1f : 0f, 1f);
                bubble.anchoredPosition = new Vector2(0f, -y);
                bubble.sizeDelta = bubbleSize;
                var label = UIFactory.Text("Text", bubble, message.text, m_Font, size, Color.white, TextAlignmentOptions.TopLeft);
                UIFactory.Stretch(label.rectTransform, padX, padX, padY, padY);
                y += bubbleSize.y + gap;
            }
        }

        // ------------------------------------------------------------------ email

        void ShowInbox()
        {
            Clear();
            SetHeader("Inbox", () => OpenApp(App.Home));
            const float h = 104f, gap = 8f;
            float y = 0f;
            foreach (var email in m_Contents.emails)
            {
                if (y + h > ContentHeight)
                    break;
                var e = email;
                var row = Row(y, h, () => ShowEmail(e));
                var from = Line(row, e.from, 21f, Color.white, 10f, 28f);
                from.fontStyle = FontStyles.Bold;
                from.rectTransform.sizeDelta -= new Vector2(110f, 0f);
                from.rectTransform.anchoredPosition -= new Vector2(55f, 0f);
                Line(row, e.time, 15f, k_Dim, 14f, 24f, TextAlignmentOptions.TopRight);
                Line(row, e.subject, 18f, Color.white, 42f, 26f);
                Line(row, FirstLine(e.body), 16f, k_Dim, 70f, 24f);
                y += h + gap;
            }
        }

        void ShowEmail(PhoneContents.Email email)
        {
            Clear();
            SetHeader("Email", () => OpenApp(App.Email));
            var subject = Line(m_Content, email.subject, 24f, Color.white, 0f, 64f, TextAlignmentOptions.TopLeft, 4f, 4f);
            subject.fontStyle = FontStyles.Bold;
            subject.textWrappingMode = TextWrappingModes.Normal;
            subject.enableAutoSizing = true;
            subject.fontSizeMin = 16f;
            subject.fontSizeMax = 24f;
            Line(m_Content, $"From: {email.from}", 17f, k_Dim, 70f, 24f, TextAlignmentOptions.TopLeft, 4f, 4f);
            Line(m_Content, email.time, 15f, k_Dim, 96f, 22f, TextAlignmentOptions.TopLeft, 4f, 4f);
            var rule = UIFactory.Image("Rule", m_Content, null, new Color(1f, 1f, 1f, 0.12f)).rectTransform;
            rule.anchorMin = new Vector2(0f, 1f);
            rule.anchorMax = new Vector2(1f, 1f);
            rule.pivot = new Vector2(0.5f, 1f);
            rule.anchoredPosition = new Vector2(0f, -126f);
            rule.sizeDelta = new Vector2(0f, 2f);
            var body = Line(m_Content, email.body, 19f, new Color(1f, 1f, 1f, 0.9f), 140f, ContentHeight - 140f, TextAlignmentOptions.TopLeft, 4f, 4f);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.overflowMode = TextOverflowModes.Truncate;
            body.enableAutoSizing = true;
            body.fontSizeMin = 13f;
            body.fontSizeMax = 19f;
        }

        // ------------------------------------------------------------------ calendar, contacts, notes

        void ShowCalendar()
        {
            Clear();
            SetHeader("Calendar", () => OpenApp(App.Home));
            const float h = 64f, gap = 6f;
            float y = 0f;
            foreach (var e in m_Contents.calendar)
            {
                if (y + h > ContentHeight)
                    break;
                var card = Card(y, h);
                var when = Line(card, $"{e.day}  {e.time}".Trim(), 14f, k_Accent, 8f, 20f);
                when.fontStyle = FontStyles.Bold;
                when.characterSpacing = 2f;
                Line(card, e.place, 14f, k_Dim, 8f, 20f, TextAlignmentOptions.TopRight);
                var title = Line(card, e.title, 19f, Color.white, 30f, 28f);
                title.fontStyle = FontStyles.Bold;
                y += h + gap;
            }
        }

        void ShowContacts()
        {
            Clear();
            SetHeader("Contacts", () => OpenApp(App.Home));
            const float h = 48f, gap = 4f;
            float y = 0f;
            foreach (var c in m_Contents.contacts)
            {
                if (y + h > ContentHeight)
                    break;
                var card = Card(y, h);
                var name = Line(card, c.name, 20f, Color.white, 11f, 28f);
                name.fontStyle = FontStyles.Bold;
                Line(card, c.detail, 15f, k_Dim, 14f, 24f, TextAlignmentOptions.TopRight);
                y += h + gap;
            }
        }

        void ShowNotes()
        {
            Clear();
            SetHeader("Notes", () => OpenApp(App.Home));
            const float h = 88f, gap = 8f;
            float y = 0f;
            foreach (var note in m_Contents.notes)
            {
                if (y + h > ContentHeight)
                    break;
                var n = note;
                var row = Row(y, h, () => ShowNote(n));
                var title = Line(row, n.title, 21f, Color.white, 12f, 28f);
                title.fontStyle = FontStyles.Bold;
                title.rectTransform.sizeDelta -= new Vector2(110f, 0f);
                title.rectTransform.anchoredPosition -= new Vector2(55f, 0f);
                Line(row, n.time, 15f, k_Dim, 16f, 24f, TextAlignmentOptions.TopRight);
                Line(row, FirstLine(n.body), 17f, k_Dim, 48f, 26f);
                y += h + gap;
            }
        }

        void ShowNote(PhoneContents.Note note)
        {
            Clear();
            SetHeader("Note", () => OpenApp(App.Notes));
            var title = Line(m_Content, note.title, 24f, Color.white, 0f, 40f, TextAlignmentOptions.TopLeft, 4f, 4f);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true;
            title.fontSizeMin = 16f;
            title.fontSizeMax = 24f;
            Line(m_Content, note.time, 15f, k_Dim, 44f, 22f, TextAlignmentOptions.TopLeft, 4f, 4f);
            var body = Line(m_Content, note.body, 19f, new Color(1f, 1f, 1f, 0.9f), 78f, ContentHeight - 78f, TextAlignmentOptions.TopLeft, 4f, 4f);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.overflowMode = TextOverflowModes.Truncate;
            body.enableAutoSizing = true;
            body.fontSizeMin = 13f;
            body.fontSizeMax = 19f;
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            int end = text.IndexOf('\n');
            return end >= 0 ? text.Substring(0, end) : text;
        }

        // ------------------------------------------------------------------ photos

        void ShowPhotos()
        {
            Clear();
            SetHeader("Photos", () => OpenApp(App.Home));
            const int columns = 3;
            const float gap = 8f;
            float side = (ContentWidth - gap * (columns - 1)) / columns;
            for (int i = 0; i < m_Contents.photos.Count; i++)
            {
                int row = i / columns, column = i % columns;
                float y = row * (side + gap);
                if (y + side > ContentHeight)
                    break;
                var photo = m_Contents.photos[i];
                var cell = Button(m_Content, "Photo", Color.white, new Color(0.85f, 0.85f, 0.85f, 1f), () => ShowPhoto(photo), 0f).rectTransform;
                cell.anchorMin = cell.anchorMax = new Vector2(0f, 1f);
                cell.pivot = new Vector2(0f, 1f);
                cell.anchoredPosition = new Vector2(column * (side + gap), -y);
                cell.sizeDelta = new Vector2(side, side);
                var image = cell.GetComponent<Image>();
                image.sprite = null;
                var picture = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
                picture.transform.SetParent(cell, false);
                picture.texture = Picture(photo);
                picture.raycastTarget = false;
                UIFactory.Stretch(picture.rectTransform, 3f, 3f, 3f, 3f);
            }
        }

        void ShowPhoto(PhoneContents.Photo photo)
        {
            Clear();
            SetHeader("Photo", () => OpenApp(App.Photos));
            var texture = Picture(photo);
            float aspect = texture != null && texture.height > 0 ? texture.width / (float)texture.height : 1f;
            float width = ContentWidth;
            float height = Mathf.Min(width / aspect, ContentHeight - 70f);
            width = height * aspect;
            var picture = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
            picture.transform.SetParent(m_Content, false);
            picture.texture = texture;
            picture.raycastTarget = false;
            var rt = picture.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -10f);
            rt.sizeDelta = new Vector2(width, height);
            var caption = Line(m_Content, photo.caption, 20f, Color.white, height + 24f, 50f, TextAlignmentOptions.Top);
            caption.textWrappingMode = TextWrappingModes.Normal;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 13f;
            caption.fontSizeMax = 20f;
        }

        // The photo's picture: its image, else its drawn scene (see PhonePictures), else a little
        // landscape in its colour.
        Texture Picture(PhoneContents.Photo photo)
        {
            if (photo.image != null)
                return photo.image;
            if (m_Placeholders.TryGetValue(photo, out var cached) && cached != null)
                return cached;
            var drawn = PhonePictures.Draw(photo.scene);
            if (drawn != null)
            {
                m_Placeholders[photo] = drawn;
                return drawn;
            }
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var c = photo.colour;
            var sky = Color.Lerp(c, Color.white, 0.45f);
            var hill = Color.Lerp(c, Color.black, 0.35f);
            var far = Color.Lerp(c, Color.black, 0.15f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    Color p = Color.Lerp(Color.Lerp(c, Color.white, 0.2f), sky, v);
                    float sun = new Vector2(u - 0.72f, v - 0.72f).magnitude;
                    if (sun < 0.1f)
                        p = Color.Lerp(new Color(1f, 0.96f, 0.85f), p, sun / 0.1f * 0.3f);
                    if (v < 0.42f + 0.08f * Mathf.Sin(u * 7f + 1f))
                        p = far;
                    if (v < 0.3f + 0.1f * Mathf.Sin(u * 4.3f + 2.5f))
                        p = hill;
                    pixels[y * size + x] = p;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            m_Placeholders[photo] = texture;
            return texture;
        }
    }
}
