using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The one icon set of the game: Google Material Symbols Rounded (filled, Apache License 2.0),
    /// rasterized to white 96 px PNGs under Resources/Icons and tinted by each control.
    /// See docs/assets-lisanslar.md. A missing file returns null so callers can keep a drawn fallback.
    /// </summary>
    public static class UiIcons
    {
        public const string Map = "map";
        public const string Warehouse = "warehouse";
        public const string Contracts = "assignment";
        public const string Truck = "local_shipping";

        /// <summary>A driver (the job screen's truck &amp; driver rows).</summary>
        public const string Driver = "person";
        public const string Company = "apartment";
        /// <summary>The Shop tab.</summary>
        public const string Shop = "storefront";
        public const string Market = "trending_up";
        public const string Road = "road";
        public const string Train = "train";
        public const string Ship = "directions_boat";
        public const string Plane = "flight";
        public const string Lock = "lock";
        public const string Wallet = "account_balance_wallet";
        /// <summary>The Altın (gold) slot: "paid", a one-piece coin. "toll" had a detached sliver that read as a stray "ı".</summary>
        public const string Gold = "paid";
        public const string Notifications = "notifications";
        public const string Settings = "settings";
        public const string Add = "add";
        public const string Expand = "open_in_full";
        public const string Collapse = "close_fullscreen";
        public const string Close = "close";
        public const string Globe = "public";
        public const string ChevronDown = "expand_more";
        public const string ChevronUp = "expand_less";
        public const string ZoomIn = "zoom_in";
        public const string ZoomOut = "zoom_out";
        public const string Restore = "restart_alt";
        public const string Pin = "location_on";
        public const string Language = "language";
        public const string Check = "check";

        /// <summary>Cold cargo (soğuk yük) and the cold room.</summary>
        public const string ColdChain = "ac_unit";

        /// <summary>Facility staff (personel): the staff entry and an employee row.</summary>
        public const string Staff = "badge";

        /// <summary>Staff roles on their cards: warehouse worker, forklift operator, warehouse manager.</summary>
        public const string StaffWorker = "pallet";
        public const string StaffOperator = "forklift";
        public const string StaffManager = "manage_accounts";
        public const string Hire = "person_add";
        public const string Team = "groups";

        /// <summary>Tesis Anları: a worker asks for a break.</summary>
        public const string StaffBreak = "coffee";

        /// <summary>A trailer (dorse) in the fleet.</summary>
        public const string Trailer = "rv_hookup";

        /// <summary>Vehicle maintenance (bakım).</summary>
        public const string Maintenance = "build";

        /// <summary>Follow a vehicle on the map (Takip Et).</summary>
        public const string Follow = "my_location";

        /// <summary>A notice or announcement.</summary>
        public const string Announcement = "campaign";

        /// <summary>Daily rewards: the login reward strip and the daily quests.</summary>
        public const string Daily = "redeem";

        /// <summary>Company Score (Şirket Puanı).</summary>
        public const string Score = "emoji_events";

        /// <summary>Settings → Sound: music volume, sound effects volume and vibration.</summary>
        public const string Music = "music_note";
        public const string Volume = "volume_up";
        public const string Vibration = "vibration";

        /// <summary>Settings → Account and the sign-in panel: sign in, sign out, delete account.</summary>
        public const string SignIn = "login";
        public const string SignOut = "logout";
        public const string DeleteAccount = "delete_forever";

        /// <summary>İ4 city panel: the neutral city icon until the İ5 city drawings land.</summary>
        public const string City = "location_city";

        /// <summary>İ3/İ4 route choice and road events: change route, a road event on a route, duration.</summary>
        public const string Reroute = "alt_route";
        public const string RoadEvent = "warning";
        public const string Duration = "schedule";

        /// <summary>İ3 road event types on the map and the delivery card.</summary>
        public const string EventAccident = "car_crash";
        public const string EventRoadWorks = "construction";
        public const string EventSnow = "weather_snowy";
        public const string EventPassClosure = "block";

        /// <summary>
        /// İ10's good surprise (clear road): the "speed" gauge (owner, 20 Dec: the road's "|||" did not say what it
        /// is). The snow loop's falling flakes are <see cref="ColdChain"/>'s snowflake (ac_unit).
        /// </summary>
        public const string EventClearRoad = "speed";

        /// <summary>
        /// The Jobs panel's route cards (owner, 21 Dec): the kind of a route (shortest, fastest, no motorway, any
        /// other), its distance, a mountain pass on it, its toll and the speed premium it earns.
        /// </summary>
        public const string RouteShortest = "straight";
        public const string RouteFastest = "bolt";
        public const string RouteNoMotorway = "remove_road";
        public const string RouteKind = "route";
        public const string Distance = "distance";
        public const string MountainPass = "landscape";
        // Not "toll": that coin was retired with the gold slot (its detached sliver read as a stray letter).
        public const string Toll = "payments";
        public const string SpeedPremium = "workspace_premium";

        /// <summary>The Jobs panel: "show origin" and "show destination", the picked card's mark, the step strip's "›".</summary>
        public const string Origin = "trip_origin";
        public const string Destination = "flag";
        public const string Picked = "check_circle";
        public const string StepNext = "chevron_right";

        /// <summary>The turning "working" mark (<see cref="UiSpinner"/>) and the "no connection" pill.</summary>
        public const string Spinner = "progress_activity";
        public const string Offline = "cloud_off";

        internal const string Folder = "Icons/";
        const float PixelsPerUnit = 96f;

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Cache.Clear();
        }

        public static Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            if (Cache.TryGetValue(name, out var cached) && cached != null)
                return cached;

            var texture = Resources.Load<Texture2D>(Folder + name);
            if (texture == null)
                return null;

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Cache[name] = sprite;
            return sprite;
        }
    }
}
