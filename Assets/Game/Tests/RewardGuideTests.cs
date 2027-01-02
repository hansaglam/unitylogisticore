using LogistiCore.Backend;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// "Collect your reward" (owner, 2 Jan 2027): what the guide points at for what the screen shows, that each lesson is
    /// learnt once, and what the daily state says waits.
    /// </summary>
    public sealed class RewardGuideTests
    {
        [SetUp]
        public void SetUp()
        {
            RewardGuide.ResetStatics();
            RewardGuide.Forgotten();
            DailyWaiting.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            RewardGuide.Forgotten();
            RewardGuide.ResetStatics();
            DailyWaiting.Reset();
        }

        static void Expect(RewardPlace place, RewardLesson lesson, in RewardGuideFacts facts, string what)
        {
            Assert.AreEqual(place, RewardGuide.Next(facts, out var now), what);
            Assert.AreEqual(lesson, now, what);
        }

        [Test]
        public void TheFirstPay_IsShownAtItsButton_Once()
        {
            var f = new RewardGuideFacts { OnMap = true, Login = true };
            Expect(RewardPlace.None, RewardLesson.None, f, "nothing has arrived yet: the map stays the player's");
            f.Arrival = true;
            Expect(RewardPlace.ArrivalButton, RewardLesson.Collect, f, "the truck is there");
            f.KnowsCollect = true;
            Expect(RewardPlace.None, RewardLesson.None, f, "skipped");
            f.KnowsCollect = false;
            f.Delivered = true;
            Expect(RewardPlace.None, RewardLesson.None, f, "a later arrival is no lesson, and its strip keeps its place");
        }

        [Test]
        public void TheLoginReward_FromTheMapToItsButton_ThenAWordAboutTheQuests()
        {
            var f = new RewardGuideFacts { OnMap = true, Delivered = true, Login = true };
            Expect(RewardPlace.CompanyTab, RewardLesson.Daily, f, "the Company tab");
            f.OnMap = false;
            Expect(RewardPlace.None, RewardLesson.None, f, "nowhere else");
            f.OnCompany = true;
            Expect(RewardPlace.DailyCard, RewardLesson.Daily, f, "the card");
            f.DailyOpen = true;
            Expect(RewardPlace.None, RewardLesson.None, f, "the button is not there yet");
            f.LoginButton = true;
            Expect(RewardPlace.LoginClaim, RewardLesson.Daily, f, "the button");
            f.Login = f.LoginButton = false;
            f.KnowsDaily = true;
            f.Word = true;
            Expect(RewardPlace.QuestList, RewardLesson.Daily, f, "the last word");
            f.DailyOpen = false;
            Expect(RewardPlace.None, RewardLesson.None, f, "closed");
            f.Login = true;
            f.Word = false;
            Expect(RewardPlace.None, RewardLesson.None, f, "tomorrow nobody is taken by the hand");
        }

        [Test]
        public void TheFirstFinishedQuest_ToItsRow()
        {
            var f = new RewardGuideFacts { OnMap = true, Delivered = true, Quest = true, KnowsDaily = true };
            Expect(RewardPlace.CompanyTab, RewardLesson.Quest, f, "the tab");
            f.OnMap = false;
            f.OnCompany = true;
            Expect(RewardPlace.DailyCard, RewardLesson.Quest, f, "the card");
            f.DailyOpen = f.QuestButton = true;
            Expect(RewardPlace.QuestClaim, RewardLesson.Quest, f, "the row's button");
            f.Login = f.LoginButton = true;
            f.KnowsDaily = false;
            Expect(RewardPlace.LoginClaim, RewardLesson.Daily, f, "one thing at a time: the login reward first");
            f.Login = false;
            f.KnowsQuest = true;
            Expect(RewardPlace.None, RewardLesson.None, f, "learnt");
        }

        [Test]
        public void ALesson_IsRemembered_UntilANewCompany()
        {
            Assert.IsFalse(RewardGuide.Knows(RewardLesson.Daily));
            RewardGuide.Learn(RewardLesson.Daily);
            Assert.IsTrue(RewardGuide.Knows(RewardLesson.Daily));
            RewardGuide.ResetStatics();
            Assert.IsTrue(RewardGuide.Knows(RewardLesson.Daily), "also after the game was closed");
            Assert.IsFalse(RewardGuide.Knows(RewardLesson.Quest));
            RewardGuide.Forgotten();
            Assert.IsFalse(RewardGuide.Knows(RewardLesson.Daily));
        }

        /// <summary>A day's state; a quest is 0 open, 1 finished with its reward waiting, 2 collected.</summary>
        static ClientDailyState State(int streak, bool claimedToday, params int[] quests)
        {
            var demo = DailyDemoSource.BuildState();
            var day = claimedToday ? streak : streak + 1;
            var login = new ClientDailyLogin(streak, claimedToday, !claimedToday, day, demo.Login.Rewards[day - 1].RewardMinor, demo.Login.Rewards);
            var slots = new[] { ClientDailySlots.Easy, ClientDailySlots.Medium, ClientDailySlots.Hard };
            var rows = new ClientDailyQuest[quests.Length];
            for (var i = 0; i < rows.Length; i++)
                rows[i] = new ClientDailyQuest(slots[i], "q" + i, ClientDailyQuestTypes.Delivery, slots[i], 2, quests[i] == 0 ? 1 : 2, quests[i] > 0, quests[i] == 1, quests[i] == 2, "300000", 80, 0, "");
            return new ClientDailyState(demo.DayKey, demo.DayStartsAt, demo.NextResetAt, demo.RulesVersion, demo.Level, rows, login, demo.Currency, demo.Scale);
        }

        [Test]
        public void WhatWaits_IsTheServersWord()
        {
            Assert.AreEqual(0, DailyWaiting.Count);
            Assert.AreEqual(0, DailyWaiting.CountOf(null));
            DailyWaiting.Take(null, 10d);
            Assert.IsFalse(DailyWaiting.Known);

            DailyWaiting.Take(State(0, false, 1, 0, 2), -1d);
            Assert.IsTrue(DailyWaiting.Known);
            Assert.IsTrue(DailyWaiting.Login);
            Assert.AreEqual(1, DailyWaiting.Quests);
            Assert.AreEqual(2, DailyWaiting.Count);
            Assert.IsFalse(DailyWaiting.LoginKnown, "never collected one");
            Assert.IsTrue(DailyWaiting.QuestKnown, "one was collected today");

            DailyWaiting.Take(State(1, true, 0, 0, 0), 60d);
            Assert.AreEqual(0, DailyWaiting.Count);
            Assert.IsTrue(DailyWaiting.LoginKnown);
            Assert.IsFalse(DailyWaiting.QuestKnown);

            DailyWaiting.Tick();
            Assert.IsTrue(DailyWaiting.Known, "without a company nothing is asked");
            DailyWaiting.Clear();
            Assert.IsFalse(DailyWaiting.Known);
            Assert.IsFalse(DailyWaiting.LoginKnown);
        }
    }
}
