using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The road report ("Yol durumu") and the reward card's road diary (owner, 26 Dec): one line and one picture per
    /// weather, the player's own way first, nothing added up on the device, and every word whole on every screen.
    /// </summary>
    public sealed class MapRoadReportTests
    {
        static readonly DateTime Now = new DateTime(2026, 12, 26, 9, 0, 0, DateTimeKind.Utc);
        static readonly Vector2[] Screens = { new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(852f, 393f) };
        const string Later = "2026-12-26T10:20:00.000Z";
        const string Soon = "2026-12-26T09:00:30.000Z";

        Func<string, string> _resolve;
        GameObject _root;
        MapRoadTrafficCard _card;
        bool _blocked;

        [SetUp]
        public void SetUp()
        {
            _resolve = MapDispatchCard.Resolve;
            ClientJobsRuntime.ResetForTests();
            MapDispatch.ResetForTests();
            ClientServerClock.DeviceUtc = () => Now;
            MapRoadMomentTests.Say(LocaleCodes.Turkish);
            _blocked = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapRoadEventsStore.ClearDemo();
            MapRoadDeliveryStore.ClearOverride();
            MapDispatch.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientServerClock.ResetForTests();
            MapDispatchCard.Resolve = _resolve;
            LocaleService.TrySelect(LocaleCodes.English);
        }

        static MapRoadEvent Event(string id, string edge, MapRoadEventType type, long extraMs, string area = "", string ends = Later, string place = "", params string[] mine)
        {
            return new MapRoadEvent(id, edge, type, 1, ends, mine.Length > 0, mine, place, extraMs, area);
        }

        static MapRoadEvent[] Winter()
        {
            return new[]
            {
                Event("s1", "e-14-gerede", MapRoadEventType.Snow, 21000, "tr-14-bolu"),
                Event("t1", "e-27-80", MapRoadEventType.Traffic, 12000),
                Event("s2", "e-81-14", MapRoadEventType.Snow, 54000, "tr-14-bolu", Later, MapContent.PlaceBoluDagi, "d1"),
                Event("s3", "e-gerede-06", MapRoadEventType.Snow, 40000, "tr-14-bolu", Later, "", "d1"),
                Event("s4", "e-57-55", MapRoadEventType.Fog, 15000, "tr-57-sinop", Soon),
                Event("s5", "e-37-57", MapRoadEventType.Fog, 18000, "tr-57-sinop", Soon),
                Event("c1", "e-06-68", MapRoadEventType.ClearRoad, -7200)
            };
        }

        [Test]
        public void OneWeather_IsOneLine_AndThePlayersOwnWayComesFirst()
        {
            var rows = MapRoadReport.Build(Winter());
            Assert.AreEqual(4, rows.Count);
            Assert.IsTrue(rows[0].Mine);
            Assert.AreEqual("e-81-14", rows[0].Lead.EdgeId, "the named road of the player's own two");
            Assert.AreEqual(3, rows[0].EdgeIds.Count);
            Assert.AreEqual(54000, rows[0].ExtraMs, "the most of the player's own roads, never a sum");
            Assert.IsTrue(rows[0].Several);
            CollectionAssert.AreEqual(new[] { "d1" }, rows[0].DeliveryIds);
            Assert.AreEqual(MapRoadEventType.Fog, rows[1].Type);
            Assert.AreEqual(18000, rows[1].ExtraMs);
            Assert.AreEqual(MapRoadEventType.Traffic, rows[2].Type);
            Assert.IsFalse(rows[2].Several);
            Assert.AreEqual(-7200, rows[3].ExtraMs);
            Assert.AreEqual(0, MapRoadReport.Build(null).Count);
        }

        [Test]
        public void OneRoadOfThePlayers_InAWiderWeather_KeepsItsOwnTime()
        {
            var rows = MapRoadReport.Build(new[]
            {
                Event("s1", "e-14-gerede", MapRoadEventType.Snow, 90000, "tr-14-bolu"),
                Event("s2", "e-81-14", MapRoadEventType.Snow, 54000, "tr-14-bolu", Later, MapContent.PlaceBoluDagi, "d1")
            });
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(54000, rows[0].ExtraMs);
            Assert.IsFalse(rows[0].Several);
        }

        [Test]
        public void TheMap_DrawsOnePicturePerWeather_OnTheRoadThatMattersMost()
        {
            var events = Winter();
            var hidden = new bool[events.Length];
            MapRoadReport.Hide(events, hidden);
            CollectionAssert.AreEqual(new[] { true, false, false, true, false, true, false }, hidden);

            MapRoadEventsStore.ApplyDemo(new MapRoadEventsSnapshot(MapRoadEventsStatus.Ready, events, true, true));
            _root = new GameObject("Events");
            var layer = _root.AddComponent<MapRoadEventLayer>();
            layer.Tick(2f, 844f, 390f, new Vector2(layer.PositionAt(0).x, layer.PositionAt(0).y), 0f);
            for (var i = 0; i < layer.ShownCount; i++)
            {
                Assert.AreEqual(hidden[i], layer.TwinAt(i), events[i].EventId);
                if (hidden[i])
                    Assert.IsFalse(layer.VisibleAt(i), events[i].EventId + " only colours its road");
            }
        }

        MapRoadTrafficCard Card(Vector2 screen)
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = new GameObject("Shell", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = screen / MapHudLayout.CanvasScale(screen.x, screen.y);
            var item = new GameObject(MapRoadTrafficCard.ObjectName, typeof(RectTransform));
            item.transform.SetParent(_root.transform, false);
            _card = item.AddComponent<MapRoadTrafficCard>();
            _card.BlockedForTests = () => _blocked;
            _card.Place(screen.x, screen.y, screen.x == 852f ? new Rect(59f, 21f, 734f, 372f) : new Rect(Vector2.zero, screen));
            _card.Tick(1f);
            return _card;
        }

        static void Events(MapRoadEvent[] events)
        {
            MapRoadEventsStore.ApplyDemo(new MapRoadEventsSnapshot(MapRoadEventsStatus.Ready, events, true, true));
        }

        static void Drive(params string[] ids)
        {
            MapRoadDeliveryStore.Override(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, ids.Select((id, i) =>
                new MapRoadDeliveryItem(id, "c" + i, MapRoadLifecycle.Active, "tr-06-ankara", "tr-77-yalova", "truck_" + i, "2026-12-26T09:05:00.000Z", false)).ToArray()));
        }

        [Test]
        public void TheCard_CountsThePlayersOwnEvents_AndStepsAside()
        {
            Events(Winter());
            Drive("d1");
            var card = Card(Screens[0]);
            Assert.IsTrue(card.Showing);
            Assert.AreEqual("Yolunda 1 olay", card.DetailText);
            Assert.GreaterOrEqual(card.CardRect.rect.height * MapHudLayout.CanvasScale(844f, 390f), 43.9f, "44 pt to touch");

            Events(new[] { Event("t1", "e-27-80", MapRoadEventType.Traffic, 12000) });
            card.Tick(1f);
            Assert.AreEqual("Yolun açık", card.DetailText);

            MapRoadDeliveryStore.ClearOverride();
            card.Tick(1f);
            Assert.AreEqual("Yollarda 1 olay", card.DetailText);

            _blocked = true;
            card.Tick(0.1f);
            Assert.IsFalse(card.Showing);
            _blocked = false;
            Events(new MapRoadEvent[0]);
            card.Tick(1f);
            Assert.IsFalse(card.Showing, "nothing on the roads, no card");
        }

        [Test]
        public void TheList_OpensInItsPlace_AndClosesUnderAnotherPanel()
        {
            Events(Winter());
            Drive("d1");
            var card = Card(Screens[0]);
            card.Button.onClick.Invoke();
            card.Tick(0.1f);
            Assert.IsTrue(card.ListOpen);
            Assert.IsFalse(card.Showing);
            Assert.AreEqual(4, card.RowButtons.Count);
            var words = card.ListTexts.Select(text => text.text).ToArray();
            CollectionAssert.Contains(words, "Bolu çevresi");
            CollectionAssert.Contains(words, "Kar · 3 yol · 1 sa 20 dk sonra biter");
            CollectionAssert.Contains(words, "Sinop çevresi");
            card.CloseButton.onClick.Invoke();
            card.Tick(0.1f);
            Assert.IsFalse(card.ListOpen);
            Assert.IsTrue(card.Showing);

            card.Toggle();
            card.Tick(0.1f);
            _blocked = true;
            card.Tick(0.1f);
            Assert.IsFalse(card.ListOpen, "another panel took over");
        }

        [Test]
        public void EveryWordOfTheReport_IsWhole([Values("en", "tr", "de")] string code)
        {
            MapRoadMomentTests.Say(code);
            Events(Winter());
            Drive("d1");
            foreach (var screen in Screens)
            {
                var card = Card(screen);
                foreach (var text in card.CardTexts)
                    Whole(text, code + " " + screen);
                card.Toggle();
                card.Tick(0.1f);
                foreach (var text in card.ListTexts)
                    Whole(text, code + " " + screen);
            }
        }

        static void Whole(Text text, string where)
        {
            Assert.IsNotEmpty(text.text, where + " " + text.name);
            Assert.IsFalse(text.text.Contains("{") || text.text.Contains("…"), where + " '" + text.text + "'");
            Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 1f, where + " '" + text.text + "'");
        }

        // --- the road diary --------------------------------------------------------------------------------------

        static MapDeliveryResult Trip(ClientRoadMoment moment, int reroutes, params MapRouteDelay[] delays)
        {
            return new MapDeliveryResult("d", "c", "tr-06-ankara", "tr-77-yalova", "timber", "150000", "LGC", 2, "", "", "",
                new MapDeliverySettlement("150000", "20000", "8000", "2500", "0", "30500", "118000", "LGC", 2), delays: delays, reroutes: reroutes, moment: moment);
        }

        static MapRouteDelay Delay(MapRoadEventType type, long ms, string place = "") => new MapRouteDelay("ev", "e-81-14", type, 1, ms, place);

        static ClientRoadMoment Moment(string choice, long ms, long minor, int xp)
        {
            return new ClientRoadMoment(ClientRoadMomentType.ExtraParcel, Now, Now, "LGC", 2, "tr-81-duzce", null, new ClientRoadMomentAnswer(choice, ms, minor, xp, false, false));
        }

        static List<MapRoadDiaryEntry> Diary(MapDeliveryResult trip) => MapRoadDiary.Entries(trip, new CultureInfo("tr"), key => MapDispatchCard.Resolve(key));

        [Test]
        public void TheDiary_TellsTheTrip_AndASingleDelayKeepsItsSentence()
        {
            Assert.AreEqual(0, Diary(Trip(null, 0)).Count);
            Assert.AreEqual(0, Diary(Trip(null, 0, Delay(MapRoadEventType.Snow, 54000))).Count);
            Assert.AreEqual(0, Diary(Trip(Moment("skip", 0, 0, 0), 0)).Count, "an answer that changed nothing is no story");
            var entries = Diary(Trip(Moment("take", 35000, 50000, 2), 1, Delay(MapRoadEventType.Traffic, 12000), Delay(MapRoadEventType.Snow, 54000, MapContent.PlaceBoluDagi)));
            Assert.AreEqual(4, entries.Count);
            Assert.AreEqual("Ek koli +500 LGC · +35sn", entries[0].Words);
            Assert.AreEqual("Bolu Dağı · Kar +54sn", entries[1].Words, "the longest first");
            Assert.AreEqual("Kar +54sn", entries[1].ShortWords);
            Assert.AreEqual("Rota değişti", entries[3].Words);
            Assert.AreEqual("Ek koli +9 XP · +35sn", Diary(Trip(Moment("tea", 35000, 0, 9), 0))[0].Words, "what it gave, also without money");
        }

        [Test]
        public void TheDiarysRow_StaysInItsPlace_AndCountsWhatHasNoRoom([Values("en", "tr", "de")] string code)
        {
            MapRoadMomentTests.Say(code);
            _root = new GameObject("Diary", typeof(RectTransform), typeof(Canvas));
            var row = new MapRoadDiaryRow(_root.transform);
            var entries = Diary(Trip(Moment("take", 35000, 50000, 2), 1, Delay(MapRoadEventType.Traffic, 12000),
                Delay(MapRoadEventType.PassClosure, 90000), Delay(MapRoadEventType.Snow, 54000, MapContent.PlaceBoluDagi)));
            foreach (var width in new[] { 620f, 420f, 300f, 200f })
            {
                row.Show(entries, width, 1f);
                foreach (var label in row.Labels)
                {
                    Whole(label, code + " " + width);
                    var plate = (RectTransform)label.transform.parent;
                    Assert.LessOrEqual(plate.anchoredPosition.x + plate.sizeDelta.x, width + 0.5f, code + " " + width);
                    Assert.GreaterOrEqual(plate.anchoredPosition.x, -0.01f);
                }
            }

            StringAssert.StartsWith("+", row.Labels[row.Labels.Count - 1].text, "the rest is counted");
        }
    }
}
