using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TechCeoDatingSim.Jessica
{
    /// <summary>
    /// Loads Jessica's JSON and checks it. Any problem throws a JessicaDataException
    /// that lists everything wrong at once, so nothing fails silently later.
    /// </summary>
    public static class JessicaDataLoader
    {
        /// <summary>Resources path of Assets/Characters/Jessica/Resources/Characters/Jessica/jessica_dialogue.json</summary>
        public const string DefaultResourcePath = "Characters/Jessica/jessica_dialogue";

        public static JessicaCharacterData LoadFromResources()
        {
            return LoadFromResources(DefaultResourcePath);
        }

        public static JessicaCharacterData LoadFromResources(string resourcePath)
        {
            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
            {
                throw new JessicaDataException("Could not find a JSON file at Resources path \"" + resourcePath
                    + "\". The default file lives at Assets/Characters/Jessica/Resources/Characters/Jessica/jessica_dialogue.json");
            }
            return LoadFromJson(asset.text);
        }

        public static JessicaCharacterData LoadFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new JessicaDataException("Jessica's JSON is empty.");

            JessicaCharacterData data;
            try
            {
                data = JsonUtility.FromJson<JessicaCharacterData>(json);
            }
            catch (Exception e)
            {
                throw new JessicaDataException("Jessica's JSON could not be parsed: " + e.Message, e);
            }
            if (data == null)
                throw new JessicaDataException("Jessica's JSON parsed to nothing.");

            List<string> errors = Validate(data);
            if (errors.Count > 0)
            {
                throw new JessicaDataException("Jessica's JSON has " + errors.Count + " problem(s):\n- "
                    + string.Join("\n- ", errors.ToArray()));
            }
            return data;
        }

        /// <summary>Returns a list of problems (empty if the data is fine). Does not throw.</summary>
        public static List<string> Validate(JessicaCharacterData data)
        {
            List<string> errors = new List<string>();
            if (data == null)
            {
                errors.Add("No character data.");
                return errors;
            }

            if (string.IsNullOrEmpty(data.characterId)) errors.Add("characterId is missing.");
            if (string.IsNullOrEmpty(data.displayName)) errors.Add("displayName is missing.");
            ValidateProfile(data.profile, errors);

            HashSet<string> lineIds = new HashSet<string>();
            if (data.objectives == null || data.objectives.Count == 0)
            {
                errors.Add("objectives is empty.");
            }
            else
            {
                HashSet<string> objectiveIds = new HashSet<string>();
                for (int i = 0; i < data.objectives.Count; i++)
                    ValidateObjective(data.objectives[i], i, objectiveIds, lineIds, errors);
            }

            ValidateEvidence(data.evidence, lineIds, !data.isSpy, errors);
            ValidateGame(data.game, errors);
            return errors;
        }

        private static void ValidateProfile(JessicaProfile profile, List<string> errors)
        {
            if (profile == null)
            {
                errors.Add("profile is missing.");
                return;
            }
            if (string.IsNullOrEmpty(profile.name)) errors.Add("profile.name is missing.");
            if (!string.IsNullOrEmpty(profile.dateOfBirth) && !IsIsoDate(profile.dateOfBirth))
                errors.Add("profile.dateOfBirth \"" + profile.dateOfBirth + "\" is not an ISO date (yyyy-MM-dd).");
        }

        private static void ValidateObjective(JessicaObjective objective, int index, HashSet<string> objectiveIds,
            HashSet<string> lineIds, List<string> errors)
        {
            string where = "objectives[" + index + "]";
            if (objective == null)
            {
                errors.Add(where + " is missing.");
                return;
            }
            if (string.IsNullOrEmpty(objective.id)) errors.Add(where + ".id is missing.");
            else if (!objectiveIds.Add(objective.id)) errors.Add(where + ": duplicate objective id \"" + objective.id + "\".");
            if (!string.IsNullOrEmpty(objective.id)) where = objective.id;
            if (string.IsNullOrEmpty(objective.title)) errors.Add(where + ": title is missing.");

            ValidateLine(objective.opening, where + " opening", lineIds, errors);

            if (objective.options == null || objective.options.Count == 0)
            {
                errors.Add(where + ": has no options.");
                return;
            }

            HashSet<string> optionIds = new HashSet<string>();
            for (int i = 0; i < objective.options.Count; i++)
            {
                JessicaOption option = objective.options[i];
                string optionWhere = where + " options[" + i + "]";
                if (option == null)
                {
                    errors.Add(optionWhere + " is missing.");
                    continue;
                }
                if (string.IsNullOrEmpty(option.id)) errors.Add(optionWhere + ": id is missing.");
                else if (!optionIds.Add(option.id)) errors.Add(optionWhere + ": duplicate option id \"" + option.id + "\".");
                if (!string.IsNullOrEmpty(option.id)) optionWhere = where + " option " + option.id;

                JessicaOutcome outcome;
                if (!JessicaEnums.TryParseOutcome(option.outcome, out outcome))
                    errors.Add(optionWhere + ": unknown outcome \"" + option.outcome + "\" (expected GOOD, NEUTRAL or BAD).");

                ValidateLine(option.question, optionWhere + " question", lineIds, errors);
                ValidateLine(option.answer, optionWhere + " answer", lineIds, errors);
            }
        }

        private static void ValidateLine(JessicaLine line, string where, HashSet<string> lineIds, List<string> errors)
        {
            if (line == null)
            {
                errors.Add(where + " is missing.");
                return;
            }
            if (string.IsNullOrEmpty(line.lineId)) errors.Add(where + ": lineId is missing.");
            else if (!lineIds.Add(line.lineId)) errors.Add(where + ": duplicate lineId \"" + line.lineId + "\".");
            if (line.speaker != JessicaLine.SpeakerJessica && line.speaker != JessicaLine.SpeakerGuy)
                errors.Add(where + ": speaker \"" + line.speaker + "\" must be \"Jessica\" or \"Guy\".");
            if (string.IsNullOrWhiteSpace(line.text)) errors.Add(where + ": text is empty.");
        }

        private static void ValidateEvidence(JessicaEvidenceData evidence, HashSet<string> lineIds, bool innocent, List<string> errors)
        {
            if (evidence == null) return; // evidence is optional

            // Phone first, so purse items can point at phone ids.
            HashSet<string> phoneIds = new HashSet<string>();
            if (evidence.phone != null)
            {
                List<JessicaPhoneEntry> entries = new List<JessicaPhoneEntry>();
                if (evidence.phone.threads != null) foreach (JessicaPhoneThread t in evidence.phone.threads) entries.Add(t);
                if (evidence.phone.instagram != null) foreach (JessicaPhoneThread t in evidence.phone.instagram) entries.Add(t);
                if (evidence.phone.notes != null) foreach (JessicaPhoneNote n in evidence.phone.notes) entries.Add(n);
                if (evidence.phone.emails != null) foreach (JessicaPhoneEmail e in evidence.phone.emails) entries.Add(e);
                if (evidence.phone.photos != null) foreach (JessicaPhonePhoto p in evidence.phone.photos) entries.Add(p);

                foreach (JessicaPhoneEntry entry in entries)
                {
                    if (entry == null)
                    {
                        errors.Add("A phone entry is missing.");
                        continue;
                    }
                    string where = "phone " + entry.id;
                    if (string.IsNullOrEmpty(entry.id)) errors.Add("A phone entry has no id.");
                    else if (!phoneIds.Add(entry.id)) errors.Add("Duplicate phone id \"" + entry.id + "\".");
                    JessicaNotificationCategory category;
                    if (!JessicaEnums.TryParseCategory(entry.category, out category))
                        errors.Add(where + ": unknown category \"" + entry.category + "\" (expected normal or suspicious).");
                }

                List<JessicaPhoneThread> allThreads = new List<JessicaPhoneThread>();
                if (evidence.phone.threads != null) allThreads.AddRange(evidence.phone.threads);
                if (evidence.phone.instagram != null) allThreads.AddRange(evidence.phone.instagram);
                {
                    foreach (JessicaPhoneThread t in allThreads)
                    {
                        if (t == null) continue;
                        if (string.IsNullOrEmpty(t.contact)) errors.Add("phone " + t.id + ": contact is missing.");
                        if (t.messages == null || t.messages.Count == 0) errors.Add("phone " + t.id + ": has no messages.");
                        else foreach (JessicaPhoneMessage m in t.messages)
                            if (m == null || string.IsNullOrWhiteSpace(m.text)) errors.Add("phone " + t.id + ": a message is empty.");
                    }
                }
                ValidateNotifications(evidence.phone, errors);
                if (evidence.phone.photos != null)
                {
                    foreach (JessicaPhonePhoto p in evidence.phone.photos)
                        if (p != null && !string.IsNullOrEmpty(p.colour) && !IsHexColour(p.colour))
                            errors.Add("phone " + p.id + ": colour \"" + p.colour + "\" must look like #RRGGBB.");
                }
            }

            if (evidence.purse == null || evidence.purse.items == null) return;
            List<JessicaPurseItem> items = evidence.purse.items;
            HashSet<string> itemIds = new HashSet<string>();
            foreach (JessicaPurseItem item in items)
            {
                if (item == null) continue;
                if (string.IsNullOrEmpty(item.id)) errors.Add("A purse item has no id.");
                else if (!itemIds.Add(item.id)) errors.Add("Duplicate purse item id \"" + item.id + "\".");
            }

            int previousDepth = int.MinValue;
            foreach (JessicaPurseItem item in items)
            {
                if (item == null)
                {
                    errors.Add("A purse item is missing.");
                    continue;
                }
                string where = "purse item " + item.id;
                if (!JessicaPurseKinds.IsValid(item.kind))
                    errors.Add(where + ": unknown kind \"" + item.kind + "\" (expected one of "
                        + string.Join(", ", JessicaPurseKinds.TeamKinds) + ", " + string.Join(", ", JessicaPurseKinds.JessicaPropKinds) + ").");
                if (item.depth < previousDepth)
                    errors.Add(where + ": depth " + item.depth + " is above the item before it. List items from the top of the purse down.");
                previousDepth = item.depth;

                JessicaItemVerdict verdict;
                bool verdictOk = JessicaEnums.TryParseVerdict(item.verdict, out verdict);
                if (!verdictOk)
                    errors.Add(where + ": unknown verdict \"" + item.verdict + "\" (expected normal, suspicious or clears).");
                if (!string.IsNullOrEmpty(item.clearedBy) && !itemIds.Contains(item.clearedBy))
                    errors.Add(where + ": clearedBy \"" + item.clearedBy + "\" is not a purse item id.");
                if (!string.IsNullOrEmpty(item.clears) && !itemIds.Contains(item.clears))
                    errors.Add(where + ": clears \"" + item.clears + "\" is not a purse item id.");
                if (item.explainedBy != null)
                {
                    foreach (string id in item.explainedBy)
                    {
                        if (!itemIds.Contains(id) && !phoneIds.Contains(id) && !lineIds.Contains(id))
                            errors.Add(where + ": explainedBy \"" + id + "\" is not a purse, phone or dialogue line id.");
                    }
                }
                if (innocent && verdictOk && verdict == JessicaItemVerdict.Suspicious && !item.IsExplained)
                    errors.Add(where + ": is suspicious but nothing explains it, and she is not a spy (add clearedBy or explainedBy).");
                if (item.HasLicense && !string.IsNullOrEmpty(item.license.dateOfBirth) && !IsIsoDate(item.license.dateOfBirth))
                    errors.Add(where + ": license.dateOfBirth \"" + item.license.dateOfBirth + "\" is not an ISO date (yyyy-MM-dd).");
            }
        }

        // Each home-screen notification must open something that exists.
        private static void ValidateNotifications(JessicaPhoneData phone, List<string> errors)
        {
            if (phone.notifications == null) return;
            foreach (JessicaPhoneNotification n in phone.notifications)
            {
                if (n == null)
                {
                    errors.Add("A phone notification is missing.");
                    continue;
                }
                string where = "notification \"" + n.title + "\"";
                if (string.IsNullOrEmpty(n.title) || string.IsNullOrEmpty(n.text)) errors.Add(where + ": needs a title and text.");
                if (string.IsNullOrEmpty(n.opens)) continue;
                bool found;
                switch (n.app)
                {
                    case JessicaPhoneNotification.AppMessages:
                        found = phone.threads != null && phone.threads.Exists(t => t != null && t.contact == n.opens); break;
                    case JessicaPhoneNotification.AppInstagram:
                        found = phone.instagram != null && phone.instagram.Exists(t => t != null && t.contact == n.opens); break;
                    case JessicaPhoneNotification.AppEmail:
                        found = phone.emails != null && phone.emails.Exists(e => e != null && e.subject == n.opens); break;
                    case JessicaPhoneNotification.AppCalendar:
                        found = true; break;
                    default:
                        errors.Add(where + ": unknown app \"" + n.app + "\" (expected Messages, Instagram, Email or Calendar).");
                        continue;
                }
                if (!found) errors.Add(where + ": opens \"" + n.opens + "\", but there is no such " + n.app + " entry.");
            }
        }

        private static void ValidateGame(JessicaGameData game, List<string> errors)
        {
            if (game == null || game.orderLines == null) return;
            for (int i = 0; i < game.orderLines.Count; i++)
            {
                JessicaOrderLine line = game.orderLines[i];
                if (line == null || (line.speaker != "Waiter" && line.speaker != JessicaLine.SpeakerJessica))
                    errors.Add("game.orderLines[" + i + "]: speaker must be \"Waiter\" or \"Jessica\".");
                else if (string.IsNullOrWhiteSpace(line.text))
                    errors.Add("game.orderLines[" + i + "]: text is empty.");
            }
        }

        internal static bool IsHexColour(string value)
        {
            if (value == null || value.Length != 7 || value[0] != '#') return false;
            for (int i = 1; i < 7; i++)
            {
                if (Uri.IsHexDigit(value[i]) == false) return false;
            }
            return true;
        }

        internal static bool IsIsoDate(string value)
        {
            DateTime ignored;
            return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out ignored);
        }
    }
}
