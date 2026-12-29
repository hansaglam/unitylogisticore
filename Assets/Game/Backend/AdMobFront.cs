using System;
using System.Threading;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Google AdMob's rewarded ad (Google Mobile Ads Unity plugin 11.5.0), one loaded at a time. The server's one-time number
    /// goes with the ad as its custom data; the reward comes from Google's signed call to our server, never from here.
    /// <para>
    /// Privacy: no consent form and no tracking question ever opens. Google's consent check only says whether this player's
    /// country needs a form (Europe, the United Kingdom, Switzerland); there, or when the check fails, there are no ads and no
    /// ad buttons. Everywhere else only non-personalized ads are asked for. The library is started after that answer, and only
    /// when the player still has an ad to watch.
    /// </para>
    /// <para>Registered in a phone build once <see cref="ClientLaunchSwitches.RewardedAds"/> is on; never in the Editor.</para>
    /// </summary>
    public sealed class AdMobFront : IRewardedAdFront
    {
        enum Country { Unknown, Asking, Open, Closed }

        /// <summary>A loaded ad is good for an hour; a little less, so it never fails under the player's finger.</summary>
        const double FreshSeconds = 55d * 60d;
        const double FirstPause = 30d;
        const double LongestPause = 600d;

        readonly string _unit;
        readonly SynchronizationContext _main;
        Country _country;
        bool _starting;
        bool _started;
        bool _loading;
        bool _showing;
        RewardedAd _ad;
        double _loadedAt;
        double _quietUntil;
        int _failures;

        AdMobFront(string unit)
        {
            _unit = unit;
            _main = SynchronizationContext.Current;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            if (!Serves(ClientLaunchSwitches.RewardedAds, Application.platform))
                return;
            var unit = AdMobConfig.UnitFor(AdMobConfig.ReadLocal(), Application.platform == RuntimePlatform.IPhonePlayer, Debug.isDebugBuild);
            if (unit.Length > 0)
                RewardedAdFronts.Register(new AdMobFront(unit));
        }

        /// <summary>A phone build with the owner's switch on.</summary>
        internal static bool Serves(bool approved, RuntimePlatform platform)
        {
            return approved && (platform == RuntimePlatform.IPhonePlayer || platform == RuntimePlatform.Android);
        }

        public event Action Changed;

        static double Now => Time.realtimeSinceStartupAsDouble;

        public bool Ready => _ad != null && !_showing && Now - _loadedAt < FreshSeconds;

        public void Prepare()
        {
            if (_showing || Ready || Now < _quietUntil)
                return;
            switch (_country)
            {
                case Country.Unknown:
                    Ask();
                    break;
                case Country.Open when !_started:
                    Begin();
                    break;
                case Country.Open when !_loading:
                    Load();
                    break;
            }
        }

        /// <summary>Asks whether this country needs a consent form; none is ever opened.</summary>
        void Ask()
        {
            _country = Country.Asking;
            ConsentInformation.Update(new ConsentRequestParameters(), error =>
            {
                var failed = error != null;
                OnMain(() =>
                {
                    if (failed)
                    {
                        _country = Country.Unknown;
                        Pause();
                        return;
                    }

                    _country = ConsentInformation.ConsentStatus == ConsentStatus.NotRequired ? Country.Open : Country.Closed;
                    Prepare();
                });
            });
        }

        void Begin()
        {
            if (_starting)
                return;
            _starting = true;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.DisableSDKCrashReporting();
            // The game (and its music) stands still under the ad, as Android does by itself.
            MobileAds.SetiOSAppPauseOnBackground(true);
            MobileAds.SetRequestConfiguration(new RequestConfiguration
            {
                MaxAdContentRating = MaxAdContentRating.G,
                PublisherPrivacyPersonalizationState = PublisherPrivacyPersonalizationState.Disabled,
                PublisherFirstPartyIdEnabled = false
            });
            MobileAds.Initialize(_ => OnMain(() =>
            {
                _started = true;
                Prepare();
            }));
        }

        void Load()
        {
            Drop();
            _loading = true;
            var request = new AdRequest();
            // Non-personalized, for the requests as well as for the library as a whole.
            request.Extras["npa"] = "1";
            RewardedAd.Load(_unit, request, (ad, error) =>
            {
                // 11.5.0: the error object must not be kept; whether there is one is all that is needed.
                var failed = error != null || ad == null;
                OnMain(() =>
                {
                    _loading = false;
                    if (failed)
                    {
                        Pause();
                        return;
                    }

                    _failures = 0;
                    _ad = ad;
                    _loadedAt = Now;
                    Changed?.Invoke();
                });
            });
        }

        /// <summary>No ad or no network: the next try waits longer each time.</summary>
        void Pause()
        {
            _quietUntil = Now + Math.Min(LongestPause, FirstPause * (1 << Math.Min(_failures, 5)));
            _failures++;
        }

        public bool Show(string adRewardId, Action<RewardedAdEnd> ended)
        {
            if (!Ready || !_ad.CanShowAd())
            {
                Drop();
                Prepare();
                return false;
            }

            var ad = _ad;
            var watched = false;
            var over = false;
            void Over(RewardedAdEnd end)
            {
                if (over)
                    return;
                over = true;
                _showing = false;
                Drop();
                Changed?.Invoke();
                ended(end);
            }

            _showing = true;
            ad.SetServerSideVerificationOptions(new ServerSideVerificationOptions { CustomData = adRewardId });
            ad.OnAdFullScreenContentFailed += _ => OnMain(() => Over(RewardedAdEnd.Failed));
            ad.OnAdFullScreenContentClosed += () => OnMain(() => Over(watched ? RewardedAdEnd.Watched : RewardedAdEnd.Stopped));
            ad.Show(_ => watched = true);
            return true;
        }

        void Drop()
        {
            if (_ad == null)
                return;
            _ad.Destroy();
            _ad = null;
        }

        void OnMain(Action act)
        {
            _main.Post(_ => act(), null);
        }
    }
}
