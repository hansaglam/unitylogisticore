using System.Collections;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The language buttons in the running game (27 Dec): the new language's tables load after the tap, and the account
    /// rows, the notifications row and the map's line kept the old language's words until the panel was opened again.
    /// Edit mode loads the tables at once, so only play mode shows it.
    /// </summary>
    public sealed class SettingsLanguagePlayModeTests
    {
        [UnityTearDown]
        public IEnumerator BackToEnglish()
        {
            LocaleService.TrySelect(LocaleCodes.English);
            for (var i = 0; i < 300 && LocaleService.LoadedCode(ShellContent.Table) != LocaleCodes.English; i++)
                yield return null;
        }

        [UnityTest]
        public IEnumerator Choosing_ALanguage_RewritesEveryRowOfTheOpenPanel()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            for (var i = 0; i < 300 && LocaleService.LoadedCode(ShellContent.Table).Length == 0; i++)
                yield return null;
            yield return null;
            var shell = MapCommandShell.Attach(SceneManager.GetActiveScene());
            Assert.IsNotNull(shell);
            var panel = AppSettingsPanel.FindOrCreate(shell.transform);
            panel.SetOpen(true);
            yield return null;
            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var want in new[] { (2, "Konto", "Benachrichtigungen"), (1, "Hesap", "Bildirimler"), (0, "Account", "Notifications") })
                {
                    panel.Choose(want.Item1);
                    for (var i = 0; i < 120; i++)
                        yield return null;
                    Assert.AreEqual(want.Item2, panel.AccountSectionText, "the account column's name, pass " + pass);
                    Assert.AreEqual(want.Item3, panel.NotifyLabelText, "the notifications row, pass " + pass);
                }
            }

            panel.SetOpen(false);
        }
    }
}
