using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace LogistiCore.Tests
{
    /// <summary>
    /// In edit mode Unity Localization does not run the startup locale selectors: the selected locale is the
    /// Editor's "Localization Scene Controls" choice, which is empty on a fresh Editor. LocaleService then never
    /// becomes ready and every localized test reads empty copy. Select the project locale for the run when the
    /// Editor has none, and put the Editor's own choice back afterwards.
    /// </summary>
    [SetUpFixture]
    public class EditModeLocaleSetUp
    {
        Locale _previous;
        bool _changed;

        [OneTimeSetUp]
        public void SelectProjectLocale()
        {
            if (Application.isPlaying || !LocalizationSettings.HasSettings)
                return;

            LocalizationSettings.InitializationOperation.WaitForCompletion();
            _previous = LocalizationSettings.SelectedLocale;
            if (_previous != null)
                return;

            var locale = LocalizationSettings.ProjectLocale;
            if (locale == null)
                return;

            LocalizationSettings.SelectedLocale = locale;
            _changed = true;
        }

        [OneTimeTearDown]
        public void RestoreEditorLocale()
        {
            if (_changed)
                LocalizationSettings.SelectedLocale = _previous;
        }
    }
}
