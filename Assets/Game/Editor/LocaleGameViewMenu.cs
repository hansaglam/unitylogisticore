using UnityEditor;
using UnityEditor.Localization;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// The Localization package draws a locale dropdown over the top-right of the Game view in Play mode.
    /// It overlapped the game's top bar, and language now lives in the in-game Settings panel, so the
    /// dropdown is turned off once per machine. Re-enable it any time in
    /// Preferences > Localization > Locale Menu In Game View; this does not switch it off again.
    /// </summary>
    [InitializeOnLoad]
    static class LocaleGameViewMenu
    {
        const string DoneKey = "LogistiCore.LocaleGameViewMenuHidden.v1";

        static LocaleGameViewMenu()
        {
            if (EditorPrefs.GetBool(DoneKey, false))
                return;

            LocalizationEditorSettings.ShowLocaleMenuInGameView = false;
            EditorPrefs.SetBool(DoneKey, true);
        }
    }
}
