using System.IO;
using System.Security.Cryptography;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    public sealed class MapTopHudTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string SceneSha = "e437dc5fbf47f9e7f55b7d76e347fdce63fe1c06bd4506ba931ecfff8bd678a0";
        const string ProjectSettingsPath = "ProjectSettings/ProjectSettings.asset";
        const string ProjectSettingsSha = "fb6ef68447c0d4c179e14642e0dc2b676c92f675535adefc6e9888e2a29e298b";

        MapCommandShell _shell;
        GameObject _root;
        string _previousLocale;

        [SetUp]
        public void SetUp()
        {
            MapCompanyEconomyRead.ResetForTests();
            MapJobsStore.ClearOverride();
            MapFleetStore.ClearOverride();
            MapRoadDeliveryStore.ClearOverride();
            MapSceneSetup.EnsureLocalization();
            _previousLocale = LocaleService.CurrentCode;
            LocaleService.TrySelect(LocaleCodes.English);
            _root = new GameObject("TopHudRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            _shell = _root.GetComponent<MapCommandShell>();
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
        }

        [TearDown]
        public void TearDown()
        {
            MapTransportMenu.LiveModesForTests = null;
            MapCompanyEconomyRead.ResetForTests();
            MapOperationStrip.ClearOverride();
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            _shell = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void SingleHeaderInstance_OnRepeatedApply()
        {
            _shell.Apply(1280f, 720f, new Rect(0f, 0f, 1280f, 720f));
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual(1, CountNamed(_shell.transform, "CommandHeader"));
            Assert.AreEqual(1, CountNamed(_shell.transform, MapTopHud.LevelRootName));
            Assert.AreEqual(1, CountNamed(_shell.transform, MapTopHud.BalanceRootName));
            Assert.AreEqual(1, CountNamed(_shell.transform, "Brand"));
            Assert.AreEqual(1, CountNamed(_shell.transform, "RegionChip"));
        }

        [Test]
        public void SignedOut_DoesNotShowBalance()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 1, 1));
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            MapCompanyEconomyRead.SignOut();
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var economy = Find(_shell.transform, "Economy").GetComponent<Text>().text;
            StringAssert.DoesNotContain("15010", economy);
            StringAssert.DoesNotContain("LGC", economy);
            // Signed out: the wallet icon with a dash, never a word such as "Unavailable".
            Assert.AreEqual(MapTopHud.NoValue, economy);
            Assert.IsFalse(Find(_shell.transform, "HudReputation").gameObject.activeSelf);
            // The bar keeps its shape but is never filled from an invented threshold.
            Assert.AreEqual(0f, Find(_shell.transform, "XpFill").GetComponent<Image>().fillAmount, 0.0001f);
        }

        [Test]
        public void MissingBalance_FailClosed()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("", "LGC", 2, 1, 1));
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var economy = Find(_shell.transform, "Economy").GetComponent<Text>().text;
            Assert.AreEqual("—", economy);
            StringAssert.DoesNotContain("₺", economy);
        }

        [Test]
        public void ReadyEconomy_FormatsLgcWithoutInventingXpFill()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 1, 1));
            LocaleService.TrySelect(LocaleCodes.English);
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual("15,010 LGC", Find(_shell.transform, "Economy").GetComponent<Text>().text);
            StringAssert.Contains("1", Find(_shell.transform, "LevelValue").GetComponent<Text>().text);
            StringAssert.Contains("1", Find(_shell.transform, "Progress").GetComponent<Text>().text);
            // The bar keeps its shape but is never filled from an invented threshold.
            Assert.AreEqual(0f, Find(_shell.transform, "XpFill").GetComponent<Image>().fillAmount, 0.0001f);
            Assert.IsFalse(Find(_shell.transform, "HudReputation").gameObject.activeSelf);
            Assert.IsNull(Find(_shell.transform, "HeaderMeta"));
        }

        [Test]
        public void Locale_FormatsBalanceTrEnDe()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 4, 2));
            LocaleService.TrySelect(LocaleCodes.English);
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual("15,010 LGC", Find(_shell.transform, "Economy").GetComponent<Text>().text);
            LocaleService.TrySelect(LocaleCodes.Turkish);
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual("15.010 LGC", Find(_shell.transform, "Economy").GetComponent<Text>().text);
            StringAssert.Contains("Seviye", Find(_shell.transform, "LevelLabel").GetComponent<Text>().text);
            LocaleService.TrySelect(LocaleCodes.German);
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual("15.010 LGC", Find(_shell.transform, "Economy").GetComponent<Text>().text);
            StringAssert.Contains("Stufe", Find(_shell.transform, "LevelLabel").GetComponent<Text>().text);
            Assert.IsFalse(Find(_shell.transform, "LevelLabel").GetComponent<Text>().text.Contains("ops.hud"));
        }

        [Test]
        public void TopBarBalance_ShowsWholeLgcWithoutDecimals()
        {
            // 65.00 LGC read on device as "65,00 LGC"; the top bar shows whole LGC only.
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("6599", "LGC", 2, 1, 1));
            LocaleService.TrySelect(LocaleCodes.Turkish);
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual("65 LGC", Find(_shell.transform, "Economy").GetComponent<Text>().text);
            LocaleService.TrySelect(LocaleCodes.English);
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual("65 LGC", Find(_shell.transform, "Economy").GetComponent<Text>().text);
        }

        [Test]
        public void WholeMoney_FloorsTowardZeroAndGroupsPerLocale()
        {
            Assert.IsTrue(MapJobsMoney.TryFormatWhole("6500", "LGC", 2, ",", out var text));
            Assert.AreEqual("65 LGC", text);
            Assert.IsTrue(MapJobsMoney.TryFormatWhole("6599", "lgc", 2, ",", out text));
            Assert.AreEqual("65 LGC", text);
            Assert.IsTrue(MapJobsMoney.TryFormatWhole("99", "LGC", 2, ",", out text));
            Assert.AreEqual("0 LGC", text);
            Assert.IsTrue(MapJobsMoney.TryFormatWhole("0", "LGC", 2, ".", out text));
            Assert.AreEqual("0 LGC", text);
            Assert.IsTrue(MapJobsMoney.TryFormatWhole("150100099", "LGC", 2, ",", out text));
            Assert.AreEqual("1.501.000 LGC", text);
            Assert.IsTrue(MapJobsMoney.TryFormatWhole("150100099", "LGC", 2, ".", out text));
            Assert.AreEqual("1,501,000 LGC", text);
            Assert.IsTrue(MapJobsMoney.TryFormatWhole("1234", "LGC", 0, ".", out text));
            Assert.AreEqual("1,234 LGC", text);
            Assert.IsFalse(MapJobsMoney.TryFormatWhole("-100", "LGC", 2, ".", out _));
            Assert.IsFalse(MapJobsMoney.TryFormatWhole("100", "LG", 2, ".", out _));
            Assert.IsFalse(MapJobsMoney.TryFormatWhole("", "LGC", 2, ".", out _));
        }

        [Test]
        public void UidSwitch_ClearsPreviousEconomy()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 1, 1));
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            MapCompanyEconomyRead.HandleAuth("next-uid", default, new ClientReadSession());
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            StringAssert.DoesNotContain("15010", Find(_shell.transform, "Economy").GetComponent<Text>().text);
        }

        [Test]
        public void Layouts_DoNotOverlapPriorityClusters()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 1, 1));
            var frames = new[]
            {
                new Vector4(1920f, 1080f, 0f, 0f),
                new Vector4(1280f, 720f, 0f, 0f),
                new Vector4(844f, 390f, 0f, 0f),
                new Vector4(2868f, 1320f, 186f, 60f)
            };
            var safes = new[]
            {
                new Rect(0f, 0f, 1920f, 1080f),
                new Rect(0f, 0f, 1280f, 720f),
                new Rect(0f, 0f, 844f, 390f),
                new Rect(186f, 60f, 2496f, 1200f)
            };
            for (var i = 0; i < frames.Length; i++)
            {
                _shell.Apply(frames[i].x, frames[i].y, safes[i]);
                Canvas.ForceUpdateCanvases();
                Assert.IsFalse(_shell.RegionChipOverlapsBrand(), frames[i].ToString());
                var core = Find(_shell.transform, "BrandCore") as RectTransform;
                var chip = Find(_shell.transform, "RegionChip") as RectTransform;
                var level = Find(_shell.transform, MapTopHud.LevelRootName) as RectTransform;
                var balance = Find(_shell.transform, MapTopHud.BalanceRootName) as RectTransform;
                Assert.IsFalse(MapTopHud.Overlaps(core, chip), "core/chip " + frames[i]);
                if (level.gameObject.activeInHierarchy)
                {
                    Assert.IsFalse(MapTopHud.Overlaps(chip, level), "chip/level " + frames[i]);
                    Assert.IsFalse(MapTopHud.Overlaps(level, balance), "level/balance " + frames[i]);
                }

                Assert.IsFalse(MapTopHud.Overlaps(chip, balance), "chip/balance " + frames[i]);
                var header = Find(_shell.transform, "CommandHeader") as RectTransform;
                var canvas = _shell.GetComponent<Canvas>();
                var scale = MapHudLayout.CanvasScale(frames[i].x, frames[i].y);
                var metrics = MapCommandLayout.Evaluate(frames[i].x, frames[i].y, safes[i], false);
                var trailing = MapTopHud.MeasureTrailing(header, metrics, scale, canvas);
                var leftPad = safes[i].xMin / Mathf.Max(0.01f, scale);
                Assert.GreaterOrEqual(balance.anchoredPosition.x, leftPad - 1f, frames[i].ToString());
                Assert.LessOrEqual(
                    balance.anchoredPosition.x + balance.sizeDelta.x,
                    header.rect.width - trailing + 2f,
                    frames[i].ToString());
                var amount = Find(_shell.transform, "Economy").GetComponent<Text>();
                Assert.GreaterOrEqual(amount.rectTransform.sizeDelta.x, amount.preferredWidth - 1f, frames[i].ToString());
                Assert.GreaterOrEqual(amount.fontSize, MapTopHud.MinReadableFont, frames[i].ToString());
            }
        }

        [Test]
        public void Balance_StaysLeftOfLocaleChromeAndKeepsFullAmount()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 1, 1));
            LocaleService.TrySelect(LocaleCodes.Turkish);
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var locale = CreateLocaleChrome(Find(_shell.transform, "CommandHeader"));
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Canvas.ForceUpdateCanvases();
            var balance = Find(_shell.transform, MapTopHud.BalanceRootName) as RectTransform;
            var amount = Find(_shell.transform, "Economy").GetComponent<Text>();
            Assert.AreEqual("15.010 LGC", amount.text);
            Assert.AreEqual(HorizontalWrapMode.Overflow, amount.horizontalOverflow);
            Assert.GreaterOrEqual(amount.rectTransform.sizeDelta.x, amount.preferredWidth - 1f);
            Assert.IsFalse(MapTopHud.Overlaps(balance, locale));
            var header = Find(_shell.transform, "CommandHeader") as RectTransform;
            Assert.LessOrEqual(
                balance.anchoredPosition.x + balance.sizeDelta.x,
                header.rect.width - locale.sizeDelta.x + 1f);
            Assert.GreaterOrEqual(Find(_shell.transform, "LevelValue").GetComponent<Text>().fontSize, MapTopHud.MinReadableFont);
        }

        [Test]
        public void LongBalance_StaysReadableWithoutEllipsis()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("150100000", "LGC", 2, 1, 1));
            LocaleService.TrySelect(LocaleCodes.Turkish);
            _shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            CreateLocaleChrome(Find(_shell.transform, "CommandHeader"));
            _shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            Canvas.ForceUpdateCanvases();
            var amount = Find(_shell.transform, "Economy").GetComponent<Text>();
            Assert.AreEqual("1.501.000 LGC", amount.text);
            Assert.AreEqual(HorizontalWrapMode.Overflow, amount.horizontalOverflow);
            Assert.GreaterOrEqual(amount.rectTransform.sizeDelta.x, amount.preferredWidth - 1f);
            Assert.GreaterOrEqual(amount.fontSize, MapTopHud.MinReadableFont);
            var level = Find(_shell.transform, MapTopHud.LevelRootName);
            if (level == null || !level.gameObject.activeInHierarchy)
            {
                Assert.IsFalse(Find(_shell.transform, MapTopHud.RuleName).gameObject.activeInHierarchy);
                var badge = Find(_shell.transform, "LevelBadge");
                Assert.IsTrue(badge == null || !badge.gameObject.activeInHierarchy);
            }
            else
            {
                Assert.IsTrue(Find(level, "LevelLabel").gameObject.activeSelf || Find(level, "Progress").gameObject.activeSelf);
            }
        }

        [Test]
        public void CompactHud_HidesLevelGroupWithoutLeftoverBadge()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 1, 1));
            LocaleService.TrySelect(LocaleCodes.Turkish);
            CreateLocaleChrome(Find(_shell.transform, "CommandHeader"));
            _shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            Canvas.ForceUpdateCanvases();
            var level = Find(_shell.transform, MapTopHud.LevelRootName);
            var rule = Find(_shell.transform, MapTopHud.RuleName);
            var badge = Find(_shell.transform, "LevelBadge");
            var balance = Find(_shell.transform, MapTopHud.BalanceRootName);
            Assert.IsTrue(balance.gameObject.activeInHierarchy);
            if (!level.gameObject.activeInHierarchy)
            {
                Assert.IsFalse(rule.gameObject.activeInHierarchy);
                Assert.IsFalse(badge.gameObject.activeInHierarchy);
                Assert.IsFalse(Find(_shell.transform, "LevelValue").gameObject.activeInHierarchy);
            }
            else
            {
                Assert.IsTrue(Find(level, "LevelLabel").gameObject.activeSelf || Find(level, "Progress").gameObject.activeSelf);
                Assert.IsFalse(MapTopHud.Overlaps(level as RectTransform, balance as RectTransform));
            }
        }

        [Test]
        public void ProtectedFiles_UnchangedAndNoFakeChrome()
        {
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            Assert.AreEqual(ProjectSettingsSha, Sha(ProjectSettingsPath));
            Assert.IsNull(Find(_shell.transform, "BrandMark"));
            Assert.IsNull(Find(_shell.transform, "HudNotify"));
            Assert.IsNull(Find(_shell.transform, "HudClock"));

            // The notification button is a placeholder: one glyph, no badge or count.
            var notifications = Find(_shell.transform, MapTopHud.NotificationsName);
            Assert.IsNotNull(notifications);
            Assert.AreEqual(1, notifications.childCount);
            Assert.AreEqual(0, notifications.GetComponentsInChildren<Text>(true).Length);
            Assert.IsFalse(ClientCommandAuthorization.AllowsLiveFunctions(null, default));
        }

        [Test]
        public void SceneHeader_KeepsSingleShellWithTheTransportMenuInsteadOfTheRail()
        {
            // Visual identity step 6 (owner, 17 December): the map shows no transport control while road is the
            // only live mode. This test measures the control as it returns with a second mode (rail).
            MapTransportMenu.LiveModesForTests = 2;
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                Assert.AreEqual(1, Count<MapCommandShell>(scene));
                Assert.AreEqual(1, CountNamed(shell.transform, "CommandHeader"));
                Assert.AreEqual(1, CountNamed(shell.transform, "ModuleRail"));
                Assert.IsFalse(Find(shell.transform, "ModuleRail").gameObject.activeSelf);
                Assert.AreEqual(1, CountNamed(shell.transform, MapTransportMenu.RootName));
                Assert.IsTrue(shell.Transport.Root.gameObject.activeSelf);
                shell.ShowModule(0);
                Assert.IsTrue(shell.ManagementOpen);
                Assert.AreEqual(MapModule.Fleet, shell.ActiveModule);
                shell.ShowModule(1);
                Assert.AreEqual(MapModule.Jobs, shell.ActiveModule);
                shell.CloseContext();
                Assert.AreEqual(SceneSha, Sha(ScenePath));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void LevelBadge_IsALitDiscWithTheNumberOnIt()
        {
            var badge = Find(_shell.transform, "LevelBadge");
            var value = Find(_shell.transform, "LevelValue");
            Assert.IsNotNull(badge);
            Assert.IsNotNull(value);
            var image = badge.GetComponent<Image>();
            // Visual identity (16 Dec): the disc is the guide's round shape, lit in the "selected and live"
            // cyan with a cyan line around it, not a solid accent disc.
            Assert.AreEqual(UiShapes.Fill(), image.sprite);
            Assert.IsNotNull(image.sprite);
            // The badge kind has no icon; the disc is a shape.
            Assert.IsNull(MapHudIcons.Get(MapHudIcons.Badge));
            Assert.AreEqual(Image.Type.Sliced, image.type);
            Assert.AreEqual(MapHudPalette.CyanFill, image.color);
            Assert.IsFalse(image.raycastTarget);
            var line = badge.Find("Line");
            Assert.IsNotNull(line, "the disc's line");
            Assert.AreEqual(MapHudPalette.CyanLine, line.GetComponent<Image>().color);
            Assert.IsFalse(line.GetComponent<Image>().raycastTarget);
            Assert.AreEqual(badge.parent, value.parent);
            Assert.Greater(value.GetSiblingIndex(), badge.GetSiblingIndex(), "the number draws over the disc");
            Assert.AreEqual(TextAnchor.MiddleCenter, value.GetComponent<Text>().alignment);
        }

        [Test]
        public void UntrustedEconomy_ShowsDashesAndAnEmptyXpBar()
        {
            Assert.IsFalse(MapCompanyStore.HasTrusted);
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual("–", Find(_shell.transform, "LevelValue").GetComponent<Text>().text);
            Assert.AreEqual(MapTopHud.NoValue, Find(_shell.transform, "Economy").GetComponent<Text>().text);
            var levelLabel = Find(_shell.transform, "LevelLabel").GetComponent<Text>().text;
            StringAssert.DoesNotContain("Unavailable", levelLabel);
            StringAssert.DoesNotContain("Loading", levelLabel);
            var progress = Find(_shell.transform, "Progress").GetComponent<Text>().text;
            StringAssert.Contains("—", progress);
            for (var i = 0; i < progress.Length; i++)
                Assert.IsFalse(char.IsDigit(progress[i]), progress);
            Assert.AreEqual(0f, Find(_shell.transform, "XpFill").GetComponent<Image>().fillAmount, 0.0001f);

            // The stacked 1920 header shows the bar under the level label; it keeps its shape, empty.
            Assert.IsTrue(Find(_shell.transform, MapTopHud.LevelRootName).gameObject.activeInHierarchy);
            Assert.IsTrue(Find(_shell.transform, "XpTrack").gameObject.activeInHierarchy);
            Assert.IsTrue(Find(_shell.transform, "XpFill").gameObject.activeInHierarchy);
        }

        [Test]
        public void TrustedEconomy_ShowsTheLevelAndFillsOnlyFromTrustedProgress()
        {
            var root = new GameObject("XpHudRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var header = new GameObject("Header", typeof(RectTransform));
                header.transform.SetParent(root.transform, false);
                var hud = MapTopHud.Build((RectTransform)header.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                Assert.IsTrue(hud.Intact);
                hud.Present();
                Assert.AreEqual("–", hud.LevelText);
                Assert.AreEqual(0f, hud.XpFill, 0.0001f);

                // Without a trusted read a progress value does not paint the bar.
                hud.SetXpProgress(0.5f);
                Assert.AreEqual(0f, hud.XpFill, 0.0001f);
                hud.SetXpProgress(0f);

                MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 40, 7));
                hud.Present();
                Assert.AreEqual("7", hud.LevelText);
                Assert.AreEqual(0f, hud.XpFill, 0.0001f, "no invented threshold");
                StringAssert.Contains("40", hud.ProgressText.text);

                hud.SetXpProgress(0.4f);
                Assert.AreEqual(0.4f, hud.XpFill, 0.0001f);
                hud.SetXpProgress(3f);
                Assert.AreEqual(1f, hud.XpFill, 0.0001f);
                hud.SetXpProgress(-1f);
                Assert.AreEqual(0f, hud.XpFill, 0.0001f);
                hud.SetXpProgress(0.25f);
                hud.Present();
                Assert.AreEqual(0.25f, hud.XpFill, 0.0001f);

                MapCompanyEconomyRead.SignOut();
                hud.Present();
                Assert.AreEqual("–", hud.LevelText);
                Assert.AreEqual(0f, hud.XpFill, 0.0001f);
                Assert.IsFalse(hud.XpBarVisible, "the bar shows only after a stacked layout");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TrustedEconomy_ShowsTheLevelNumberInTheShellBadge()
        {
            MapCompanyStore.TryApplyTrusted(ReadyEconomy("1501000", "LGC", 2, 40, 7));
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual("7", Find(_shell.transform, "LevelValue").GetComponent<Text>().text);
            StringAssert.Contains("40", Find(_shell.transform, "Progress").GetComponent<Text>().text);
            Assert.IsTrue(Find(_shell.transform, "XpTrack").gameObject.activeInHierarchy);
            Assert.AreEqual(0f, Find(_shell.transform, "XpFill").GetComponent<Image>().fillAmount, 0.0001f);
        }

        static RectTransform CreateLocaleChrome(Transform header)
        {
            var item = new GameObject("LocaleMenu", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.transform.SetParent(header, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(140f, 32f);
            rect.anchoredPosition = Vector2.zero;
            var text = item.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 14;
            text.text = "Turkish";
            text.alignment = TextAnchor.MiddleRight;
            text.raycastTarget = false;
            return rect;
        }

        static ClientEconomyState ReadyEconomy(string balance, string currency, int scale, int xp, int level)
        {
            return new ClientEconomyState(
                true,
                true,
                "co_test",
                balance,
                currency,
                scale,
                xp,
                level,
                "cfg",
                "rules");
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }

        static int CountNamed(Transform root, string name)
        {
            var count = 0;
            var items = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < items.Length; i++)
            {
                if (items[i].name == name)
                    count++;
            }

            return count;
        }

        static int Count<T>(Scene scene) where T : Component
        {
            var count = 0;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<T>(true).Length;
            return count;
        }

        static string Sha(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                var text = "";
                for (var i = 0; i < hash.Length; i++)
                    text += hash[i].ToString("x2");
                return text;
            }
        }
    }
}
