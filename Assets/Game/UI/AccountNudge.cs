using LogistiCore.Backend;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// One reminder to a guest whose company has become worth keeping (27 Dec; players of the genre lose their companies
    /// with their phones): after the second truck, or level 4, the sign-in card opens once, on the calm map, saying that a
    /// guest's company lives on this phone only. Closing it is the last word: it never comes again. A guest who buys is told
    /// before the purchase (<see cref="MapPackGuestDialog"/>), and Settings keeps the way in.
    /// </summary>
    internal static class AccountNudge
    {
        const string Key = "lc.account.nudge";
        public const int Trucks = 2;
        public const int Level = 4;

        public static bool Shown => PlayerPrefs.GetInt(Key, 0) != 0;

        /// <summary>Pure: is it time? A company that is worth keeping, a guest, and a way to link on this phone.</summary>
        public static bool Due(bool feature, bool shown, int trucks, int level, bool guest, bool canLink)
        {
            return feature && !shown && guest && canLink && (trucks >= Trucks || level >= Level);
        }

        public static void MarkShown()
        {
            PlayerPrefs.SetInt(Key, 1);
            PlayerPrefs.Save();
        }

        /// <summary>A new company on this device gets its own reminder.</summary>
        public static void Forget() => PlayerPrefs.DeleteKey(Key);

        internal static void ResetForTests() => Forget();

        /// <summary>The company's trucks as the backend lists them; none from a sample or the demo.</summary>
        internal static int OwnTrucks()
        {
            var fleet = MapFleetStore.Current;
            if (fleet.Synthetic || fleet.Assets == null)
                return 0;
            var trucks = 0;
            for (var i = 0; i < fleet.Assets.Length; i++)
            {
                if (fleet.Assets[i].Kind == MapFleetKind.Truck)
                    trucks++;
            }

            return trucks;
        }

        internal static bool CanLink(IAccountAuthenticator account)
        {
            return account.IsAvailable(AccountProvider.Apple) || account.IsAvailable(AccountProvider.Google);
        }
    }
}
