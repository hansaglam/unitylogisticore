using System;

namespace LogistiCore.Backend
{
    /// <summary>How an ad ended for the player.</summary>
    public enum RewardedAdEnd
    {
        /// <summary>Watched to its end. That alone gives nothing: the server waits for the ad network's own signed word.</summary>
        Watched = 0,

        /// <summary>Closed early.</summary>
        Stopped = 1,
        Failed = 2
    }

    /// <summary>
    /// The ad network as the game sees it: an ad that is loaded or not, and showing it. The real one is AdMobFront (phone
    /// builds, once its launch switch is on); the Editor has a pretend one for the local emulator. Without a registered front no
    /// ad button exists and getMyAdRewards is not read.
    /// </summary>
    public interface IRewardedAdFront
    {
        /// <summary>An ad can be shown now: this country allows it without a consent form, and one is loaded.</summary>
        bool Ready { get; }

        /// <summary><see cref="Ready"/> changed; always on the main thread.</summary>
        event Action Changed;

        /// <summary>The player may want an ad soon: load one. Called often; asks the network only when needed.</summary>
        void Prepare();

        /// <summary>
        /// Shows the ad with the server's one-time number as its custom data; false when it could not be opened.
        /// <paramref name="ended"/> comes once, on the main thread, after the ad's window closed.
        /// </summary>
        bool Show(string adRewardId, Action<RewardedAdEnd> ended);
    }

    /// <summary>The one ad front of this device; none until something registers it.</summary>
    public static class RewardedAdFronts
    {
        public static IRewardedAdFront Current { get; private set; }

        /// <summary>Another front, or the same one's <see cref="IRewardedAdFront.Ready"/>.</summary>
        public static event Action Changed;

        public static void Register(IRewardedAdFront front)
        {
            if (ReferenceEquals(Current, front))
                return;
            if (Current != null)
                Current.Changed -= Raise;
            Current = front;
            if (front != null)
                front.Changed += Raise;
            Raise();
        }

        static void Raise()
        {
            Changed?.Invoke();
        }

        internal static void ResetForTests()
        {
            if (Current != null)
                Current.Changed -= Raise;
            Current = null;
            Changed = null;
        }
    }
}
