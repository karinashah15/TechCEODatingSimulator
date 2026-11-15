using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace TechCeoDatingSim.Jessica
{
    /// <summary>
    /// Read-only view of Jessica's purse, phone and licence data.
    /// The lists cannot be changed; the items are the loaded data objects, so treat them as read-only too.
    /// NOTE: all evidence is PROPOSED (not from the team's design doc). See README.
    /// </summary>
    public sealed class JessicaEvidence
    {
        public const string DrivingLicenseId = "drivingLicense";
        public const string ConcealedCarryLicenceId = "concealedCarryLicence";

        private static readonly ReadOnlyCollection<string> NoIds = new ReadOnlyCollection<string>(new string[0]);

        private readonly JessicaCharacterData _data;
        private readonly ReadOnlyCollection<JessicaPurseItem> _items;
        private readonly ReadOnlyCollection<JessicaPurseItem> _itemsByDepth;
        private readonly ReadOnlyCollection<JessicaPhoneThread> _threads;
        private readonly ReadOnlyCollection<JessicaPhoneEmail> _emails;
        private readonly ReadOnlyCollection<JessicaPhonePhoto> _photos;
        private readonly ReadOnlyCollection<JessicaPhoneThread> _instagram;
        private readonly ReadOnlyCollection<JessicaPhoneNote> _notes;
        private readonly ReadOnlyCollection<JessicaPhoneNotification> _notifications;
        private readonly ReadOnlyCollection<JessicaCalendarEvent> _calendar;
        private readonly ReadOnlyCollection<JessicaPhoneContact> _contacts;
        private readonly Dictionary<string, JessicaPurseItem> _itemsById = new Dictionary<string, JessicaPurseItem>();
        private readonly Dictionary<string, JessicaPhoneEntry> _phoneById = new Dictionary<string, JessicaPhoneEntry>();

        public JessicaEvidence(JessicaCharacterData data)
        {
            if (data == null) throw new ArgumentNullException("data");
            _data = data;

            JessicaEvidenceData evidence = data.evidence;
            JessicaPurseData purse = evidence != null ? evidence.purse : null;
            JessicaPhoneData phone = evidence != null ? evidence.phone : null;

            List<JessicaPurseItem> items = NonNull(purse != null ? purse.items : null);
            _items = items.AsReadOnly();
            _itemsByDepth = items.OrderBy(i => i.depth).ToList().AsReadOnly(); // stable: keeps authored order within a depth
            _threads = NonNull(phone != null ? phone.threads : null).AsReadOnly();
            _emails = NonNull(phone != null ? phone.emails : null).AsReadOnly();
            _photos = NonNull(phone != null ? phone.photos : null).AsReadOnly();
            _instagram = NonNull(phone != null ? phone.instagram : null).AsReadOnly();
            _notes = NonNull(phone != null ? phone.notes : null).AsReadOnly();
            _notifications = NonNull(phone != null ? phone.notifications : null).AsReadOnly();
            _calendar = NonNull(phone != null ? phone.calendar : null).AsReadOnly();
            _contacts = NonNull(phone != null ? phone.contacts : null).AsReadOnly();

            foreach (JessicaPurseItem item in items)
            {
                if (!string.IsNullOrEmpty(item.id) && !_itemsById.ContainsKey(item.id)) _itemsById.Add(item.id, item);
            }
            foreach (JessicaPhoneEntry entry in AllPhoneEntries)
            {
                if (!string.IsNullOrEmpty(entry.id) && !_phoneById.ContainsKey(entry.id)) _phoneById.Add(entry.id, entry);
            }
        }

        private static List<T> NonNull<T>(List<T> list) where T : class
        {
            return list != null ? list.Where(x => x != null).ToList() : new List<T>();
        }

        // ---- Profile (what she says about herself) ----

        public JessicaProfile Profile { get { return _data.profile; } }
        public bool IsSpy { get { return _data.isSpy; } }

        /// <summary>True when the evidence was invented by the brief author, not the design doc.</summary>
        public bool IsProposed { get { return _data.evidence != null && _data.evidence.proposed; } }

        // ---- Purse ----

        public bool PurseHasSign { get { return _data.evidence != null && _data.evidence.purse != null && _data.evidence.purse.hasSign; } }

        /// <summary>Purse items in the order they come out of the purse.</summary>
        public IReadOnlyList<JessicaPurseItem> PurseItems { get { return _items; } }

        /// <summary>Purse items from the top (depth 1) to the bottom.</summary>
        public IReadOnlyList<JessicaPurseItem> PurseItemsByDepth { get { return _itemsByDepth; } }

        public bool TryGetPurseItem(string id, out JessicaPurseItem item)
        {
            item = null;
            return id != null && _itemsById.TryGetValue(id, out item);
        }

        /// <summary>Returns the item with this id, or null.</summary>
        public JessicaPurseItem GetPurseItem(string id)
        {
            JessicaPurseItem item;
            TryGetPurseItem(id, out item);
            return item;
        }

        /// <summary>The purse item that explains a red herring (gun -> concealed carry licence), or null.</summary>
        public JessicaPurseItem GetClearingItem(JessicaPurseItem item)
        {
            return item == null ? null : GetPurseItem(item.clearedBy);
        }

        /// <summary>Ids of the phone entries or dialogue lines that explain an item (may be empty).</summary>
        public IReadOnlyList<string> GetExplanationIds(JessicaPurseItem item)
        {
            if (item == null || item.explainedBy == null) return NoIds;
            return item.explainedBy.AsReadOnly();
        }

        public JessicaPurseItem DrivingLicense { get { return GetPurseItem(DrivingLicenseId); } }
        public JessicaPurseItem ConcealedCarryLicence { get { return GetPurseItem(ConcealedCarryLicenceId); } }

        /// <summary>True if every suspicious purse item has an innocent explanation somewhere.</summary>
        public bool EverySuspiciousItemExplained
        {
            get { return _items.All(i => i.Verdict != JessicaItemVerdict.Suspicious || i.IsExplained); }
        }

        // ---- Phone ----

        public string PhoneOwner
        {
            get { return _data.evidence != null && _data.evidence.phone != null ? _data.evidence.phone.owner : null; }
        }

        public IReadOnlyList<JessicaPhoneThread> PhoneThreads { get { return _threads; } }
        public IReadOnlyList<JessicaPhoneEmail> PhoneEmails { get { return _emails; } }
        public IReadOnlyList<JessicaPhonePhoto> PhonePhotos { get { return _photos; } }
        public IReadOnlyList<JessicaPhoneThread> PhoneInstagram { get { return _instagram; } }
        public IReadOnlyList<JessicaPhoneNote> PhoneNotes { get { return _notes; } }
        public IReadOnlyList<JessicaPhoneNotification> PhoneNotifications { get { return _notifications; } }
        public IReadOnlyList<JessicaCalendarEvent> PhoneCalendar { get { return _calendar; } }
        public IReadOnlyList<JessicaPhoneContact> PhoneContacts { get { return _contacts; } }

        /// <summary>Every message thread, Instagram thread, email, photo and note, in that order.</summary>
        public IEnumerable<JessicaPhoneEntry> AllPhoneEntries
        {
            get
            {
                foreach (JessicaPhoneThread t in _threads) yield return t;
                foreach (JessicaPhoneThread t in _instagram) yield return t;
                foreach (JessicaPhoneEmail e in _emails) yield return e;
                foreach (JessicaPhonePhoto p in _photos) yield return p;
                foreach (JessicaPhoneNote n in _notes) yield return n;
            }
        }

        /// <summary>Returns the thread, email or photo with this id, or null.</summary>
        public JessicaPhoneEntry GetPhoneEntry(string id)
        {
            JessicaPhoneEntry entry;
            return id != null && _phoneById.TryGetValue(id, out entry) ? entry : null;
        }

        /// <summary>True if anything on the phone is categorised "suspicious" (nothing is, for Jessica).</summary>
        public bool HasSuspiciousPhoneEntry
        {
            get { return AllPhoneEntries.Any(e => e.Category == JessicaNotificationCategory.Suspicious); }
        }

        // ---- Age helper for the licence check ----

        /// <summary>Her age on a given date, from profile.dateOfBirth.</summary>
        public int GetAgeOn(DateTime date)
        {
            return CalculateAge(Profile != null ? Profile.dateOfBirth : null, date);
        }

        /// <summary>Age in whole years on a date, from an ISO (yyyy-MM-dd) birthday.</summary>
        public static int CalculateAge(string isoDateOfBirth, DateTime onDate)
        {
            DateTime birthday;
            if (!DateTime.TryParseExact(isoDateOfBirth, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out birthday))
                throw new JessicaDataException("\"" + isoDateOfBirth + "\" is not an ISO date (yyyy-MM-dd).");

            int age = onDate.Year - birthday.Year;
            if (onDate.Month < birthday.Month || (onDate.Month == birthday.Month && onDate.Day < birthday.Day)) age--;
            return age;
        }
    }
}
