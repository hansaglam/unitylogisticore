using LogistiCore.Facility;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The interface sounds (<see cref="UiSoundPlayer"/>), the music (<see cref="UiMusic"/>), the mix rules
    /// (<see cref="UiSoundMix"/>), vibration (<see cref="UiHaptics"/>) and the shipped bank: silence at volume 0,
    /// the throttled count-up tick, fewer voices on Low, the music ducking under the level-up jingle, pause, and no
    /// allocation while playing. 15 Dec: every tab plays the one fixed tab-switch clip and nothing else (no panel
    /// open/close, no click), chrome sounds share one voice and never overlap (priority inside the window), and a
    /// reward sound of the same tap wins over chrome.
    /// </summary>
    public sealed class UiSoundTests
    {
        sealed class EffectsPreferences : IFacilityEffectsPreferences
        {
            public int Value;

            public bool TryRead(out int value)
            {
                value = Value;
                return true;
            }

            public void Write(int value)
            {
                Value = value;
            }

            public void Clear()
            {
            }
        }

        sealed class FakeHaptics : IHapticsDevice
        {
            public bool Has = true;
            public int Pulses;

            public bool Supported => Has;

            public void Pulse(UiHapticMoment moment)
            {
                Pulses++;
            }
        }

        GameObject _root;
        UiSoundBank _bank;
        AudioPreferencesTests.MemoryStore _store;
        AudioPreferences _preferences;
        EffectsPreferences _effects;
        AudioClip _short;
        AudioClip _jingle;
        AudioClip _track;

        [SetUp]
        public void SetUp()
        {
            UiMusic.ResumePoint = default;
            _short = AudioClip.Create("short", 4410, 1, 44100, false);
            _jingle = AudioClip.Create("jingle", 44100, 1, 44100, false);
            _track = AudioClip.Create("track", 441000, 1, 44100, false);
            _bank = ScriptableObject.CreateInstance<UiSoundBank>();
            for (var cue = 0; cue < UiSoundMix.CueCount; cue++)
                _bank.Set((UiSoundCue)cue, _short, _short, _short);
            _bank.Set(UiSoundCue.LevelUp, _jingle);
            _bank.SetMusic(_track);
            _store = new AudioPreferencesTests.MemoryStore();
            _preferences = new AudioPreferences(_store);
            _effects = new EffectsPreferences { Value = (int)FacilityEffectsQuality.High };
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            Object.DestroyImmediate(_bank);
            Object.DestroyImmediate(_short);
            Object.DestroyImmediate(_jingle);
            Object.DestroyImmediate(_track);
            UiMusic.ResumePoint = default;
        }

        UiSoundPlayer Player()
        {
            _root = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
            var player = UiSoundPlayer.Attach(_root.transform);
            player.UseBank(_bank);
            player.UsePreferences(_preferences);
            player.EffectsSettings = new FacilityEffectsSettings(_effects, new FacilityDeviceCapability(8000, 8, 50));
            player.SkipSettle();
            return player;
        }

        /// <summary>Runs the music long enough for its fade-in to finish (a step is clamped to a quarter second).</summary>
        static void Settle(UiMusic music)
        {
            for (var i = 0; i < 20; i++)
                music.Step(0.1f);
        }

        static int PlayingVoices(UiSoundPlayer player)
        {
            var count = 0;
            for (var i = 0; i < UiSoundMix.HighVoices; i++)
            {
                if (player.VoiceCue(i) >= 0)
                    count++;
            }

            return count;
        }

        [Test]
        public void Attach_IsOnePerCanvas_AndForFindsItFromAChild()
        {
            var player = Player();
            Assert.AreSame(player, UiSoundPlayer.Attach(_root.transform));
            var child = new GameObject("Child", typeof(RectTransform));
            child.transform.SetParent(_root.transform, false);
            Assert.AreSame(player, UiSoundPlayer.For(child.transform));
            Assert.AreSame(player, UiSoundPlayer.Find(child.transform));
            Assert.AreEqual(UiSoundPlayer.ObjectName, player.name);
            Assert.AreEqual(UiSoundMix.HighVoices + 2, player.GetComponents<AudioSource>().Length, "the reward pool, the chrome voice and the jingle voice");
            foreach (var source in player.GetComponents<AudioSource>())
            {
                Assert.IsFalse(source.playOnAwake);
                Assert.AreEqual(0f, source.spatialBlend, "2D interface sound");
            }
        }

        [Test]
        public void For_DoesNotCreateAPlayerOutsidePlayMode()
        {
            _root = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
            Assert.IsNull(UiSoundPlayer.For(_root.transform));
            Assert.IsNull(_root.transform.Find(UiSoundPlayer.ObjectName));
            Assert.IsFalse(UiSoundPlayer.Play(_root.transform, UiSoundCue.Click));
        }

        [Test]
        public void Play_SetsTheCueClipAtItsVolume()
        {
            var player = Player();
            _preferences.SetSfxVolume(0.5f);
            Assert.IsTrue(player.Play(UiSoundCue.CoinsLand, 10f, 1));
            var voice = player.Voice(0);
            Assert.AreSame(_short, voice.clip);
            Assert.AreEqual(UiSoundMix.Gain(UiSoundCue.CoinsLand) * 0.5f, voice.volume, 0.0001f);
            Assert.AreEqual((int)UiSoundCue.CoinsLand, player.VoiceCue(0));
        }

        [Test]
        public void EffectsVolumeZero_PlaysNothing()
        {
            var player = Player();
            _preferences.SetSfxVolume(0f);
            for (var cue = 0; cue < UiSoundMix.CueCount; cue++)
                Assert.IsFalse(player.Play((UiSoundCue)cue, 10f + cue, cue), ((UiSoundCue)cue).ToString());
            Assert.AreEqual(0, PlayingVoices(player));
            Assert.IsNull(player.JingleSource.clip, "the jingle did not start either");
        }

        [Test]
        public void CountTick_IsThrottled()
        {
            var player = Player();
            Assert.IsTrue(player.Play(UiSoundCue.CountTick, 1f, 1));
            Assert.IsFalse(player.Play(UiSoundCue.CountTick, 1.03f, 2), "inside the gap");
            Assert.IsFalse(player.Play(UiSoundCue.CountTick, 1.07f, 3));
            Assert.IsTrue(player.Play(UiSoundCue.CountTick, 1f + UiSoundMix.MinGap(UiSoundCue.CountTick), 4));

            // At most about 13 ticks a second however often the number changes.
            var played = 0;
            for (var frame = 0; frame < 60; frame++)
            {
                if (player.Play(UiSoundCue.CountTick, 5f + frame / 60f, 100 + frame))
                    played++;
            }

            Assert.LessOrEqual(played, Mathf.CeilToInt(1f / UiSoundMix.MinGap(UiSoundCue.CountTick)));
            Assert.GreaterOrEqual(played, 10);
        }

        [Test]
        public void Chrome_PlaysOnOneVoice_NeverTwoAtOnce()
        {
            var player = Player();
            var time = 1f;
            for (var cue = 0; cue < UiSoundMix.CueCount; cue++)
            {
                if (!UiSoundMix.IsChrome((UiSoundCue)cue))
                    continue;
                time += 1f;
                Assert.IsTrue(player.Play((UiSoundCue)cue, time, (int)(time * 10f)), ((UiSoundCue)cue).ToString());
                Assert.AreEqual((UiSoundCue)cue, player.ChromeCue);
                Assert.AreEqual(UiSoundMix.Gain((UiSoundCue)cue), player.ChromeSource.volume, 0.0001f);
            }

            Assert.AreEqual(0, PlayingVoices(player), "chrome never takes a reward voice");
            Assert.AreEqual(UiSoundMix.HighVoices + 2, player.GetComponents<AudioSource>().Length, "still one chrome voice");
        }

        [Test]
        public void Chrome_InsideTheWindow_HigherOrSameCuts_LowerIsSkipped()
        {
            var player = Player();
            Assert.IsTrue(player.Play(UiSoundCue.Click, 1f, 7));
            Assert.IsTrue(player.Play(UiSoundCue.PanelClose, 1f, 7), "the panel sound cuts the click");
            Assert.AreEqual(UiSoundCue.PanelClose, player.ChromeCue);
            Assert.IsFalse(player.Play(UiSoundCue.Click, 1.1f, 8), "a click right after a panel sound is skipped");
            Assert.IsTrue(player.Play(UiSoundCue.Back, 1.12f, 9), "back outranks the panel sound and cuts it");
            Assert.IsFalse(player.Play(UiSoundCue.PanelOpen, 1.14f, 10), "a panel sound after back is skipped");
            Assert.AreEqual(UiSoundCue.Back, player.ChromeCue);

            // Same priority inside the window: the newer cuts the older (one voice, so still no stacking).
            Assert.IsTrue(player.Play(UiSoundCue.Click, 3f, 20));
            Assert.IsTrue(player.Play(UiSoundCue.Click, 3.1f, 21));
            Assert.AreEqual(UiSoundCue.Click, player.ChromeCue);

            // After the window anything takes the voice again.
            var after = 3.1f + UiSoundMix.ChromeWindowSeconds + 0.01f;
            Assert.IsTrue(player.Play(UiSoundCue.TabSwitch, after, 30));
            Assert.IsTrue(player.Play(UiSoundCue.Click, after + UiSoundMix.ChromeWindowSeconds + 0.01f, 31), "outside the window");
            Assert.IsTrue(player.Play(UiSoundCue.CoinsLand, 50f, 40), "reward sounds are not chrome");
        }

        [Test]
        public void TabSwitch_HoldsBackPanelOpenCloseAndClick_ExactlyOneSound()
        {
            var player = Player();
            var before = player.Plays;
            // The in-map tab path (World Map, Contracts, Fleet): the tab sound first, then the panels it toggles.
            Assert.IsTrue(player.Play(UiSoundCue.TabSwitch, 5f, 50));
            Assert.IsFalse(player.Play(UiSoundCue.PanelClose, 5f, 50), "the old module closing");
            Assert.IsFalse(player.Play(UiSoundCue.PanelOpen, 5f, 50), "the new module opening");
            Assert.IsFalse(player.Play(UiSoundCue.PanelOpen, 5.05f, 51), "the panel fading in a frame later");
            Assert.IsFalse(player.Play(UiSoundCue.Click, 5.06f, 52), "a click on the tab button");
            Assert.IsFalse(player.Play(UiSoundCue.Select, 5.07f, 53));
            Assert.AreEqual(before + 1, player.Plays, "exactly one sound for the tab switch");
            Assert.AreEqual(UiSoundCue.TabSwitch, player.ChromeCue);
            Assert.IsTrue(player.ChromeLive);

            // Panels first (the other order), then the tab sound: it still ends as the one tab sound.
            Assert.IsTrue(player.Play(UiSoundCue.PanelClose, 10f, 100));
            Assert.IsTrue(player.Play(UiSoundCue.TabSwitch, 10f, 100), "the tab sound cuts the panel sound on the one voice");
            Assert.AreEqual(UiSoundCue.TabSwitch, player.ChromeCue);
        }

        [Test]
        public void TabSwitch_IsOneFixedClip_NoVariation()
        {
            var other = AudioClip.Create("other", 4410, 1, 44100, false);
            try
            {
                // Even a bank with several clips for the tab gives the first one only.
                _bank.Set(UiSoundCue.TabSwitch, _short, other, other);
                Assert.AreEqual(1, _bank.Count(UiSoundCue.TabSwitch));
                var player = Player();
                for (var i = 0; i < 8; i++)
                {
                    Assert.IsTrue(player.Play(UiSoundCue.TabSwitch, 1f + i, 10 + i));
                    Assert.AreSame(_short, player.ChromeSource.clip, "tap " + i);
                }
            }
            finally
            {
                Object.DestroyImmediate(other);
            }

            var shipped = Resources.Load<UiSoundBank>(UiSoundBank.ResourcePath);
            Assert.AreEqual(1, shipped.Count(UiSoundCue.TabSwitch));
            Assert.AreSame(shipped.Clip(UiSoundCue.TabSwitch, 0), shipped.Clip(UiSoundCue.TabSwitch, 5));
        }

        [Test]
        public void EveryTab_UsesTheTabSwitchCue_AndPlaysItOnTheRightScreen()
        {
            var tabs = AppNavigation.Tabs;
            Assert.AreEqual(6, tabs.Length);
            foreach (var tab in tabs)
                Assert.AreEqual(UiSoundCue.TabSwitch, AppTabBar.TabCue(tab), tab.ToString());

            try
            {
                AppNavigation.SceneAvailableOverride = name => name == AppNavigation.FacilitySceneName;
                // On the map: World Map, Contracts, Fleet and Shop stay (their panels open here), so the sound plays here;
                // Facility and Company load their scene, which plays it as it starts.
                Assert.IsTrue(AppTabBar.TabSoundHere(AppTab.WorldMap, AppNavigation.MapSceneName));
                Assert.IsTrue(AppTabBar.TabSoundHere(AppTab.Contracts, AppNavigation.MapSceneName));
                Assert.IsTrue(AppTabBar.TabSoundHere(AppTab.Fleet, AppNavigation.MapSceneName));
                Assert.IsTrue(AppTabBar.TabSoundHere(AppTab.Shop, AppNavigation.MapSceneName));
                Assert.IsFalse(AppTabBar.TabSoundHere(AppTab.Facility, AppNavigation.MapSceneName));
                Assert.IsFalse(AppTabBar.TabSoundHere(AppTab.Company, AppNavigation.MapSceneName));
                // On the Facility and Company screens only their own tab stays.
                Assert.IsTrue(AppTabBar.TabSoundHere(AppTab.Facility, AppNavigation.FacilitySceneName));
                Assert.IsFalse(AppTabBar.TabSoundHere(AppTab.Fleet, AppNavigation.FacilitySceneName));
                Assert.IsTrue(AppTabBar.TabSoundHere(AppTab.Company, AppNavigation.CompanySceneName));
                Assert.IsFalse(AppTabBar.TabSoundHere(AppTab.Contracts, AppNavigation.CompanySceneName));
                Assert.IsFalse(AppTabBar.TabSoundHere(AppTab.WorldMap, null));

                // Without the Facility scene its tab opens the warehouse panel on the map: played here.
                AppNavigation.SceneAvailableOverride = _ => false;
                Assert.IsTrue(AppTabBar.TabSoundHere(AppTab.Facility, AppNavigation.MapSceneName));
            }
            finally
            {
                AppNavigation.SceneAvailableOverride = null;
            }
        }

        [Test]
        public void TabButtons_KeepThePressFeel_ButNeverClick()
        {
            _root = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
            var bar = AppTabBar.Attach((RectTransform)_root.transform);
            Assert.IsNotNull(bar);
            foreach (var tab in AppNavigation.Tabs)
            {
                var button = bar.TabButton(tab);
                Assert.IsNotNull(button, tab.ToString());
                var feel = button.GetComponent<UiPressFeel>();
                Assert.IsNotNull(feel, tab + " has the press feel");
                Assert.IsTrue(feel.Silenced, tab.ToString());
                Assert.IsFalse(feel.Skipped, tab + " still shrinks when pressed");
                Assert.IsNull(feel.TapCue(), tab + " plays no click on top of the tab sound");
            }

            // The sweep that gives every other button its click leaves the tabs silent.
            var buffer = new System.Collections.Generic.List<UnityEngine.UI.Button>();
            UiPressFeel.AttachAll(_root.transform, buffer);
            Assert.IsNull(bar.TabButton(AppTab.Fleet).GetComponent<UiPressFeel>().TapCue());
        }

        [Test]
        public void RewardOfTheSameTap_CutsTheChromeSound_AndHoldsChromeBack()
        {
            var player = Player();
            Assert.IsTrue(player.Play(UiSoundCue.Click, 2f, 20), "the claim button's click");
            Assert.IsTrue(player.Play(UiSoundCue.DailyClaim, 2f, 20), "the claim sound");
            Assert.IsFalse(player.ChromeLive, "the click is cut: the reward speaks for the tap");
            Assert.IsFalse(player.Play(UiSoundCue.Select, 2.05f, 21), "chrome right after the reward is skipped");
            Assert.IsTrue(player.Play(UiSoundCue.RewardPopup, 2.06f, 22), "reward sounds keep their own behaviour");

            Assert.IsTrue(player.Play(UiSoundCue.Back, 5f, 50));
            Assert.IsTrue(player.Play(UiSoundCue.CountTick, 5f, 50), "count ticks are not tap sounds");
            Assert.IsTrue(player.ChromeLive, "and do not touch chrome");
            Assert.IsTrue(player.Play(UiSoundCue.Click, 5f + UiSoundMix.ChromeWindowSeconds + 0.01f, 60), "later chrome plays again");

            Assert.IsTrue(UiSoundMix.IsTapReward(UiSoundCue.CoinsLand));
            Assert.IsTrue(UiSoundMix.IsTapReward(UiSoundCue.LevelUp));
            Assert.IsFalse(UiSoundMix.IsTapReward(UiSoundCue.CountTick));
            Assert.IsFalse(UiSoundMix.IsTapReward(UiSoundCue.Click));
        }

        [Test]
        public void ChromePriority_TabOverBackAndErrorOverPanelsOverClick()
        {
            Assert.Greater(UiSoundMix.ChromePriority(UiSoundCue.TabSwitch), UiSoundMix.ChromePriority(UiSoundCue.Back));
            Assert.AreEqual(UiSoundMix.ChromePriority(UiSoundCue.Back), UiSoundMix.ChromePriority(UiSoundCue.Error));
            Assert.Greater(UiSoundMix.ChromePriority(UiSoundCue.Error), UiSoundMix.ChromePriority(UiSoundCue.PanelOpen));
            Assert.AreEqual(UiSoundMix.ChromePriority(UiSoundCue.PanelOpen), UiSoundMix.ChromePriority(UiSoundCue.PanelClose));
            Assert.AreEqual(UiSoundMix.ChromePriority(UiSoundCue.PanelOpen), UiSoundMix.ChromePriority(UiSoundCue.Select));
            Assert.Greater(UiSoundMix.ChromePriority(UiSoundCue.Select), UiSoundMix.ChromePriority(UiSoundCue.Click));
            Assert.AreEqual(-1, UiSoundMix.ChromePriority(UiSoundCue.CoinsLand));
            Assert.IsTrue(UiSoundMix.ChromeWins(UiSoundCue.TabSwitch, UiSoundCue.PanelOpen));
            Assert.IsFalse(UiSoundMix.ChromeWins(UiSoundCue.PanelClose, UiSoundCue.TabSwitch));
            Assert.IsTrue(UiSoundMix.ChromeWins(UiSoundCue.Click, UiSoundCue.Click));
        }

        [Test]
        public void Low_UsesFewerVoices_AndNoCountTicks()
        {
            var player = Player();
            _effects.Value = (int)FacilityEffectsQuality.Low;
            Assert.IsFalse(player.Play(UiSoundCue.CountTick, 1f, 1));
            for (var i = 0; i < 12; i++)
                Assert.IsTrue(player.Play(UiSoundCue.CoinsLand, 2f + i, 10 + i));
            for (var i = UiSoundMix.LowVoices; i < UiSoundMix.HighVoices; i++)
                Assert.AreEqual(-1, player.VoiceCue(i), "voice " + i + " is not used on Low");
            Assert.AreEqual(UiSoundMix.LowVoices, UiSoundMix.Voices(FacilityEffectsQuality.Low));
            Assert.Less(UiSoundMix.Voices(FacilityEffectsQuality.Low), UiSoundMix.Voices(FacilityEffectsQuality.High));
        }

        [Test]
        public void LevelUp_PlaysOnTheJingleVoice_AndDucksTheMusic()
        {
            var player = Player();
            var music = player.StartMusic(AppTab.Facility);
            Assert.IsTrue(music.Playing);
            Settle(music);
            var full = music.Volume;
            Assert.AreEqual(UiSoundMix.MusicVolume(0.75f, UiSoundMix.FacilityMusic, 1f, 1f), full, 0.0001f);

            Assert.IsTrue(player.Play(UiSoundCue.LevelUp, 5f, 1));
            Assert.AreSame(_jingle, player.JingleSource.clip);
            Assert.AreSame(_jingle, player.Bank.LevelUpJingle);
            Assert.IsTrue(music.Ducking);

            music.Step(UiSoundMix.DuckAttackSeconds + 0.01f);
            Assert.AreEqual(full * UiSoundMix.DuckLevel, music.Volume, 0.0001f, "ducked under the jingle");
            music.Step(_jingle.length * 0.5f);
            Assert.AreEqual(full * UiSoundMix.DuckLevel, music.Volume, 0.0001f, "held while it plays");
            for (var i = 0; i < 20; i++)
                music.Step(0.1f);
            Assert.IsFalse(music.Ducking);
            Assert.AreEqual(full, music.Volume, 0.0001f, "back to full after the jingle");
        }

        [Test]
        public void Duck_DipsHoldsAndComesBack()
        {
            Assert.AreEqual(1f, UiSoundMix.Duck(0f, 1f), 0.0001f);
            Assert.AreEqual(UiSoundMix.DuckLevel, UiSoundMix.Duck(UiSoundMix.DuckAttackSeconds, 1f), 0.0001f);
            Assert.AreEqual(UiSoundMix.DuckLevel, UiSoundMix.Duck(UiSoundMix.DuckAttackSeconds + 0.99f, 1f), 0.0001f);
            var mid = UiSoundMix.Duck(UiSoundMix.DuckAttackSeconds + 1f + UiSoundMix.DuckReleaseSeconds * 0.5f, 1f);
            Assert.Greater(mid, UiSoundMix.DuckLevel);
            Assert.Less(mid, 1f);
            Assert.AreEqual(1f, UiSoundMix.Duck(UiSoundMix.DuckAttackSeconds + 1f + UiSoundMix.DuckReleaseSeconds, 1f), 0.0001f);
            Assert.IsTrue(UiSoundMix.DuckDone(UiSoundMix.DuckAttackSeconds + 1f + UiSoundMix.DuckReleaseSeconds + 0.001f, 1f));
            Assert.IsFalse(UiSoundMix.DuckDone(UiSoundMix.DuckAttackSeconds + 1f, 1f));
        }

        [Test]
        public void Music_IsLowerOnTheMapThanOnTheFacility_AndFadesIn()
        {
            Assert.Less(UiSoundMix.SceneMusic(AppTab.WorldMap), UiSoundMix.SceneMusic(AppTab.Facility));
            Assert.AreEqual(AppTab.Facility, AppMoments.ScreenTab("Facility"));
            Assert.AreEqual(AppTab.WorldMap, AppMoments.ScreenTab("WorldMapVerticalSlice"));
            Assert.AreEqual(AppTab.Company, AppMoments.ScreenTab("Company"));

            var player = Player();
            var music = player.StartMusic(AppTab.WorldMap);
            Assert.AreEqual(UiSoundMix.MapMusic, music.SceneLevel);
            Assert.AreEqual(0f, music.Volume, 0.0001f, "starts silent");
            music.Step(UiSoundMix.FadeInSeconds * 0.25f);
            Assert.Greater(music.Volume, 0f);
            Settle(music);
            Assert.AreEqual(UiSoundMix.MusicVolume(0.75f, UiSoundMix.MapMusic, 1f, 1f), music.Volume, 0.0001f);
            Assert.IsTrue(music.ActiveSource.loop, "a single track loops on one source");
            Assert.AreSame(_track, music.ActiveSource.clip);
        }

        [Test]
        public void MusicVolumeZero_IsSilentAndPausesTheStream()
        {
            var player = Player();
            var music = player.StartMusic(AppTab.Facility);
            Settle(music);
            Assert.Greater(music.Volume, 0f);

            _preferences.SetMusicVolume(0f);
            Assert.IsTrue(music.SilentPaused, "applied at once through the shared preferences");
            Assert.AreEqual(0f, music.Volume, 0.0001f);
            music.Step(1f);
            Assert.AreEqual(0f, music.Volume, 0.0001f);

            _preferences.SetMusicVolume(0.5f);
            Assert.IsFalse(music.SilentPaused);
            music.Step(0.1f);
            Assert.AreEqual(UiSoundMix.MusicVolume(0.5f, UiSoundMix.FacilityMusic, 1f, 1f), music.Volume, 0.0001f);
        }

        [Test]
        public void Music_SeesAChangeFromAnotherInstanceOnItsNextPoll()
        {
            var player = Player();
            var music = player.StartMusic(AppTab.Facility);
            music.Step(1f);
            new AudioPreferences(_store).SetMusicVolume(0f);
            Assert.IsFalse(music.SilentPaused, "another instance: not yet");
            for (var i = 0; i < 6; i++)
                music.Step(AudioPreferences.PollSeconds / 5f);
            Assert.IsTrue(music.SilentPaused, "within one poll");
        }

        [Test]
        public void AppPause_StopsTheMusicUntilItComesBack()
        {
            var player = Player();
            var music = player.StartMusic(AppTab.Facility);
            music.Step(1f);
            var before = music.Volume;
            music.SetAppPaused(true);
            Assert.IsTrue(music.AppPaused);
            music.Duck(1f);
            music.Step(0.2f);
            music.SetAppPaused(false);
            Assert.IsFalse(music.AppPaused);
            Assert.IsTrue(music.Playing);
            Assert.Greater(before, 0f);
        }

        [Test]
        public void Music_RemembersWhereItWasForTheNextScreen()
        {
            var player = Player();
            var music = player.StartMusic(AppTab.Facility);
            Assert.IsTrue(music.Playing);
            music.Stop();
            Assert.IsTrue(UiMusic.ResumePoint.Has);
            Assert.AreEqual(0, UiMusic.ResumePoint.Track);
            Assert.IsFalse(music.Playing);
        }

        [Test]
        public void TwoTracks_CrossfadeNearTheEnd()
        {
            Assert.IsFalse(UiMusic.CrossfadeDue(10f, 97f, UiSoundMix.CrossfadeSeconds));
            Assert.IsTrue(UiMusic.CrossfadeDue(95f, 97f, UiSoundMix.CrossfadeSeconds));
            Assert.IsFalse(UiMusic.CrossfadeDue(0f, 0f, UiSoundMix.CrossfadeSeconds));
            Assert.AreEqual(0f, UiSoundMix.Crossfade(FacilityEffectsQuality.Low), "Low: one stream at a time");

            var second = AudioClip.Create("track2", 441000, 1, 44100, false);
            try
            {
                _bank.SetMusic(_track, second);
                var player = Player();
                var music = player.StartMusic(AppTab.Facility);
                Assert.IsFalse(music.ActiveSource.loop, "two tracks take turns instead of looping one");
                music.Step(1f);
                music.NextTrack(UiSoundMix.CrossfadeSeconds);
                Assert.IsTrue(music.Crossing);
                Assert.AreEqual(1, music.Track);
                Assert.AreSame(second, music.ActiveSource.clip);
                for (var i = 0; i < 12; i++)
                    music.Step(0.1f);
                Assert.Greater(music.ActiveSource.volume, 0f);
                Assert.Greater(music.OtherSource.volume, 0f, "both are heard half way");
                for (var i = 0; i < 20; i++)
                    music.Step(0.1f);
                Assert.IsFalse(music.Crossing);
            }
            finally
            {
                Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void Playing_DoesNotAllocate()
        {
            var player = Player();
            var music = player.StartMusic(AppTab.Facility);
            player.Play(UiSoundCue.Click, 0f, 0);
            player.Play(UiSoundCue.CoinsLand, 0f, 0);
            player.Play(UiSoundCue.TabSwitch, 0.5f, 0);
            music.Step(0.016f);
            var time = 1f;
            var frame = 1;
            Assert.That(() =>
            {
                for (var i = 0; i < 50; i++)
                {
                    time += 0.2f;
                    frame++;
                    player.Play(UiSoundCue.Click, time, frame);
                    player.Play(UiSoundCue.PanelOpen, time, frame);
                    player.Play(UiSoundCue.TabSwitch, time + 0.01f, frame);
                    player.Play(UiSoundCue.CountTick, time, frame);
                    player.Play(UiSoundCue.CoinsLand, time, frame);
                    music.Step(0.016f);
                }
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Haptics_RespectTheToggle_TheGapAndTheDevice()
        {
            var device = new FakeHaptics();
            var haptics = new UiHaptics(device);
            Assert.IsTrue(haptics.Pulse(UiHapticMoment.Claim, _preferences, 1f));
            Assert.IsFalse(haptics.Pulse(UiHapticMoment.LevelUp, _preferences, 1.2f), "never twice inside the gap");
            Assert.IsTrue(haptics.Pulse(UiHapticMoment.LevelUp, _preferences, 1f + UiSoundMix.HapticGapSeconds));
            Assert.AreEqual(2, device.Pulses);

            _preferences.SetHaptics(false);
            Assert.IsFalse(haptics.Pulse(UiHapticMoment.RewardCollect, _preferences, 10f), "Vibration off");
            _preferences.SetHaptics(true);
            device.Has = false;
            Assert.IsFalse(haptics.Pulse(UiHapticMoment.RewardCollect, _preferences, 20f), "no vibration on this device");
            Assert.IsFalse(haptics.Pulse(UiHapticMoment.RewardCollect, null, 30f));
            Assert.AreEqual(2, device.Pulses);

            // The editor's default device never vibrates.
            Assert.IsFalse(new HandheldHaptics().Supported);
        }

        [Test]
        public void PressFeel_BackSoundForCloseButtons()
        {
            Assert.IsTrue(UiPressFeel.IsBackName("SettingsClose"));
            Assert.IsTrue(UiPressFeel.IsBackName("RewardBack"));
            Assert.IsFalse(UiPressFeel.IsBackName("SettingsGuide"));
            Assert.IsFalse(UiPressFeel.IsBackName(null));

            _root = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
            var close = new GameObject("SettingsClose", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            close.transform.SetParent(_root.transform, false);
            var feel = UiPressFeel.Add(close.GetComponent<UnityEngine.UI.Button>());
            Assert.AreEqual(UiSoundCue.Back, feel.TapCue());
            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            backdrop.transform.SetParent(_root.transform, false);
            UiPressFeel.Skip(backdrop.GetComponent<UnityEngine.UI.Button>());
            Assert.IsNull(backdrop.GetComponent<UiPressFeel>().TapCue(), "skipped buttons are silent");
            var plain = new GameObject("Go", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            plain.transform.SetParent(_root.transform, false);
            var button = plain.GetComponent<UnityEngine.UI.Button>();
            var plainFeel = UiPressFeel.Add(button);
            Assert.AreEqual(UiSoundCue.Click, plainFeel.TapCue());
            button.interactable = false;
            Assert.IsNull(plainFeel.TapCue(), "a disabled button is silent");
        }

        [Test]
        public void ShippedBank_HasEveryCue_TheDefaultJingle_AndStreamedMusic()
        {
            var bank = Resources.Load<UiSoundBank>(UiSoundBank.ResourcePath);
            Assert.IsNotNull(bank, "Assets/Game/UI/Audio/Resources/UiSoundBank.asset");
            for (var cue = 0; cue < UiSoundMix.CueCount; cue++)
            {
                Assert.Greater(bank.Count((UiSoundCue)cue), 0, ((UiSoundCue)cue).ToString());
                Assert.IsNotNull(bank.Clip((UiSoundCue)cue, 0), ((UiSoundCue)cue).ToString());
            }

            Assert.AreEqual(UiSoundBank.DefaultLevelUpJingle, bank.LevelUpJingle.name);
            Assert.AreEqual("sfx_coins_01", bank.Clip(UiSoundCue.CoinsLand, 0).name);
            Assert.AreEqual(3, bank.Count(UiSoundCue.CountTick));
            Assert.GreaterOrEqual(bank.MusicCount, 1);
            Assert.AreEqual("music_calm_01", bank.Music(0).name);
            Assert.AreEqual(AudioClipLoadType.Streaming, bank.Music(0).loadType, "music streams");
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, bank.Clip(UiSoundCue.Click, 0).loadType);
        }

        [Test]
        public void Mix_ScalesWithTheEffectsVolume()
        {
            Assert.AreEqual(0f, UiSoundMix.Volume(UiSoundCue.Click, 0f));
            Assert.AreEqual(0f, UiSoundMix.Volume(UiSoundCue.Click, float.NaN));
            Assert.IsFalse(UiSoundMix.Audible(UiSoundMix.Volume(UiSoundCue.LevelUp, 0f)));
            Assert.AreEqual(UiSoundMix.Gain(UiSoundCue.Click), UiSoundMix.Volume(UiSoundCue.Click, 1f), 0.0001f);
            Assert.AreEqual(0f, UiSoundMix.MusicVolume(0f, 1f, 1f, 1f));
            Assert.Less(UiSoundMix.Gain(UiSoundCue.CountTick), UiSoundMix.Gain(UiSoundCue.CoinsLand), "ticks sit under the coins");
            for (var cue = 0; cue < UiSoundMix.CueCount; cue++)
            {
                Assert.Greater(UiSoundMix.Gain((UiSoundCue)cue), 0f);
                Assert.LessOrEqual(UiSoundMix.Gain((UiSoundCue)cue), 1f);
            }
        }
    }
}
