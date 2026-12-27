using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The settings overlay the top bar's gear opens: English, Türkçe, and Deutsch, a close
    /// button, and a dimmed backdrop that closes it.
    /// </summary>
    public sealed class AppSettingsPanelTests
    {
        GameObject _root;
        MapCommandShell _shell;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            _root = new GameObject("SettingsRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            _shell = _root.GetComponent<MapCommandShell>();
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            _shell = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void Gear_OpensOneSettingsPanelOnTheRootCanvas()
        {
            Assert.IsNull(_root.transform.Find(AppSettingsPanel.ObjectName));
            var gear = Gear();
            Assert.AreEqual(0, gear.onClick.GetPersistentEventCount());
            gear.onClick.Invoke();

            var panel = Panel();
            Assert.IsNotNull(panel);
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(_root.transform, panel.transform.parent);
            Assert.AreEqual(_root.transform.childCount - 1, panel.transform.GetSiblingIndex(), "drawn above the map shell");
            Assert.IsNotNull(panel.transform.Find(AppSettingsPanel.CardName));
            Assert.IsNotNull(panel.CloseButton);
            Assert.AreEqual(AppSettingsPanel.CloseName, panel.CloseButton.name);

            // The gear toggles the same panel; it never stacks a second one.
            gear.onClick.Invoke();
            Assert.IsFalse(panel.IsOpen);
            gear.onClick.Invoke();
            Assert.IsTrue(panel.IsOpen);
            Assert.AreSame(panel, Panel());
            Assert.AreSame(panel, AppSettingsPanel.FindOrCreate(_shell.transform));
            Assert.AreEqual(1, CountNamed(_root.transform, AppSettingsPanel.ObjectName));
            Assert.IsNull(AppSettingsPanel.FindOrCreate(null));
            Assert.IsNull(AppSettingsPanel.Toggle(null));
        }

        [Test]
        public void Panel_ListsEnglishTurkishAndGerman()
        {
            Gear().onClick.Invoke();
            var panel = Panel();
            var codes = new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };
            for (var i = 0; i < codes.Length; i++)
            {
                Assert.AreEqual(codes[i], AppSettingsPanel.LanguageCode(i));
                var button = panel.Language(i);
                Assert.IsNotNull(button, codes[i]);
                Assert.IsTrue(button.interactable, codes[i]);
                Assert.IsTrue(button.targetGraphic.raycastTarget, codes[i]);
                Assert.IsNotNull(button.transform.Find("Label"), codes[i]);
                Assert.IsNotNull(button.transform.Find("Check"), codes[i]);
            }

            Assert.IsNull(panel.Language(-1));
            Assert.IsNull(panel.Language(codes.Length));
            Assert.AreEqual(LocaleCodes.English, AppSettingsPanel.LanguageCode(-1));
            Assert.AreEqual(LocaleCodes.English, AppSettingsPanel.LanguageCode(codes.Length));
        }

        [Test]
        public void CloseButtonAndBackdrop_CloseThePanel()
        {
            Gear().onClick.Invoke();
            var panel = Panel();
            Assert.IsTrue(panel.IsOpen);
            panel.CloseButton.onClick.Invoke();
            Assert.IsFalse(panel.IsOpen);

            Gear().onClick.Invoke();
            Assert.IsTrue(panel.IsOpen);
            var backdrop = panel.GetComponent<Button>();
            Assert.IsNotNull(backdrop);
            Assert.IsTrue(panel.GetComponent<Image>().raycastTarget);
            backdrop.onClick.Invoke();
            Assert.IsFalse(panel.IsOpen);

            // The card takes its own taps so only the backdrop closes the panel.
            Assert.IsTrue(panel.transform.Find(AppSettingsPanel.CardName).GetComponent<Image>().raycastTarget);
        }

        [Test]
        public void Choose_SelectsTheLocaleAndMovesTheCheck()
        {
            Assert.IsTrue(LocaleService.IsReady);
            Gear().onClick.Invoke();
            var panel = Panel();
            Assert.AreEqual(LocaleCodes.English, LocaleService.CurrentCode);
            AssertCheck(panel, 0);

            panel.Choose(1);
            Assert.AreEqual(LocaleCodes.Turkish, LocaleService.CurrentCode);
            AssertCheck(panel, 1);

            panel.Language(2).onClick.Invoke();
            Assert.AreEqual(LocaleCodes.German, LocaleService.CurrentCode);
            AssertCheck(panel, 2);

            panel.Choose(7);
            Assert.AreEqual(LocaleCodes.German, LocaleService.CurrentCode, "an unknown slot changes nothing");
            panel.Choose(0);
            Assert.AreEqual(LocaleCodes.English, LocaleService.CurrentCode);
            AssertCheck(panel, 0);
            Assert.IsTrue(panel.IsOpen, "choosing a language keeps the panel open");
        }

        [Test]
        public void Copy_ExistsInEnglishTurkishAndGerman()
        {
            Assert.AreEqual("shell.settings.title", ShellContent.SettingsTitle);
            Assert.AreEqual("shell.settings.language", ShellContent.SettingsLanguage);
            CollectionAssert.Contains(ShellContent.Keys, ShellContent.SettingsTitle);
            CollectionAssert.Contains(ShellContent.Keys, ShellContent.SettingsLanguage);
            var collection = LocalizationEditorSettings.GetStringTableCollection(ShellContent.Table);
            Assert.IsNotNull(collection);
            Assert.AreEqual("Settings", Value(collection, "en", ShellContent.SettingsTitle));
            Assert.AreEqual("Ayarlar", Value(collection, "tr", ShellContent.SettingsTitle));
            Assert.AreEqual("Einstellungen", Value(collection, "de", ShellContent.SettingsTitle));
            Assert.AreEqual("Language", Value(collection, "en", ShellContent.SettingsLanguage));
            Assert.AreEqual("Dil", Value(collection, "tr", ShellContent.SettingsLanguage));
            Assert.AreEqual("Sprache", Value(collection, "de", ShellContent.SettingsLanguage));
            var languages = new[] { LocalizationContent.LanguageEnglish, LocalizationContent.LanguageTurkish, LocalizationContent.LanguageGerman };
            var codes = new[] { "en", "tr", "de" };
            for (var l = 0; l < languages.Length; l++)
            {
                for (var c = 0; c < codes.Length; c++)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(Value(collection, codes[c], languages[l])), codes[c] + " " + languages[l]);
            }
        }

        /// <summary>
        /// İ9 (owner, 21 Dec): the tab bar must not cover the Settings card's bottom row or Delete account. While
        /// Settings is open it stays above the bar and the map shell (its dim covers the bar), however often they lay
        /// out again; the delete dialog opened from it and a popup shown on top keep their place above Settings;
        /// closed, the bar is on top again. At 1920×1080 the card also clears the bar's rect.
        /// </summary>
        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void OpenSettings_StaysAboveTheTabBarAndShell_WhenTheyLayOutAgain(float width, float height)
        {
            var canvas = new GameObject("TabBarRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var root = (RectTransform)canvas.transform;
                var safe = new Rect(0f, 0f, width, height);
                var shellObject = new GameObject("CommandShell", typeof(RectTransform));
                shellObject.transform.SetParent(root, false);
                var shell = shellObject.AddComponent<MapCommandShell>();
                shell.Apply(width, height, safe);
                var bar = shell.AttachTabBar(root);
                var settings = AppSettingsPanel.Toggle(shell.transform);
                Assert.AreEqual(root, settings.transform.parent, "the bar and Settings share the root canvas");
                Assert.IsTrue(settings.IsOpen);
                settings.Fit(width, height);

                bar.Apply(width, height, safe);
                shell.Apply(width, height, safe);
                bar.Apply(width, height, safe);
                shell.Apply(width, height, safe);
                var index = settings.transform.GetSiblingIndex();
                Assert.AreEqual(root.childCount - 1, index, "Settings drawn last");
                Assert.Greater(index, bar.transform.GetSiblingIndex(), "Settings above the tab bar");
                Assert.Greater(index, shell.transform.GetSiblingIndex(), "Settings above the map shell");

                var dialog = settings.AccountDelete();
                bar.Apply(width, height, safe);
                shell.Apply(width, height, safe);
                Assert.AreEqual(root.childCount - 1, dialog.transform.GetSiblingIndex(), "the delete dialog stays above Settings");
                Assert.Greater(settings.transform.GetSiblingIndex(), bar.transform.GetSiblingIndex(), "Settings still above the bar");
                dialog.SetOpen(false);

                var help = HelpCard.Open(settings.transform);
                Assert.AreEqual(root, help.transform.parent);
                bar.Apply(width, height, safe);
                shell.Apply(width, height, safe);
                Assert.AreEqual(root.childCount - 1, help.transform.GetSiblingIndex(), "the help card stays above Settings");
                Assert.Greater(settings.transform.GetSiblingIndex(), bar.transform.GetSiblingIndex(), "Settings still above the bar");
                help.gameObject.SetActive(false);

                var reward = RewardOverlay.Attach(root);
                Assert.IsTrue(reward.Show(RewardMoment.LevelUp(3, null)));
                bar.Apply(width, height, safe);
                shell.Apply(width, height, safe);
                Assert.AreEqual(root.childCount - 1, reward.transform.GetSiblingIndex(), "a popup stays above Settings");
                Assert.Greater(settings.transform.GetSiblingIndex(), bar.transform.GetSiblingIndex(), "Settings still above the bar");
                reward.Close();

                if (width >= 1920f)
                {
                    // Screen pixels, y up: the card is placed from the screen's centre (owner, 21 Dec: in its frame between
                    // the top band and the tab bar, no longer at the centre); the bar is AppTabBarLayout's rect. The
                    // delete row is placed from the top of the card's scrolled rows, which starts at the card's top.
                    var scale = settings.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
                    var card = settings.CardRect.sizeDelta * scale;
                    var centre = new Vector2(width, height) * 0.5f + settings.CardRect.anchoredPosition * scale;
                    var cardRect = new Rect(centre.x - card.x * 0.5f, centre.y - card.y * 0.5f, card.x, card.y);
                    var delete = settings.AccountRow(AppSettingsPanel.AccountDeleteRow);
                    var deleteRect = Rect.MinMaxRect(
                        cardRect.xMin + delete.offsetMin.x * scale,
                        cardRect.yMax + delete.offsetMin.y * scale,
                        cardRect.xMax + delete.offsetMax.x * scale,
                        cardRect.yMax + delete.offsetMax.y * scale);
                    var barRect = AppTabBarLayout.Evaluate(width, height, safe).Bar;
                    Assert.IsFalse(cardRect.Overlaps(barRect), "the card, its bottom row included, clears the bar");
                    Assert.IsFalse(deleteRect.Overlaps(barRect), "Delete account clears the bar");
                }

                settings.SetOpen(false);
                bar.Apply(width, height, safe);
                Assert.AreEqual(root.childCount - 1, bar.transform.GetSiblingIndex(), "closed, the bar is on top again");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        Button Gear()
        {
            var gear = Find(_shell.transform, MapTopHud.SettingsName);
            Assert.IsNotNull(gear);
            var button = gear.GetComponent<Button>();
            Assert.IsNotNull(button);
            return button;
        }

        AppSettingsPanel Panel()
        {
            var item = _root.transform.Find(AppSettingsPanel.ObjectName);
            Assert.IsNotNull(item, "settings panel");
            return item.GetComponent<AppSettingsPanel>();
        }

        static void AssertCheck(AppSettingsPanel panel, int selected)
        {
            for (var i = 0; i < 3; i++)
            {
                var check = panel.Language(i).transform.Find("Check").GetComponent<Image>();
                Assert.AreEqual(i == selected, check.enabled, AppSettingsPanel.LanguageCode(i));
            }
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != code)
                    continue;

                var entry = table.GetEntry(key);
                Assert.IsNotNull(entry, code + " " + key);
                return entry.Value;
            }

            Assert.Fail("Missing table " + code);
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
    }
}
