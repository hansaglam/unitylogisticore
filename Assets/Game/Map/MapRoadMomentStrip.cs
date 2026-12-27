using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The road moment strip (owner, 26 Dec): glass above the tab bar when something happens to one of the player's
    /// trucks: its picture, what the driver sees, and two answers, each with what it gives and what it costs (27 Dec), as
    /// the server sent it. A thin line
    /// shows how long there is to choose; nobody has to, the cross puts it away and nothing changes. After an answer the
    /// strip tells what came of it, how the other drivers chose (27 Dec, once the server has counted enough of them) and
    /// the coins fly to the balance. <see cref="MapRoadMoments"/> decides what waits.
    /// It keeps out of the way of every panel as <see cref="MapRoadDecisionStrip"/> does, and the two never show
    /// together: the one that is open stays. The copy is rebuilt when something shown changes; a frame allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoadMomentStrip : MonoBehaviour
    {
        public const string ObjectName = "MapRoadMomentStrip";
        public const float ResultSeconds = 4f;
        public const float MissedSeconds = 2.6f;

        /// <summary>A result with the other drivers' choice has one more line to read.</summary>
        public const float CrowdSeconds = 6f;

        const float MaxWidth = 760f;
        const float ResultWidth = 470f;
        const float Pad = 10f;
        const float Gap = 8f;
        const float Picture = 62f;
        const float ButtonWidth = 186f;
        const float MinButtonWidth = 156f;
        const float RoomyTextWidth = 200f;
        const float ButtonHeight = 40f;
        const float CaptionHeight = 14f;
        const float TitleHeight = 19f;
        const float StoryHeight = 33f;
        const float TruckHeight = 15f;
        const float RewardWidth = 128f;
        const float LineHeight = 3f;
        const float CrowdHeight = 18f;
        const float CrowdBar = 8f;
        const float CrowdTextWidth = 172f;
        const float CrowdPercentWidth = 42f;
        const float CrowdSlideSeconds = 0.6f;

        /// <summary>Under this width beside the buttons the story would need a third line: the words go above them.</summary>
        const float MinTextWidth = 170f;
        const float LineSeconds = 0.25f;

        RectTransform _card;
        MapPanelCover _cover;
        Image _plate;
        Image _icon;
        Image _picture;
        Text _title;
        Text _story;
        Text _truck;
        Text _money;
        Text _xp;
        Button _show;
        Button _close;
        Image _track;
        Image _fill;
        Text _crowd;
        Text _crowdSame;
        Text _crowdOther;
        Image _crowdSameBar;
        Image _crowdOtherBar;
        float _crowdLeft;
        float _crowdWidth;
        float _crowdTop;
        float _crowdSlide;
        readonly Button[] _buttons = new Button[2];
        readonly Text[] _captions = new Text[2];
        readonly Text[] _costs = new Text[2];

        MapRoadMoment _shown;
        bool _has;
        ClientRoadMomentAnswer _answer;
        MapRoadMoment _answered;
        float _resultLeft;
        bool _missed;
        bool _flown;
        DateTime _next = DateTime.MinValue;
        long _leftBucket;
        float _linePoll;
        bool _dirty = true;
        bool _placedOnce;
        float _unit;
        float _width;
        float _height;
        float _lift;
        Rect _safe;
        Rect _placed;
        readonly Vector2[] _point = new Vector2[1];
        MapCameraRig _rig;

        static MapRoadMomentStrip _current;

        /// <summary>Tests replace what blocks the strip; null asks the screen.</summary>
        internal Func<bool> BlockedForTests;

        internal bool Showing => _card != null && _card.gameObject.activeSelf;
        internal bool ShowingResult => Showing && _resultLeft > 0f;
        internal MapRoadMoment Moment => _shown;
        internal string TitleText => _title.text;
        internal string StoryText => _story.gameObject.activeSelf ? _story.text : "";
        internal string TruckText => _truck.text;
        internal string MoneyText => _money.gameObject.activeSelf ? _money.text : "";
        internal string XpText => _xp.gameObject.activeSelf ? _xp.text : "";
        internal string CrowdText => _crowd.gameObject.activeSelf ? _crowd.text + " " + _crowdSame.text + " " + _crowdOther.text : "";
        internal RectTransform CrowdSameBar => _crowdSameBar.rectTransform;
        internal RectTransform CrowdOtherBar => _crowdOtherBar.rectTransform;
        internal string CaptionText(int index) => _captions[index].text;
        internal string CostText(int index) => _costs[index].text;
        internal Button AnswerButton(int index) => _buttons[index];
        internal Button CloseButton => _close;
        internal Button ShowButton => _show;
        internal RectTransform CardRect => _card;
        internal Text[] Texts => new[] { _title, _story, _truck, _money, _xp, _captions[0], _captions[1], _costs[0], _costs[1], _crowd, _crowdSame, _crowdOther };
        internal float LineShare => _fill != null ? _fill.rectTransform.anchorMax.x : 0f;

        public static MapRoadMomentStrip Attach(Transform parent)
        {
            var found = parent.Find(ObjectName);
            if (found != null)
                return found.GetComponent<MapRoadMomentStrip>();
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(parent, false);
            return item.AddComponent<MapRoadMomentStrip>();
        }

        // EditMode tests build the strip without entering Play mode, where OnEnable does not run.
        internal static void UseForTests(MapRoadMomentStrip strip)
        {
            if (_current != null)
                _current.Unhook();
            _current = strip;
            if (strip != null)
                strip.Hook();
        }

        /// <summary>The strip's screen rectangle while it shows in <paramref name="scene"/>. No allocation.</summary>
        internal static bool TryCovered(UnityEngine.SceneManagement.Scene scene, float width, float height, out Rect rect)
        {
            rect = default;
            return _current != null && _current.Showing && _current.gameObject.scene == scene
                && _current._cover.TryScreenRect(width, height, out rect);
        }

        void OnEnable()
        {
            _current = this;
            Hook();
            _dirty = true;
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
            Unhook();
        }

        // EditMode tests build the strip without entering Play mode, where OnEnable does not run.
        internal void HookForTests(bool on)
        {
            if (on)
                Hook();
            else
                Unhook();
        }

        void Hook()
        {
            Unhook();
            MapRoadMoments.Changed += MarkDirty;
            MapRoadMoments.Answered += OnAnswered;
            MapRoadMoments.Missed += OnMissed;
            MapDispatch.Changed += MarkDirty;
            MapDispatchDemo.Changed += MarkDirty;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        }

        void Unhook()
        {
            MapRoadMoments.Changed -= MarkDirty;
            MapRoadMoments.Answered -= OnAnswered;
            MapRoadMoments.Missed -= OnMissed;
            MapDispatch.Changed -= MarkDirty;
            MapDispatchDemo.Changed -= MarkDirty;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        void MarkDirty()
        {
            _dirty = true;
        }

        void OnLocaleChanged(UnityEngine.Localization.Locale locale)
        {
            _dirty = true;
        }

        void OnAnswered(MapRoadMoment moment, ClientRoadMomentAnswer answer)
        {
            _dirty = true;
            _answered = moment;
            _answer = answer;
            _missed = false;
            _flown = false;
            _crowdSlide = 0f;
            _resultLeft = answer.Crowd.Present ? CrowdSeconds : ResultSeconds;
        }

        internal void ShowForTests(MapRoadMoment moment, ClientRoadMomentAnswer answer) => OnAnswered(moment, answer);

        void OnMissed(MapRoadMoment moment)
        {
            _dirty = true;
            _answered = moment;
            _answer = default;
            _missed = true;
            _flown = true;
            _resultLeft = MissedSeconds;
        }

        /// <summary>The screen's size and safe area, as <see cref="MapRoadDecisionStrip.Place"/> takes them.</summary>
        public void Place(float width, float height, Rect safe, float lift = 0f)
        {
            _lift = lift;
            _width = width;
            _height = height;
            _safe = safe.width < 1f || safe.height < 1f ? new Rect(0f, 0f, width, height) : safe;
            var unit = UiScale.Unit(height, MapHudLayout.CanvasScale(width, height));
            // The card is built with its first moment: a map without one carries no extra touch surface.
            if (_card != null && Mathf.Abs(unit - _unit) > 0.0001f)
                Build(unit);
            _unit = unit;
            _placedOnce = true;
            _dirty = true;
        }

        void Update()
        {
            if (Application.isPlaying && _placedOnce)
                Tick(Time.unscaledDeltaTime);
        }

        /// <summary>One frame (tests call it).</summary>
        internal void Tick(float seconds)
        {
            if (!_placedOnce)
                return;
            var now = MapRoadMoments.ServerNow;
            // Something opens or closes by itself at a known time: no read, no list is asked for before it.
            if (_dirty || now >= _next)
                Find(now);
            _linePoll += seconds;
            if (_linePoll >= LineSeconds)
            {
                _linePoll = 0f;
                Pass(now);
            }

            var show = (_has || _resultLeft > 0f) && !(BlockedForTests != null ? BlockedForTests() : Blocked());
            if (_card != null && _card.gameObject.activeSelf != show)
                _card.gameObject.SetActive(show);
            if (!show || _resultLeft <= 0f)
                return;
            if (!_flown)
            {
                _flown = true;
                Fly();
            }

            if (_answer.Crowd.Present && _crowdSlide < CrowdSlideSeconds)
            {
                _crowdSlide += seconds;
                SlideCrowd();
            }

            _resultLeft -= seconds;
            if (_resultLeft <= 0f)
                _dirty = true;
        }

        void Find(DateTime now)
        {
            _dirty = false;
            var road = MapDispatch.Road;
            _next = MapRoadMoments.NextChange(road, now);
            _has = MapRoadMoments.TryFind(road, now, out _shown);
            if (_has || _resultLeft > 0f)
                Paint(now);
        }

        /// <summary>The thin line runs out, and the words with it.</summary>
        void Pass(DateTime now)
        {
            if (_card == null || !_has || _resultLeft > 0f)
                return;
            var moment = _shown.Moment;
            var whole = (moment.ClosesAtUtc - moment.OpensAtUtc).TotalMilliseconds;
            var share = whole > 0d ? Mathf.Clamp01((float)((moment.ClosesAtUtc - now).TotalMilliseconds / whole)) : 0f;
            _fill.rectTransform.anchorMax = new Vector2(share, 1f);
            if (MapCountdownCopy.Bucket(moment.ClosesAtUtc - now) != _leftBucket)
                _dirty = true;
        }

        bool Blocked()
        {
            return MapGestures.FirstRunHoldsTaps
                || AppTutorial.AnyOpen
                || MapHeadquartersPanel.AnyOpen
                || MapPanelCover.AnyOpen(gameObject.scene, _cover, MapArrivalStrip.CurrentCover);
        }

        void Fly()
        {
            if (!Application.isPlaying || _answer.RewardMinor <= 0)
                return;
            var fly = RewardFly.For(this);
            if (fly != null)
                fly.Launch(_money.rectTransform, true, _answer.RewardXp > 0);
        }

        /// <summary>One of the two answers. One command, never repeated.</summary>
        internal void Answer(int index)
        {
            if (!_has || _resultLeft > 0f || MapRoadMoments.Busy || index < 0 || index >= 2)
                return;
            var type = _shown.Moment.Type.ToString();
            var choice = _shown.Moment.Choices[Order(index)].ChoiceId;
            var sent = MapRoadMoments.TryAnswer(_shown.DeliveryId, choice);
            AppAnalytics.Events.RoadMoment(type, choice, sent);
            _dirty = true;
        }

        /// <summary>The first answer ("help", "take") is the one that does something: it stands at the right, in amber.</summary>
        static int Order(int button) => button == 1 ? 0 : 1;

        /// <summary>The cross: a result goes, a question is put away (the truck's bubble brings it back). Sends nothing.</summary>
        internal void CloseTapped()
        {
            _dirty = true;
            if (_resultLeft > 0f)
            {
                _resultLeft = 0f;
                return;
            }

            if (!_has || MapRoadMoments.IsBusy(_shown.DeliveryId))
                return;
            AppAnalytics.Events.RoadMoment(_shown.Moment.Type.ToString(), "ignore", false);
            MapRoadMoments.Close(_shown.DeliveryId);
        }

        /// <summary>A tap on the words: the map brings the truck into its open part above the strip. Sends nothing.</summary>
        internal void ShowTruck()
        {
            if (_resultLeft > 0f)
            {
                CloseTapped();
                return;
            }

            var layer = _has ? MapRouteLayer.Current : null;
            if (layer == null || !layer.TryVehicle(_shown.DeliveryId, out _point[0]))
                return;
            if (_rig == null)
                _rig = FindAnyObjectByType<MapCameraRig>();
            if (_rig != null)
                _rig.FramePoints(_point, 1, OpenMap);
        }

        Rect OpenMap
        {
            get
            {
                var point = UiScale.Screen(_height);
                var screenSafe = Rect.MinMaxRect(_safe.xMin, _safe.yMin - _lift, _safe.xMax, _safe.yMax);
                MapPlayArea.Chrome(_width, _height, screenSafe, point, out var top, out _);
                var edge = 28f * point;
                var bottom = _placed.yMax + edge;
                return Rect.MinMaxRect(_safe.xMin + edge, bottom, _safe.xMax - edge, Mathf.Max(bottom + 1f, top.yMin - edge));
            }
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : MapDispatchCard.Resolve(key) ?? "";
        }

        void Paint(DateTime now)
        {
            if (_card == null)
                Build(_unit);
            var result = _resultLeft > 0f;
            var moment = result ? _answered : _shown;
            var type = moment.Moment.Type;
            var culture = LocaleService.CurrentCulture;
            var picture = result ? MapRoadMomentCopy.Picture(type, _answer.ChoiceId) : MapRoadMomentCopy.Picture(type);
            _picture.gameObject.SetActive(picture != null);
            _plate.gameObject.SetActive(picture == null);
            if (picture != null)
                _picture.sprite = picture;
            else
                _icon.sprite = UiIcons.Get(MapRoadMomentCopy.Icon(type));
            for (var i = 0; i < 2; i++)
            {
                _buttons[i].gameObject.SetActive(!result);
                _captions[i].gameObject.SetActive(!result);
                _costs[i].gameObject.SetActive(!result);
            }

            _track.gameObject.SetActive(!result);
            _story.gameObject.SetActive(!result);
            _money.gameObject.SetActive(result && _answer.RewardMinor != 0);
            _xp.gameObject.SetActive(result && _answer.RewardXp > 0);
            var crowd = result && _answer.Crowd.Present;
            _crowd.gameObject.SetActive(crowd);
            _crowdSame.gameObject.SetActive(crowd);
            _crowdOther.gameObject.SetActive(crowd);
            _crowdSameBar.gameObject.SetActive(crowd);
            _crowdOtherBar.gameObject.SetActive(crowd && _answer.Crowd.OtherPct > 0);
            var plate = MapRoadMomentCopy.Truck(moment.TruckId, Line);
            if (result)
            {
                _title.text = _missed ? Line(OpsContent.MomentOver) : MapRoadMomentCopy.Outcome(moment, _answer, culture, Line);
                _truck.text = MapDispatchCopy.Join(plate, MapRoadMomentCopy.When(_answer.ExtraMs, culture, Line));
                _truck.color = MapHudPalette.InkMuted;
                _money.text = MapRoadMomentCopy.Money(_answer.RewardMinor, moment.Moment.Currency, moment.Moment.Scale, culture);
                _money.color = _answer.RewardMinor > 0 ? MapHudPalette.Amber : MapHudPalette.InkSecondary;
                _xp.text = MapRoadMomentCopy.Xp(_answer.RewardXp, culture, Line);
                if (crowd)
                {
                    _crowd.text = MapRoadMomentCopy.Crowd(_answer.Crowd, Line);
                    _crowdSame.text = MapRoadMomentCopy.Percent(_answer.Crowd.SamePct, culture);
                    _crowdOther.text = MapRoadMomentCopy.Percent(_answer.Crowd.OtherPct, culture);
                }

                LayoutResult();
                return;
            }

            _title.text = Line(MapRoadMomentCopy.TitleKey(type));
            _story.text = MapRoadMomentCopy.Story(moment, culture, Line);
            var left = moment.Moment.ClosesAtUtc - now;
            _leftBucket = MapCountdownCopy.Bucket(left);
            var message = Line(MapRoadMoments.MessageFor(moment.DeliveryId));
            _truck.text = message.Length > 0
                ? message
                : string.Format(culture, Line(OpsContent.MomentLeft), plate, MapCountdownCopy.Short(left, culture, Line));
            _truck.color = message.Length > 0 ? MapDispatchCopy.ErrorColor : MapHudPalette.InkMuted;
            var sending = MapRoadMoments.SendingChoice(moment.DeliveryId);
            var open = "<color=#" + ColorUtility.ToHtmlStringRGB(MapHudPalette.Amber) + ">";
            for (var i = 0; i < 2; i++)
            {
                var choice = moment.Moment.Choices[Order(i)];
                var face = _buttons[i].GetComponent<UiButtonFace>();
                if (sending == choice.ChoiceId)
                {
                    face.Load(Line(MapRoadMoments.Checking ? OpsContent.ClaimChecking : OpsContent.RouteSending));
                }
                else
                {
                    face.Enable();
                    face.Label.text = Line(MapRoadMomentCopy.ChoiceKey(choice.ChoiceId));
                    _buttons[i].interactable = sending.Length == 0;
                }

                _captions[i].text = MapRoadMomentCopy.Gain(choice, moment.Moment.Currency, moment.Moment.Scale, culture, Line, open, "</color>");
                _costs[i].text = MapRoadMomentCopy.Cost(choice, moment.Moment.Currency, moment.Moment.Scale, culture, Line);
            }

            Layout();
            Pass(now);
        }

        void Layout()
        {
            var point = UiScale.Screen(_height);
            var width = Mathf.Min(MaxWidth * point, _safe.width - UiMetrics.Edge * 2f * point);
            var w = width / point;
            const float close = UiMetrics.IconButtonBox;
            const float buttonsH = ButtonHeight + 3f + CaptionHeight * 2f;
            var text = Pad + Picture + Gap + 2f;
            // On a tablet-shaped screen the buttons give up a little width before they go under the text: the map stays in sight.
            var free = w - text - Gap * 3f - close - Pad;
            var button = Mathf.Clamp((free - RoomyTextWidth) * 0.5f, MinButtonWidth, ButtonWidth);
            var beside = free - button * 2f;
            var stacked = beside < MinTextWidth;
            var words = TitleHeight + StoryHeight + TruckHeight;
            var inner = Mathf.Max(words, Picture) + (stacked ? Gap + buttonsH : 0f);
            Raise(w, inner + Pad * 2f + LineHeight, point);

            var textW = stacked ? w - text - Gap - close - Pad : beside;
            PlacePicture(Pad + (Mathf.Max(words, Picture) - Picture) * 0.5f);
            Set(_title.rectTransform, text, Pad, textW, TitleHeight);
            Set(_story.rectTransform, text, Pad + TitleHeight, textW, StoryHeight);
            Set(_truck.rectTransform, text, Pad + TitleHeight + StoryHeight, textW, TruckHeight);
            Fit(_title, UiType.CardTitleStrong, 12f);
            MapTextFit.Words(_story, _story.text, UiType.Secondary.FontSize(_unit), Mathf.RoundToInt(11f * _unit));
            _story.verticalOverflow = VerticalWrapMode.Overflow;
            Fit(_truck, UiType.Label, 11f);
            Set((RectTransform)_show.transform, 0f, 0f, text + textW, stacked ? Pad + words : inner + Pad * 2f);
            Set((RectTransform)_close.transform, w - Pad - close, Pad, close, close);

            var each = stacked ? (w - Pad * 2f - Gap) * 0.5f : button;
            var top = stacked ? Pad + Mathf.Max(words, Picture) + Gap : Pad + (inner - buttonsH) * 0.5f;
            var right = stacked ? w - Pad : w - Pad - close - Gap;
            for (var i = 0; i < 2; i++)
            {
                var x = right - each * (2 - i) - Gap * (1 - i);
                Set((RectTransform)_buttons[i].transform, x, top, each, ButtonHeight);
                Set(_captions[i].rectTransform, x - Gap * 0.5f, top + ButtonHeight + 3f, each + Gap, CaptionHeight);
                _buttons[i].GetComponent<UiButtonFace>().FitTouch();
                Set(_costs[i].rectTransform, x - Gap * 0.5f, top + ButtonHeight + 3f + CaptionHeight, each + Gap, CaptionHeight);
                Fit(_captions[i], UiType.Label, 10.5f);
                Fit(_costs[i], UiType.Label, 10.5f);
            }

            UiButtons.FillHeight(_buttons[1]);
            Set(_track.rectTransform, Pad, Pad + inner + (Pad - LineHeight) * 0.5f + 1f, w - Pad * 2f, LineHeight);
        }

        void LayoutResult()
        {
            var point = UiScale.Screen(_height);
            var w = Mathf.Min(ResultWidth, _safe.width / point - UiMetrics.Edge * 2f);
            const float close = UiMetrics.IconButtonBox;
            const float inner = Picture;
            var crowd = _crowd.gameObject.activeSelf;
            var height = inner + Pad * 2f + (crowd ? Gap + CrowdHeight : 0f);
            Raise(w, height, point);
            var paid = _money.gameObject.activeSelf || _xp.gameObject.activeSelf;
            var text = Pad + Picture + Gap + 2f;
            var textW = w - text - Pad - close - Gap - (paid ? RewardWidth + Gap : 0f);
            PlacePicture(Pad);
            const float lines = 37f + TruckHeight;
            var y = Pad + (inner - lines) * 0.5f;
            Set(_title.rectTransform, text, y, textW, 37f);
            Set(_truck.rectTransform, text, y + 37f, textW, TruckHeight);
            _title.alignment = TextAnchor.MiddleLeft;
            MapTextFit.Words(_title, _title.text, UiType.CardTitleStrong.FontSize(_unit), Mathf.RoundToInt(12f * _unit));
            _title.verticalOverflow = VerticalWrapMode.Overflow;
            Fit(_truck, UiType.Label, 11f);
            var x = w - Pad - close - Gap - RewardWidth;
            var both = _money.gameObject.activeSelf && _xp.gameObject.activeSelf;
            Set(_money.rectTransform, x, Pad + (inner - (both ? 42f : 24f)) * 0.5f, RewardWidth, 24f);
            Set(_xp.rectTransform, x, Pad + (both ? (inner - 42f) * 0.5f + 25f : (inner - 17f) * 0.5f), RewardWidth, 17f);
            Fit(_money, UiType.PanelTitle, 13f);
            Fit(_xp, UiType.Secondary, 11f);
            Set((RectTransform)_close.transform, w - Pad - close, Pad, close, close);
            Set((RectTransform)_show.transform, 0f, 0f, w - Pad - close - Gap, height);
            if (crowd)
                LayoutCrowd(w, Pad + inner + Gap);
        }

        /// <summary>One line under the result: the sentence, then the two shares at the ends of one split bar.</summary>
        void LayoutCrowd(float w, float y)
        {
            Set(_crowd.rectTransform, Pad, y, CrowdTextWidth, CrowdHeight);
            Fit(_crowd, UiType.Secondary, 11f);
            var x = Pad + CrowdTextWidth + Gap;
            Set(_crowdSame.rectTransform, x, y, CrowdPercentWidth, CrowdHeight);
            Fit(_crowdSame, UiType.CardTitleStrong, 11f);
            Set(_crowdOther.rectTransform, w - Pad - CrowdPercentWidth, y, CrowdPercentWidth, CrowdHeight);
            Fit(_crowdOther, UiType.Secondary, 11f);
            _crowdLeft = x + CrowdPercentWidth + Gap;
            _crowdWidth = w - Pad - CrowdPercentWidth - Gap - _crowdLeft;
            _crowdTop = y + (CrowdHeight - CrowdBar) * 0.5f;
            SlideCrowd();
        }

        /// <summary>The bar starts even and slides to where the drivers are.</summary>
        void SlideCrowd()
        {
            const float seam = 2f;
            var done = 1f - Mathf.Clamp01(_crowdSlide / CrowdSlideSeconds);
            var share = Mathf.Lerp(0.5f, _answer.Crowd.SamePct * 0.01f, 1f - done * done * done);
            var whole = _answer.Crowd.OtherPct == 0;
            var same = whole ? _crowdWidth : Mathf.Clamp((_crowdWidth - seam) * share, CrowdBar, _crowdWidth - seam - CrowdBar);
            Set(_crowdSameBar.rectTransform, _crowdLeft, _crowdTop, same, CrowdBar);
            if (!whole)
                Set(_crowdOtherBar.rectTransform, _crowdLeft + same + seam, _crowdTop, _crowdWidth - same - seam, CrowdBar);
        }

        /// <summary>The card's size in points, centred above the tab bar.</summary>
        void Raise(float w, float h, float point)
        {
            var screenSafe = Rect.MinMaxRect(_safe.xMin, _safe.yMin - _lift, _safe.xMax, _safe.yMax);
            MapPlayArea.Chrome(_width, _height, screenSafe, point, out _, out var tabBar);
            _placed = new Rect(_safe.center.x - w * point * 0.5f, tabBar.yMax + Gap * point, w * point, h * point);
            MapManagementLayout.Place(_card, _placed, _safe, point / _unit);
        }

        void PlacePicture(float y)
        {
            Set(_picture.rectTransform, Pad, y, Picture, Picture);
            Set(_plate.rectTransform, Pad, y, Picture, Picture);
            Set((RectTransform)_icon.transform, (Picture - 34f) * 0.5f, (Picture - 34f) * 0.5f, 34f, 34f);
        }

        void Fit(Text label, UiTextStyle style, float floorPoints)
        {
            var size = style.FontSize(_unit);
            MapTextFit.Line(label, label.text, size, Mathf.Min(size, Mathf.RoundToInt(floorPoints * _unit)));
            // A line a little taller than its row must not vanish (seen at 1920×1080).
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        void Set(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * _unit, -y * _unit);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width) * _unit, height * _unit);
        }

        void Build(float unit)
        {
            _unit = unit;
            if (_card != null)
            {
                if (Application.isPlaying)
                    Destroy(_card.gameObject);
                else
                    DestroyImmediate(_card.gameObject);
            }

            OverlayWidgets.Stretch((RectTransform)transform);
            _card = UiGlass.Panel(transform, "RoadMomentCard", unit, out var fill);
            fill.raycastTarget = true;
            MapPanelCover.Mark(_card);
            _cover = _card.GetComponent<MapPanelCover>();
            var reach = OverlayWidgets.Image(_card, "RoadMomentShow", Color.clear, false, true);
            _show = reach.gameObject.AddComponent<Button>();
            _show.transition = Selectable.Transition.None;
            _show.onClick.AddListener(ShowTruck);
            _plate = UiGlass.Plate(_card, "Plate", MapHudPalette.Well, UiMetrics.RadiusCard, unit, false);
            _icon = UiGlass.Icon(_plate.transform, "Icon", UiIcons.RoadEvent, 34f, MapHudPalette.Cyan, unit);
            _picture = OverlayWidgets.Image(_card, "Picture", Color.white, false, false);
            _picture.preserveAspect = true;
            _title = UiGlass.Label(_card, "Title", UiType.CardTitleStrong, unit);
            _title.alignment = TextAnchor.MiddleLeft;
            _story = UiGlass.Label(_card, "Story", UiType.Secondary, unit);
            _story.alignment = TextAnchor.UpperLeft;
            _truck = UiGlass.Label(_card, "Truck", UiType.Label, unit);
            _truck.alignment = TextAnchor.MiddleLeft;
            _money = UiGlass.Label(_card, "Money", UiType.PanelTitle, unit);
            _money.alignment = TextAnchor.MiddleRight;
            _xp = UiGlass.Label(_card, "Xp", UiType.Secondary, unit);
            _xp.alignment = TextAnchor.MiddleRight;
            _crowd = UiGlass.Label(_card, "Crowd", UiType.Secondary, unit);
            _crowd.alignment = TextAnchor.MiddleLeft;
            _crowdSame = UiGlass.Label(_card, "CrowdSame", UiType.CardTitleStrong, unit);
            _crowdSame.alignment = TextAnchor.MiddleRight;
            _crowdSame.color = MapHudPalette.Cyan;
            _crowdOther = UiGlass.Label(_card, "CrowdOther", UiType.Secondary, unit);
            _crowdOther.alignment = TextAnchor.MiddleLeft;
            _crowdOther.color = MapHudPalette.InkMuted;
            _crowdSameBar = UiGlass.Plate(_card, "CrowdSameBar", MapHudPalette.Cyan, CrowdBar * 0.5f, unit, false);
            _crowdOtherBar = UiGlass.Plate(_card, "CrowdOtherBar", MapHudPalette.InkMuted, CrowdBar * 0.5f, unit, false);
            for (var i = 0; i < 2; i++)
            {
                var index = i;
                _buttons[i] = i == 0
                    ? UiButtons.Secondary(_card, "RoadMomentLeft", unit)
                    : UiButtons.Primary(_card, "RoadMomentRight", unit);
                _buttons[i].onClick.AddListener(() => Answer(index));
                _captions[i] = UiGlass.Label(_card, "Caption" + i, UiType.Label, unit);
                _captions[i].alignment = TextAnchor.MiddleCenter;
                _captions[i].color = MapHudPalette.InkSecondary;
                // Only our own formatted numbers go in: what an answer pays is written in the reward's colour.
                _captions[i].supportRichText = true;
                _costs[i] = UiGlass.Label(_card, "Cost" + i, UiType.Label, unit);
                _costs[i].alignment = TextAnchor.MiddleCenter;
                _costs[i].color = MapHudPalette.Warn;
            }

            _close = UiButtons.Icon(_card, "RoadMomentClose", UiIcons.Close, unit);
            _close.onClick.AddListener(CloseTapped);
            _track = UiGlass.Plate(_card, "Track", MapHudPalette.Well, LineHeight * 0.5f, unit, false);
            _fill = UiGlass.Plate(_track.transform, "Fill", MapHudPalette.Cyan, LineHeight * 0.5f, unit, false);
            _fill.rectTransform.anchorMin = Vector2.zero;
            _fill.rectTransform.anchorMax = Vector2.one;
            _fill.rectTransform.offsetMin = Vector2.zero;
            _fill.rectTransform.offsetMax = Vector2.zero;
            _card.gameObject.SetActive(false);
        }
    }
}
