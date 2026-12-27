using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>One open road moment: whose truck, and what may be answered.</summary>
    public readonly struct MapRoadMoment
    {
        public MapRoadMoment(MapRoadDeliveryItem item)
        {
            DeliveryId = item.DeliveryId;
            TruckId = item.TruckId;
            DriverId = item.DriverId;
            Moment = item.Moment;
        }

        public bool Present => Moment != null && !string.IsNullOrEmpty(DeliveryId);
        public string DeliveryId { get; }
        public string TruckId { get; }
        public string DriverId { get; }
        public ClientRoadMoment Moment { get; }
    }

    /// <summary>
    /// The small things that happen to one truck on its way (ROAD_MOMENTS_CONTRACT): which of them wait for an answer
    /// now, and the one resolveRoadMoment on its way. The deliveries carry a moment before it opens, so the client only
    /// compares times with the server's clock; it computes no reward and no arrival. Nobody has to answer: when the
    /// truck reaches its last road the moment closes and nothing has changed.
    /// <para>
    /// One tap sends one command, never again by itself. After a lost answer the trusted deliveries decide, as in
    /// <see cref="MapDeliveryClaim"/>; a further tap on the same answer carries the same key.
    /// </para>
    /// </summary>
    public static class MapRoadMoments
    {
        static readonly HashSet<string> Closed = new HashSet<string>(StringComparer.Ordinal);
        // Answered here, until the deliveries say so too.
        static readonly HashSet<string> Done = new HashSet<string>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.Ordinal);

        static ClientCommandSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static MapRoadMoment _target;
        static string _choice = "";
        static string _first = "";
        static bool _busy;
        static bool _checking;
        static string _messageFor = "";
        static string _messageKey = "";

        /// <summary>Something the strip or the map shows changed.</summary>
        public static event Action Changed;

        /// <summary>The server confirmed an answer: what it did.</summary>
        public static event Action<MapRoadMoment, ClientRoadMomentAnswer> Answered;

        /// <summary>The moment was over before the answer reached the server; nothing has changed.</summary>
        public static event Action<MapRoadMoment> Missed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static void ResetForTests()
        {
            Changed = null;
            Answered = null;
            Missed = null;
            _session = null;
            _status = default;
            _uid = "";
            Commands = 0;
            Forget();
        }

        /// <summary>Real commands handed to the session (tests count them; the demo adds none).</summary>
        internal static int Commands { get; private set; }
        public static bool Busy => _busy;
        public static bool Checking => _checking;

        /// <summary>The demo plays the server, so its trucks run on its clock.</summary>
        internal static DateTime ServerNow => MapDispatch.Demo ? MapDispatchDemo.UtcNow : ClientServerClock.UtcNow;

        public static bool IsBusy(string deliveryId) => _busy && _target.DeliveryId == deliveryId;

        /// <summary>The answer on its way for <paramref name="deliveryId"/>; empty otherwise.</summary>
        internal static string SendingChoice(string deliveryId) => IsBusy(deliveryId) ? _choice : "";

        /// <summary>Why the last try for this delivery gave nothing; empty otherwise.</summary>
        public static string MessageFor(string deliveryId)
        {
            return !string.IsNullOrEmpty(deliveryId) && _messageFor == deliveryId ? _messageKey : "";
        }

        public static void BeginPlaySession()
        {
            Forget();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status, ClientCommandSession session)
        {
            uid = uid ?? "";
            if (uid.Length == 0)
            {
                SignOut();
                return;
            }

            _status = status;
            _session = session;
            if (_uid == uid)
                return;
            _uid = uid;
            Forget();
            Notify();
        }

        public static void SignOut()
        {
            _uid = "";
            _session = null;
            Forget();
            Notify();
        }

        /// <summary>A new demo starts with nothing answered or put away.</summary>
        internal static void ForgetDemo()
        {
            Forget();
            Notify();
        }

        static void Forget()
        {
            _generation++;
            _target = default;
            _choice = "";
            _first = "";
            _busy = false;
            _checking = false;
            _messageFor = "";
            _messageKey = "";
            Closed.Clear();
            Done.Clear();
            Keys.Clear();
        }

        /// <summary><paramref name="item"/>'s moment waits for an answer at <paramref name="now"/>.</summary>
        internal static bool IsOpen(MapRoadDeliveryItem item, DateTime now)
        {
            return item.Moment != null && item.Lifecycle == MapRoadLifecycle.Active && !item.ArrivalReady
                && item.Moment.IsOpen(now) && !Done.Contains(item.DeliveryId);
        }

        /// <summary>The open moment that closes first; one the player put away (<see cref="Close"/>) is left out.</summary>
        internal static bool TryFind(MapRoadDeliverySnapshot road, DateTime now, out MapRoadMoment moment)
        {
            moment = default;
            // An editor fixture is only a picture: nothing can be answered on it.
            if (road.Items == null || (road.Synthetic && !MapDispatch.Demo))
                return false;
            var best = -1;
            for (var i = 0; i < road.Items.Length; i++)
            {
                if (!IsOpen(road.Items[i], now) || Closed.Contains(road.Items[i].DeliveryId))
                    continue;
                // The one being answered, or picked on the map, stays in front of the player.
                if (IsBusy(road.Items[i].DeliveryId) || (!_busy && _first == road.Items[i].DeliveryId))
                {
                    best = i;
                    break;
                }

                if (best < 0 || road.Items[i].Moment.ClosesAtUtc < road.Items[best].Moment.ClosesAtUtc)
                    best = i;
            }

            if (best < 0)
                return false;
            moment = new MapRoadMoment(road.Items[best]);
            return true;
        }

        /// <summary>The next time something opens or closes by itself, so that views need not ask every frame.</summary>
        internal static DateTime NextChange(MapRoadDeliverySnapshot road, DateTime now)
        {
            var next = DateTime.MaxValue;
            for (var i = 0; road.Items != null && i < road.Items.Length; i++)
            {
                var moment = road.Items[i].Moment;
                if (moment == null || moment.Answer.Present || Done.Contains(road.Items[i].DeliveryId))
                    continue;
                if (moment.OpensAtUtc > now && moment.OpensAtUtc < next)
                    next = moment.OpensAtUtc;
                else if (moment.OpensAtUtc <= now && moment.ClosesAtUtc > now && moment.ClosesAtUtc < next)
                    next = moment.ClosesAtUtc;
            }

            return next;
        }

        /// <summary>The player put the question away; the truck's bubble on the map brings it back.</summary>
        internal static void Close(string deliveryId)
        {
            if (Closed.Add(deliveryId ?? ""))
                Notify();
        }

        /// <summary>The player picked this truck's bubble: its question comes first, also after it was put away.</summary>
        internal static void Reopen(string deliveryId)
        {
            Closed.Remove(deliveryId ?? "");
            _first = deliveryId ?? "";
            Notify();
        }

        /// <summary>The player's tap. True when the one command went out (or the demo answered).</summary>
        public static bool TryAnswer(string deliveryId, string choiceId)
        {
            if (_busy || !MapDispatch.Road.TryGet(deliveryId, out var item) || !IsOpen(item, ServerNow) || !item.Moment.TryChoice(choiceId, out _))
                return false;
            _messageFor = "";
            _messageKey = "";
            _target = new MapRoadMoment(item);
            _choice = choiceId;
            if (MapDispatch.Demo)
            {
                if (!MapDispatchDemo.TryAnswerMoment(deliveryId, choiceId, out var sample))
                    return false;
                Finish(sample);
                return true;
            }

            if (_session == null)
                return false;
            var tap = deliveryId + "|" + choiceId;
            if (!Keys.TryGetValue(tap, out var key))
                Keys[tap] = key = ClientValue.NewIdempotencyKey();
            _busy = true;
            _checking = false;
            Notify();
            var gen = _generation;
            Commands++;
            _session.ExecuteAsync(
                ClientCallableCatalog.ResolveRoadMoment,
                _status,
                _uid.Length > 0,
                ClientValue.CommandRequest(key, ClientValue.RoadMomentPayload(deliveryId, choiceId)),
                outcome => Hear(gen, outcome));
            return true;
        }

        static void Hear(int gen, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            if (outcome.Ok && ClientRoadMomentParser.TryReceipt(outcome.Envelope.Result, _target.DeliveryId, out var answer))
            {
                Finish(answer);
                return;
            }

            if (outcome.DetailsCode == "MOMENT_NOT_ACTIVE")
            {
                var late = _target;
                Done.Add(late.DeliveryId);
                Release("");
                Missed?.Invoke(late);
                MapRoadDeliveriesRead.RequestTrustedRefresh();
                return;
            }

            // Refused before it left the device, or refused in the server's own words.
            if (!outcome.Ok && (MapDeliveryClaim.NotSent(outcome.Fault) || outcome.DetailsCode == "INSUFFICIENT_FUNDS"))
            {
                Release(outcome.Fault == ClientCallableFault.ConnectionHold ? OpsContent.ErrorLiveHold
                    : outcome.DetailsCode == "INSUFFICIENT_FUNDS" ? OpsContent.ErrorInsufficientFunds : OpsContent.MomentLost);
                return;
            }

            // No answer, an unreadable one or "already answered": the trusted deliveries decide what the player sees.
            _checking = true;
            MapRoadDeliveriesRead.RequestTrustedRefresh();
            if (_checking && !MapRoadDeliveriesRead.InFlight)
                Decide();
            Notify();
        }

        /// <summary>The deliveries were read (or the demo moved).</summary>
        internal static void RoadApplied()
        {
            if (_checking && !MapRoadDeliveriesRead.InFlight)
                Decide();
            Notify();
        }

        static void Decide()
        {
            if (MapRoadDeliveryStore.Current.TryGet(_target.DeliveryId, out var item) && item.Moment != null && item.Moment.Answer.Present)
                Finish(item.Moment.Answer, true);
            else
                Release(OpsContent.MomentLost);
        }

        static void Release(string messageKey)
        {
            _busy = false;
            _checking = false;
            _messageFor = messageKey.Length > 0 ? _target.DeliveryId : "";
            _messageKey = messageKey;
            _target = default;
            _choice = "";
            if (messageKey.Length > 0 && Application.isPlaying && MapDispatch.SoundAnchor != null)
                UiSoundPlayer.Play(MapDispatch.SoundAnchor, UiSoundCue.Error);
            Notify();
        }

        static void Finish(ClientRoadMomentAnswer answer, bool read = false)
        {
            var moment = _target;
            _busy = false;
            _checking = false;
            _target = default;
            _choice = "";
            Done.Add(moment.DeliveryId);
            Answered?.Invoke(moment, answer);
            Notify();
            if (MapDispatch.Demo)
                return;
            // What the answer changed is the server's to say: the arrival, the balance and the XP.
            if (!read)
                MapRoadDeliveriesRead.RequestTrustedRefresh();
            MapCompanyEconomyRead.RequestTrustedRefresh();
        }

        static void Notify()
        {
            Changed?.Invoke();
        }
    }

    /// <summary>What the road moments say (localized; money, time and chance as the server sent them).</summary>
    public static class MapRoadMomentCopy
    {
        /// <summary>The painted picture of a kind, or null until there is one (then <see cref="Icon"/>).</summary>
        public static Sprite Picture(ClientRoadMomentType type)
        {
            return type == ClientRoadMomentType.Convoy
                ? MapEventSheet.Get(MapRoadEventType.Convoy)
                : MapMomentSheet.Get(MapMomentSheet.IndexOf(type));
        }

        /// <summary>The picture once it is answered: the service van where one was called, otherwise the kind's own.</summary>
        public static Sprite Picture(ClientRoadMomentType type, string choiceId)
        {
            return (type == ClientRoadMomentType.FlatTire && choiceId == "roadside") || (type == ClientRoadMomentType.StrandedCar && choiceId == "tow")
                ? MapMomentSheet.Get(MapMomentSheet.Service)
                : Picture(type);
        }

        public static string Icon(ClientRoadMomentType type)
        {
            switch (type)
            {
                case ClientRoadMomentType.StrandedCar:
                    return UiIcons.EventAccident;
                case ClientRoadMomentType.Convoy:
                    return UiIcons.Music;
                case ClientRoadMomentType.FlatTire:
                    return UiIcons.Maintenance;
                case ClientRoadMomentType.Shortcut:
                    return UiIcons.Reroute;
                case ClientRoadMomentType.RestStop:
                    return UiIcons.StaffBreak;
                case ClientRoadMomentType.LooseLoad:
                    return UiIcons.Trailer;
                case ClientRoadMomentType.CheapFuel:
                    return UiIcons.Toll;
                default:
                    return UiIcons.StaffWorker;
            }
        }

        public static string TitleKey(ClientRoadMomentType type)
        {
            switch (type)
            {
                case ClientRoadMomentType.StrandedCar:
                    return OpsContent.MomentStrandedTitle;
                case ClientRoadMomentType.Convoy:
                    return OpsContent.MomentConvoyTitle;
                case ClientRoadMomentType.FlatTire:
                    return OpsContent.MomentTireTitle;
                case ClientRoadMomentType.Shortcut:
                    return OpsContent.MomentShortcutTitle;
                case ClientRoadMomentType.RestStop:
                    return OpsContent.MomentRestTitle;
                case ClientRoadMomentType.LooseLoad:
                    return OpsContent.MomentLoadTitle;
                case ClientRoadMomentType.CheapFuel:
                    return OpsContent.MomentFuelTitle;
                default:
                    return OpsContent.MomentParcelTitle;
            }
        }

        /// <summary>The kind in a word or two, for the road diary.</summary>
        public static string ShortKey(ClientRoadMomentType type)
        {
            switch (type)
            {
                case ClientRoadMomentType.StrandedCar:
                    return OpsContent.MomentStrandedShort;
                case ClientRoadMomentType.Convoy:
                    return OpsContent.MomentConvoyShort;
                case ClientRoadMomentType.FlatTire:
                    return OpsContent.MomentTireShort;
                case ClientRoadMomentType.Shortcut:
                    return OpsContent.MomentShortcutShort;
                case ClientRoadMomentType.RestStop:
                    return OpsContent.MomentRestShort;
                case ClientRoadMomentType.LooseLoad:
                    return OpsContent.MomentLoadShort;
                case ClientRoadMomentType.CheapFuel:
                    return OpsContent.MomentFuelShort;
                default:
                    return OpsContent.MomentParcelShort;
            }
        }

        static string StoryKey(ClientRoadMomentType type)
        {
            switch (type)
            {
                case ClientRoadMomentType.StrandedCar:
                    return OpsContent.MomentStrandedStory;
                case ClientRoadMomentType.Convoy:
                    return OpsContent.MomentConvoyStory;
                case ClientRoadMomentType.FlatTire:
                    return OpsContent.MomentTireStory;
                case ClientRoadMomentType.Shortcut:
                    return OpsContent.MomentShortcutStory;
                case ClientRoadMomentType.RestStop:
                    return OpsContent.MomentRestStory;
                case ClientRoadMomentType.LooseLoad:
                    return OpsContent.MomentLoadStory;
                case ClientRoadMomentType.CheapFuel:
                    return OpsContent.MomentFuelStory;
                default:
                    return OpsContent.MomentParcelStory;
            }
        }

        /// <summary>"Murat K. sağa çekti, lastiklerden biri inmiş."; the parcel names its town instead.</summary>
        public static string Story(MapRoadMoment moment, CultureInfo culture, Func<string, string> line)
        {
            var type = moment.Moment.Type;
            var who = type == ClientRoadMomentType.ExtraParcel ? City(moment.Moment.CityId) : Driver(moment.DriverId, line);
            return MapDispatchCopy.Format(line(StoryKey(type)), who, culture);
        }

        /// <summary>The button of an answer; empty for one this version does not know.</summary>
        public static string ChoiceKey(string choiceId)
        {
            switch (choiceId)
            {
                case "help":
                    return OpsContent.MomentStrandedHelp;
                case "tow":
                    return OpsContent.MomentStrandedTow;
                case "join":
                    return OpsContent.MomentConvoyJoin;
                case "overtake":
                    return OpsContent.MomentConvoyOvertake;
                case "change":
                    return OpsContent.MomentTireChange;
                case "roadside":
                    return OpsContent.MomentTireRoadside;
                case "take":
                    return OpsContent.MomentParcelTake;
                case "squeeze":
                    return OpsContent.MomentParcelSqueeze;
                case "shortcut":
                    return OpsContent.MomentShortcutTake;
                case "toll":
                    return OpsContent.MomentShortcutToll;
                case "tea":
                    return OpsContent.MomentRestTea;
                case "coffee":
                    return OpsContent.MomentRestCoffee;
                case "tie":
                    return OpsContent.MomentLoadTie;
                case "risk":
                    return OpsContent.MomentLoadRisk;
                case "queue":
                    return OpsContent.MomentFuelQueue;
                case "haggle":
                    return OpsContent.MomentFuelHaggle;
                default:
                    return "";
            }
        }

        /// <summary>What came of it, in one sentence.</summary>
        public static string Outcome(MapRoadMoment moment, ClientRoadMomentAnswer answer, CultureInfo culture, Func<string, string> line)
        {
            switch (answer.ChoiceId)
            {
                case "help":
                    return line(OpsContent.MomentStrandedHelped);
                case "tow":
                    return line(OpsContent.MomentStrandedTowed);
                case "join":
                    return line(OpsContent.MomentConvoyJoined);
                case "overtake":
                    return line(answer.Lucky ? OpsContent.MomentConvoyWon : OpsContent.MomentConvoyLost);
                case "change":
                    return line(OpsContent.MomentTireChanged);
                case "roadside":
                    return line(OpsContent.MomentTireHelped);
                case "take":
                    return line(OpsContent.MomentParcelTaken);
                case "squeeze":
                    return line(answer.Lucky ? OpsContent.MomentParcelWon : OpsContent.MomentParcelLost);
                case "shortcut":
                    return line(answer.Lucky ? OpsContent.MomentShortcutWon : OpsContent.MomentShortcutLost);
                case "toll":
                    return line(OpsContent.MomentShortcutPaid);
                case "tea":
                    return line(OpsContent.MomentRestRested);
                case "coffee":
                    return line(OpsContent.MomentRestAwake);
                case "tie":
                    return line(OpsContent.MomentLoadTied);
                case "risk":
                    return line(answer.Lucky ? OpsContent.MomentLoadWon : OpsContent.MomentLoadLost);
                case "queue":
                    return line(OpsContent.MomentFuelQueued);
                case "haggle":
                    return line(answer.Lucky ? OpsContent.MomentFuelWon : OpsContent.MomentFuelLost);
                default:
                    return MapDispatchCopy.Format(line(OpsContent.MomentPassed), Driver(moment.DriverId, line), culture);
            }
        }

        /// <summary>How the drivers chose, in a sentence: with most of them, evenly split (45–55 percent) or against most.</summary>
        public static string Crowd(ClientRoadMomentCrowd crowd, Func<string, string> line)
        {
            return !crowd.Present ? "" : line(crowd.SamePct > 55 ? OpsContent.MomentCrowdMost
                : crowd.SamePct >= 45 ? OpsContent.MomentCrowdSplit : OpsContent.MomentCrowdFew);
        }

        /// <summary>
        /// Under a button, first line, what the answer gives: "+330 LGC · +3 XP", "35sn erken"; with a chance in it, how it
        /// goes well: "%60 şans: 40sn erken · +120 LGC". Money coming in is wrapped in <paramref name="moneyOpen"/>/
        /// <paramref name="moneyClose"/> (the reward's colour).
        /// </summary>
        public static string Gain(ClientRoadMomentChoice choice, string currency, int scale, CultureInfo culture, Func<string, string> line,
            string moneyOpen = "", string moneyClose = "")
        {
            var money = Money(choice.RewardMinor, currency, scale, culture);
            if (choice.RewardMinor > 0 && money.Length > 0)
                money = moneyOpen + money + moneyClose;
            var xp = Xp(choice.RewardXp, culture, line);
            if (choice.HasLuck)
                return string.Format(culture, line(OpsContent.MomentLuck), Percent(choice.LuckPct, culture),
                    MapDispatchCopy.Join(MapDispatchCopy.Join(When(choice.ExtraMs, culture, line), money), xp));
            return MapDispatchCopy.Join(MapDispatchCopy.Join(choice.ExtraMs < 0 ? When(choice.ExtraMs, culture, line) : "", choice.RewardMinor > 0 ? money : ""), xp);
        }

        /// <summary>Second line, what it costs: "30sn geç", "−120 LGC"; with a chance in it, how it goes badly: "yoksa 40sn geç".</summary>
        public static string Cost(ClientRoadMomentChoice choice, string currency, int scale, CultureInfo culture, Func<string, string> line)
        {
            if (choice.HasLuck)
                return MapDispatchCopy.Format(line(OpsContent.MomentElse),
                    MapDispatchCopy.Join(When(choice.OtherwiseMs, culture, line), Money(choice.OtherwiseMinor, currency, scale, culture)), culture);
            return MapDispatchCopy.Join(choice.ExtraMs > 0 ? When(choice.ExtraMs, culture, line) : "",
                choice.RewardMinor < 0 ? Money(choice.RewardMinor, currency, scale, culture) : "");
        }

        /// <summary>"35sn erken" / "30sn geç"; empty for no change.</summary>
        public static string When(long ms, CultureInfo culture, Func<string, string> line)
        {
            return ms == 0 ? "" : MapDispatchCopy.Format(line(ms < 0 ? OpsContent.MomentSooner : OpsContent.MomentLater),
                MapDispatchCopy.Duration(ms < 0 ? -ms : ms, culture), culture);
        }

        /// <summary>"+30sn" / "−25sn"; empty for no change.</summary>
        public static string Time(long ms, CultureInfo culture)
        {
            return ms == 0 ? "" : (ms < 0 ? "\u2212" : "+") + MapDispatchCopy.Duration(ms < 0 ? -ms : ms, culture);
        }

        /// <summary>"+330 LGC" / "−120 LGC"; empty for none.</summary>
        public static string Money(long minor, string currency, int scale, CultureInfo culture)
        {
            if (minor == 0)
                return "";
            var text = MapDispatchCopy.Money((minor < 0 ? -minor : minor).ToString(CultureInfo.InvariantCulture), currency, scale, culture);
            return text.Length == 0 ? "" : (minor < 0 ? "\u2212" : "+") + text;
        }

        public static string Xp(int xp, CultureInfo culture, Func<string, string> line)
        {
            return xp > 0 ? MapDispatchCopy.Format(line(OpsContent.DailyRewardXp), xp.ToString(culture), culture) : "";
        }

        internal static string Percent(int percent, CultureInfo culture)
        {
            return (percent / 100m).ToString("P0", culture);
        }

        public static string Driver(string driverId, Func<string, string> line)
        {
            return MapDispatch.Fleet.TryGet(driverId, out var driver) && !string.IsNullOrEmpty(driver.DriverName)
                ? driver.DriverName
                : line(OpsContent.MomentDriver);
        }

        public static string Truck(string truckId, Func<string, string> line)
        {
            return MapDispatch.Fleet.TryGet(truckId, out var truck) && !string.IsNullOrEmpty(truck.Plate)
                ? truck.Plate
                : line(OpsContent.FleetKindTruck);
        }

        static string City(string cityId)
        {
            return MapCities.TryGet(cityId, out var city) ? MapCities.Name(city, LocaleService.CurrentCode) : "";
        }
    }
}
