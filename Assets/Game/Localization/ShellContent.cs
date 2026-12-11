namespace LogistiCore.Localization
{
    /// <summary>
    /// Player-facing copy for the landscape shell screens and the shared bottom tab bar.
    /// Values live in the Foundation string table.
    /// </summary>
    public static class ShellContent
    {
        public const string Table = LocalizationContent.Table;

        public const string Brand = "shell.brand";
        public const string Heading = "shell.home.heading";
        public const string Support = "shell.home.support";
        public const string Offline = "shell.home.offline";
        public const string WorldMap = "shell.action.world_map";
        public const string MapCaption = "shell.home.map_caption";
        public const string Home = "shell.action.home";
        public const string CompanyHeading = "shell.company.heading";
        public const string CompanyStatus = "shell.company.status";
        public const string CompanyUnconnected = "shell.company.unconnected";
        public const string CompanyAction = "shell.action.company";
        public const string CompanyCaption = "shell.home.company_caption";
        public const string CompanyMarket = "shell.company.market";
        public const string TabWorldMap = "shell.tab.world_map";
        public const string TabFacility = "shell.tab.facility";
        public const string TabContracts = "shell.tab.contracts";
        public const string TabFleet = "shell.tab.fleet";
        public const string TabCompany = "shell.tab.company";
        public const string SettingsTitle = "shell.settings.title";
        public const string SettingsLanguage = "shell.settings.language";

        public const string LongestWorldMapLabel = "Dünya Haritası";
        public const string LongestHomeLabel = "Startseite";
        public const string LongestCompanyLabel = "Unternehmen";
        public const string LongestHeading = "Operationszentrum";
        public const string LongestMapCaption = "Şehirleri ve dünya haritasını keşfet.";
        public const string LongestTabLabel = "Dünya Haritası";

        /// <summary>
        /// Bottom tab labels in <see cref="LogistiCore.UI.AppTab"/> order.
        /// </summary>
        public static readonly string[] TabKeys =
        {
            TabWorldMap,
            TabFacility,
            TabContracts,
            TabFleet,
            TabCompany
        };

        public const string CompanySoon = "shell.company.soon";
        public const string CompanyMarketNote = "shell.company.market_note";
        public const string SettingsGuide = "shell.settings.guide";
        public const string SettingsEffects = "shell.settings.effects";
        public const string SettingsEffectsLow = "shell.settings.effects_low";
        public const string SettingsEffectsMedium = "shell.settings.effects_medium";
        public const string SettingsEffectsHigh = "shell.settings.effects_high";
        public const string SettingsSound = "shell.settings.sound";
        public const string SettingsMusic = "shell.settings.music";
        public const string SettingsSfx = "shell.settings.sfx";
        public const string SettingsVibration = "shell.settings.vibration";
        public const string SettingsOn = "shell.settings.on";
        public const string SettingsOff = "shell.settings.off";

        /// <summary>
        /// The 14 Dec volume pattern ("{0}" is the whole percent). Since 15 Dec the Settings sliders use LocalizedFormatting.Percent (same
        /// patterns) and no longer read it; it stays so the string tables need no change.
        /// </summary>
        public const string SettingsPercent = "shell.settings.percent";

        public static readonly string[] Keys =
        {
            Brand,
            Heading,
            Support,
            Offline,
            WorldMap,
            MapCaption,
            Home,
            CompanyHeading,
            CompanyStatus,
            CompanyUnconnected,
            CompanyAction,
            CompanyCaption,
            CompanyMarket,
            TabWorldMap,
            TabFacility,
            TabContracts,
            TabFleet,
            TabCompany,
            SettingsTitle,
            SettingsLanguage,
            CompanySoon,
            CompanyMarketNote,
            SettingsGuide,
            SettingsEffects,
            SettingsEffectsLow,
            SettingsEffectsMedium,
            SettingsEffectsHigh,
            SettingsSound,
            SettingsMusic,
            SettingsSfx,
            SettingsVibration,
            SettingsOn,
            SettingsOff,
            SettingsPercent
        };

        public readonly struct Line
        {
            public readonly string Key;
            public readonly string English;
            public readonly string Turkish;
            public readonly string German;

            public Line(string key, string english, string turkish, string german)
            {
                Key = key;
                English = english;
                Turkish = turkish;
                German = german;
            }
        }

        public static readonly Line[] Lines =
        {
            new Line(Brand, "LOGISTICORE", "LOGISTICORE", "LOGISTICORE"),
            new Line(Heading, "Operations Center", "Operasyon Merkezi", "Operationszentrum"),
            new Line(Support, "Select a destination.", "Bir hedef seçin.", "Ziel auswählen."),
            new Line(
                Offline,
                "No live operations are connected.",
                "Canlı operasyon bağlantısı yok.",
                "Keine Live-Operationen verbunden."),
            new Line(WorldMap, "World Map", "Dünya Haritası", "Weltkarte"),
            new Line(MapCaption, "Explore cities and the world map.", "Şehirleri ve dünya haritasını keşfet.", "Entdecke Städte und die Weltkarte."),
            new Line(Home, "Home", "Ana Sayfa", "Startseite"),
            new Line(CompanyHeading, "Company", "Şirket", "Unternehmen"),
            new Line(CompanyStatus, "Not connected yet", "Henüz bağlı değil", "Noch nicht verbunden"),
            new Line(
                CompanyUnconnected,
                "Company data is not connected yet.",
                "Şirket verisi henüz bağlı değil.",
                "Unternehmensdaten sind noch nicht verbunden."),
            new Line(CompanyAction, "Company", "Şirket", "Unternehmen"),
            new Line(CompanyCaption, "Open the company overview.", "Şirket özetini açın.", "Übersicht öffnen."),
            new Line(CompanyMarket, "Marketplace", "Pazar", "Marktplatz"),
            new Line(TabWorldMap, "World Map", "Dünya Haritası", "Weltkarte"),
            new Line(TabFacility, "Facility", "Tesis", "Anlage"),
            new Line(TabContracts, "Contracts", "Sözleşmeler", "Aufträge"),
            new Line(TabFleet, "Fleet", "Filo", "Flotte"),
            new Line(TabCompany, "Company", "Şirket", "Unternehmen"),
            new Line(SettingsTitle, "Settings", "Ayarlar", "Einstellungen"),
            new Line(SettingsLanguage, "Language", "Dil", "Sprache"),
            new Line(CompanySoon, "Coming soon", "Yakında", "Demnächst"),
            new Line(CompanyMarketNote, "Player-to-player vehicle trading arrives in March.", "Oyuncular arası araç alım satımı Mart'ta geliyor.", "Der Fahrzeughandel zwischen Spielern kommt im März."),
            new Line(SettingsGuide, "Game guide", "Oyun rehberi", "Spielanleitung"),
            new Line(SettingsEffects, "Effects quality", "Efekt kalitesi", "Effektqualität"),
            new Line(SettingsEffectsLow, "Low", "Düşük", "Niedrig"),
            new Line(SettingsEffectsMedium, "Medium", "Orta", "Mittel"),
            new Line(SettingsEffectsHigh, "High", "Yüksek", "Hoch"),
            new Line(SettingsSound, "Sound", "Ses", "Ton"),
            new Line(SettingsMusic, "Music", "Müzik", "Musik"),
            new Line(SettingsSfx, "Sound effects", "Ses efektleri", "Soundeffekte"),
            new Line(SettingsVibration, "Vibration", "Titreşim", "Vibration"),
            new Line(SettingsOn, "On", "Açık", "An"),
            new Line(SettingsOff, "Off", "Kapalı", "Aus"),
            new Line(SettingsPercent, "{0}%", "%{0}", "{0} %")
        };
    }
}
