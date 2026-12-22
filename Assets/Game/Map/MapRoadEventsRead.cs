using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The road events the map shows (İ3): the backend's <c>getMyRoadEvents</c> summary, or the demo's while the
    /// route-choice demo runs. Nothing here is computed: events are only read and placed.
    /// </summary>
    public static class MapRoadEventsStore
    {
        static bool _hasTrusted;
        static MapRoadEventsSnapshot _trusted;
        static bool _hasDemo;
        static MapRoadEventsSnapshot _demo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ClearTrusted();
            ClearDemo();
        }

        public static event Action Changed;

        /// <summary>Moves on every <see cref="Changed"/>; a layer that cannot hear the event (Edit mode) compares it.</summary>
        public static int Version { get; private set; }

        public static MapRoadEventsSnapshot Current
        {
            get
            {
                if (_hasDemo)
                    return _demo;
                if (_hasTrusted)
                    return _trusted;
                return new MapRoadEventsSnapshot(MapRoadEventsStatus.Unconfigured, null, false, false);
            }
        }

        public static bool ShowingDemo => _hasDemo;

        public static void ApplyTrusted(MapRoadEventsSnapshot snapshot)
        {
            if (snapshot.Synthetic)
                return;
            _trusted = snapshot;
            _hasTrusted = true;
            Notify();
        }

        /// <summary>The demo's events (marked synthetic); cleared when the demo ends.</summary>
        public static void ApplyDemo(MapRoadEventsSnapshot snapshot)
        {
            _demo = new MapRoadEventsSnapshot(snapshot.Status, snapshot.Events, snapshot.Winter, true);
            _hasDemo = true;
            Notify();
        }

        public static void ClearDemo()
        {
            var had = _hasDemo;
            _hasDemo = false;
            _demo = default;
            if (had)
                Notify();
        }

        public static void ClearTrusted()
        {
            _hasTrusted = false;
            _trusted = default;
        }

        static void Notify()
        {
            Version++;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Auth-gated <c>getMyRoadEvents</c> → <see cref="MapRoadEventsStore"/>. Reads at sign-in and then at most every
    /// <see cref="MinRefreshSeconds"/> when the map asks (events change by the hour on the server). A failed read
    /// keeps the last summary; it is never retried in a loop.
    /// </summary>
    public static class MapRoadEventsRead
    {
        public const float MinRefreshSeconds = 60f;

        static ClientReadSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;
        static float _lastRead = float.NegativeInfinity;

        public static bool InFlight => _inFlight;
        public static int Reads { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static void ResetForTests()
        {
            _session = null;
            _status = default;
            _uid = "";
            _generation++;
            _inFlight = false;
            _lastRead = float.NegativeInfinity;
            Reads = 0;
            MapRoadEventsStore.ClearTrusted();
        }

        public static void BeginPlaySession()
        {
            _generation++;
            _inFlight = false;
            _lastRead = float.NegativeInfinity;
            MapRoadEventsStore.ClearTrusted();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status, ClientReadSession session)
        {
            uid = uid ?? "";
            _status = status;
            _session = session;
            if (string.IsNullOrEmpty(uid))
            {
                SignOut();
                return;
            }

            if (_uid != uid)
            {
                _generation++;
                _uid = uid;
                _lastRead = float.NegativeInfinity;
                MapRoadEventsStore.ClearTrusted();
            }

            TryRefresh(Time.realtimeSinceStartup);
        }

        public static void SignOut()
        {
            _generation++;
            _uid = "";
            _session = null;
            _inFlight = false;
            MapRoadEventsStore.ClearTrusted();
        }

        /// <summary>
        /// Reads now, whatever the last read's age (Görev 8: a command met ROUTE_NOT_AVAILABLE, the road changed). A
        /// read already on its way is enough. Returns true when a read went out.
        /// </summary>
        public static bool RequestRefresh()
        {
            _lastRead = float.NegativeInfinity;
            return TryRefresh(Time.realtimeSinceStartup);
        }

        /// <summary>Reads again when the last read is older than <see cref="MinRefreshSeconds"/>. Returns true when a read went out.</summary>
        public static bool TryRefresh(float now)
        {
            if (string.IsNullOrEmpty(_uid) || _session == null || _inFlight || !_session.HasInvoker)
                return false;
            if (now - _lastRead < MinRefreshSeconds)
                return false;
            var gate = ClientConnectionGate.Inspect(_status, true, ClientReadAuthorization.IsApproved(_status));
            if (gate != ClientCallableFault.None)
                return false;

            var gen = _generation;
            _inFlight = true;
            _lastRead = now;
            Reads++;
            _session.ReadAsync(
                ClientCallableCatalog.GetMyRoadEvents,
                _status,
                true,
                ClientValue.ReadRequest(),
                outcome => Complete(gen, outcome));
            return true;
        }

        static void Complete(int gen, ClientReadOutcome outcome)
        {
            _inFlight = false;
            if (gen != _generation || !outcome.Ok)
                return;
            if (ClientRouteChoiceParser.TryRoadEvents(outcome.Envelope.Result, out var state))
                MapRoadEventsStore.ApplyTrusted(MapRouteChoiceBridge.Events(state));
        }
    }
}
