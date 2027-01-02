using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;

namespace LogistiCore.UI
{
    public enum RewardMomentKind
    {
        Reward = 0,
        LevelUp = 1
    }

    /// <summary>What the player claimed; it only picks the popup's title.</summary>
    public enum RewardSource
    {
        Other = 0,
        Delivery = 1,
        DailyLogin = 2,
        DailyQuest = 3,
        Construction = 4,

        /// <summary>The first delivery into a city (2 Jan 2027, phone notes 2.3): the company knows it now.</summary>
        City = 5
    }

    /// <summary>Something a new level opened, as the backend's data names it (a structure type's name and icon).</summary>
    public readonly struct RewardUnlock
    {
        public readonly string NameKey;
        public readonly string Icon;

        public RewardUnlock(string nameKey, string icon)
        {
            NameKey = nameKey ?? string.Empty;
            Icon = icon ?? string.Empty;
        }
    }

    /// <summary>
    /// One popup of the reward screen: either a reward (LGC and XP a claim credited) or a level-up (the
    /// company's new level and what it opened). Every number comes from a backend result or read the
    /// client already parsed; the popup never computes a reward, a level or an unlock rule.
    /// </summary>
    public readonly struct RewardMoment
    {
        static readonly RewardUnlock[] NoUnlocks = new RewardUnlock[0];

        public readonly RewardMomentKind Kind;
        public readonly RewardSource Source;

        /// <summary>Minor units as the backend sent them; empty when the moment has no money.</summary>
        public readonly string RewardMinor;
        public readonly string Currency;
        public readonly int Scale;

        /// <summary>XP gained; -1 when unknown, 0 when none.</summary>
        public readonly int Xp;

        /// <summary>Gold the claim brought; 0 when none.</summary>
        public readonly int Gold;

        /// <summary>The daily picture the popup shows instead of an icon (<see cref="DailyPictures"/>); -1 for none.</summary>
        public readonly int Picture;

        /// <summary>The new level of a level-up; -1 for a reward.</summary>
        public readonly int Level;

        public readonly RewardUnlock[] Unlocks;

        /// <summary>The city of a <see cref="RewardSource.City"/> moment; its painted picture stands on the card.</summary>
        public readonly string CityId;

        /// <summary>True for the demo moments shown without a session.</summary>
        public readonly bool IsDemo;

        RewardMoment(
            RewardMomentKind kind,
            RewardSource source,
            string rewardMinor,
            string currency,
            int scale,
            int xp,
            int level,
            RewardUnlock[] unlocks,
            bool demo,
            int gold = 0,
            int picture = -1,
            string cityId = "")
        {
            CityId = cityId ?? string.Empty;
            Picture = picture;
            Gold = gold;
            Kind = kind;
            Source = source;
            RewardMinor = rewardMinor ?? string.Empty;
            Currency = currency ?? string.Empty;
            Scale = scale;
            Xp = xp;
            Level = level;
            Unlocks = unlocks ?? NoUnlocks;
            IsDemo = demo;
        }

        public static RewardMoment Reward(RewardSource source, string rewardMinor, string currency, int scale, int xp, bool demo = false, int gold = 0, int picture = -1)
        {
            var money = ClientMoney.TryValidate(rewardMinor, currency, scale) ? rewardMinor : string.Empty;
            return new RewardMoment(RewardMomentKind.Reward, source, money, currency, scale, xp, -1, NoUnlocks, demo, gold, picture);
        }

        public static RewardMoment LevelUp(int level, RewardUnlock[] unlocks, bool demo = false)
        {
            return new RewardMoment(RewardMomentKind.LevelUp, RewardSource.Other, string.Empty, string.Empty, 0, -1, level, unlocks, demo);
        }

        /// <summary>"You know this city now": its picture, its name and the XP the backend gave for it.</summary>
        public static RewardMoment City(string cityId, int xp, bool demo = false)
        {
            return new RewardMoment(RewardMomentKind.Reward, RewardSource.City, string.Empty, string.Empty, 0, xp, -1, NoUnlocks, demo, cityId: cityId);
        }

        public bool IsCity => Source == RewardSource.City && !string.IsNullOrEmpty(CityId);

        public bool HasMoney => RewardMinor.Length > 0;
        public bool HasXp => Xp > 0;
        public bool HasGold => Gold > 0;

        /// <summary>A reward with neither money nor XP, or a level-up without a level: nothing to show.</summary>
        public bool IsEmpty => Kind == RewardMomentKind.Reward ? !HasMoney && !HasXp && !HasGold && Source != RewardSource.Construction : Level <= 0;

        /// <summary>What the popup shows: a daily reward's own picture, the cup for a level, the digger for a finished building.</summary>
        internal UnityEngine.Sprite Drawing
        {
            get
            {
                if (Picture >= 0)
                    return DailyPictures.Get(Picture);
                if (Kind == RewardMomentKind.LevelUp)
                    return CompanyPictures.Get(CompanyPictures.Score);
                return DailyPictures.Get(Source == RewardSource.Construction ? DailyPictures.Build : DailyPictures.QuestReward);
            }
        }

        /// <summary>A line stands under the headline: what the level opened, or the experience beside the money.</summary>
        internal bool HasSub => Kind == RewardMomentKind.LevelUp || IsCity || (HasMoney && (HasXp || HasGold));

        /// <summary>The Ops key of the popup's title.</summary>
        public string TitleKey
        {
            get
            {
                if (Kind == RewardMomentKind.LevelUp)
                    return OpsContent.LevelUpTitle;
                switch (Source)
                {
                    case RewardSource.DailyLogin:
                        return OpsContent.RewardTitleLogin;
                    case RewardSource.DailyQuest:
                        return OpsContent.RewardTitleQuest;
                    case RewardSource.Construction:
                        return OpsContent.RewardTitleConstruction;
                    case RewardSource.Delivery:
                        return OpsContent.RewardTitleDelivery;
                    case RewardSource.City:
                        return OpsContent.RewardTitleCity;
                    default:
                        return OpsContent.RewardTitle;
                }
            }
        }

        /// <summary>The popup's icon (Material Symbols via <see cref="UiIcons"/>).</summary>
        public string Icon
        {
            get
            {
                if (Kind == RewardMomentKind.LevelUp)
                    return UiIcons.Score;
                switch (Source)
                {
                    case RewardSource.Construction:
                        return UiIcons.Warehouse;
                    case RewardSource.Delivery:
                        return UiIcons.Truck;
                    case RewardSource.City:
                        return UiIcons.Pin;
                    case RewardSource.DailyLogin:
                    case RewardSource.DailyQuest:
                        return UiIcons.Daily;
                    default:
                        return UiIcons.Wallet;
                }
            }
        }
    }

    /// <summary>
    /// Turns parsed backend results into reward popups. Pure; tested without a scene. A level-up is shown
    /// only when the backend's level after a claim is above the level the client last read from it.
    /// </summary>
    public static class RewardMoments
    {
        /// <summary>Demo amounts for the popup without a session (marked demo on screen).</summary>
        public const string DemoRewardMinor = "150000";
        public const string DemoCurrency = "LGC";
        public const int DemoScale = 2;
        public const int DemoXp = 40;
        public const int DemoLevel = 3;

        /// <summary>Where the demo company's next level starts, for its XP lines.</summary>
        public const int DemoNextLevelXp = 1000;

        /// <summary>
        /// The demo company's balance in minor units (95 000 LGC: enough to try the shop's first truck, 22 Dec). The top
        /// bar shows it with <see cref="DemoLevel"/> and <see cref="DemoXp"/>, marked demo, while no live session
        /// exists (owner fb8 8). Display only.
        /// </summary>
        public const string DemoBalanceMinor = "9500000";

        public static bool LeveledUp(int levelBefore, int levelAfter)
        {
            return levelBefore > 0 && levelAfter > levelBefore;
        }

        /// <summary>
        /// A daily claim's popups: the reward, then a level-up when the result's level is above
        /// <paramref name="levelBefore"/> (the level getMyDailyState reported before the claim).
        /// <paramref name="picture"/> is the claimed reward's own picture.
        /// </summary>
        public static int FromDailyClaim(ClientClaimReward reward, bool login, int levelBefore, List<RewardMoment> into, int picture = -1)
        {
            if (into == null)
                return 0;

            var added = 0;
            var moment = RewardMoment.Reward(
                login ? RewardSource.DailyLogin : RewardSource.DailyQuest,
                reward.RewardMinor,
                reward.Currency,
                reward.Scale,
                reward.RewardXp,
                gold: reward.Gold,
                picture: picture);
            if (!moment.IsEmpty)
            {
                into.Add(moment);
                added++;
            }

            if (LeveledUp(levelBefore, reward.Level))
            {
                into.Add(RewardMoment.LevelUp(reward.Level, null));
                added++;
            }

            return added;
        }

        /// <summary>
        /// A construction claim's popups: "construction complete" with the XP the backend's catalog lists for
        /// the tier (or none when unknown), then a level-up with the build options the new level opened.
        /// </summary>
        public static int FromConstruction(int xpGained, int levelBefore, int levelAfter, IReadOnlyList<FacilityBuildOption> options, List<RewardMoment> into)
        {
            if (into == null)
                return 0;

            into.Add(RewardMoment.Reward(RewardSource.Construction, string.Empty, string.Empty, 0, xpGained));
            if (!LeveledUp(levelBefore, levelAfter))
                return 1;

            into.Add(RewardMoment.LevelUp(levelAfter, UnlocksBetween(levelBefore, levelAfter, options)));
            return 2;
        }

        /// <summary>
        /// Build options whose backend <c>requiredLevel</c> lies in (<paramref name="levelBefore"/>,
        /// <paramref name="levelAfter"/>]: what the level-up opened. Unknown structure types are skipped.
        /// </summary>
        public static RewardUnlock[] UnlocksBetween(int levelBefore, int levelAfter, IReadOnlyList<FacilityBuildOption> options)
        {
            if (options == null || options.Count == 0 || !LeveledUp(levelBefore, levelAfter))
                return new RewardUnlock[0];

            var found = new List<RewardUnlock>(options.Count);
            for (var i = 0; i < options.Count; i++)
            {
                var option = options[i];
                var key = FacilityBuildTypes.NameKey(option.StructureType);
                if (key.Length == 0 || option.LimitReached)
                    continue;
                if (option.RequiredLevel > levelBefore && option.RequiredLevel <= levelAfter)
                    found.Add(new RewardUnlock(key, FacilityBuildTypes.Icon(option.StructureType)));
            }

            return found.ToArray();
        }

        public static RewardMoment DemoReward()
        {
            return RewardMoment.Reward(RewardSource.DailyQuest, DemoRewardMinor, DemoCurrency, DemoScale, DemoXp, true);
        }

        public static RewardMoment DemoLevelUp()
        {
            return RewardMoment.LevelUp(
                DemoLevel,
                new[] { new RewardUnlock(OpsContent.BuildStructureExtraRamp, UiIcons.Truck) },
                true);
        }
    }
}
