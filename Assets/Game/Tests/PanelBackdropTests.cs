using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ9 (owner, 21 Dec): full-screen panels and dialogs have a dark, opaque background (the palette's screen
    /// ground, <see cref="OverlayWidgets.PanelBackdrop"/>), so the map and its city names never show through, and an
    /// open panel draws above the city labels even after the label layer brings a name to the front or a map name
    /// layer attaches late. The first-run guide keeps its see-through dim (it points at a tab).
    /// One design pattern (owner, 21 Dec) changed Settings alone: it is a bordered card on a dark scrim that lets the
    /// map show faintly; the card itself is opaque (see SettingsCardTests).
    /// </summary>
    public sealed class PanelBackdropTests
    {
        GameObject _root;
        MapCommandShell _shell;
        RectTransform _cityLabels;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            // As in the map scene: the city labels' root first on the canvas, then the shell, then the overlays.
            _root = new GameObject("PanelRoot", typeof(RectTransform), typeof(Canvas));
            _cityLabels = (RectTransform)new GameObject("CityLabels", typeof(RectTransform)).transform;
            _cityLabels.SetParent(_root.transform, false);
            for (var i = 0; i < 3; i++)
                new GameObject("Plate_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).transform.SetParent(_cityLabels, false);
            var shell = new GameObject("CommandShell", typeof(RectTransform));
            shell.transform.SetParent(_root.transform, false);
            _shell = shell.AddComponent<MapCommandShell>();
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
        public void PanelBackdrop_IsThePalettesOpaqueGround()
        {
            Assert.AreEqual(1f, OverlayWidgets.PanelBackdrop.a, "opaque");
            Assert.AreEqual(MapHudPalette.Ground, OverlayWidgets.PanelBackdrop, "an existing palette colour, not a new one");
            Assert.Less(Luminance(OverlayWidgets.PanelBackdrop), 0.1f, "dark");
            Assert.Less(OverlayWidgets.Dim.a, 1f, "the guide's dim stays see-through");
        }

        [Test]
        public void FullScreenPanels_HaveTheOpaqueDarkBackground()
        {
            var root = (RectTransform)_root.transform;
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            // Owner, 21 Dec: Settings' full-screen ground became a see-through scrim around an opaque card.
            Assert.AreEqual(OverlayWidgets.Dim, settings.GetComponent<Image>().color, "Settings scrim");
            Assert.Less(settings.GetComponent<Image>().color.a, 1f, "the map shows faintly around Settings");
            Assert.AreEqual(1f, settings.CardFillImage.color.a, 1e-4f, "the Settings card is opaque");
            Expect(settings.AccountDelete().GetComponent<Image>(), "Delete account dialog");
            Expect(SignInBackdrop(settings), "Sign-in dialog");

            var reward = RewardOverlay.Attach(root);
            Assert.IsTrue(reward.Show(RewardMoment.LevelUp(3, null)));
            Expect(reward.GetComponent<Image>(), "Reward popup");
            reward.Close();

            Expect(Blocker(DailyPanel.Attach(root, null).transform, "DailyBlocker"), "Daily screen");
            Expect(Blocker(MapSoonPanel.Attach(_shell).transform, "SoonBlocker"), "Coming soon panel");
            Expect(Blocker(MapManagementPanel.Attach(_shell).transform, "ManagementBlocker"), "Jobs/Fleet management panel");
            Expect(Blocker(MapContractResultView.Attach(_shell).transform, "DeliveryResultBlocker"), "Delivery result");
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void OpenPanels_DrawAboveTheCityLabels_AfterTheLabelsMove(float width, float height)
        {
            var root = (RectTransform)_root.transform;
            var safe = new Rect(0f, 0f, width, height);
            var bar = _shell.AttachTabBar(root);
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            var dialog = settings.AccountDelete();
            var reward = RewardOverlay.Attach(root);
            Assert.IsTrue(reward.Show(RewardMoment.LevelUp(3, null)));

            // The label layer brings a name to the front, a map name layer attaches late, everything lays out again.
            _cityLabels.GetChild(0).SetAsLastSibling();
            var country = new GameObject("CountryLabels", typeof(RectTransform)).transform;
            country.SetParent(root, false);
            MapCommandShell.KeepUnderShell(country);
            _shell.Apply(width, height, safe);
            bar.Apply(width, height, safe);

            var labels = _cityLabels.GetSiblingIndex();
            Assert.Less(labels, _shell.transform.GetSiblingIndex(), "the shell's panels (jobs, fleet, results) above the city names");
            Assert.Less(labels, settings.transform.GetSiblingIndex(), "Settings above the city names");
            Assert.Less(labels, dialog.transform.GetSiblingIndex(), "the delete dialog above the city names");
            Assert.Less(labels, reward.transform.GetSiblingIndex(), "the popup above the city names");
            Assert.Less(country.GetSiblingIndex(), settings.transform.GetSiblingIndex(), "a late name layer under Settings");
            Assert.AreSame(_cityLabels, _cityLabels.GetChild(0).parent, "a name moves only inside its layer");
            reward.Close();
        }

        static Image SignInBackdrop(AppSettingsPanel settings)
        {
            // The sign-in flag is off, so Settings does not open it: build it where it would open, without opening
            // it (no authenticator is asked), to read its background.
            var panel = AccountOverlay.FindOrCreate<AccountSignInPanel>(settings.transform, AccountSignInPanel.ObjectName);
            panel.SetOpen(false);
            return panel.GetComponent<Image>();
        }

        static Image Blocker(Transform panel, string name)
        {
            var blocker = panel.Find(name);
            Assert.IsNotNull(blocker, name);
            return blocker.GetComponent<Image>();
        }

        static void Expect(Image background, string panel)
        {
            Assert.IsNotNull(background, panel);
            Assert.AreEqual(1f, background.color.a, 1e-4f, panel + " background is opaque");
            Assert.AreEqual(OverlayWidgets.PanelBackdrop, background.color, panel + " background is the dark ground");
        }

        static float Luminance(Color color)
        {
            return 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
        }
    }
}
