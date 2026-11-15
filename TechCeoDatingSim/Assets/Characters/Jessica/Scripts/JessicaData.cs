using System;
using System.Collections.Generic;

// Data classes for jessica_dialogue.json.
// Field names match the JSON keys exactly because Unity's JsonUtility needs that.
// JsonUtility cannot read enums from strings, so "outcome", "verdict" and "category"
// are stored as strings and exposed as enums through read-only properties.

namespace TechCeoDatingSim.Jessica
{
    /// <summary>How an answer went. JSON "outcome": GOOD / NEUTRAL / BAD.</summary>
    public enum JessicaOutcome { Good, Neutral, Bad }

    /// <summary>What a purse item means on its own. JSON "verdict": normal / suspicious / clears.</summary>
    public enum JessicaItemVerdict { Normal, Suspicious, Clears }

    /// <summary>Phone notification category. JSON "category": normal / suspicious.</summary>
    public enum JessicaNotificationCategory { Normal, Suspicious }

    /// <summary>Thrown when Jessica's JSON is missing, malformed or fails validation.</summary>
    public class JessicaDataException : Exception
    {
        public JessicaDataException(string message) : base(message) { }
        public JessicaDataException(string message, Exception inner) : base(message, inner) { }
    }

    [Serializable]
    public class JessicaCharacterData
    {
        public string characterId;
        public int characterNumber;
        public string displayName;
        public bool isSpy;
        public JessicaProfile profile;
        public List<JessicaObjective> objectives = new List<JessicaObjective>();
        public JessicaEvidenceData evidence;
        public JessicaGameData game;
    }

    [Serializable]
    public class JessicaProfile
    {
        public string name;
        public string origin;
        public string currentResidence;
        public string occupation;
        public int age;
        public string dateOfBirth; // ISO yyyy-MM-dd
        public string education;
        public string family;
        public List<string> personality = new List<string>();
        public string playerObjective;
    }

    [Serializable]
    public class JessicaObjective
    {
        public string id;
        public string title;
        public JessicaLine opening;
        public List<JessicaOption> options = new List<JessicaOption>();
    }

    /// <summary>One spoken line. lineId is stable so voice/AI tools can be plugged in later.</summary>
    [Serializable]
    public class JessicaLine
    {
        public const string SpeakerJessica = "Jessica";
        public const string SpeakerGuy = "Guy"; // the player character

        public string lineId;
        public string speaker;
        public string text;

        public bool IsPlayer { get { return speaker == SpeakerGuy; } }
    }

    [Serializable]
    public class JessicaOption
    {
        public string id; // "A".."D"
        public string outcome; // "GOOD" | "NEUTRAL" | "BAD"
        public int angerDelta;
        public JessicaLine question;
        public JessicaLine answer;

        /// <summary>outcome as an enum. Throws JessicaDataException if the string is unknown.</summary>
        public JessicaOutcome Outcome { get { return JessicaEnums.ParseOutcome(outcome, "option " + id); } }
    }

    [Serializable]
    public class JessicaEvidenceData
    {
        public bool proposed;
        public JessicaPurseData purse;
        public JessicaPhoneData phone;
    }

    [Serializable]
    public class JessicaPurseData
    {
        public bool hasSign;
        public List<JessicaPurseItem> items = new List<JessicaPurseItem>();
    }

    [Serializable]
    public class JessicaPurseItem
    {
        public string id;
        public string label;
        public string kind; // see JessicaPurseKinds
        public string text; // writing on it: the note's words, the photo's caption
        public int depth; // 1 = on top, higher = buried deeper (list order = order it comes out)
        public string verdict; // "normal" | "suspicious" | "clears"
        public string note;
        public string clearedBy; // on a suspicious item: id of the item that explains it
        public string clears; // on a clearing item: id of the item it explains
        public List<string> explainedBy = new List<string>(); // other evidence that explains it: phone ids or dialogue lineIds
        public JessicaLicense license; // optional

        /// <summary>verdict as an enum. Throws JessicaDataException if the string is unknown.</summary>
        public JessicaItemVerdict Verdict { get { return JessicaEnums.ParseVerdict(verdict, "purse item " + id); } }

        /// <summary>True if this item carries licence details (JsonUtility never leaves it null).</summary>
        public bool HasLicense
        {
            get
            {
                return license != null && !(string.IsNullOrEmpty(license.fullName)
                    && string.IsNullOrEmpty(license.dateOfBirth)
                    && string.IsNullOrEmpty(license.hometown)
                    && string.IsNullOrEmpty(license.issuingRegion));
            }
        }

        /// <summary>True if something (another purse item, the phone or her dialogue) explains this item.</summary>
        public bool IsExplained
        {
            get { return !string.IsNullOrEmpty(clearedBy) || (explainedBy != null && explainedBy.Count > 0); }
        }
    }

    [Serializable]
    public class JessicaLicense
    {
        public string fullName;
        public string dateOfBirth; // ISO yyyy-MM-dd
        public string hometown;
        public string issuingRegion;
    }

    [Serializable]
    public class JessicaPhoneData
    {
        public string owner;
        public List<JessicaPhoneNotification> notifications = new List<JessicaPhoneNotification>(); // home screen, newest first
        public List<JessicaPhoneThread> instagram = new List<JessicaPhoneThread>();
        public List<JessicaCalendarEvent> calendar = new List<JessicaCalendarEvent>();
        public List<JessicaPhoneContact> contacts = new List<JessicaPhoneContact>();
        public List<JessicaPhoneNote> notes = new List<JessicaPhoneNote>();
        public List<JessicaPhoneThread> threads = new List<JessicaPhoneThread>();
        public List<JessicaPhoneEmail> emails = new List<JessicaPhoneEmail>();
        public List<JessicaPhonePhoto> photos = new List<JessicaPhonePhoto>();
    }

    /// <summary>Fields every phone thing has (a message thread, an email or a photo).</summary>
    [Serializable]
    public class JessicaPhoneEntry
    {
        public string id;
        public string category; // "normal" | "suspicious"
        public bool redHerring; // sounds suspicious out of context, but is innocent
        public string innocentExplanation; // for the team only, never shown in game

        /// <summary>category as an enum. Throws JessicaDataException if the string is unknown.</summary>
        public JessicaNotificationCategory Category { get { return JessicaEnums.ParseCategory(category, "phone " + id); } }
    }

    [Serializable]
    public class JessicaPhoneMessage
    {
        public bool fromHer; // sent by her (shown on the right)
        public string text;
    }

    [Serializable]
    public class JessicaPhoneThread : JessicaPhoneEntry
    {
        public string contact;
        public string time; // as shown in the list, e.g. "8:47 PM", "Yesterday"
        public List<JessicaPhoneMessage> messages = new List<JessicaPhoneMessage>(); // oldest first
    }

    [Serializable]
    public class JessicaPhoneEmail : JessicaPhoneEntry
    {
        public string from;
        public string subject;
        public string time;
        public string body;
    }

    [Serializable]
    public class JessicaPhonePhoto : JessicaPhoneEntry
    {
        public string caption;
        public string colour; // placeholder colour, "#RRGGBB"
        public string scene; // optional: one of the team's drawn pictures (see PhonePictures)
        public string picture; // optional: her own drawing, in the team's PhonePictures shape language
    }

    [Serializable]
    public class JessicaPhoneNote : JessicaPhoneEntry
    {
        public string title;
        public string time;
        public string body;
    }

    /// <summary>A notification on her home screen. Tapping it opens the matching app/thread/email.</summary>
    [Serializable]
    public class JessicaPhoneNotification
    {
        public const string AppMessages = "Messages", AppInstagram = "Instagram", AppEmail = "Email", AppCalendar = "Calendar";

        public string app; // Messages, Instagram, Email or Calendar
        public string title;
        public string text;
        public string time;
        public string opens; // thread contact, Instagram name or email subject; empty = just the app
    }

    [Serializable]
    public class JessicaCalendarEvent
    {
        public string day;
        public string time;
        public string title;
        public string place;
    }

    [Serializable]
    public class JessicaPhoneContact
    {
        public string name;
        public string detail;
    }

    /// <summary>One line while she orders: speaker "Waiter" or "Jessica".</summary>
    [Serializable]
    public class JessicaOrderLine
    {
        public string speaker;
        public string text;
    }

    [Serializable]
    public class JessicaFailureText
    {
        public string headline;
        public string subheadline;
        public string secondStory;
    }

    /// <summary>Settings and text for the team's date systems (anger bar, reactions, CIA ending).</summary>
    [Serializable]
    public class JessicaGameData
    {
        public string model; // which Low Poly People model she uses, e.g. "woman 4"
        public float angerPerPoint; // how much of the anger bar one anger point fills
        public string exitLine; // what she says before going to the bathroom
        public List<string> breakReactions = new List<string>();
        public List<string> hitReactions = new List<string>(); // when you hit her with something
        public string purseCaughtLine;
        public string phoneCaughtLine;
        public string goodbye; // what she says at the end of the date
        public List<JessicaOrderLine> orderLines = new List<JessicaOrderLine>();
        public JessicaFailureText failure;
        public JessicaEndingText ending;
    }

    [Serializable]
    public class JessicaEndingText
    {
        public string briefing;
        public string winHeadline;
        public string winSubheadline;
        public string loseHeadline;
        public string loseSubheadline;
        public string loseSecondStory;
        public string winCaption;
        public string loseCaption;
    }

    /// <summary>Allowed purse item kinds: the team's built-in items plus Jessica's own props.</summary>
    public static class JessicaPurseKinds
    {
        public static readonly string[] TeamKinds = { "DriversLicense", "Money", "Note", "Gum", "Lipstick", "HairTie", "Photo" };
        public static readonly string[] JessicaPropKinds = { "Gun", "Tampon", "DriversLicenseUS", "CarryLicense" };

        public static bool IsTeamKind(string kind) { return Array.IndexOf(TeamKinds, kind) >= 0; }
        public static bool IsJessicaProp(string kind) { return Array.IndexOf(JessicaPropKinds, kind) >= 0; }
        public static bool IsValid(string kind) { return IsTeamKind(kind) || IsJessicaProp(kind); }
    }

    /// <summary>Converts the JSON strings to enums, with clear errors for unknown values.</summary>
    public static class JessicaEnums
    {
        public static bool TryParseOutcome(string value, out JessicaOutcome result)
        {
            switch (value)
            {
                case "GOOD": result = JessicaOutcome.Good; return true;
                case "NEUTRAL": result = JessicaOutcome.Neutral; return true;
                case "BAD": result = JessicaOutcome.Bad; return true;
                default: result = JessicaOutcome.Neutral; return false;
            }
        }

        public static bool TryParseVerdict(string value, out JessicaItemVerdict result)
        {
            switch (value)
            {
                case "normal": result = JessicaItemVerdict.Normal; return true;
                case "suspicious": result = JessicaItemVerdict.Suspicious; return true;
                case "clears": result = JessicaItemVerdict.Clears; return true;
                default: result = JessicaItemVerdict.Normal; return false;
            }
        }

        public static bool TryParseCategory(string value, out JessicaNotificationCategory result)
        {
            switch (value)
            {
                case "normal": result = JessicaNotificationCategory.Normal; return true;
                case "suspicious": result = JessicaNotificationCategory.Suspicious; return true;
                default: result = JessicaNotificationCategory.Normal; return false;
            }
        }

        public static JessicaOutcome ParseOutcome(string value, string context)
        {
            JessicaOutcome result;
            if (!TryParseOutcome(value, out result))
                throw new JessicaDataException(context + ": unknown outcome \"" + value + "\" (expected GOOD, NEUTRAL or BAD).");
            return result;
        }

        public static JessicaItemVerdict ParseVerdict(string value, string context)
        {
            JessicaItemVerdict result;
            if (!TryParseVerdict(value, out result))
                throw new JessicaDataException(context + ": unknown verdict \"" + value + "\" (expected normal, suspicious or clears).");
            return result;
        }

        public static JessicaNotificationCategory ParseCategory(string value, string context)
        {
            JessicaNotificationCategory result;
            if (!TryParseCategory(value, out result))
                throw new JessicaDataException(context + ": unknown category \"" + value + "\" (expected normal or suspicious).");
            return result;
        }
    }
}
