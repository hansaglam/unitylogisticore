using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The badges of the signed-in company (getMyAchievements, ACHIEVEMENT_CONTRACT), or the demo's. Reads only; without an
    /// answer there is nothing to show and nothing is guessed. Which earned badges the player has already looked at is
    /// kept on this device (their ids only).
    /// </summary>
    public sealed class AchievementSource
    {
        internal const string SeenKey = "lc.badges.seen";

        readonly ClientReadSession _session;
        ClientAchievement[] _rows;

        AchievementSource(ClientReadSession session)
        {
            _session = session;
        }

        public bool IsDemo => _session == null;

        /// <summary>Changes with every answer that landed.</summary>
        public int Version { get; private set; }

        public static AchievementSource Demo()
        {
            var demo = new AchievementSource(null);
            demo._rows = new[]
            {
                new ClientAchievement("first_delivery", 1, 1, true, ""),
                new ClientAchievement("trucks_2", 2, 2, true, ""),
                new ClientAchievement("first_city", 1, 1, true, ""),
                new ClientAchievement("cold_room", 0, 1, false, ""),
                new ClientAchievement("deliveries_25", 18, 25, false, ""),
                new ClientAchievement("trucks_4", 2, 4, false, ""),
                new ClientAchievement("ramps_5", 3, 5, false, ""),
                new ClientAchievement("deliveries_100", 18, 100, false, ""),
                new ClientAchievement("region_full", 6, 13, false, "ic_anadolu"),
                new ClientAchievement("days_30", 9, 30, false, ""),
                new ClientAchievement("deliveries_500", 18, 500, false, ""),
                new ClientAchievement("cities_all", 14, 81, false, "")
            };
            demo.Version = 1;
            return demo;
        }

        /// <summary>A live source; <paramref name="session"/> is injected by tests, else the Functions read invoker.</summary>
        public static AchievementSource Live(ClientReadSession session = null)
        {
            if (session == null)
            {
                session = new ClientReadSession();
                session.SetAsyncInvoker(ClientFunctionsReadInvoker.Invoke);
            }

            return new AchievementSource(session);
        }

        /// <summary>The badges in the contract's order; false while none was read.</summary>
        public bool TryGet(out ClientAchievement[] rows)
        {
            rows = _rows;
            return _rows != null && _rows.Length > 0;
        }

        /// <summary>One read; an answer that does not come or does not parse leaves the last badges as they were.</summary>
        public void Refresh()
        {
            if (_session == null)
                return;
            _session.ReadAsync(
                ClientCallableCatalog.GetMyAchievements,
                FirebaseClient.Current,
                ClientFacilityFunctionsInvoker.HasSignedInUser(),
                ClientValue.ReadRequest(),
                outcome =>
                {
                    if (outcome.Ok)
                        Apply(outcome.Envelope.Result);
                });
        }

        internal bool Apply(object result)
        {
            if (!ClientAchievementParser.TryParse(result, out var rows))
                return false;
            _rows = rows;
            Version++;
            return true;
        }

        /// <summary>True for a badge that was earned and not looked at yet on this device; the demo has none.</summary>
        public bool IsNew(in ClientAchievement row)
        {
            return !IsDemo && row.Earned && !Seen(PlayerPrefs.GetString(SeenKey, ""), row.Id);
        }

        /// <summary>The player has looked at the badges: none of the earned ones is new any more.</summary>
        public void MarkSeen()
        {
            if (IsDemo || _rows == null)
                return;
            var seen = PlayerPrefs.GetString(SeenKey, "");
            var before = seen;
            for (var i = 0; i < _rows.Length; i++)
            {
                if (_rows[i].Earned && !Seen(seen, _rows[i].Id))
                    seen = seen.Length == 0 ? _rows[i].Id : seen + "," + _rows[i].Id;
            }

            if (seen == before)
                return;
            PlayerPrefs.SetString(SeenKey, seen);
            PlayerPrefs.Save();
        }

        static bool Seen(string list, string id)
        {
            return Array.IndexOf(list.Split(','), id) >= 0;
        }
    }
}
