using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 26 Dec: the Jobs screen starts from the trucks (<see cref="MapJobsBoard"/>). Every truck and what it is
    /// doing on the left; on the right only the jobs the chosen one can take, the road, the driver and one button that
    /// accepts and sends off, each command once. A refusal loses no job. Nothing is cut or on top of another on three
    /// screens in Turkish and German.
    /// </summary>
    public sealed class MapJobsBoardTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2532f, 1170f),
            new Vector2(1920f, 1080f),
            new Vector2(844f, 390f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(141f, 63f, 2250f, 1107f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(0f, 0f, 844f, 390f)
        };

        static readonly string[] Locales = { LocaleCodes.Turkish, LocaleCodes.German };

        DateTime _now;

        /// <summary>The demo's answers, counted, with a refusal or a silence where a test asks for one.</summary>
        sealed class Server : IMapDispatchSource
        {
            public int Accepts;
            public int Starts;
            public string StartCode = "";
            public bool Silent;
            public string Sent = "";
            readonly IMapDispatchSource _demo;

            public Server(IMapDispatchSource demo)
            {
                _demo = demo;
            }

            public bool IsDemo => true;

            public void Accept(string contractId, string routeId, Action<MapDispatchResult> done)
            {
                Accepts++;
                if (!Silent)
                    _demo.Accept(contractId, routeId, done);
            }

            public void Start(string contractId, string truckId, string driverId, string trailerId, string routeId, Action<MapDispatchResult> done)
            {
                Starts++;
                Sent = contractId + "|" + truckId + "|" + driverId + "|" + routeId;
                if (StartCode.Length > 0)
                    done(MapDispatchResult.Failure(StartCode));
                else
                    _demo.Start(contractId, truckId, driverId, trailerId, routeId, done);
            }

            public void Reroute(string deliveryId, string routeId, Action<MapDispatchResult> done)
            {
                _demo.Reroute(deliveryId, routeId, done);
            }
        }

        [SetUp]
        public void SetUp()
        {
            _now = new DateTime(2026, 12, 26, 14, 39, 0, DateTimeKind.Utc);
            ClientJobsRuntime.HoldNoSessionForTests();
            MapJobsView.BoardOff = false;
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsBoardFixtures.Clear();
            MapDispatchDemo.UseClockForTests(() => _now);
            ClientServerClock.DeviceUtc = () => _now;
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.End();
            MapDispatchDemo.UseClockForTests(null);
            ClientServerClock.ResetForTests();
            MapDispatch.UseSourceForTests(null);
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapJobsBoardFixtures.Clear();
            MapJobsContractsRead.NextOffersUtc = null;
            MapJobsStore.ClearTrusted();
            MapFleetStore.ClearTrusted();
            LocaleService.TrySelect(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            ClientJobsRuntime.ReleaseNoSessionForTests();
        }

        // ---------------------------------------------------------------- What it shows

        [Test]
        public void Opens_OnTheFirstFreeTruck_WithItsJobsAsPostcards()
        {
            OnPhone((shell, jobs) =>
            {
                Demo(jobs);
                var board = jobs.Board;
                Assert.IsTrue(jobs.BoardOpen);
                Assert.IsTrue(board.DeskShown);
                Assert.IsFalse(jobs.DetailVisible, "the desk stands in for the list and the detail");
                Assert.AreEqual(2, board.TruckCardCount);
                Assert.AreEqual(MapDispatchDemo.Fleet.Assets[0].AssetId, board.TruckId);
                Assert.AreEqual(5, board.JobCardCount);
                Assert.AreEqual(board.JobsShown[0].ContractId, board.JobId, "a job is on the desk at once");
                Assert.AreEqual(board.JobId, MapDispatch.Jobs.SelectedId, "and chosen where it always was: the map draws its road");
                Assert.AreEqual(3, board.RouteCount);
                StringAssert.Contains("06 LX 001", board.DepartText);
                Assert.IsNotEmpty(board.DriverId, "the driver is picked for the player");
                Assert.IsFalse(board.Picked);
            });
        }

        [Test]
        public void ATruck_ShowsOnlyTheJobsTheBackendSaysItCanTake()
        {
            OnPhone((shell, jobs) =>
            {
                Company(jobs);
                var board = jobs.Board;
                Assert.AreEqual(6, board.TruckCardCount);
                Assert.AreEqual(MapJobsBoardFixtures.Free, board.TruckId, "the first free truck with a job");
                Assert.AreEqual(9, board.JobCardCount);

                Assert.IsTrue(board.PickTruck(MapJobsBoardFixtures.Picky));
                Assert.AreEqual(2, board.JobCardCount);
                for (var i = 0; i < board.JobsShown.Count; i++)
                    Assert.IsTrue(board.JobsShown[i].IsEligible(MapFleetKind.Truck, MapJobsBoardFixtures.Picky));

                Assert.IsTrue(board.PickTruck(MapJobsBoardFixtures.Waiting));
                Assert.AreEqual(10, board.JobCardCount);
                Assert.AreEqual(MapJobsBoardFixtures.WaitingJob, board.JobId, "a job that has not left comes first");

                Assert.IsTrue(board.PickTruck(MapJobsBoardFixtures.Workshop));
                Assert.AreEqual(0, board.JobCardCount);
                Assert.IsNotEmpty(board.RestTitleText);

                Assert.IsTrue(board.PickTruck(MapJobsBoardFixtures.Driving));
                Assert.IsTrue(board.DetailShown, "a truck on the road shows its road");
                Assert.IsTrue(jobs.DetailVisible);
                Assert.AreEqual("board_job_driving", MapDispatch.Jobs.SelectedId);
            });
        }

        [Test]
        public void AnOfferThatEnds_LeavesTheRowByItself()
        {
            OnPhone((shell, jobs) =>
            {
                Company(jobs);
                var board = jobs.Board;
                Assert.AreEqual("board_job_0", board.JobId);
                StringAssert.Contains("6", board.HeadFactsText, "the time left stands in the head");
                _now = _now.AddMinutes(7);
                board.Tick(false);
                Assert.AreEqual(8, board.JobCardCount);
                Assert.AreEqual("board_job_1", board.JobId);
            });
        }

        [Test]
        public void NoJobForAFreeTruck_SaysWhenTheNextOnesCome()
        {
            OnPhone((shell, jobs) =>
            {
                MapJobsBoardFixtures.Apply(_now, 2, 0);
                MapJobsContractsRead.NextOffersUtc = _now.AddMinutes(7);
                Show(jobs);
                var board = jobs.Board;
                Assert.IsTrue(jobs.BoardOpen, "no offer at all is no reason to leave the trucks");
                Assert.AreEqual(0, board.JobCardCount);
                Assert.IsNotEmpty(board.RestTitleText);
                StringAssert.Contains("7", board.RestBodyText);
            });
        }

        [Test]
        public void ReadAgain_TheScreenNeitherBlinksNorForgetsTheTruckAndTheJob()
        {
            OnPhone((shell, jobs) =>
            {
                MapJobsBoardFixtures.Apply(_now);
                var fleet = MapFleetStore.Current;
                var road = MapRoadDeliveryStore.Current;
                var list = MapJobsStore.Current;
                MapFleetStore.ClearOverride();
                MapJobsStore.ClearOverride();
                // First opening: the reads are on their way.
                MapJobsStore.TryApplyTrusted(MapJobsSnapshot.Loading());
                MapFleetStore.TryApplyTrusted(MapFleetSnapshot.Loading());
                Show(jobs);
                var board = jobs.Board;
                Assert.IsTrue(jobs.BoardOpen, "it opens on its own screen, not on the list first");
                Assert.AreEqual(MapDispatchCard.Resolve(OpsContent.JobsLoading), board.RestTitleText);
                Assert.AreEqual(0, board.JobCardCount);
                Assert.IsFalse(board.Depart());

                void Answer()
                {
                    MapFleetStore.TryApplyTrusted(new MapFleetSnapshot(MapFleetStatus.Ready, fleet.Assets, "", false));
                    jobs.Refresh();
                    MapJobsStore.TryApplyTrusted(new MapJobsSnapshot(MapJobsStatus.Ready, list.Items, "", MapJobCategory.Available, false));
                    jobs.Refresh();
                    MapRoadDeliveryStore.TryApplyTrusted(road);
                    jobs.Refresh();
                }

                Answer();
                Assert.AreEqual(MapJobsBoardFixtures.Free, board.TruckId);
                Assert.IsTrue(board.PickTruck(MapJobsBoardFixtures.Waiting));
                Assert.IsTrue(board.PickJob("board_job_3"));
                var before = Ids(board.transform);

                MapRoadDeliveryStore.TryApplyTrusted(MapRoadDeliverySnapshot.Loading());
                jobs.Refresh();
                MapJobsStore.TryApplyTrusted(MapJobsSnapshot.Loading());
                jobs.Refresh();
                MapFleetStore.TryApplyTrusted(MapFleetSnapshot.Loading());
                jobs.Refresh();
                Assert.IsTrue(jobs.BoardOpen);
                Assert.AreEqual("board_job_3", board.JobId);
                Assert.AreEqual(10, board.JobCardCount);
                Assert.AreEqual(6, board.TruckCardCount);
                CollectionAssert.AreEqual(before, Ids(board.transform), "nothing is drawn anew while it waits");

                Answer();
                Assert.AreEqual(MapJobsBoardFixtures.Waiting, board.TruckId);
                Assert.AreEqual("board_job_3", board.JobId, "the read forgot the choice, the desk did not");
                Assert.AreEqual("board_job_3", MapDispatch.Jobs.SelectedId, "and the map draws its road again");

                // The past jobs open at once, whatever is being read; another player never sees this one's desk.
                MapJobsStore.TryApplyTrusted(MapJobsSnapshot.Loading());
                jobs.Refresh();
                Assert.AreEqual(6, board.TruckCardCount);
                MapJobsDeparture.Forget();
                jobs.Refresh();
                Assert.AreEqual(0, board.Trucks.Count);
                Assert.IsNotEmpty(board.RestTitleText);
                board.HistoryButton.onClick.Invoke();
                Assert.IsFalse(jobs.BoardOpen);
            });
        }

        // ---------------------------------------------------------------- One tap

        [Test]
        public void OneTap_AcceptsAndSendsOnce_AndTheNextFreeTruckComesToTheDesk()
        {
            OnPhone((shell, jobs) =>
            {
                var server = Demo(jobs);
                var board = jobs.Board;
                var first = board.TruckId;
                Assert.IsTrue(board.PickJob(MapDispatchDemo.JobYalova));
                Assert.IsTrue(board.PickRoute(1));
                var driver = board.DriverId;
                Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobYalova, out var item));
                var route = item.RouteOptions[1].RouteId;

                board.DepartButton.onClick.Invoke();
                Assert.AreEqual(1, server.Accepts);
                Assert.AreEqual(1, server.Starts);
                Assert.AreEqual(MapDispatchDemo.JobYalova + "|" + first + "|" + driver + "|" + route, server.Sent);
                Assert.AreEqual(1, MapDispatch.TrucksOnRoad);
                Assert.IsFalse(MapJobsDeparture.Busy);

                Assert.AreNotEqual(first, board.TruckId, "the next free truck is on the desk");
                Assert.IsTrue(board.DeskShown);
                Assert.AreEqual(4, board.JobCardCount, "the job that left is gone from the row");
                Assert.AreNotEqual(driver, board.DriverId, "with the driver who is still here");
                Assert.IsEmpty(board.MessageText);

                board.DepartButton.onClick.Invoke();
                Assert.AreEqual(2, server.Accepts);
                Assert.AreEqual(2, server.Starts);
                Assert.AreEqual(2, MapDispatch.TrucksOnRoad);
                Assert.IsTrue(board.DetailShown, "every truck is out: the desk shows the road");
            });
        }

        [Test]
        public void WhenTheTruckHasLeft_TheNextFreeOneComes_ThoughEverythingIsBeingReadAgain()
        {
            OnPhone((shell, jobs) =>
            {
                MapJobsBoardFixtures.Apply(_now);
                var fleet = MapFleetStore.Current;
                var road = MapRoadDeliveryStore.Current;
                var list = MapJobsStore.Current;
                MapFleetStore.ClearOverride();
                MapJobsStore.ClearOverride();

                void Answer(MapJobsItem[] items, MapRoadDeliverySnapshot deliveries)
                {
                    MapFleetStore.TryApplyTrusted(new MapFleetSnapshot(MapFleetStatus.Ready, fleet.Assets, "", false));
                    jobs.Refresh();
                    MapJobsStore.TryApplyTrusted(new MapJobsSnapshot(MapJobsStatus.Ready, items, "", MapJobCategory.Available, false));
                    jobs.Refresh();
                    MapRoadDeliveryStore.TryApplyTrusted(deliveries);
                    jobs.Refresh();
                }

                Answer(list.Items, road);
                Show(jobs);
                var board = jobs.Board;
                Assert.IsTrue(board.PickTruck(MapJobsBoardFixtures.Free));
                Assert.IsTrue(board.PickJob("board_job_3"));

                // On the server the departure starts the reads first; the stores are empty when the screen hears of it.
                MapJobsStore.TryApplyTrusted(MapJobsSnapshot.Loading());
                MapFleetStore.TryApplyTrusted(MapFleetSnapshot.Loading());
                MapRoadDeliveryStore.TryApplyTrusted(MapRoadDeliverySnapshot.Loading());
                board.OnLeft("board_job_3", MapJobsBoardFixtures.Free);

                var left = new System.Collections.Generic.List<MapJobsItem>();
                foreach (var item in list.Items)
                {
                    left.Add(item.ContractId != "board_job_3" ? item : new MapJobsItem(item.ContractId, MapJobContractStatus.InProgress, false, item.OriginCityId,
                        item.DestinationCityId, item.CargoId, item.Quantity, item.Unit, item.Reward, item.Currency, item.Scale, "board_road_9", MapJobDeliveryStatus.Active,
                        "", MapJobsBoardFixtures.Free, distanceKm: item.DistanceKm, route: item.Route));
                }

                var deliveries = new System.Collections.Generic.List<MapRoadDeliveryItem>(road.Items)
                {
                    new MapRoadDeliveryItem("board_road_9", "board_job_3", MapRoadLifecycle.Active, "tr-06-ankara", "tr-07-antalya", MapJobsBoardFixtures.Free,
                        _now.AddMinutes(6).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"), false, 450)
                };
                Answer(left.ToArray(), new MapRoadDeliverySnapshot(MapRoadDeliveryStatus.Ready, deliveries.ToArray(), "", false));
                Assert.AreEqual(MapJobsBoardFixtures.Waiting, board.TruckId, "the next free truck is on the desk");
                Assert.IsTrue(board.DeskShown);
                Assert.AreNotEqual("board_job_3", board.JobId);

                // The store may still name the job that left; the desk does not follow it.
                MapJobsStore.Select("board_job_3");
                jobs.Refresh();
                Assert.AreEqual(MapJobsBoardFixtures.Waiting, board.TruckId);
                // Asked for by the player, its truck comes.
                Assert.IsTrue(board.PickTruck(MapJobsBoardFixtures.Free));
                Assert.IsTrue(board.DetailShown);
            });
        }

        [Test]
        public void EveryWayToTheJobs_OpensTheTrucksScreen()
        {
            OnPhone((shell, jobs) =>
            {
                Demo(jobs);
                shell.CloseContext();
                shell.OpenJobs(MapJobCategory.Available);
                Assert.IsTrue(shell.ManagementExpanded, "the result card, the goal, the city and the Shop's receipt open the big screen");
                Assert.IsTrue(jobs.BoardOpen);
                shell.CloseContext();
                shell.OpenJobs(MapJobCategory.Active);
                Assert.IsTrue(shell.ManagementExpanded);
            });
        }

        [Test]
        public void ARefusedDeparture_KeepsTheJobBesideItsTruck_AndNothingIsSentAgain()
        {
            OnPhone((shell, jobs) =>
            {
                var server = Demo(jobs);
                server.StartCode = "EQUIPMENT_BUSY";
                var board = jobs.Board;
                var truck = board.TruckId;
                var job = board.JobId;
                board.Depart();
                Assert.AreEqual(1, server.Accepts);
                Assert.AreEqual(1, server.Starts);
                Assert.IsNotEmpty(board.MessageText, "it says why");
                Assert.AreEqual(truck, board.TruckId, "the desk stays");
                Assert.AreEqual(job, board.JobId);
                Assert.AreEqual(job, board.JobsShown[0].ContractId, "the job is the truck's first one");
                Assert.AreEqual(MapJobContractStatus.Accepted, board.JobsShown[0].ContractStatus);
                Assert.AreEqual(job, board.Trucks[0].Waiting, "and its card says it has not left");

                for (var i = 0; i < 3; i++)
                {
                    jobs.Refresh();
                    MapDispatchDemo.Advance();
                }

                Assert.AreEqual(1, server.Accepts, "nothing goes out by itself");
                Assert.AreEqual(1, server.Starts);

                // The player's next tap sends only what is missing.
                server.StartCode = "";
                Assert.IsTrue(board.Depart());
                Assert.AreEqual(1, server.Accepts, "it is accepted already");
                Assert.AreEqual(2, server.Starts);
                Assert.AreEqual(1, MapDispatch.TrucksOnRoad);
            });
        }

        [Test]
        public void WhileTheAnswerIsAwaited_ASecondTapSendsNothing()
        {
            OnPhone((shell, jobs) =>
            {
                var server = Demo(jobs);
                server.Silent = true;
                var board = jobs.Board;
                var truck = board.TruckId;
                board.Depart();
                Assert.IsTrue(MapJobsDeparture.Busy);
                Assert.AreEqual(UiButtonState.Loading, board.DepartButton.GetComponent<UiButtonFace>().State);
                Assert.IsFalse(board.Depart());
                Assert.IsFalse(board.PickTruck(board.Trucks[1].Asset.AssetId), "the desk waits with the player");
                Assert.IsFalse(board.PickJob(board.JobsShown[1].ContractId));
                Assert.AreEqual(1, server.Accepts);
                Assert.AreEqual(0, server.Starts);
                Assert.AreEqual(truck, board.TruckId);
            });
        }

        [Test]
        public void WithoutASession_TheTapSaysSo_AndTheJobStaysOnOffer()
        {
            OnPhone((shell, jobs) =>
            {
                Company(jobs);
                var board = jobs.Board;
                Assert.IsFalse(board.Depart());
                Assert.IsNotEmpty(board.MessageText);
                Assert.IsFalse(MapJobsDeparture.Busy);
                Assert.AreEqual(MapJobContractStatus.Offered, board.JobsShown[0].ContractStatus);
                MapJobsDeparture.Dismiss();
                Assert.IsEmpty(board.MessageText);
            });
        }

        [Test]
        public void WithoutAFreeDriver_TheJobIsNotTaken()
        {
            OnPhone((shell, jobs) =>
            {
                var server = Demo(jobs);
                Assert.IsFalse(MapJobsDeparture.TryGo(jobs.Board.JobId, jobs.Board.TruckId, ""));
                Assert.AreEqual(0, server.Accepts);
                Assert.AreEqual(OpsContent.JobsNoFreeDriver, MapJobsDeparture.MessageFor(jobs.Board.JobId));
            });
        }

        [Test]
        public void AnotherDriver_IsTheOneSent()
        {
            OnPhone((shell, jobs) =>
            {
                var server = Demo(jobs);
                var board = jobs.Board;
                var before = board.DriverId;
                board.DriverButton.onClick.Invoke();
                Assert.IsTrue(board.DriversOpen);
                Assert.AreEqual(2, board.DriverChoices.Count);
                board.DriverChoices[1].onClick.Invoke();
                Assert.IsFalse(board.DriversOpen);
                Assert.AreNotEqual(before, board.DriverId);
                var picked = board.DriverId;
                board.Depart();
                StringAssert.Contains("|" + picked + "|", server.Sent);
            });
        }

        // ---------------------------------------------------------------- From elsewhere and back

        [Test]
        public void AJobFromTheCityPanel_ComesToTheDeskWithATruckThatCanTakeIt()
        {
            OnPhone((shell, jobs) =>
            {
                Demo(jobs);
                shell.CloseContext();
                shell.OpenCityOffer(MapDispatchDemo.JobAntalya);
                Assert.IsTrue(jobs.BoardOpen);
                Assert.IsTrue(jobs.Board.DeskShown);
                Assert.AreEqual(MapDispatchDemo.JobAntalya, jobs.Board.JobId);
                Assert.IsTrue(jobs.Board.Picked);

                // The same job again, after the desk went to another truck's road.
                jobs.Board.PickJob(MapDispatchDemo.JobYalova);
                jobs.Board.Depart();
                var out1 = MapDispatch.Road.Items[0].TruckId;
                jobs.Board.PickTruck(out1);
                Assert.IsTrue(jobs.Board.DetailShown);
                shell.CloseContext();
                shell.OpenCityOffer(MapDispatchDemo.JobAntalya);
                Assert.IsTrue(jobs.Board.DeskShown);
                Assert.AreEqual(MapDispatchDemo.JobAntalya, jobs.Board.JobId);
                Assert.AreNotEqual(out1, jobs.Board.TruckId);
            });
        }

        [Test]
        public void AnArrivedTruck_HasItsRewardOnItsCard_AndIsFreeAfterIt()
        {
            OnPhone((shell, jobs) =>
            {
                Demo(jobs);
                var board = jobs.Board;
                var truck = board.TruckId;
                board.Depart();
                _now = _now.AddMinutes(30);
                MapDispatchDemo.Advance();
                jobs.Refresh();
                Assert.IsTrue(board.Trucks[0].Arrived);
                Assert.IsNotNull(board.ClaimButton(0), "the reward waits on the truck's own card");
                Assert.IsNull(board.ClaimButton(1));

                // "The arrived strip" leads to that truck; there the desk has the button.
                shell.OpenJobs(MapJobCategory.Active);
                Assert.AreEqual(truck, board.TruckId);
                Assert.IsTrue(board.DetailShown);
                Assert.IsNull(board.ClaimButton(0));

                board.PickTruck(board.Trucks[1].Asset.AssetId);
                board.ClaimButton(0).onClick.Invoke();
                jobs.Refresh();
                Assert.IsFalse(board.Trucks[0].Arrived);
                Assert.IsTrue(board.Trucks[0].Idle);
                Assert.AreEqual(0, MapDispatch.TrucksOnRoad);
            });
        }

        [Test]
        public void ThePastJobs_AreOneButtonAway_AndTheTrucksComeBack()
        {
            OnPhone((shell, jobs) =>
            {
                Demo(jobs);
                jobs.Board.HistoryButton.onClick.Invoke();
                Assert.IsFalse(jobs.BoardOpen);
                Assert.AreEqual(MapJobCategory.History, jobs.Category);
                Assert.IsNotNull(jobs.TrucksButton);
                jobs.TrucksButton.onClick.Invoke();
                Assert.IsTrue(jobs.BoardOpen);
                Assert.IsNull(jobs.TrucksButton);
                Assert.AreEqual(5, jobs.Board.JobCardCount);

                jobs.Board.HistoryButton.onClick.Invoke();
                shell.OpenJobs(MapJobCategory.Available);
                Assert.IsTrue(jobs.BoardOpen, "new offers are the trucks' screen");
            });
        }

        [Test]
        public void TheFirstJobGuide_HasOneStepFewer()
        {
            Assert.AreEqual(3, MapFirstJobGuide.Number(FirstJobStep.Accept, true));
            Assert.AreEqual(3, MapFirstJobGuide.Number(FirstJobStep.Depart, true));
            Assert.AreEqual(5, MapFirstJobGuide.Number(FirstJobStep.Reward, true));
            Assert.AreEqual(4, MapFirstJobGuide.Number(FirstJobStep.Depart, false));
            Assert.AreEqual(6, MapFirstJobGuide.Number(FirstJobStep.Reward, false));
        }

        [Test]
        public void ManyTrucks_TheListsEdgeCutsACard_NeverARewardButton()
        {
            Assert.AreEqual(66f, MapJobsBoard.CardHeight(90f, 222f, new List<int>()), "a few trucks fill the column");
            for (var room = 190f; room <= 260f; room += 5f)
            {
                for (var asks = -1; asks < 4; asks++)
                {
                    var asking = new List<int>();
                    if (asks >= 0)
                        asking.Add(asks);
                    var h = MapJobsBoard.CardHeight(20f, room, asking);
                    Assert.GreaterOrEqual(h, UiMetrics.MinTouch);
                    var y = 0f;
                    for (var i = 0; i < 6; i++)
                    {
                        var body = y + h;
                        var whole = body + (i == asks ? 47f : 0f);
                        if (i == asks)
                            Assert.IsFalse(body + 1f < room && whole > room, "room " + room + " reward on card " + i + " height " + h);
                        y = whole + 6f;
                    }
                }
            }
        }

        [Test]
        public void DrawnAgain_NothingIsBuiltAnew()
        {
            OnPhone((shell, jobs) =>
            {
                Company(jobs);
                jobs.Refresh();
                var before = Ids(jobs.Board.transform);
                for (var i = 0; i < 5; i++)
                    jobs.Refresh();
                CollectionAssert.AreEqual(before, Ids(jobs.Board.transform));
                Assert.Less(before.Count, 700);
            });
        }

        // ---------------------------------------------------------------- Nothing is cut, nothing is on top of another

        [Test]
        public void Demo_FitsOnEveryScreen()
        {
            OnEveryScreen((shell, jobs, at) =>
            {
                Demo(jobs);
                foreach (var id in new[] { MapDispatchDemo.JobYalova, MapDispatchDemo.JobKayseri, MapDispatchDemo.JobAntalya })
                {
                    Assert.IsTrue(jobs.Board.PickJob(id), at + " " + id);
                    Canvas.ForceUpdateCanvases();
                    AssertDesk(jobs, at + " " + id);
                }
            });
        }

        [Test]
        public void Company_FitsOnEveryScreen()
        {
            OnEveryScreen((shell, jobs, at) =>
            {
                Company(jobs);
                foreach (var truck in new[] { MapJobsBoardFixtures.Free, MapJobsBoardFixtures.Waiting, MapJobsBoardFixtures.Picky })
                {
                    Assert.IsTrue(jobs.Board.PickTruck(truck), at + " " + truck);
                    Canvas.ForceUpdateCanvases();
                    AssertDesk(jobs, at + " " + truck);
                }

                jobs.Board.PickTruck(MapJobsBoardFixtures.Workshop);
                Canvas.ForceUpdateCanvases();
                AssertWhole(jobs, at + " workshop");
                jobs.Board.PickTruck(MapJobsBoardFixtures.Arrived);
                Canvas.ForceUpdateCanvases();
                AssertWhole(jobs, at + " arrived");

                // The longest names: the card keeps its state, whole.
                MapJobsBoardFixtures.Apply(_now, 6, 9, "tr-46-kahramanmaras", "tr-03-afyonkarahisar");
                Show(jobs);
                jobs.Board.PickTruck(MapJobsBoardFixtures.Free);
                Canvas.ForceUpdateCanvases();
                AssertWhole(jobs, at + " long names");
                StringAssert.Contains("4", jobs.Board.TruckStateText(1), at + " the countdown stays");
                StringAssert.Contains(MapDispatchCard.Resolve(OpsContent.RouteArrivalReady), jobs.Board.TruckStateText(2), at);
            });
        }

        static void AssertDesk(MapJobsView jobs, string at)
        {
            var board = jobs.Board;
            var panel = Box((RectTransform)board.transform);
            var point = MapJobsLayout.CanvasPerPoint(jobs.CanvasTouch) * ((RectTransform)board.transform).lossyScale.x;
            var row = new List<RectTransform>
            {
                (RectTransform)board.OriginButton.transform, (RectTransform)board.DestinationButton.transform, (RectTransform)board.DriverButton.transform, (RectTransform)board.DepartButton.transform
            };
            for (var i = 0; i < board.RouteCount; i++)
                row.Add((RectTransform)board.RouteButton(i).transform);
            for (var i = 0; i < row.Count; i++)
            {
                var box = Box(row[i]);
                Assert.GreaterOrEqual(box.xMin, panel.xMin - 0.5f, at + " " + row[i].name);
                Assert.LessOrEqual(box.xMax, panel.xMax + 0.5f, at + " " + row[i].name);
                Assert.GreaterOrEqual(box.yMin, panel.yMin - 0.5f, at + " " + row[i].name);
                Assert.GreaterOrEqual(box.width, UiMetrics.MinTouch * point - 0.5f, at + " " + row[i].name);
                for (var j = i + 1; j < row.Count; j++)
                    Assert.IsFalse(Shrunk(box, 0.5f).Overlaps(Shrunk(Box(row[j]), 0.5f)), at + " " + row[i].name + " on " + row[j].name);
                AssertTouch(row[i], point, at);
            }

            for (var i = 0; i < board.JobCardCount; i++)
            {
                var card = Box(board.JobRect(i));
                Assert.GreaterOrEqual(card.height, 60f * point, at + " postcard");
                Assert.GreaterOrEqual(card.width, 100f * point, at + " postcard");
                for (var r = 0; r < row.Count; r++)
                    Assert.LessOrEqual(Box(row[r]).yMax, card.yMin + 0.5f, at + " " + row[r].name + " is under the postcards");
            }

            AssertWhole(jobs, at);
        }

        static void AssertTouch(RectTransform item, float point, string at)
        {
            var best = 0f;
            foreach (var image in item.GetComponentsInChildren<Image>(false))
            {
                if (!image.raycastTarget)
                    continue;
                var box = Box(image.rectTransform);
                var pad = image.raycastPadding * image.rectTransform.lossyScale.y;
                best = Mathf.Max(best, box.height - pad.y - pad.w);
            }

            Assert.GreaterOrEqual(best, UiMetrics.MinTouch * point - 0.6f, at + " " + item.name + " touch");
        }

        /// <summary>Every shown word is at least 12 points, whole, and inside its own box.</summary>
        static void AssertWhole(MapJobsView jobs, string at)
        {
            var small = UiType.MinPoints * MapJobsLayout.CanvasPerPoint(jobs.CanvasTouch);
            foreach (var label in jobs.Board.GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(label.text))
                    continue;
                StringAssert.DoesNotContain("…", label.text, at + " " + label.name);
                Assert.GreaterOrEqual(label.fontSize, small - 0.6f, at + " " + label.name + " \"" + label.text + "\"");
                StringAssert.DoesNotContain("ops.", label.text, at + " " + label.name + " has its words");
                if (label.horizontalOverflow == HorizontalWrapMode.Wrap)
                    continue;
                Assert.LessOrEqual(MapTextFit.Width(label, label.text), label.rectTransform.rect.width + 1.5f, at + " " + label.name + " \"" + label.text + "\"");
            }
        }

        // ---------------------------------------------------------------- Setting up

        Server Demo(MapJobsView jobs)
        {
            MapDispatchDemo.End();
            MapDispatchDemo.Begin();
            var server = new Server(MapDispatchDemo.Source);
            MapDispatch.UseSourceForTests(server);
            Show(jobs);
            return server;
        }

        void Company(MapJobsView jobs)
        {
            MapDispatchDemo.End();
            MapJobsBoardFixtures.Apply(_now);
            Show(jobs);
        }

        static void Show(MapJobsView jobs)
        {
            jobs.Refresh();
            Canvas.ForceUpdateCanvases();
        }

        static List<int> Ids(Transform root)
        {
            var ids = new List<int>();
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
                ids.Add(item.gameObject.GetHashCode());
            return ids;
        }

        static Rect Box(RectTransform rect)
        {
            return MapCityPanelFeedbackTests.WorldRect(rect);
        }

        static Rect Shrunk(Rect rect, float by)
        {
            return new Rect(rect.x + by, rect.y + by, rect.width - by * 2f, rect.height - by * 2f);
        }

        static void OnPhone(Action<MapCommandShell, MapJobsView> check)
        {
            Posed(2, 3, new[] { LocaleCodes.Turkish }, (shell, jobs, at) => check(shell, jobs));
        }

        static void OnEveryScreen(Action<MapCommandShell, MapJobsView, string> check)
        {
            Posed(0, Screens.Length, Locales, check);
        }

        static void Posed(int from, int to, string[] locales, Action<MapCommandShell, MapJobsView, string> check)
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                foreach (var locale in locales)
                {
                    LocaleService.TrySelect(locale);
                    for (var i = from; i < to; i++)
                    {
                        shell.Apply(Screens[i].x, Screens[i].y, Safes[i]);
                        shell.OpenManagement(MapModule.Jobs);
                        shell.SetManagementExpanded(true);
                        check(shell, shell.Management.Jobs, locale + " " + Screens[i].x + "x" + Screens[i].y);
                        shell.CloseContext();
                    }
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
