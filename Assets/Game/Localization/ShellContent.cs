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
        public const string TabShop = "shell.tab.shop";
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
            TabCompany,
            TabShop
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
        public const string SettingsBlocked = "shell.settings.blocked";

        /// <summary>
        /// The 14 Dec volume pattern ("{0}" is the whole percent). Since 15 Dec the Settings sliders use LocalizedFormatting.Percent (same
        /// patterns) and no longer read it; it stays so the string tables need no change.
        /// </summary>
        public const string SettingsPercent = "shell.settings.percent";

        // İ7 (12 Dec): Settings → Account, the sign-in panel and the delete-account dialog. Sign in / Sign out show
        // only while AccountFeatures.SignIn is on (on for v2.0, plan G3); since İ9 (21 Dec) the Account section and
        // Delete account show for every player, guests included.
        public const string AccountSection = "shell.account.section";
        public const string AccountSignIn = "shell.account.sign_in";
        public const string AccountSignOut = "shell.account.sign_out";
        public const string AccountDelete = "shell.account.delete";
        public const string SignInTitle = "shell.account.sign_in_title";
        public const string SignInBody = "shell.account.sign_in_body";
        public const string SignInApple = "shell.account.sign_in_apple";
        public const string SignInGoogle = "shell.account.sign_in_google";
        public const string SignInBusy = "shell.account.sign_in_busy";
        public const string SignInFailed = "shell.account.sign_in_failed";
        // v2.0 G3 (21 Dec): the Account section's status beside its header: the linked provider, or a short failure.
        public const string AccountLinkedApple = "shell.account.linked_apple";
        public const string AccountLinkedGoogle = "shell.account.linked_google";
        public const string AccountLinkedOther = "shell.account.linked_other";
        public const string AccountSignInFailedShort = "shell.account.sign_in_failed_short";
        public const string DeleteTitle = "shell.account.delete_title";
        public const string DeleteBody = "shell.account.delete_body";
        public const string DeletePrompt = "shell.account.delete_prompt";
        public const string DeleteWord = "shell.account.delete_word";
        public const string DeleteConfirm = "shell.account.delete_confirm";
        public const string DeleteCancel = "shell.account.delete_cancel";
        public const string DeleteBusy = "shell.account.delete_busy";
        public const string DeleteFailed = "shell.account.delete_failed";
        public const string DeleteDone = "shell.account.delete_done";
        public const string DeleteWeb = "shell.account.delete_web";
        public const string DeleteGuest = "shell.account.delete_guest";

        // G1/G2 (owner, 21 Dec): the first-run welcome and the choice when the provider account already has a company.
        public const string AccountCollisionTitle = "shell.account.collision_title";
        public const string AccountCollisionBody = "shell.account.collision_body";
        public const string AccountCollisionKeep = "shell.account.collision_keep";
        public const string AccountCollisionSwitch = "shell.account.collision_switch";

        // A player of the first game finds the way to the reward (2 Jan 2027).
        public const string FounderAsk = "shell.account.founder_ask";
        public const string FounderWaits = "shell.account.founder_waits";
        public const string WelcomeTitle = "shell.welcome.title";
        public const string WelcomeBody = "shell.welcome.body";
        public const string WelcomeGuest = "shell.welcome.guest";

        // B3 (owner, 21 Dec): the one-time notifications explainer after the first delivery, and the Settings switch.
        public const string NotifyTitle = "shell.notify.title";
        public const string NotifyBody = "shell.notify.body";
        public const string NotifyYes = "shell.notify.yes";
        public const string NotifyNo = "shell.notify.no";
        public const string SettingsNotifications = "shell.settings.notifications";

        // Akış 9: the welcome's brand buttons, in the providers' own wording (docs/release/giris-dugmeleri.md)
        public const string SignInAppleButton = "shell.account.apple_button";
        public const string SignInGoogleButton = "shell.account.google_button";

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
            TabShop,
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
            SettingsBlocked,
            SettingsPercent,
            AccountSection,
            AccountSignIn,
            AccountSignOut,
            AccountDelete,
            SignInTitle,
            SignInBody,
            SignInApple,
            SignInGoogle,
            SignInBusy,
            SignInFailed,
            AccountLinkedApple,
            AccountLinkedGoogle,
            AccountLinkedOther,
            AccountSignInFailedShort,
            DeleteTitle,
            DeleteBody,
            DeletePrompt,
            DeleteWord,
            DeleteConfirm,
            DeleteCancel,
            DeleteBusy,
            DeleteFailed,
            DeleteDone,
            DeleteWeb,
            DeleteGuest,
            AccountCollisionTitle,
            AccountCollisionBody,
            AccountCollisionKeep,
            AccountCollisionSwitch,
            FounderAsk,
            FounderWaits,
            WelcomeTitle,
            WelcomeBody,
            WelcomeGuest,
            NotifyTitle,
            NotifyBody,
            NotifyYes,
            NotifyNo,
            SettingsNotifications,
            SignInAppleButton,
            SignInGoogleButton,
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
            new Line(TabContracts, "Jobs", "İşler", "Aufträge"),
            new Line(TabFleet, "Fleet", "Filo", "Flotte"),
            new Line(TabCompany, "Company", "Şirket", "Unternehmen"),
            new Line(TabShop, "Shop", "Mağaza", "Shop"),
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
            new Line(SettingsBlocked, "Off on this phone", "Telefonda kapalı", "Am Handy aus"),
            new Line(SettingsPercent, "{0}%", "%{0}", "{0} %"),
            new Line(AccountSection, "Account", "Hesap", "Konto"),
            new Line(AccountSignIn, "Sign in", "Giriş yap", "Anmelden"),
            new Line(AccountSignOut, "Sign out", "Çıkış yap", "Abmelden"),
            new Line(AccountDelete, "Delete account", "Hesabı sil", "Konto löschen"),
            new Line(SignInTitle, "Keep your company", "Şirketini koru", "Unternehmen sichern"),
            new Line(SignInBody, "Sign in to keep your company on every device.", "Şirketini her cihazda sürdürmek için giriş yap.", "Melde dich an, um dein Unternehmen auf jedem Gerät weiterzuführen."),
            new Line(SignInApple, "Sign in with Apple", "Apple ile giriş", "Mit Apple anmelden"),
            new Line(SignInGoogle, "Sign in with Google", "Google ile giriş", "Mit Google anmelden"),
            new Line(SignInBusy, "Signing in…", "Giriş yapılıyor…", "Anmeldung läuft…"),
            new Line(SignInFailed, "Sign-in did not work. Try again.", "Giriş yapılamadı. Tekrar dene.", "Anmeldung fehlgeschlagen. Versuche es erneut."),
            new Line(AccountLinkedApple, "Linked to Apple", "Apple ile bağlı", "Mit Apple verbunden"),
            new Line(AccountLinkedGoogle, "Linked to Google", "Google ile bağlı", "Mit Google verbunden"),
            new Line(AccountLinkedOther, "Signed in", "Giriş yapıldı", "Angemeldet"),
            new Line(AccountSignInFailedShort, "Not signed in", "Giriş yapılamadı", "Nicht angemeldet"),
            new Line(DeleteTitle, "Delete account?", "Hesap silinsin mi?", "Konto löschen?"),
            new Line(DeleteBody, "Your company, fleet, facility, deliveries, money and score are deleted for good. This cannot be undone.", "Şirketin, filon, tesisin, teslimatların, paran ve puanın kalıcı olarak silinir. Bu işlem geri alınamaz.", "Dein Unternehmen, deine Flotte, deine Anlage, Lieferungen, Geld und Punkte werden endgültig gelöscht. Das kann nicht rückgängig gemacht werden."),
            new Line(DeletePrompt, "Type {0} to confirm", "Onaylamak için {0} yaz", "Zur Bestätigung {0} eingeben"),
            new Line(DeleteWord, "DELETE", "SİL", "LÖSCHEN"),
            new Line(DeleteConfirm, "Delete for good", "Kalıcı olarak sil", "Endgültig löschen"),
            new Line(DeleteCancel, "Cancel", "Vazgeç", "Abbrechen"),
            new Line(DeleteBusy, "Deleting…", "Siliniyor…", "Wird gelöscht…"),
            new Line(DeleteFailed, "Deletion did not finish. Try again.", "Silme tamamlanmadı. Tekrar dene.", "Löschen nicht abgeschlossen. Versuche es erneut."),
            new Line(DeleteDone, "Your account was deleted.", "Hesabın silindi.", "Dein Konto wurde gelöscht."),
            new Line(DeleteWeb, "You can also ask for deletion on the web: {0}", "Silme isteğini web'den de gönderebilirsin: {0}", "Du kannst die Löschung auch im Web anfordern: {0}"),
            new Line(DeleteGuest, "Playing as a guest? Your progress on this device is lost too.", "Misafir olarak oynuyorsan bu cihazdaki ilerlemen de silinir.", "Spielst du als Gast? Dann geht auch dein Fortschritt auf diesem Gerät verloren."),
            new Line(AccountCollisionTitle, "We know this account", "Bu hesabı tanıyoruz", "Dieses Konto kennen wir"),
            new Line(AccountCollisionBody, "You have played with it before. If you switch, you carry on there. The guest company on this device is not deleted, but you can no longer open it.", "Bu hesapla daha önce oynadın. Geçersen orada devam edersin. Bu cihazdaki misafir şirket silinmez, ama ona bir daha giremezsin.", "Du hast schon damit gespielt. Wenn du wechselst, machst du dort weiter. Das Gastunternehmen auf diesem Gerät wird nicht gelöscht, aber du kannst es nicht mehr öffnen."),
            new Line(AccountCollisionKeep, "Stay with the guest company", "Misafir şirkette kal", "Beim Gastunternehmen bleiben"),
            new Line(AccountCollisionSwitch, "Switch to my account", "Hesabıma geç", "Zu meinem Konto wechseln"),
            new Line(FounderAsk, "Did you play the first game?", "Eski oyuncu musun?", "Hast du das erste Spiel gespielt?"),
            new Line(FounderWaits, "Your Founder reward is waiting in your account.", "Kurucu ödülün hesabında seni bekliyor.", "Deine Gründer-Belohnung wartet in deinem Konto."),
            new Line(WelcomeTitle, "Welcome to LogistiCore", "LogistiCore'a hoş geldin", "Willkommen bei LogistiCore"),
            new Line(WelcomeBody, "Sign in and your company is with you on every device. Or start as a guest and sign in later in Settings.", "Giriş yap, şirketin her cihazda seninle olsun. Ya da misafir başla, sonra Ayarlar'dan girersin.", "Mit Konto spielst du auf jedem Gerät. Oder starte als Gast und melde dich später in den Einstellungen an."),
            new Line(WelcomeGuest, "Continue as guest", "Misafir olarak devam et", "Als Gast fortfahren"),
            new Line(NotifyTitle, "Know when your truck arrives", "Tırın varınca haberin olsun", "Wir sagen dir, wenn dein Lkw ankommt"),
            new Line(NotifyBody, "We'll tell you when a truck arrives, and about new events and important news. You can turn this off any time in Settings.", "Tırın vardığında, yeni etkinliklerde ve önemli haberlerde sana bildirim gönderelim. İstediğin zaman Ayarlar'dan kapatabilirsin.", "Wir melden uns, wenn ein Lkw ankommt, und bei neuen Events und wichtigen Neuigkeiten. Du kannst das jederzeit in den Einstellungen ausschalten."),
            new Line(NotifyYes, "Turn on notifications", "Bildirimleri aç", "Benachrichtigungen an"),
            new Line(NotifyNo, "Not now", "Şimdi değil", "Nicht jetzt"),
            new Line(SettingsNotifications, "Notifications", "Bildirimler", "Benachrichtigungen"),
            new Line(SignInAppleButton, "Sign in with Apple", "Apple ile giriş yap", "Mit Apple anmelden"),
            new Line(SignInGoogleButton, "Sign in with Google", "Google ile oturum açın", "Über Google anmelden"),
        };
    }
}
