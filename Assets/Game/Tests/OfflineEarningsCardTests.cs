using System.Collections;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>The earnings card and the Facility's button on a phone, in the three languages.</summary>
    public sealed class OfflineEarningsCardTests
    {
        const float W = 844f;
        const float H = 390f;
        Scene _scene;
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            ClientJobsRuntime.ResetForTests();
            _scene = TestScenes.NewAdditive();
        }

        [TearDown]
        public void TearDown()
        {
            LocaleService.TrySelect(LocaleCodes.English);
            ClientJobsRuntime.ResetForTests();
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        [UnityTest]
        public IEnumerator Card_Fits_InEveryLanguage([Values("en", "tr", "de")] string code)
        {
            MapSceneSetup.EnsureLocalization();
            LocaleService.TrySelect(code);
            for (var i = 0; i < 300 && FacilityHud.Lookup(OpsContent.Table, OpsContent.OfflineTitle).Length == 0; i++)
                yield return null;

            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            OfflineEarnings.ShowFullDemoForTests();
            var card = OfflineEarningsCard.Open((RectTransform)_root.transform);
            card.Fit(W, H);
            card.Paint();
            var scale = MapHudLayout.CanvasScale(W, H);
            Assert.LessOrEqual(card.CardRect.rect.height * scale, H - 16f, "inside the screen");
            foreach (var text in card.Texts)
            {
                if (text.text.Length == 0)
                    continue;
                Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 0.5f, code + " " + text.name + ": " + text.text);
                StringAssert.DoesNotContain("ops.", text.text);
            }

            // Name and value share a line and never touch.
            for (var i = 0; i < 5; i++)
            {
                var name = card.CardRect.Find("Name" + i).GetComponent<Text>();
                var value = card.CardRect.Find("Value" + i).GetComponent<Text>();
                Assert.Less(name.preferredWidth + value.preferredWidth, name.rectTransform.rect.width - 4f, code + " row " + i);
            }

            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.OfflineFullManager), card.NoteText);
            Assert.IsEmpty(card.RowText(2), "nothing saved before: no row");
            // Edit mode sends no OnEnable, so the card's own subscription is made here.
            OfflineEarnings.Collected += card.OnCollected;
            var before = card.AmountText;
            card.CollectButton.onClick.Invoke();
            Assert.AreEqual(before, card.AmountText);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.OfflineCollected), card.TitleText);
            Assert.AreEqual(0, OfflineEarnings.Commands);
            card.Tick(OfflineEarningsCard.PaidSeconds + 0.1f);
            Assert.IsFalse(OfflineEarningsCard.AnyOpen);
        }

        [UnityTest]
        public IEnumerator Button_IsClearOfTheOthers_AndAsksForStaffWithoutAny([Values("en", "tr", "de")] string code)
        {
            MapSceneSetup.EnsureLocalization();
            LocaleService.TrySelect(code);
            for (var i = 0; i < 300 && FacilityHud.Lookup(OpsContent.Table, OpsContent.OfflineOpen).Length == 0; i++)
                yield return null;

            var shell = FacilityShell.Ensure(_scene);
            shell.BuildIfNeeded();
            shell.BindSourceIfUnbound();
            var safe = new Rect(47f, 21f, 750f, 369f);
            shell.Apply(W, H, safe);
            var button = shell.EarningsButton;
            button.Sync(false);
            Assert.IsFalse(button.Visible, "staff, nothing to collect: no button");

            OfflineEarnings.BeginDemo(false);
            Assert.IsFalse(OfflineEarnings.CardDue, "the Facility's demo opens no card by itself");
            button.Sync(false);
            Check(shell, safe, code);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.OfflineOpen), button.Text);
            button.Sync(true);
            Assert.IsFalse(button.Visible, "gives way to an open panel");

            OfflineEarnings.TryClaim();
            var demo = shell.StaffPanel.Source;
            demo.TryGetRoster(out var roster);
            foreach (var employee in roster.Employees)
                demo.Fire(employee.StaffId, null);
            button.Sync(false);
            Check(shell, safe, code);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.OfflineNoStaff), button.Text);
            button.Button.onClick.Invoke();
            Assert.IsTrue(shell.StaffPanel.IsOpen);
        }

        static void Check(FacilityShell shell, Rect safe, string code)
        {
            var button = shell.EarningsButton;
            Assert.IsTrue(button.Visible, code);
            var rect = button.ScreenRect;
            Assert.IsFalse(rect.Overlaps(shell.StaffPanel.Metrics.Entry), code + " staff");
            Assert.IsFalse(rect.Overlaps(shell.BuildPanel.Metrics.Entry), code + " build");
            Assert.GreaterOrEqual(rect.xMin, safe.xMin, code);
            var label = button.Button.GetComponentInChildren<Text>();
            Assert.Less(label.preferredWidth * shell.StaffPanel.Metrics.CanvasScale, rect.width - 20f, code + ": " + label.text);
        }
    }
}
