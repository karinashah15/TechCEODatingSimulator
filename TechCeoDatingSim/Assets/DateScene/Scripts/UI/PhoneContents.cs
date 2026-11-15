using System;
using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// What's on a character's phone: the notifications on her home screen, her text messages,
    /// Instagram messages, email inbox, calendar, photos, contacts and notes. Shown by
    /// <see cref="PhoneBrowser"/> while you're holding her phone. Make one per character
    /// (Create > Tech CEO Dating Sim > Phone Contents). The UI font only has plain English
    /// letters, so avoid accents, emoji and curly quotes.
    /// </summary>
    [CreateAssetMenu(menuName = "Tech CEO Dating Sim/Phone Contents", fileName = "Phone Contents")]
    public class PhoneContents : ScriptableObject
    {
        [Serializable]
        public class Message
        {
            [Tooltip("Sent by her (shown on the right), rather than to her.")]
            public bool fromHer;
            [TextArea(1, 4)] public string text;

            public Message() { }
            public Message(bool fromHer, string text)
            {
                this.fromHer = fromHer;
                this.text = text;
            }
        }

        [Serializable]
        public class Thread
        {
            public string contact = "Contact";
            [Tooltip("When the last message came, as shown in the list (e.g. 8:42 PM, Yesterday).")]
            public string time = "";
            [Tooltip("Oldest first.")]
            public List<Message> messages = new List<Message>();
        }

        [Serializable]
        public class Email
        {
            public string from = "Sender";
            public string subject = "Subject";
            public string time = "";
            [TextArea(3, 10)] public string body = "";
        }

        [Serializable]
        public class Photo
        {
            public string caption = "";
            [Tooltip("The picture. Leave empty to have one drawn (see Scene).")]
            public Texture2D image;
            [Tooltip("With no Image: which drawn picture to show (rome, vienna, istanbul, prague, palermo, lisbon, geneva, pool, parents). Empty or unknown: a plain landscape in the colour below.")]
            public string scene = "";
            public Color colour = new Color(0.45f, 0.6f, 0.8f, 1f);
        }

        [Serializable]
        public class Notification
        {
            [Tooltip("Which app it's from: Messages, Instagram, Email or Calendar. Tapping it opens that app.")]
            public string app = "Messages";
            [Tooltip("Who it's from, or the event's name.")]
            public string title = "";
            [TextArea(1, 3)] public string text = "";
            public string time = "";
            [Tooltip("What tapping it opens: the contact's conversation (Messages, Instagram) or the email's subject (Email). Empty: just the app.")]
            public string opens = "";
        }

        [Serializable]
        public class Contact
        {
            public string name = "";
            [Tooltip("Shown beside the name (a phone number, a note).")]
            public string detail = "";
        }

        [Serializable]
        public class CalendarEvent
        {
            [Tooltip("e.g. TODAY, THU 13 NOV.")]
            public string day = "";
            public string time = "";
            public string title = "";
            [Tooltip("Where (city or place).")]
            public string place = "";
        }

        [Serializable]
        public class Note
        {
            public string title = "";
            public string time = "";
            [TextArea(3, 10)] public string body = "";
        }

        [Tooltip("Whose phone it is, shown at the top.")]
        public string owner = "Emily";

        [Tooltip("On her home screen, newest first.")]
        public List<Notification> notifications = new List<Notification>();
        [Tooltip("Her Instagram messages (same as text messages).")]
        public List<Thread> instagram = new List<Thread>();
        public List<CalendarEvent> calendar = new List<CalendarEvent>();
        public List<Contact> contacts = new List<Contact>();
        public List<Note> notes = new List<Note>();

        public List<Thread> threads = new List<Thread>
        {
            new Thread
            {
                contact = "Mom", time = "7:58 PM",
                messages = new List<Message>
                {
                    new Message(false, "Have fun tonight sweetheart!"),
                    new Message(false, "Call me after and tell me everything"),
                    new Message(true, "Will do, love you"),
                },
            },
            new Thread
            {
                contact = "Sophie", time = "8:31 PM",
                messages = new List<Message>
                {
                    new Message(false, "Sooo how is it going??"),
                    new Message(true, "Placeholder message"),
                    new Message(false, "Placeholder reply"),
                    new Message(true, "Placeholder message"),
                },
            },
            new Thread
            {
                contact = "Work", time = "Yesterday",
                messages = new List<Message>
                {
                    new Message(false, "Placeholder: are we still on for the meeting?"),
                    new Message(true, "Placeholder: yes, see you then"),
                },
            },
            new Thread
            {
                contact = "Unknown number", time = "Monday",
                messages = new List<Message>
                {
                    new Message(false, "Placeholder message from an unknown number"),
                },
            },
        };

        public List<Email> emails = new List<Email>
        {
            new Email
            {
                from = "Placeholder Sender", subject = "Placeholder subject line", time = "8:12 PM",
                body = "This is placeholder email text. The real email will go here.\n\nBest,\nPlaceholder",
            },
            new Email
            {
                from = "Newsletter", subject = "Your weekly update", time = "Yesterday",
                body = "Placeholder newsletter text.",
            },
            new Email
            {
                from = "Bank", subject = "Your statement is ready", time = "Tuesday",
                body = "Placeholder text: your monthly statement is now available.",
            },
            new Email
            {
                from = "Travel Booking", subject = "Booking confirmation", time = "Last week",
                body = "Placeholder text: thank you for your booking.",
            },
        };

        public List<Photo> photos = new List<Photo>
        {
            new Photo { caption = "Placeholder photo 1", colour = new Color(0.45f, 0.62f, 0.85f) },
            new Photo { caption = "Placeholder photo 2", colour = new Color(0.85f, 0.55f, 0.4f) },
            new Photo { caption = "Placeholder photo 3", colour = new Color(0.45f, 0.75f, 0.5f) },
            new Photo { caption = "Placeholder photo 4", colour = new Color(0.75f, 0.5f, 0.8f) },
            new Photo { caption = "Placeholder photo 5", colour = new Color(0.9f, 0.78f, 0.4f) },
            new Photo { caption = "Placeholder photo 6", colour = new Color(0.4f, 0.7f, 0.75f) },
        };
    }
}
