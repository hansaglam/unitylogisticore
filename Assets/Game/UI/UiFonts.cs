using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The game's typeface: Barlow Regular and SemiBold (SIL OFL 1.1, docs/assets-lisanslar.md), loaded once from
    /// Resources/Fonts. Heavy text takes the SemiBold file with the Normal style; Unity's Bold style would
    /// fake the weight. A missing file falls back to the built-in font so text never disappears.
    /// </summary>
    public static class UiFonts
    {
        internal const string RegularPath = "Fonts/Barlow-Regular";
        internal const string SemiBoldPath = "Fonts/Barlow-SemiBold";

        static Font _regular;
        static Font _semiBold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _regular = null;
            _semiBold = null;
        }

        public static Font Regular
        {
            get
            {
                if (_regular == null)
                    _regular = Load(RegularPath);
                return _regular;
            }
        }

        public static Font SemiBold
        {
            get
            {
                if (_semiBold == null)
                    _semiBold = Load(SemiBoldPath);
                return _semiBold;
            }
        }

        public static Font For(bool semiBold)
        {
            return semiBold ? SemiBold : Regular;
        }

        static Font Load(string path)
        {
            var font = Resources.Load<Font>(path);
            return font != null ? font : ShellWidgets.Builtin();
        }
    }
}
