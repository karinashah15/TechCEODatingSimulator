using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace TechCeoDatingSim.Jessica.Tests
{
    // EditMode tests. Run them from Window > General > Test Runner > EditMode > Run All.
    public class JessicaDataTests
    {
        private static string RealJson()
        {
            TextAsset asset = Resources.Load<TextAsset>(JessicaDataLoader.DefaultResourcePath);
            Assert.IsNotNull(asset, "jessica_dialogue.json was not found in Resources.");
            return asset.text;
        }

        private static JessicaCharacterData LoadReal()
        {
            return JessicaDataLoader.LoadFromJson(RealJson());
        }

        private static string ReplaceFirst(string text, string find, string replacement)
        {
            int at = text.IndexOf(find, StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, "Test setup: could not find " + find + " in the JSON.");
            return text.Substring(0, at) + replacement + text.Substring(at + find.Length);
        }

        private static string FirstOptionWith(JessicaConversation conversation, JessicaOutcome outcome)
        {
            foreach (JessicaOption option in conversation.CurrentOptions)
            {
                if (option.Outcome == outcome) return option.id;
            }
            Assert.Fail("Objective " + conversation.CurrentObjective.id + " has no " + outcome + " option.");
            return null;
        }

        // ---- Loader ----

        [Test]
        public void RealFile_LoadsAndValidates()
        {
            JessicaCharacterData data = JessicaDataLoader.LoadFromResources();
            Assert.AreEqual("jessica", data.characterId);
            Assert.AreEqual(2, data.characterNumber);
            Assert.IsFalse(data.isSpy);
            Assert.AreEqual(6, data.objectives.Count);
            CollectionAssert.IsEmpty(JessicaDataLoader.Validate(data));
        }

        [Test]
        public void Loader_RejectsUnknownOutcome()
        {
            string broken = ReplaceFirst(RealJson(), "\"outcome\": \"BAD\"", "\"outcome\": \"TERRIBLE\"");
            JessicaDataException e = Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(broken));
            StringAssert.Contains("TERRIBLE", e.Message);
        }

        [Test]
        public void Loader_RejectsDuplicateLineId()
        {
            string broken = ReplaceFirst(RealJson(), "\"jessica.obj1.B.question\"", "\"jessica.obj1.A.question\"");
            JessicaDataException e = Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(broken));
            StringAssert.Contains("duplicate lineId", e.Message);
        }

        [Test]
        public void Loader_RejectsMissingClearingItem()
        {
            string broken = ReplaceFirst(RealJson(), "\"clearedBy\": \"concealedCarryLicence\"", "\"clearedBy\": \"noSuchItem\"");
            JessicaDataException e = Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(broken));
            StringAssert.Contains("noSuchItem", e.Message);
        }

        [Test]
        public void Loader_RejectsUnknownPurseKind()
        {
            string broken = ReplaceFirst(RealJson(), "\"kind\": \"Gun\"", "\"kind\": \"Bazooka\"");
            JessicaDataException e = Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(broken));
            StringAssert.Contains("Bazooka", e.Message);
        }

        [Test]
        public void Loader_RejectsUnexplainedSuspiciousItem()
        {
            // The note loses its explanation: an innocent character can't have unexplained suspicious items.
            string broken = ReplaceFirst(RealJson(), "\"explainedBy\": [\"obaachan\"],", "");
            JessicaDataException e = Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(broken));
            StringAssert.Contains("nothing explains it", e.Message);
        }

        [Test]
        public void Loader_RejectsUnknownExplanationId()
        {
            string broken = ReplaceFirst(RealJson(), "\"explainedBy\": [\"obaachan\"],", "\"explainedBy\": [\"noSuchThread\"],");
            JessicaDataException e = Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(broken));
            StringAssert.Contains("noSuchThread", e.Message);
        }

        [Test]
        public void Loader_RejectsNotificationThatOpensNothing()
        {
            string broken = ReplaceFirst(RealJson(), "\"opens\": \"yuki.kyoto\"", "\"opens\": \"nobody.here\"");
            JessicaDataException e = Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(broken));
            StringAssert.Contains("nobody.here", e.Message);
        }

        [Test]
        public void Loader_RejectsUnknownOrderSpeaker()
        {
            string broken = ReplaceFirst(RealJson(), "{ \"speaker\": \"Waiter\", \"text\": \"Good evening!", "{ \"speaker\": \"Chef\", \"text\": \"Good evening!");
            JessicaDataException e = Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(broken));
            StringAssert.Contains("orderLines", e.Message);
        }

        [Test]
        public void Loader_RejectsInvalidJson()
        {
            Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson("{ this is not json"));
            Assert.Throws<JessicaDataException>(() => JessicaDataLoader.LoadFromJson(""));
        }

        // ---- Conversation ----

        [Test]
        public void Anger_StartsAtZero_AndNeverGoesBelowZero()
        {
            JessicaConversation conversation = new JessicaConversation(LoadReal());
            List<int> angerEvents = new List<int>();
            conversation.AngerChanged += angerEvents.Add;
            conversation.Begin();
            Assert.AreEqual(0, conversation.Anger);

            conversation.Choose(FirstOptionWith(conversation, JessicaOutcome.Good)); // -1, clamped
            Assert.AreEqual(0, conversation.Anger);
            CollectionAssert.IsEmpty(angerEvents);

            conversation.Choose(FirstOptionWith(conversation, JessicaOutcome.Bad));  // +2
            conversation.Choose(FirstOptionWith(conversation, JessicaOutcome.Good)); // -1
            Assert.AreEqual(1, conversation.Anger);
            CollectionAssert.AreEqual(new[] { 2, 1 }, angerEvents);
        }

        [Test]
        public void AngerLimit_EndsConversation()
        {
            JessicaConversation conversation = new JessicaConversation(LoadReal(), 6);
            JessicaEndReason endedWith = JessicaEndReason.None;
            conversation.Ended += reason => endedWith = reason;
            conversation.Begin();

            for (int i = 0; i < 3; i++) conversation.Choose(FirstOptionWith(conversation, JessicaOutcome.Bad));

            Assert.AreEqual(JessicaEndReason.AngerLimitReached, endedWith);
            Assert.IsTrue(conversation.IsEnded);
            Assert.AreEqual(6, conversation.Anger);
            JessicaConversationSummary summary = conversation.GetSummary();
            Assert.AreEqual(3, summary.BadCount);
            Assert.AreEqual(JessicaEndReason.AngerLimitReached, summary.EndReason);
            Assert.Throws<InvalidOperationException>(() => conversation.Choose("A"));
        }

        [Test]
        public void AllGoodPlaythrough_Completes()
        {
            JessicaConversation conversation = new JessicaConversation(LoadReal());
            List<JessicaSpokenLine> lines = new List<JessicaSpokenLine>();
            List<string> titles = new List<string>();
            JessicaEndReason endedWith = JessicaEndReason.None;
            conversation.LineSpoken += lines.Add;
            conversation.ObjectiveChanged += (index, title) => titles.Add(title);
            conversation.Ended += reason => endedWith = reason;

            conversation.Begin();
            while (!conversation.IsEnded) conversation.Choose(FirstOptionWith(conversation, JessicaOutcome.Good));

            Assert.AreEqual(JessicaEndReason.Completed, endedWith);
            Assert.AreEqual(6, titles.Count);
            Assert.AreEqual(18, lines.Count); // 6 openings + 6 questions + 6 answers
            Assert.AreEqual("jessica.obj1.opening", lines[0].LineId);

            JessicaConversationSummary summary = conversation.GetSummary();
            Assert.AreEqual(6, summary.GoodCount);
            Assert.AreEqual(0, summary.NeutralCount);
            Assert.AreEqual(0, summary.BadCount);
            Assert.AreEqual(0, summary.FinalAnger);
            Assert.IsFalse(summary.SuspicionFlagged);
        }

        [Test]
        public void Misuse_ThrowsClearErrors()
        {
            JessicaConversation conversation = new JessicaConversation(LoadReal());
            Assert.Throws<InvalidOperationException>(() => conversation.Choose("A")); // before Begin
            conversation.Begin();
            Assert.Throws<ArgumentException>(() => conversation.Choose("Z"));         // unknown id
            Assert.Throws<InvalidOperationException>(() => conversation.Begin());     // Begin twice
        }

        // ---- Evidence ----

        [Test]
        public void Evidence_EverythingSuspiciousHasAnInnocentReason()
        {
            JessicaEvidence evidence = new JessicaEvidence(LoadReal());
            Assert.IsFalse(evidence.IsSpy);
            Assert.IsTrue(evidence.EverySuspiciousItemExplained);
            Assert.IsFalse(evidence.HasSuspiciousPhoneEntry);

            JessicaPurseItem gun = evidence.GetPurseItem("gun");
            Assert.AreSame(evidence.ConcealedCarryLicence, evidence.GetClearingItem(gun));
            Assert.Greater(evidence.ConcealedCarryLicence.depth, gun.depth);
            int tampons = 0;
            foreach (JessicaPurseItem item in evidence.PurseItems)
            {
                if (item.kind == "Tampon" && item.depth > gun.depth && item.depth < evidence.ConcealedCarryLicence.depth) tampons++;
            }
            Assert.AreEqual(4, tampons, "The carry licence should be buried under four tampons.");

            CollectionAssert.Contains(evidence.GetExplanationIds(evidence.GetPurseItem("note")), "obaachan");
            Assert.IsNotNull(evidence.GetPhoneEntry("obaachan"));
            Assert.AreEqual("Jessica Brown", evidence.DrivingLicense.license.fullName);
            Assert.AreEqual(27, evidence.GetAgeOn(new DateTime(2026, 11, 14)));

            // The newer phone sections are hers too, and still innocent.
            Assert.Greater(evidence.PhoneNotifications.Count, 0);
            Assert.Greater(evidence.PhoneInstagram.Count, 0);
            Assert.Greater(evidence.PhoneCalendar.Count, 0);
            Assert.Greater(evidence.PhoneContacts.Count, 0);
            Assert.Greater(evidence.PhoneNotes.Count, 0);
            Assert.IsNotNull(evidence.GetPhoneEntry("yuki"), "Instagram threads count as phone entries");
            Assert.IsNotNull(evidence.GetPhoneEntry("noteObaachan"), "notes count as phone entries");
        }
    }
}
