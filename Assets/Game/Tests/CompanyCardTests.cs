using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// One design pattern (owner, 21 Dec, item 2): the Company tab is one opaque Fleet-style card under a thin season
    /// strip. In it the company's depot at dusk with its trucks and its name (25 Dec), the identity (name, level and XP
    /// bar, headquarters, founded) on the picture's dark side, Daily rewards with its countdown over "Marketplace ·
    /// Coming soon" on the right, the stat tiles under both. Without data the tiles stay and read "—"; a failed read
    /// offers "Try again". Checked on phones with and without a notch and at 1920×1080 in English, Turkish and German:
    /// inside the frame between the top chips and the tab bar, no text clipped, the card opaque.
    /// </summary>
    public sealed class CompanyCardTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2532f, 1170f), new Vector2(1334f, 750f), new Vector2(2868f, 1320f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 844f, 390f), new Rect(0f, 0f, 1920f, 1080f), new Rect(141f, 63f, 2250f, 1107f), new Rect(0f, 0f, 1334f, 750f), new Rect(186f, 60f, 2496f, 1200f)
        };

        Scene _company;

        [TearDown]
        public void TearDown()
        {
            CompanyShellLayout.Marketplace = false;
            CompanyShell.LeaderboardNoticeDismissed = false;
            MapCompanyStore.ClearTrusted();
            MapFleetStore.ClearOverride();
            if (_company.IsValid() && _company.isLoaded)
                EditorSceneManager.CloseScene(_company, true);
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        // ---- Geometry (engine-free) ----

        [TestCase(844f, 390f, true, false)]
        [TestCase(844f, 390f, false, false)]
        [TestCase(1920f, 1080f, true, false)]
        [TestCase(1920f, 1080f, false, false)]
        [TestCase(844f, 390f, true, true)]
        [TestCase(1920f, 1080f, true, true)]
        public void Layout_FitsBetweenTheTopChipsAndTheTabBar(float width, float height, bool strip, bool market)
        {
            CompanyShellLayout.Marketplace = market;
            var safe = new Rect(0f, 0f, width, height);
            var m = CompanyShellLayout.Evaluate(width, height, safe, strip);
            var label = width + "x" + height + (strip ? " strip" : "") + (market ? " market" : "");
            var chips = ShellTopBar.HeaderMetrics(width, height, safe).Header;
            var bar = AppTabBarLayout.Evaluate(width, height, safe);
            Assert.IsFalse(m.Overflow, label);

            Rect[] parts = { m.Notice, m.Header, m.Identity, m.Tiles, m.DailyButton, m.MarketButton, m.Tile(0), m.Tile(CompanyShellLayout.TileCount - 1) };
            for (var i = 0; i < parts.Length; i++)
            {
                Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, parts[i]), label + " part " + i + " in the frame");
                Assert.GreaterOrEqual(parts[i].yMin, bar.Top - 0.5f, label + " part " + i + " above the tab bar");
                Assert.LessOrEqual(parts[i].yMax, chips.yMin + 0.5f, label + " part " + i + " under the top chips");
            }

            if (strip)
            {
                Assert.Greater(m.Announcement.height, 1f, label);
                Assert.LessOrEqual(m.Announcement.yMax, chips.yMin + 0.5f, label + " strip under the top chips");
                Assert.LessOrEqual(m.Notice.yMax, m.Announcement.yMin + 0.5f, label + " strip above the card");
                Assert.LessOrEqual(m.Announcement.height, CompanyShellLayout.StripHeight * m.Point + 0.5f, label + " a thin strip");
            }
            else
            {
                Assert.AreEqual(0f, m.Announcement.height, 0.01f, label);
            }

            // The tiles sit side by side in their row, none over another.
            for (var i = 0; i < CompanyShellLayout.TileCount - 1; i++)
                Assert.LessOrEqual(m.Tile(i).xMax, m.Tile(i + 1).xMin + 0.5f, label + " tile " + i);
            Assert.AreEqual(m.Tiles.xMax, m.Tile(CompanyShellLayout.TileCount - 1).xMax, 0.5f, label);
            Assert.GreaterOrEqual(m.DailyButton.height, UiMetrics.MinTouch * m.Point - 0.5f, label + " Daily is a touch target");
            if (market)
                Assert.GreaterOrEqual(m.MarketButton.height, UiMetrics.MinTouch * m.Point - 0.5f, label + " Marketplace is a touch target");
            else
                Assert.AreEqual(m.Scene.yMin, m.DailyButton.yMin, 0.5f, label + " Daily has the whole column");
        }

        /// <summary>
        /// Owner's run at c21851b: at 2868×1320 with 60 px safe insets top and bottom the strip left the identity
        /// 313 px of the 332 it needs (Overflow). A short frame now gives back its vertical gaps first; a frame with
        /// room keeps every gap (844×390 is exactly the design).
        /// </summary>
        [Test]
        public void ShortFrame_GivesBackItsGaps_AndTheBodyKeepsItsSizes()
        {
            var safe = new Rect(186f, 60f, 2496f, 1200f);
            var m = CompanyShellLayout.Evaluate(2868f, 1320f, safe, true);
            Assert.IsFalse(m.Overflow, "2868x1320 with the strip");
            Assert.GreaterOrEqual(m.Identity.height, CompanyShellLayout.IdentityHeight * m.Point - 0.5f, "the identity's height");
            Assert.GreaterOrEqual(m.Tiles.height, CompanyShellLayout.TileMin * m.Point - 0.5f, "the tiles' height");
            Assert.GreaterOrEqual(m.DailyButton.height, UiMetrics.MinTouch * m.Point - 0.5f, "Daily is a touch target");
            Assert.GreaterOrEqual(m.Content.yMin - m.Frame.yMin, CompanyShellLayout.MinGap * m.Point - 0.5f, "an inset at the bottom");
            Assert.GreaterOrEqual(m.Frame.yMax - m.Content.yMax, CompanyShellLayout.MinGap * m.Point - 0.5f, "an inset on top");
            Assert.GreaterOrEqual(m.Announcement.yMin - m.Notice.yMax, CompanyShellLayout.MinGap * m.Point - 0.5f, "a gap under the strip");
            Assert.LessOrEqual(m.Notice.yMax, m.Announcement.yMin + 0.5f, "the strip above the card");

            var design = CompanyShellLayout.Evaluate(844f, 390f, new Rect(0f, 0f, 844f, 390f), true);
            var squeeze = CompanyShellLayout.Squeeze(design.Frame.height / design.Point, true, design.Point);
            Assert.AreEqual(0f, squeeze.InsetY + squeeze.StripGap, 0.001f, "844x390 keeps every gap");
            Assert.AreEqual(CompanyShellLayout.InsetY * design.Point, design.Content.yMin - design.Frame.yMin, 0.01f, "844x390: the design's inset");
        }

        // ---- The read source (engine-free) ----

        [Test]
        public void Source_KeepsTheNameLevelAndXpItReads()
        {
            var source = CompanyScoreSource.Live(new ClientReadSession());
            Assert.IsFalse(source.TryGetName(out _), "nothing read yet");
            Assert.IsFalse(source.TryGetEconomy(out _));
            Assert.IsTrue(source.ApplyResult(CompanyScoreParserTests.Company()));
            Assert.IsTrue(source.TryGetName(out var name));
            Assert.AreEqual("Anka Lojistik", name);
            Assert.IsTrue(source.ApplyEconomy(Economy(3, 281)));
            Assert.IsTrue(source.TryGetEconomy(out var economy));
            Assert.AreEqual(3, economy.Level);
            Assert.AreEqual(281, economy.Xp);
            Assert.IsFalse(source.ApplyEconomy("not a map"), "a broken result keeps the last values");
            Assert.IsTrue(source.TryGetEconomy(out economy));
            Assert.AreEqual(3, economy.Level);

            var demo = CompanyScoreSource.Demo();
            Assert.IsFalse(demo.ApplyEconomy(Economy(3, 281)), "the demo reads nothing");
            Assert.IsFalse(demo.TryGetName(out _));
            Assert.IsFalse(demo.Failed);
            demo.MarkFailed();
            Assert.IsFalse(demo.Failed, "the demo never fails");
            source.MarkFailed();
            Assert.IsTrue(source.Failed);
        }

        [Test]
        public void NewKeys_HaveCopyInEnglishTurkishAndGerman()
        {
            string[] keys = { OpsContent.CompanyLevel, OpsContent.CompanyXp, OpsContent.CompanyHq, OpsContent.CompanyFounded, OpsContent.CompanyError };
            for (var i = 0; i < keys.Length; i++)
            {
                CollectionAssert.Contains(OpsContent.Keys, keys[i]);
                var found = false;
                for (var l = 0; l < OpsContent.Lines.Length; l++)
                {
                    var line = OpsContent.Lines[l];
                    if (line.Key != keys[i])
                        continue;
                    found = true;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.English), keys[i] + " en");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.Turkish), keys[i] + " tr");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.German), keys[i] + " de");
                }

                Assert.IsTrue(found, keys[i]);
            }
        }

        // ---- The screen (Unity) ----

        [TestCase(LocaleCodes.English)]
        [TestCase(LocaleCodes.Turkish)]
        [TestCase(LocaleCodes.German)]
        public void Card_IsOpaqueAndNoTextIsClipped(string code)
        {
            var shell = Open(code);
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = code + " " + w + "x" + h;
                var safe = Safes[s];
                shell.Apply(w, h, safe);
                shell.PresentScore();

                Assert.AreEqual(1f, shell.CardFill.color.a, 1e-4f, label + " the card is opaque");
                Assert.IsNotNull(shell.CardRect.Find("Line"), label + " the card's border");
                Assert.IsTrue(shell.AnnouncementVisible, label + " the season strip");
                Assert.IsFalse(string.IsNullOrEmpty(shell.TitleText), label + " title");
                Assert.IsFalse(string.IsNullOrEmpty(shell.AnnouncementText), label + " strip copy");

                // Every text fits its rect (nothing clipped), in the card's language.
                var texts = shell.CardTexts();
                Assert.Greater(texts.Length, 10, label);
                for (var i = 0; i < texts.Length; i++)
                {
                    var text = texts[i];
                    if (string.IsNullOrEmpty(text.text))
                        continue;
                    Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 1f, label + " " + text.name + " '" + text.text + "' fits");
                }

                // The card and the strip stay between the top chips and the tab bar.
                var m = CompanyShellLayout.Evaluate(w, h, safe, true);
                var canvas = shell.CardRect.sizeDelta * m.CanvasScale;
                Assert.AreEqual(m.Notice.width, canvas.x, 1f, label);
                Assert.AreEqual(m.Notice.height, canvas.y, 1f, label);
                Assert.AreEqual(m.Notice.xMin, shell.CardRect.anchoredPosition.x * m.CanvasScale, 1f, label);
                Assert.AreEqual(m.Notice.yMin, shell.CardRect.anchoredPosition.y * m.CanvasScale, 1f, label);
                Assert.GreaterOrEqual(m.Notice.yMin, AppTabBarLayout.Evaluate(w, h, safe).Top - 0.5f, label + " above the tab bar");
                Assert.LessOrEqual(m.Announcement.yMax, ShellTopBar.HeaderMetrics(w, h, safe).Header.yMin + 0.5f, label + " under the top chips");
            }
        }

        /// <summary>
        /// The depot is the player's own: as many trucks at its docks as the company owns (four at most), its name on the
        /// board, whole and clear of the words beside it. Nothing read: an empty yard and an empty board, never a guess.
        /// </summary>
        [Test]
        public void Depot_ShowsTheCompanysTrucksAndName()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(CompanyPictures.EmptyYard), "the yard");
            Assert.IsNotNull(Resources.Load<Texture2D>(CompanyPictures.Trucks), "the trucks in it");
            for (var i = 0; i < CompanyPictures.Columns * CompanyPictures.Rows; i++)
                Assert.IsNotNull(CompanyPictures.Get(i), "picture " + i);

            var shell = Open(LocaleCodes.Turkish);
            foreach (var name in new[] { "Ay", "Şahin Çağrı Nakliyat", "WWWWWWWWWWWWWWWWWWWW" })
            {
                var source = CompanyScoreSource.Live(new ClientReadSession());
                var company = CompanyScoreParserTests.Company();
                company["name"] = name;
                Assert.IsTrue(source.ApplyResult(company));
                shell.BindScore(source);
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = name + " " + Screens[s];
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    Assert.AreEqual(name, shell.BoardText, label);
                    Assert.LessOrEqual(shell.BoardLabel.preferredWidth, shell.BoardLabel.rectTransform.rect.width + 0.5f, label + " whole on the board");
                    var board = World(shell.BoardLabel.rectTransform);
                    foreach (var text in shell.Words)
                        Assert.IsFalse(Drawn(text).Overlaps(board), label + " " + text.name + " beside the board");
                    Assert.IsTrue(shell.SceneRect.rect.width > 0f && World(shell.SceneRect).xMax < World(shell.DailyRect).xMin, label + " the picture ends before Daily");
                }
            }

            shell.BindScore(CompanyScoreSource.Live(new ClientReadSession()));
            Assert.AreEqual(string.Empty, shell.BoardText, "no name read: an empty board");
            for (var trucks = 0; trucks <= CompanyPictures.Docks + 2; trucks++)
            {
                var assets = new MapFleetAsset[trucks];
                for (var i = 0; i < trucks; i++)
                    assets[i] = new MapFleetAsset("t" + i, MapFleetKind.Truck, "", MapFleetAssetStatus.Operational, true, "", "", "", false, 0d, false, 0d);
                MapFleetStore.Override(new MapFleetSnapshot(MapFleetStatus.Ready, assets, "", true));
                shell.PresentScore();
                Assert.AreEqual(Mathf.Min(trucks, CompanyPictures.Docks), shell.TrucksShown, trucks + " trucks");
            }
        }

        /// <summary>Every line of the Daily card stands clear of its picture, whatever waits.</summary>
        [Test]
        public void Daily_SaysWhatWaits([Values("en", "tr", "de")] string code)
        {
            var shell = Open(code);
            shell.Daily.BindDemo();
            Assert.IsTrue(shell.Daily.Source.TryGetState(out var state));
            for (var s = 0; s < Screens.Length; s++)
            {
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var waits = state.Login.ClaimableToday ? 1 : 0;
                foreach (var quest in state.Quests)
                    waits += quest.Claimable ? 1 : 0;
                if (waits > 0)
                    Assert.AreEqual(OverlayWidgets.Format(FacilityHud.Lookup(OpsContent.Table, OpsContent.CompanyDailyReady), waits.ToString()), shell.DailyStatusText);
                else
                    Assert.AreEqual(DailyCopy.Tomorrow(state, LocaleService.CurrentCulture), shell.DailyStatusText);
                Assert.AreSame(DailyPictures.Waiting(state), shell.DailyPicture.sprite);
                var picture = World(shell.DailyPicture.rectTransform);
                Assert.Greater(picture.width, 0f);
                foreach (var text in shell.DailyButton.GetComponentsInChildren<Text>())
                    Assert.LessOrEqual(Drawn(text).xMax, picture.xMin + 0.5f, code + " " + Screens[s] + " " + text.name + " '" + text.text + "'");
            }

            // The longest thing tomorrow can bring still fits.
            var rewards = new ClientLoginReward[ClientDailyLogin.Days];
            for (var i = 0; i < rewards.Length; i++)
                rewards[i] = new ClientLoginReward(i + 1, "1000000", 5);
            var collected = new ClientDailyState(state.DayKey, state.DayStartsAt, state.NextResetAt, state.RulesVersion, 5, new ClientDailyQuest[0],
                new ClientDailyLogin(6, true, false, 6, "1000000", rewards), state.Currency, state.Scale);
            Assert.AreSame(DailyPictures.Day(7), DailyPictures.Waiting(collected), "tomorrow's reward");
            var line = DailyCopy.Tomorrow(collected, LocaleService.CurrentCulture);
            shell.Daily.Bind(new DailyPictureTests.StateSource(collected));
            for (var s = 0; s < Screens.Length; s++)
            {
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var status = shell.DailyButton.transform.Find("Status").GetComponent<Text>();
                Assert.AreEqual(line, status.text);
                Assert.GreaterOrEqual(status.fontSize, Mathf.RoundToInt(UiType.MinPoints * CompanyShellLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s], true).Unit), "readable");
                Assert.LessOrEqual(status.preferredWidth, status.rectTransform.rect.width + 1f, code + " " + Screens[s] + " '" + line + "'");
            }
        }

        [Test]
        public void NoData_KeepsTheTilesWithDashes()
        {
            var shell = Open(LocaleCodes.Turkish);
            shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            shell.BindScore(CompanyScoreSource.Live(new ClientReadSession()));
            var missing = LocalizedFormatting.Missing;
            for (var i = 0; i < CompanyShellLayout.TileCount; i++)
            {
                Assert.IsTrue(shell.TileRect(i).gameObject.activeInHierarchy, "tile " + i + " stays");
                Assert.IsFalse(string.IsNullOrEmpty(shell.TileLabel(i)), "tile " + i + " caption");
            }

            Assert.AreEqual(missing, shell.ScoreTotalText);
            Assert.AreEqual(missing, shell.ScoreWeeklyText);
            Assert.AreEqual(missing, shell.CompanyNameText);
            Assert.AreEqual(missing, shell.HeadquartersText);
            Assert.AreEqual(missing, shell.FoundedText, "no founding date was read");
            StringAssert.Contains(missing, shell.LevelText);
            StringAssert.Contains(missing, shell.XpText);
            Assert.IsTrue(shell.XpBarVisible, "the bar keeps its place");
            Assert.AreEqual(0f, shell.XpFill, 1e-4f, "no level band was read: the bar stays empty");
            Assert.IsFalse(shell.RetryVisible, "nothing failed");

            // The old "Not connected yet" box is gone.
            var texts = shell.CardTexts();
            for (var i = 0; i < texts.Length; i++)
            {
                StringAssert.DoesNotContain("bağlı değil", texts[i].text);
                StringAssert.DoesNotContain("not connected", texts[i].text.ToLowerInvariant());
            }
        }

        [Test]
        public void ReadValues_FillTheIdentityAndTiles()
        {
            var shell = Open(LocaleCodes.English);
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var source = CompanyScoreSource.Live(new ClientReadSession());
            var company = CompanyScoreParserTests.Company();
            company["companyScore"] = CompanyScoreParserTests.Score(1431, 1431);
            Assert.IsTrue(source.ApplyResult(company));
            Assert.IsTrue(source.ApplyEconomy(Economy(3, 281)));
            shell.BindScore(source);
            var culture = LocaleService.CurrentCulture;
            Assert.AreEqual("Anka Lojistik", shell.CompanyNameText);
            Assert.AreEqual("Level 3", shell.LevelText);
            Assert.AreEqual(281.ToString("N0", culture) + " XP", shell.XpText);
            Assert.AreEqual(1431.ToString("N0", culture), shell.ScoreTotalText);
            Assert.AreEqual(1431.ToString("N0", culture), shell.ScoreWeeklyText);
        }

        /// <summary>
        /// The name screen (22 Dec, second round): the card shows the name exactly as createCompany stored it (the
        /// backend normalizes it; the client never re-cases or shortens it), Turkish letters and the 20-character
        /// maximum included.
        /// </summary>
        [TestCase("Yıldız Lojistik")]
        [TestCase("Şahin Çağrı Nakliyat")]
        public void CreatedCompanyName_ShowsAsTheBackendStoredIt(string name)
        {
            Assert.LessOrEqual(name.Length, 20, "the backend's maximum");
            var shell = Open(LocaleCodes.Turkish);
            shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            var source = CompanyScoreSource.Live(new ClientReadSession());
            var company = CompanyScoreParserTests.Company();
            company["name"] = name;
            Assert.IsTrue(source.ApplyResult(company));
            shell.BindScore(source);
            Assert.AreEqual(name, shell.CompanyNameText);
        }

        /// <summary>
        /// 2 Jan 2027: "Adı değiştir" stands right after the name when the server sent a price for it, never over another word and
        /// never making the name unreadable; without a price there is no such button.
        /// </summary>
        [Test]
        public void Rename_StandsAfterTheName_OnlyWithAPrice()
        {
            foreach (var code in new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German })
            {
                if (_company.IsValid() && _company.isLoaded)
                    EditorSceneManager.CloseScene(_company, true);
                var shell = Open(code);
                foreach (var name in new[] { "Ay", "Şahin Çağrı Nakliyat", "WWWWWWWWWWWWWWWWWWWW" })
                {
                    var source = CompanyScoreSource.Live(new ClientReadSession());
                    var company = CompanyScoreParserTests.Company();
                    company["name"] = name;
                    Assert.IsTrue(source.ApplyResult(company));
                    shell.BindScore(source);
                    shell.Apply(844f, 390f, Safes[0]);
                    Assert.IsFalse(shell.RenameButton.gameObject.activeSelf, name + ": no price");

                    company["nameChange"] = new Dictionary<string, object> { { "price", "0" }, { "laterPrice", "1000000" }, { "currency", "LGC" }, { "scale", 2 } };
                    Assert.IsTrue(source.ApplyResult(company));
                    shell.BindScore(source);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        shell.PresentScore();
                        var label = code + " " + name + " " + Screens[s];
                        Assert.IsTrue(shell.RenameButton.gameObject.activeSelf, label);
                        var words = shell.RenameButton.GetComponent<UiButtonFace>().Label;
                        Assert.LessOrEqual(words.preferredWidth, words.rectTransform.rect.width + 1f, label + " whole");
                        var button = World((RectTransform)shell.RenameButton.transform);
                        // After the name; above it only when the name is too wide to share its line.
                        var drawn = Drawn(shell.NameLabel);
                        Assert.IsTrue(drawn.xMax <= button.xMin + 0.5f || (name[0] == 'W' && drawn.yMax <= button.yMin + 0.5f), label + " after the name " + drawn + " " + button);
                        Assert.LessOrEqual(shell.NameLabel.preferredWidth, shell.NameLabel.rectTransform.rect.width + 1f, label + " the whole name");
                        foreach (var text in shell.Words)
                        {
                            if (text != shell.NameLabel)
                                Assert.IsFalse(Drawn(text).Overlaps(button), label + " over " + text.name);
                        }

                        Assert.GreaterOrEqual(UiButtons.TouchSize(shell.RenameButton).y * CompanyShellLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s], false).CanvasScale, 44f * UiScale.Factor(Screens[s].y) * 0.99f, label + " touch");
                    }
                }
            }
        }

        [Test]
        public void ReadBandAndFoundedAt_FillTheXpBarAndFounded()
        {
            var shell = Open(LocaleCodes.Turkish);
            shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            var source = CompanyScoreSource.Live(new ClientReadSession());
            var company = CompanyScoreParserTests.Company();
            // 22:30 UTC on 1 Dec is 2 Dec in Türkiye.
            company["foundedAt"] = "2026-12-01T22:30:00.000Z";
            Assert.IsTrue(source.ApplyResult(company));
            Assert.IsTrue(source.ApplyEconomy(CompanyLevelBandTests.Economy(2, 40, 10L, 50L)));
            shell.BindScore(source);
            Assert.AreEqual(0.75f, shell.XpFill, 1e-4f, "(40 - 10) / (50 - 10)");
            Assert.AreEqual(new System.DateTime(2026, 12, 2).ToString("d", LocaleService.CurrentCulture), shell.FoundedText, "the date in Türkiye, no time, no raw ISO");
            Assert.IsTrue(source.TryGetFoundedUtc(out _));

            // A new read moves the bar; the last level is full.
            Assert.IsTrue(source.ApplyEconomy(CompanyLevelBandTests.Economy(3, 1000, 50L, null)));
            shell.PresentScore();
            Assert.AreEqual(1f, shell.XpFill, 1e-4f, "the last level: full");

            // An older backend sends neither: the bar keeps its place, empty, and Founded reads "—".
            var old = CompanyLevelBandTests.Economy(3, 281, 0, 0);
            old.Remove("levelFloorXp");
            old.Remove("nextLevelXp");
            Assert.IsTrue(source.ApplyEconomy(old));
            Assert.IsTrue(source.ApplyResult(CompanyScoreParserTests.Company()));
            shell.PresentScore();
            Assert.AreEqual(0f, shell.XpFill, 1e-4f);
            Assert.IsTrue(shell.XpBarVisible);
            Assert.AreEqual(LocalizedFormatting.Missing, shell.FoundedText);
        }

        [Test]
        public void FoundedAt_FollowsTheLanguage()
        {
            var shell = Open(LocaleCodes.German);
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var source = CompanyScoreSource.Live(new ClientReadSession());
            var company = CompanyScoreParserTests.Company();
            company["foundedAt"] = "2026-12-01T09:30:00.000Z";
            Assert.IsTrue(source.ApplyResult(company));
            shell.BindScore(source);
            Assert.AreEqual(new System.DateTime(2026, 12, 1).ToString("d", LocaleService.CurrentCulture), shell.FoundedText);
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.English));
            shell.PresentScore();
            Assert.AreEqual(new System.DateTime(2026, 12, 1).ToString("d", LocaleService.CurrentCulture), shell.FoundedText);
        }

        [Test]
        public void FailedRead_OffersTryAgainOverThePicture()
        {
            var shell = Open(LocaleCodes.German);
            for (var s = 0; s < Screens.Length; s++)
                FailedRead(shell, Screens[s], Safes[s]);
        }

        static void FailedRead(CompanyShell shell, Vector2 screen, Rect safe)
        {
            shell.Apply(screen.x, screen.y, safe);
            var source = CompanyScoreSource.Live(new ClientReadSession());
            shell.BindScore(source);
            Assert.IsFalse(shell.RetryVisible);
            source.MarkFailed();
            shell.PresentScore();
            Assert.IsTrue(shell.RetryVisible, "Try again");
            Assert.IsFalse(string.IsNullOrEmpty(shell.ErrorText), "the message");
            var retryLabel = shell.RetryButton.GetComponent<UiButtonFace>().Label;
            Assert.AreEqual("Erneut versuchen", retryLabel.text);
            Assert.LessOrEqual(retryLabel.preferredWidth, retryLabel.rectTransform.rect.width + 1f, "Try again fits");

            // The message and the button sit on a plate over the picture: right of every word, inside the picture.
            var retry = World((RectTransform)shell.RetryButton.transform);
            var plate = World((RectTransform)shell.CardRect.Find("ErrorPlate"));
            var message = shell.CardRect.Find("ErrorText").GetComponent<Text>();
            var scene = World(shell.SceneRect);
            foreach (var text in shell.Words)
                Assert.LessOrEqual(Drawn(text).xMax, plate.xMin + 0.5f, screen + " " + text.name + " stays left of the plate");
            Assert.IsTrue(ShellFrameLayout.Contains(scene, plate), screen + " inside the picture");
            Assert.IsTrue(ShellFrameLayout.Contains(plate, retry) && ShellFrameLayout.Contains(plate, World(message.rectTransform)), screen + " both on the plate");
            Assert.LessOrEqual(message.preferredHeight, message.rectTransform.rect.height + 2f, screen + " the whole message");
            for (var i = 0; i < CompanyShellLayout.TileCount; i++)
                Assert.IsTrue(shell.TileRect(i).gameObject.activeInHierarchy, "the tiles stay");
            shell.Retry();
        }

        [Test]
        public void Daily_CountsDownAndMarketplaceIsLocked()
        {
            CompanyShellLayout.Marketplace = true;
            var shell = Open(LocaleCodes.Turkish);
            shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            shell.Daily.BindDemo();
            shell.PresentScore();
            Assert.AreEqual("Günlük ödüller", shell.DailyButtonText);
            StringAssert.StartsWith("Yeni gün", shell.DailyCountdownText, "the demo's countdown to the next day");
            Assert.AreEqual("Pazar · Yakında", shell.MarketText);
            Assert.AreEqual("Yakında", shell.MarketBadgeText);
            var lockIcon = shell.MarketButton.transform.Find("Icon").GetComponent<Image>();
            Assert.AreSame(UiIcons.Get(UiIcons.Lock), lockIcon.sprite);
            shell.OpenDaily();
            Assert.IsTrue(shell.Daily.IsOpen, "Daily rewards opens the Daily screen");
        }

        /// <summary>The Marketplace waits for the market itself (v2.3; owner, 27 Dec): it is not on the screen, and Daily takes its place.</summary>
        [Test]
        public void Marketplace_IsNotShownUntilTheMarketComes()
        {
            Assert.IsFalse(CompanyShellLayout.Marketplace, "off in the game");
            var shell = Open(LocaleCodes.Turkish);
            for (var s = 0; s < Screens.Length; s++)
            {
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var label = Screens[s].x + "x" + Screens[s].y;
                Assert.IsFalse(shell.MarketButton.gameObject.activeInHierarchy, label);
                Assert.IsEmpty(shell.MarketBadgeText, label);
                Assert.IsTrue(shell.DailyButton.gameObject.activeInHierarchy, label);
                foreach (var text in shell.GetComponentsInChildren<Text>(false))
                    StringAssert.DoesNotContain("Pazar", text.text, label);
            }
        }

        CompanyShell Open(string code)
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Assert.IsTrue(LocaleService.TrySelect(code), code);
            CompanyShell.LeaderboardNoticeDismissed = false;
            _company = EditorSceneManager.OpenScene(AppNavigation.CompanyScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_company);
            CompanyShell shell = null;
            var roots = _company.GetRootGameObjects();
            for (var i = 0; i < roots.Length && shell == null; i++)
                shell = roots[i].GetComponentInChildren<CompanyShell>(true);
            Assert.IsNotNull(shell);
            shell.BuildIfNeeded();
            return shell;
        }

        static Dictionary<string, object> Economy(int level, int xp)
        {
            return new Dictionary<string, object>
            {
                { "hasCompany", true },
                { "economyReady", true },
                { "companyId", "company_1" },
                { "balance", "232936" },
                { "currency", "LGC" },
                { "scale", 2 },
                { "xp", xp },
                { "level", level }
            };
        }

        /// <summary>Where a one-line text is really drawn.</summary>
        static Rect Drawn(Text text)
        {
            var box = World(text.rectTransform);
            var width = text.preferredWidth * box.width / Mathf.Max(0.001f, text.rectTransform.rect.width);
            var right = text.alignment == TextAnchor.MiddleRight;
            return new Rect(right ? box.xMax - width : box.xMin, box.yMin, width, box.height);
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
