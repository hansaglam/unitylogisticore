using System.Collections;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    /// <summary>The road and facility quests (Görev 11): their title, icon and where a tap leads; an unknown one stays generic.</summary>
    public sealed class DailyQuestRoadFacilityTests
    {
        [TestCase("road", "avoid_event", OpsContent.DailyQuestRoadAvoid, UiIcons.Road, AppTab.WorldMap)]
        [TestCase("road", "reroute_event", OpsContent.DailyQuestRoadReroute, UiIcons.Reroute, AppTab.WorldMap)]
        [TestCase("road", "winter_pass", OpsContent.DailyQuestRoadWinter, UiIcons.MountainPass, AppTab.WorldMap)]
        [TestCase("facility", "", OpsContent.DailyQuestFacility, UiIcons.Warehouse, AppTab.Facility)]
        [TestCase("road", "moon", OpsContent.DailyQuestOther, UiIcons.Daily, AppTab.None)]
        [TestCase("weekly_chain", "", OpsContent.DailyQuestOther, UiIcons.Daily, AppTab.None)]
        [TestCase("delivery", "", OpsContent.DailyQuestDelivery, UiIcons.Truck, AppTab.None)]
        public void Quest_HasItsTitleIconAndPlace(string type, string kind, string title, string icon, AppTab tab)
        {
            var quest = Quest(type, kind);
            Assert.AreEqual(title, DailyCopy.QuestTitleKey(quest));
            Assert.AreEqual(icon, DailyCopy.QuestIcon(quest));
            Assert.IsNotNull(UiIcons.Get(icon));
            Assert.AreEqual(tab, DailyCopy.QuestTab(quest));
        }

        [UnityTest]
        public IEnumerator Rows_DrawTheirWholeTitle_AndATapOpensTheRightPlace()
        {
            var root = new GameObject("DailyRows", typeof(RectTransform), typeof(Canvas));
            try
            {
                MapSceneSetup.EnsureLocalization();
                var panel = DailyPanel.Attach((RectTransform)root.transform, UiFonts.For(false));
                var source = new DailyDemoSource();
                Assert.IsTrue(source.TryGetState(out var state));
                var quests = state.Quests;
                quests[0] = Quest("facility", "");
                quests[1] = Quest("road", "winter_pass");
                panel.Bind(source);
                panel.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
                panel.Open();
                for (var frame = 0; frame < 300 && (panel.CopyPending || panel.RowTitleText(0).Length == 0); frame++)
                {
                    panel.Refresh();
                    yield return null;
                }

                var opened = AppTab.None;
                panel.Navigate = tab => opened = tab;
                for (var i = 0; i < 3; i++)
                {
                    var label = panel.RowTitleLabel(i);
                    Assert.IsNotEmpty(label.text, "row " + i);
                    var generator = new TextGenerator();
                    generator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size));
                    Assert.Greater(generator.characterCountVisible, 0, "row " + i + " draws its title");
                }

                Assert.IsNull(panel.RowOpenButton(2), "a delivery quest leads nowhere");
                panel.RowOpenButton(0).onClick.Invoke();
                Assert.AreEqual(AppTab.Facility, opened);
                panel.Open();
                panel.Refresh();
                panel.RowOpenButton(1).onClick.Invoke();
                Assert.AreEqual(AppTab.WorldMap, opened);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Parser_KeepsTheKind()
        {
            var state = ClientDailyTests.State();
            var quests = (List<object>)state["quests"];
            var row = (Dictionary<string, object>)quests[0];
            row["type"] = "road";
            row["params"] = new Dictionary<string, object> { { "kind", "reroute_event" } };
            Assert.IsTrue(ClientDailyParser.TryParseState(state, out var parsed));
            Assert.AreEqual("road", parsed.Quests[0].Type);
            Assert.AreEqual("reroute_event", parsed.Quests[0].Kind);
            Assert.AreEqual("", parsed.Quests[1].Kind);
        }

        static ClientDailyQuest Quest(string type, string kind)
        {
            return new ClientDailyQuest("easy", "dq", type, "easy", 1, 0, false, false, false, "50000", 20, 0, "", kind);
        }
    }
}
