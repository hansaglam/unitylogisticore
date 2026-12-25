using System.Collections.Generic;

namespace LogistiCore.Backend
{
    /// <summary>One badge as getMyAchievements sent it (ACHIEVEMENT_CONTRACT §3). The client counts nothing itself.</summary>
    public readonly struct ClientAchievement
    {
        public ClientAchievement(string id, int progress, int target, bool earned, string region)
        {
            Id = id ?? "";
            Progress = progress;
            Target = target;
            Earned = earned;
            Region = region ?? "";
        }

        public string Id { get; }
        public int Progress { get; }
        public int Target { get; }
        public bool Earned { get; }

        /// <summary>The region the row speaks of (<c>region_full</c> only); empty for the others.</summary>
        public string Region { get; }
    }

    public static class ClientAchievementParser
    {
        const int MaxTarget = 1000000;

        /// <summary>
        /// The rows of a getMyAchievements result in their order; false when it is not one or the company is not ready.
        /// A row that contradicts itself refuses the whole answer; ids this version has no picture for are the screen's to skip.
        /// </summary>
        public static bool TryParse(object result, out ClientAchievement[] achievements)
        {
            achievements = null;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryBool(ClientValue.Get(map, "achievementsReady"), out var ready) || !ready
                || !ClientValue.TryList(ClientValue.Get(map, "achievements"), out var rows))
                return false;

            var list = new List<ClientAchievement>(rows.Count);
            for (var i = 0; i < rows.Count; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row)
                    || !ClientValue.TryString(ClientValue.Get(row, "achievementId"), out var id) || id.Length == 0
                    || !ClientValue.TryInt(ClientValue.Get(row, "progress"), out var progress)
                    || !ClientValue.TryInt(ClientValue.Get(row, "target"), out var target)
                    || !ClientValue.TryBool(ClientValue.Get(row, "earned"), out var earned)
                    || target < 1 || target > MaxTarget || progress < 0 || progress > target || earned != (progress == target))
                    return false;
                ClientValue.TryString(ClientValue.Get(row, "region"), out var region);
                list.Add(new ClientAchievement(id, progress, target, earned, region));
            }

            achievements = list.ToArray();
            return true;
        }
    }
}
