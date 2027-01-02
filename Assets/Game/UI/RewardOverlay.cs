using System.Collections.Generic;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The reward and level-up popup, over the whole screen of the scene it is attached to (landscape, card
    /// inside the safe area). It shows <see cref="RewardMoment"/>s one at a time: a reward (LGC and XP a
    /// claim credited) or a level-up (the backend's new level and what its data says the level opened).
    /// It only presents values the client already parsed from backend results and reads.
    /// The card pops in over <see cref="AnimationSeconds"/> (unscaled time). A tap anywhere first finishes
    /// the animation, then moves to the next moment or closes; nothing waits for the player.
    /// A level-up also celebrates (13 Dec): a confetti burst from the badge, the badge scaling in and the
    /// unlocks appearing one by one over <see cref="CelebrationSeconds"/>; any tap skips it. Leaving a reward
    /// sends its coins and XP to the top bar (<see cref="RewardFly"/>). Effects quality Low shows the level-up
    /// at once without confetti and sends no coins; Medium uses half the confetti.
    /// Built lazily on the first <see cref="Show"/>, so a screen that never shows a reward adds no widgets.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RewardOverlay : MonoBehaviour, IPointerClickHandler
    {
        public const string ObjectName = "RewardOverlay";
        public const float AnimationSeconds = 0.35f;
        public const float FadeSeconds = 0.2f;
        public const float StartScale = 0.82f;

        /// <summary>The most moments waiting at once; older ones beyond it are dropped.</summary>
        public const int MaxQueued = 4;

        /// <summary>The whole level-up celebration (confetti fall, badge, unlock rows).</summary>
        public const float CelebrationSeconds = 1.3f;
        public const float BadgeDelaySeconds = 0.05f;
        public const float BadgeSeconds = 0.45f;
        public const float RowDelaySeconds = 0.3f;
        public const float RowStaggerSeconds = 0.09f;
        public const float RowSeconds = 0.22f;
        public const int MaxConfetti = UiFeel.HighConfetti;

        internal static readonly Color[] ConfettiInks =
        {
            new Color(0.24f, 0.78f, 0.86f, 1f),
            new Color(0.96f, 0.78f, 0.34f, 1f),
            new Color(0.98f, 0.45f, 0.72f, 1f),
            new Color(0.62f, 0.42f, 0.92f, 1f),
            new Color(0.55f, 0.88f, 0.52f, 1f)
        };

        readonly List<RewardMoment> _queue = new List<RewardMoment>(MaxQueued);
        RewardMoment _current;
        bool _open;
        bool _built;
        float _elapsed;
        bool _animating;
        bool _copyPending;
        string _culture = string.Empty;
        int _celebratedLevel;
        Vector2Int _screen;
        Rect _safe;
        bool _placed;

        CanvasGroup _group;
        Image _backdrop;
        RectTransform _card;
        Image _icon;
        Image _light;
        Image _cityWindow;
        RawImage _city;
        float _cityLife;
        Text _title;
        Text _headline;
        Text _sub;
        Text _demo;
        Text _hint;
        readonly RectTransform[] _rows = new RectTransform[RewardOverlayLayout.UnlockRows];
        readonly Image[] _rowIcons = new Image[RewardOverlayLayout.UnlockRows];
        readonly Text[] _rowLabels = new Text[RewardOverlayLayout.UnlockRows];
        readonly CanvasGroup[] _rowGroups = new CanvasGroup[RewardOverlayLayout.UnlockRows];
        RewardOverlayLayout.Metrics _metrics;
        readonly RectTransform[] _confetti = new RectTransform[MaxConfetti];
        readonly Vector2[] _confettiStart = new Vector2[MaxConfetti];
        readonly Vector2[] _confettiVelocity = new Vector2[MaxConfetti];
        readonly float[] _confettiSpin = new float[MaxConfetti];
        bool _confettiBuilt;
        int _confettiCount;
        float _gravity;
        bool _celebrating;
        float _celebration;
        FacilityEffectsSettings _effects;

        public bool IsOpen => _open;
        public bool Animating => _animating;
        public RewardMoment Current => _current;
        public int Waiting => _queue.Count;
        public string TitleText => Shown(_title);
        public string HeadlineText => Shown(_headline);
        public string SubText => Shown(_sub);
        public string HintText => Shown(_hint);
        public string DemoText => Shown(_demo);
        public RewardOverlayLayout.Metrics Metrics => _metrics;
        public float CardScale => _card != null ? _card.localScale.x : 0f;

        public string UnlockText(int index)
        {
            return index >= 0 && index < _rowLabels.Length && _rows[index] != null && _rows[index].gameObject.activeSelf
                ? Shown(_rowLabels[index])
                : string.Empty;
        }

        public int UnlocksShown
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _rows.Length; i++)
                {
                    if (_rows[i] != null && _rows[i].gameObject.activeSelf)
                        count++;
                }

                return count;
            }
        }

        internal RectTransform CardRect => _card;

        /// <summary>The city's painted picture on a <see cref="RewardSource.City"/> moment; null otherwise.</summary>
        internal Texture CityPicture => _cityWindow != null && _cityWindow.gameObject.activeInHierarchy ? _city.texture : null;
        internal RectTransform CityRect => _cityWindow != null ? _cityWindow.rectTransform : null;
        internal Sprite Picture => _icon != null ? _icon.sprite : null;
        internal Color PictureTint => _icon != null ? _icon.color : Color.clear;

        /// <summary>True while the level-up celebration runs.</summary>
        public bool Celebrating => _celebrating;

        /// <summary>Confetti pieces of the running celebration (0 on Effects quality Low).</summary>
        public int ConfettiCount => _celebrating ? _confettiCount : 0;

        public float BadgeScale => _icon != null ? _icon.rectTransform.localScale.x : 0f;

        internal float RowAlpha(int index)
        {
            return index >= 0 && index < _rowGroups.Length && _rowGroups[index] != null ? _rowGroups[index].alpha : 0f;
        }

        internal bool ConfettiVisible(int index)
        {
            return index >= 0 && index < MaxConfetti && _confetti[index] != null && _confetti[index].gameObject.activeSelf;
        }

        /// <summary>Tests pick the Effects quality.</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set => _effects = value;
        }

        /// <summary>True while a line still waits for its string table (tests poll <see cref="RefreshCopy"/>).</summary>
        internal bool CopyPending => _copyPending;

        /// <summary>Writes the copy again (Edit Mode tests; in play LateUpdate does it).</summary>
        internal void RefreshCopy()
        {
            PresentCopy();
        }

        /// <summary>
        /// The overlay under <paramref name="root"/> (a full-screen rect: the scene's root canvas or screen
        /// root), created once and hidden until something is shown.
        /// </summary>
        public static RewardOverlay Attach(RectTransform root)
        {
            if (root == null)
                return null;

            var existing = root.Find(ObjectName);
            if (existing != null && existing.TryGetComponent<RewardOverlay>(out var found))
                return found;

            var item = new GameObject(ObjectName, typeof(RectTransform));
            ShellWidgets.Mark(item);
            item.SetActive(false);
            item.transform.SetParent(root, false);
            OverlayWidgets.Stretch((RectTransform)item.transform);
            return item.AddComponent<RewardOverlay>();
        }

        /// <summary>True once a level-up for <paramref name="level"/> (or a higher one) was shown here.</summary>
        public bool HasCelebrated(int level)
        {
            return level > 0 && level <= _celebratedLevel;
        }

        /// <summary>Queues a moment and opens the popup if it is closed. Empty moments are ignored.</summary>
        public bool Show(RewardMoment moment)
        {
            if (moment.IsEmpty)
                return false;
            if (moment.Kind == RewardMomentKind.LevelUp)
            {
                if (HasCelebrated(moment.Level))
                    return false;
                _celebratedLevel = moment.Level;
            }

            if (_open)
            {
                if (_queue.Count >= MaxQueued)
                    _queue.RemoveAt(0);
                _queue.Add(moment);
                return true;
            }

            Build();
            _open = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Present(moment);
            return true;
        }

        /// <summary>Queues several moments in order.</summary>
        public int ShowAll(List<RewardMoment> moments)
        {
            if (moments == null)
                return 0;

            var shown = 0;
            for (var i = 0; i < moments.Count; i++)
            {
                if (Show(moments[i]))
                    shown++;
            }

            return shown;
        }

        /// <summary>A tap: finishes the pop-in, else moves to the next moment or closes.</summary>
        public void Skip()
        {
            if (!_open)
                return;

            if (_animating)
            {
                Finish();
                return;
            }

            // Collecting the reward: its coins and XP fly to the top bar.
            CollectCurrent();
            if (_queue.Count > 0)
            {
                var next = _queue[0];
                _queue.RemoveAt(0);
                Present(next);
                return;
            }

            Close();
        }

        public void Close()
        {
            _open = false;
            _animating = false;
            StopCelebration();
            _queue.Clear();
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            Skip();
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            Build();
            // The card ends under what it says: a level lists what it opened, a reward its amounts.
            var rows = _current.Kind == RewardMomentKind.LevelUp && _current.Unlocks != null ? Mathf.Min(_current.Unlocks.Length, RewardOverlayLayout.UnlockRows) : 0;
            var city = CityOf(_current);
            _metrics = RewardOverlayLayout.Evaluate(screenWidth, screenHeight, safeArea, rows, city != null ? RewardOverlayLayout.CityPoints : RewardOverlayLayout.PicturePoints, _current.HasSub, city != null ? (float)city.width / city.height : 1f);
            _screen = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            _safe = safeArea;
            _placed = true;
            var m = _metrics;
            var scale = m.CanvasScale;
            var card = m.Card;
            OverlayWidgets.PlaceCentered(_card, card, scale);
            var unit = m.Point / scale;
            UiGlass.Refit(_card, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, unit);
            OverlayWidgets.PlaceIn(_icon.rectTransform, card, m.Icon, scale);
            // It grows about its middle.
            _icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _icon.rectTransform.anchoredPosition += m.Icon.size * (0.5f / scale);
            OverlayWidgets.PlaceIn(_cityWindow.rectTransform, card, m.Icon, scale);
            _cityWindow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _cityWindow.rectTransform.anchoredPosition += m.Icon.size * (0.5f / scale);
            UiShapes.Round(_cityWindow, UiShapes.Fill(), UiMetrics.RadiusCard * unit);
            // The light reaches the card's width but stays inside its height.
            var pool = new Vector2(Mathf.Min(m.Icon.width * 2.6f, card.width), (card.yMax - m.Icon.center.y) * 2f);
            OverlayWidgets.PlaceIn(_light.rectTransform, card, new Rect(m.Icon.center - pool * 0.5f, pool), scale);
            OverlayWidgets.PlaceIn(_title.rectTransform, card, m.Title, scale);
            OverlayWidgets.PlaceIn(_headline.rectTransform, card, m.Headline, scale);
            OverlayWidgets.PlaceIn(_sub.rectTransform, card, m.Sub, scale);
            OverlayWidgets.PlaceIn(_hint.rectTransform, card, m.Hint, scale);
            // The demo mark shares the hint's band, on its left.
            OverlayWidgets.PlaceIn(_demo.rectTransform, card, m.Hint, scale);
            _title.fontSize = m.CanvasFont(RewardOverlayLayout.TitleTextPoints);
            _headline.fontSize = m.CanvasFont(RewardOverlayLayout.HeadlineTextPoints);
            _sub.fontSize = m.CanvasFont(RewardOverlayLayout.SubTextPoints);
            _hint.fontSize = m.CanvasFont(RewardOverlayLayout.HintTextPoints);
            _demo.fontSize = _hint.fontSize;
            for (var i = 0; i < _rows.Length; i++)
            {
                UiGlass.Refit(_rows[i], UiMetrics.RadiusBadge, 0f, 0f, unit);
                var row = m.Row(i);
                OverlayWidgets.PlaceIn(_rows[i], card, row, scale);
                var iconSize = row.height * 0.8f / scale;
                var iconRect = _rowIcons[i].rectTransform;
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.sizeDelta = new Vector2(iconSize, iconSize);
                iconRect.anchoredPosition = new Vector2(iconSize * 0.4f, 0f);
                var label = _rowLabels[i].rectTransform;
                label.anchorMin = Vector2.zero;
                label.anchorMax = Vector2.one;
                label.offsetMin = new Vector2(iconSize * 1.7f, 0f);
                label.offsetMax = new Vector2(-iconSize * 0.4f, 0f);
                _rowLabels[i].fontSize = m.CanvasFont(RewardOverlayLayout.RowTextPoints);
            }
        }

        void LateUpdate()
        {
            if (!_open)
                return;
            if (!_built)
                return;

            if (Application.isPlaying)
            {
                var safe = Screen.safeArea;
                if (Screen.width != _screen.x || Screen.height != _screen.y || safe != _safe)
                    Apply(Screen.width, Screen.height, safe);
                Step(Time.unscaledDeltaTime);
            }

            var culture = LocaleService.CurrentCulture;
            var name = culture != null ? culture.Name : string.Empty;
            if (_copyPending || name != _culture)
                PresentCopy();
        }

        /// <summary>Advances the pop-in and the level-up celebration by <paramref name="seconds"/> (tests drive it directly).</summary>
        internal void Step(float seconds)
        {
            if (_celebrating)
            {
                _celebration += Mathf.Max(0f, seconds);
                ApplyCelebration();
            }

            if (_cityWindow != null && _cityWindow.gameObject.activeSelf && _cityLife < CitySeconds)
            {
                _cityLife += Mathf.Max(0f, seconds);
                ApplyCity();
            }

            if (!_animating)
                return;

            _elapsed += Mathf.Max(0f, seconds);
            ApplyAnimation();
        }

        /// <summary>How long the camera takes to settle on a city's picture, and how close it starts.</summary>
        const float CitySeconds = 2.4f;
        const float CityClose = 0.14f;

        static Texture2D CityOf(RewardMoment moment) => moment.IsCity ? MapCityBanners.Get(moment.CityId) : null;

        /// <summary>The picture opens from close by, as if the truck drove in: only the part shown changes, never the shape.</summary>
        void ApplyCity()
        {
            var still = !UiFeel.Celebration(UiFeel.Read(ref _effects));
            var left = still ? 0f : CityClose * (1f - UiFeel.EaseOutCubic(_cityLife / CitySeconds));
            _city.uvRect = new Rect(left * MapCityBanners.FocusX, left * 0.4f, 1f - left, 1f - left);
        }

        void Present(RewardMoment moment)
        {
            _current = moment;
            // The card's height goes with the kind of moment.
            if (_placed)
                Apply(_screen.x, _screen.y, _safe);
            else
                Apply(Screen.width, Screen.height, Screen.safeArea);
            _elapsed = 0f;
            _animating = true;
            ApplyAnimation();
            if (_icon != null)
                ShowPicture(moment);
            PresentCopy();
            if (moment.Kind == RewardMomentKind.LevelUp)
                StartCelebration(UiFeel.Read(ref _effects));
            else
                StopCelebration();
            Sound(moment);
            ReportView(moment);
        }

        /// <summary>The thing itself stands there in its own light; without its picture, the icon.</summary>
        void ShowPicture(RewardMoment moment)
        {
            var city = CityOf(moment);
            _cityWindow.gameObject.SetActive(city != null);
            _icon.gameObject.SetActive(city == null);
            if (city != null)
            {
                _city.texture = city;
                _cityLife = 0f;
                ApplyCity();
                _light.gameObject.SetActive(false);
                return;
            }

            // A city without its picture keeps its pin.
            var picture = moment.IsCity ? null : moment.Drawing;
            _icon.sprite = picture != null ? picture : UiIcons.Get(moment.Icon);
            _icon.color = picture != null ? Color.white : MapHudPalette.Cyan;
            _light.gameObject.SetActive(picture != null);
        }

        /// <summary>
        /// The popup's sound: the level-up jingle (the music ducks under it) with a short vibration, else the
        /// reward chime. The level-up sound plays on Effects quality Low too (only the motion is dropped).
        /// </summary>
        void Sound(RewardMoment moment)
        {
            if (moment.Kind == RewardMomentKind.LevelUp)
            {
                UiSoundPlayer.Play(this, UiSoundCue.LevelUp);
                UiSoundPlayer.Pulse(this, UiHapticMoment.LevelUp);
                return;
            }

            UiSoundPlayer.Play(this, UiSoundCue.RewardPopup);
        }

        /// <summary>Sends the reward being left to the top bar: coins for LGC, marks for XP.</summary>
        void CollectCurrent()
        {
            var moment = _current;
            if (moment.Kind != RewardMomentKind.Reward || (!moment.HasMoney && !moment.HasXp && !moment.HasGold) || _headline == null)
                return;
            UiSoundPlayer.Pulse(this, UiHapticMoment.RewardCollect);
            var fly = RewardFly.For(this);
            if (fly != null)
                fly.Launch(_headline.rectTransform, moment.HasMoney, moment.HasXp, moment.HasGold, moment.IsCity ? _sub.rectTransform : null);
        }

        /// <summary>
        /// Starts the level-up celebration for <paramref name="quality"/>: confetti (none on Low), the badge
        /// scaling in and the unlock rows appearing in turn. On Low everything shows at once.
        /// </summary>
        internal void StartCelebration(FacilityEffectsQuality quality)
        {
            if (!_built)
                return;

            if (!UiFeel.Celebration(quality))
            {
                StopCelebration();
                return;
            }

            _confettiCount = Mathf.Min(MaxConfetti, UiFeel.Confetti(quality));
            if (_confettiCount > 0)
                BuildConfetti();
            SeedConfetti();
            _celebration = 0f;
            _celebrating = true;
            ApplyCelebration();
        }

        /// <summary>Ends the celebration in its final state: badge at full size, rows shown, confetti gone.</summary>
        void StopCelebration()
        {
            _celebrating = false;
            _celebration = CelebrationSeconds;
            if (_icon != null)
                _icon.rectTransform.localScale = Vector3.one;
            for (var i = 0; i < _rowGroups.Length; i++)
            {
                if (_rowGroups[i] != null)
                    _rowGroups[i].alpha = 1f;
            }

            for (var i = 0; i < MaxConfetti; i++)
            {
                if (_confetti[i] != null && _confetti[i].gameObject.activeSelf)
                    _confetti[i].gameObject.SetActive(false);
            }
        }

        void ApplyCelebration()
        {
            if (_celebration >= CelebrationSeconds)
            {
                StopCelebration();
                return;
            }

            var badge = Mathf.Clamp01((_celebration - BadgeDelaySeconds) / BadgeSeconds);
            var b = UiFeel.EaseOutBack(badge);
            _icon.rectTransform.localScale = new Vector3(b, b, 1f);

            for (var i = 0; i < _rowGroups.Length; i++)
            {
                if (_rowGroups[i] == null)
                    continue;
                var t = (_celebration - RowDelaySeconds - i * RowStaggerSeconds) / RowSeconds;
                _rowGroups[i].alpha = UiFeel.EaseOutCubic(t);
            }

            var fade = Mathf.Clamp01((CelebrationSeconds - _celebration) / (CelebrationSeconds * 0.35f));
            for (var i = 0; i < _confettiCount; i++)
            {
                var piece = _confetti[i];
                var time = _celebration;
                var position = _confettiStart[i] + _confettiVelocity[i] * time + new Vector2(0f, 0.5f * _gravity * time * time);
                piece.anchoredPosition = position;
                piece.localRotation = Quaternion.Euler(0f, 0f, _confettiSpin[i] * time);
                var s = fade;
                piece.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>Places the confetti on the badge with deterministic fan-shaped velocities scaled to the card.</summary>
        void SeedConfetti()
        {
            var root = (RectTransform)transform;
            var badge = _icon.rectTransform;
            var origin = (Vector2)root.InverseTransformPoint(badge.TransformPoint(badge.rect.center)) - root.rect.center;
            var cardHeight = _card != null && _card.rect.height > 1f ? _card.rect.height : 300f;
            _gravity = -cardHeight * 3.4f;
            for (var i = 0; i < MaxConfetti; i++)
            {
                var piece = _confetti[i];
                if (piece == null)
                    continue;
                var on = i < _confettiCount;
                if (piece.gameObject.activeSelf != on)
                    piece.gameObject.SetActive(on);
                if (!on)
                    continue;

                // Golden-ratio spread: an upward fan, ±75° around straight up, with varied speeds.
                var u = (i * 0.61803398f) % 1f;
                var v = (i * 0.75487767f) % 1f;
                var angle = (90f + (u * 2f - 1f) * 75f) * Mathf.Deg2Rad;
                var speed = cardHeight * (1.3f + 1.1f * v);
                _confettiStart[i] = origin;
                _confettiVelocity[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                _confettiSpin[i] = (v * 2f - 1f) * 720f;
                // Sized from the card so the pieces read the same at every resolution.
                var unit = cardHeight * 0.03f;
                piece.sizeDelta = i % 3 == 0 ? new Vector2(unit, unit) : new Vector2(unit * 0.8f, unit * 1.5f);
                piece.anchoredPosition = origin;
            }
        }

        void BuildConfetti()
        {
            if (_confettiBuilt)
                return;

            _confettiBuilt = true;
            var root = (RectTransform)transform;
            var cardIndex = _card != null ? _card.GetSiblingIndex() : 0;
            for (var i = 0; i < MaxConfetti; i++)
            {
                // Plain coloured quads (not icons), behind the card so the copy stays readable.
                var face = OverlayWidgets.Image(root, "Confetti" + i, ConfettiInks[i % ConfettiInks.Length], false, false);
                var rect = face.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.SetSiblingIndex(cardIndex);
                face.gameObject.SetActive(false);
                _confetti[i] = rect;
            }
        }

        static void ReportView(RewardMoment moment)
        {
            if (moment.Kind == RewardMomentKind.LevelUp)
                AppAnalytics.Events.LevelUpView(moment.Level, moment.Unlocks != null ? moment.Unlocks.Length : 0, moment.IsDemo);
            else
                AppAnalytics.Events.RewardView(moment.Source, moment.RewardMinor, moment.Currency, moment.Xp, moment.IsDemo);
        }

        void Finish()
        {
            _elapsed = AnimationSeconds;
            ApplyAnimation();
            StopCelebration();
        }

        void ApplyAnimation()
        {
            var t = Mathf.Clamp01(_elapsed / AnimationSeconds);
            if (t >= 1f)
                _animating = false;
            if (_group != null)
                _group.alpha = Mathf.Clamp01(_elapsed / FadeSeconds);
            if (_card != null)
            {
                // Ease-out with a slight overshoot, settling at 1.
                var eased = 1f + 1.7f * Mathf.Pow(t - 1f, 3f) + 0.7f * Mathf.Pow(t - 1f, 2f);
                var s = Mathf.LerpUnclamped(StartScale, 1f, eased);
                _card.localScale = new Vector3(s, s, 1f);
                // The reward itself lands a little harder than its card.
                if (_light != null && _light.gameObject.activeSelf && !_celebrating)
                {
                    var p = Mathf.LerpUnclamped(0.55f, 1f, UiFeel.EaseOutBack(t));
                    _icon.rectTransform.localScale = new Vector3(p, p, 1f);
                }
            }
        }

        void PresentCopy()
        {
            if (!_built)
                return;

            var culture = LocaleService.CurrentCulture;
            _culture = culture != null ? culture.Name : string.Empty;
            var pending = false;
            var moment = _current;
            _title.text = Copy(moment.TitleKey, ref pending);
            // Amber is for what was earned; a new level is news.
            _headline.color = moment.Kind == RewardMomentKind.LevelUp ? MapHudPalette.Cyan : moment.IsCity ? MapHudPalette.Ink : MapHudPalette.Amber;
            _sub.color = moment.IsCity ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
            _hint.text = Copy(OpsContent.RewardContinue, ref pending);
            _demo.text = moment.IsDemo ? Copy(OpsContent.RewardDemo, ref pending) : string.Empty;
            _demo.gameObject.SetActive(moment.IsDemo);
            _hint.alignment = moment.IsDemo ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            for (var i = 0; i < _rows.Length; i++)
                _rows[i].gameObject.SetActive(false);

            if (moment.Kind == RewardMomentKind.LevelUp)
            {
                _headline.text = OverlayWidgets.Format(Copy(OpsContent.LevelUpLevel, ref pending), Number(moment.Level, culture));
                var unlocks = moment.Unlocks;
                _sub.text = Copy(unlocks.Length > 0 ? OpsContent.LevelUpUnlocks : OpsContent.LevelUpNone, ref pending);
                var rows = Mathf.Min(unlocks.Length, _rows.Length);
                for (var i = 0; i < rows; i++)
                {
                    _rows[i].gameObject.SetActive(true);
                    _rowIcons[i].sprite = UiIcons.Get(unlocks[i].Icon);
                    _rowLabels[i].text = Copy(unlocks[i].NameKey, ref pending);
                }
            }
            else
            {
                var xp = moment.HasXp
                    ? OverlayWidgets.Format(Copy(OpsContent.DailyRewardXp, ref pending), Number(moment.Xp, culture))
                    : string.Empty;
                if (moment.IsCity)
                {
                    _headline.text = MapCities.TryGet(moment.CityId, out var city) ? MapCities.Name(city, LocaleService.CurrentCode) : string.Empty;
                    _sub.text = xp;
                    _copyPending = pending;
                    return;
                }

                if (moment.HasGold)
                    xp = "+" + MapPackCopy.Gold(moment.Gold) + (xp.Length > 0 ? " \u00B7 " + xp : string.Empty);
                if (moment.HasMoney)
                {
                    _headline.text = "+" + WholeMoney(moment, culture);
                    _sub.text = xp;
                }
                else
                {
                    // XP only (a quest without money, a construction): XP is the headline.
                    _headline.text = xp;
                    _sub.text = string.Empty;
                }
            }

            _copyPending = pending;
        }

        /// <summary>
        /// Whole LGC without the decimals (10 Dec decision), grouped like the top bar. Display only: the amount
        /// is the backend's minor-unit string and nothing is rounded up.
        /// </summary>
        static string WholeMoney(RewardMoment moment, System.Globalization.CultureInfo culture)
        {
            return MapJobsMoney.TryFormatWhole(moment.RewardMinor, moment.Currency, moment.Scale, culture ?? System.Globalization.CultureInfo.InvariantCulture, out var display)
                ? display
                : LocalizedFormatting.Missing;
        }

        static string Number(int value, System.Globalization.CultureInfo culture)
        {
            return culture != null ? value.ToString("N0", culture) : value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        static string Copy(string key, ref bool pending)
        {
            if (string.IsNullOrEmpty(key))
                return string.Empty;
            var text = FacilityHud.Lookup(OpsContent.Table, key);
            if (text.Length == 0)
                pending = true;
            return text;
        }

        void Build()
        {
            if (_built)
                return;

            _built = true;
            var root = (RectTransform)transform;
            OverlayWidgets.Stretch(root);
            _group = gameObject.GetComponent<CanvasGroup>();
            if (_group == null)
                _group = gameObject.AddComponent<CanvasGroup>();
            // The dimmed backdrop takes every tap: it is how the player skips.
            _backdrop = gameObject.AddComponent<Image>();
            _backdrop.color = OverlayWidgets.PanelBackdrop;
            _backdrop.raycastTarget = true;

            // Sizes and corners are set in Apply.
            _card = UiGlass.Panel(root, "RewardCard", 1f, out var fill);
            fill.color = OverlayWidgets.OpaqueCard;
            fill.raycastTarget = false;
            MapPanelCover.Mark(_card);
            _light = OverlayWidgets.Image(_card, "RewardLight", new Color(MapHudPalette.Amber.r, MapHudPalette.Amber.g, MapHudPalette.Amber.b, 0.10f), false, false);
            _light.sprite = UiShapes.Light();
            _light.gameObject.SetActive(false);
            _icon = OverlayWidgets.Icon(_card, "RewardIcon", UiIcons.Wallet, MapHudPalette.Cyan);
            _cityWindow = OverlayWidgets.Image(_card, "RewardCity", Color.white, false, false);
            _cityWindow.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _city = MapPackWidgets.Picture(_cityWindow.transform, "Picture", null, 0f, 0f, 0f, 0f, 0.5f, 0.5f, 1f);
            _city.enabled = true;
            OverlayWidgets.Stretch(_city.rectTransform);
            _cityWindow.gameObject.SetActive(false);
            _title = Label(_card, "RewardTitle", true, MapHudPalette.Ink, TextAnchor.MiddleCenter);
            _headline = Label(_card, "RewardHeadline", true, MapHudPalette.Amber, TextAnchor.MiddleCenter);
            _headline.horizontalOverflow = HorizontalWrapMode.Overflow;
            _sub = Label(_card, "RewardSub", false, MapHudPalette.InkSecondary, TextAnchor.MiddleCenter);
            for (var i = 0; i < _rows.Length; i++)
            {
                _rows[i] = UiGlass.Card(_card, "RewardUnlock" + i, 1f, out var face);
                face.raycastTarget = false;
                _rowIcons[i] = OverlayWidgets.Icon(_rows[i], "Icon", UiIcons.Warehouse, MapHudPalette.Cyan);
                _rowLabels[i] = Label(_rows[i], "Name", true, MapHudPalette.Ink, TextAnchor.MiddleLeft);
                _rowGroups[i] = _rows[i].gameObject.AddComponent<CanvasGroup>();
                _rows[i].gameObject.SetActive(false);
            }

            _hint = Label(_card, "RewardHint", false, MapHudPalette.InkMuted, TextAnchor.MiddleCenter);
            _demo = Label(_card, "RewardDemo", false, MapHudPalette.InkMuted, TextAnchor.MiddleLeft);
            _demo.gameObject.SetActive(false);
        }

        static Text Label(Transform parent, string name, bool strong, Color color, TextAnchor anchor)
        {
            return OverlayWidgets.Label(parent, name, UiFonts.For(strong), FontStyle.Normal, color, anchor);
        }

        static string Shown(Text text)
        {
            return text != null && text.gameObject.activeInHierarchy ? text.text : string.Empty;
        }
    }
}
