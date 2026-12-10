using System.Collections.Generic;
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

        static readonly Color CardFace = new Color(0.035f, 0.075f, 0.11f, 0.98f);
        static readonly Color RowFace = new Color(0.07f, 0.13f, 0.18f, 1f);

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
        Image _cardFace;
        Image _icon;
        Text _title;
        Text _headline;
        Text _sub;
        Text _demo;
        Text _hint;
        readonly RectTransform[] _rows = new RectTransform[RewardOverlayLayout.UnlockRows];
        readonly Image[] _rowIcons = new Image[RewardOverlayLayout.UnlockRows];
        readonly Text[] _rowLabels = new Text[RewardOverlayLayout.UnlockRows];
        RewardOverlayLayout.Metrics _metrics;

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
            if (!_placed)
                Apply(Screen.width, Screen.height, Screen.safeArea);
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
            _metrics = RewardOverlayLayout.Evaluate(screenWidth, screenHeight, safeArea);
            _screen = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            _safe = safeArea;
            _placed = true;
            var m = _metrics;
            var scale = m.CanvasScale;
            var card = m.Card;
            OverlayWidgets.PlaceCentered(_card, card, scale);
            OverlayWidgets.PlaceIn(_icon.rectTransform, card, m.Icon, scale);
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

        /// <summary>Advances the pop-in by <paramref name="seconds"/> (tests drive it directly).</summary>
        internal void Step(float seconds)
        {
            if (!_animating)
                return;

            _elapsed += Mathf.Max(0f, seconds);
            ApplyAnimation();
        }

        void Present(RewardMoment moment)
        {
            _current = moment;
            _elapsed = 0f;
            _animating = true;
            ApplyAnimation();
            if (_icon != null)
                _icon.sprite = UiIcons.Get(moment.Icon);
            PresentCopy();
            ReportView(moment);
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
            var decimalSeparator = culture != null ? culture.NumberFormat.NumberDecimalSeparator : ".";
            return MapJobsMoney.TryFormatWhole(moment.RewardMinor, moment.Currency, moment.Scale, decimalSeparator, out var display)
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
            var font = ShellWidgets.Builtin();
            var root = (RectTransform)transform;
            OverlayWidgets.Stretch(root);
            _group = gameObject.GetComponent<CanvasGroup>();
            if (_group == null)
                _group = gameObject.AddComponent<CanvasGroup>();
            // The dimmed backdrop takes every tap: it is how the player skips.
            _backdrop = gameObject.AddComponent<Image>();
            _backdrop.color = OverlayWidgets.Dim;
            _backdrop.raycastTarget = true;

            _cardFace = OverlayWidgets.Image(root, "RewardCard", CardFace, true, false);
            _card = _cardFace.rectTransform;
            var outline = _cardFace.gameObject.AddComponent<Outline>();
            outline.effectColor = ShellPalette.BorderStrong;
            outline.effectDistance = new Vector2(2f, -2f);
            _icon = OverlayWidgets.Icon(_card, "RewardIcon", UiIcons.Wallet, ShellPalette.Accent);
            _title = OverlayWidgets.Label(_card, "RewardTitle", font, FontStyle.Bold, ShellPalette.Text, TextAnchor.MiddleCenter);
            _headline = OverlayWidgets.Label(_card, "RewardHeadline", font, FontStyle.Bold, ShellPalette.Accent, TextAnchor.MiddleCenter);
            _headline.horizontalOverflow = HorizontalWrapMode.Overflow;
            _sub = OverlayWidgets.Label(_card, "RewardSub", font, FontStyle.Normal, ShellPalette.TextSecondary, TextAnchor.MiddleCenter);
            for (var i = 0; i < _rows.Length; i++)
            {
                var face = OverlayWidgets.Image(_card, "RewardUnlock" + i, RowFace, true, false);
                _rows[i] = face.rectTransform;
                _rowIcons[i] = OverlayWidgets.Icon(face.transform, "Icon", UiIcons.Warehouse, ShellPalette.Accent);
                _rowLabels[i] = OverlayWidgets.Label(face.transform, "Name", font, FontStyle.Bold, ShellPalette.Text, TextAnchor.MiddleLeft);
                face.gameObject.SetActive(false);
            }

            _hint = OverlayWidgets.Label(_card, "RewardHint", font, FontStyle.Normal, ShellPalette.TextMuted, TextAnchor.MiddleCenter);
            _demo = OverlayWidgets.Label(_card, "RewardDemo", font, FontStyle.Normal, ShellPalette.TextMuted, TextAnchor.MiddleLeft);
            _demo.gameObject.SetActive(false);
        }

        static string Shown(Text text)
        {
            return text != null && text.gameObject.activeInHierarchy ? text.text : string.Empty;
        }
    }
}
