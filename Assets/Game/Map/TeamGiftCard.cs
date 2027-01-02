using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// "Your team is growing": the card of the second truck (<see cref="TeamGift"/>). First the truck with its driver and one
    /// button to welcome them; once the server gave them, their plate and name from the fleet and the way to their first job.
    /// When the level has just been reached the same card says so, with the level-up's sound and confetti: one card, not two.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TeamGiftCard : MonoBehaviour
    {
        public const string ObjectName = "TeamGiftCard";

        const float Width = 360f;
        const float Inset = 6f;
        const float PictureHeight = 138f;
        const float Pad = 16f;
        const float TitleHeight = 24f;
        const float NameHeight = 24f;

        static TeamGiftCard _shown;

        RectTransform _card;
        Text _level;
        Text _title;
        Text _body;
        Text _driver;
        RectTransform _plate;
        Button _take;
        Button _see;
        Button _job;
        Button _later;
        float _unit;
        int _width;
        int _height;
        int _version = -1;
        bool _dirty;
        FacilityEffectsSettings _effects;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeInHierarchy;
        public Button TakeButton => _take;
        public Button FindJobButton => _job;
        public Button SeeFleetButton => _see;
        public Button LaterButton => _later;
        public string LevelText => _level != null ? _level.text : "";
        public string TitleText => _title.text;
        public string BodyText => _body != null ? _body.text : "";
        public string PlateText => _plate != null ? _plate.Find("Name").GetComponent<Text>().text : "";
        public string DriverText => _driver != null ? _driver.text : "";
        internal RectTransform CardRect => _card;

        /// <summary>Opens the card on <paramref name="root"/> (a screen's root); null while there is no gift.</summary>
        public static TeamGiftCard Open(RectTransform root)
        {
            if (root == null || !(TeamGift.Waits || TeamGift.TryReceipt(out _)))
                return null;
            var found = root.Find(ObjectName);
            var card = found != null ? found.GetComponent<TeamGiftCard>() : null;
            if (card == null)
            {
                var item = new GameObject(ObjectName, typeof(RectTransform));
                ShellWidgets.Mark(item);
                item.SetActive(false);
                item.transform.SetParent(root, false);
                OverlayWidgets.Stretch((RectTransform)item.transform);
                card = item.AddComponent<TeamGiftCard>();
            }

            _shown = card;
            card.Fit(Screen.width, Screen.height);
            card.transform.SetAsLastSibling();
            card.gameObject.SetActive(true);
            if (TeamGift.ReachedLevel > 0)
                card.Celebrate();
            return card;
        }

        void Celebrate()
        {
            AppAnalytics.Events.LevelUpView(TeamGift.ReachedLevel, 0, false);
            if (!Application.isPlaying)
                return;
            UiSoundPlayer.Play(this, UiSoundCue.LevelUp);
            UiSoundPlayer.Pulse(this, UiHapticMoment.LevelUp);
            UiCelebration.Attach((RectTransform)transform).Play(_card, _level.rectTransform, UiFeel.Read(ref _effects));
        }

        /// <summary>Draws the card for a screen (tests give their own).</summary>
        internal void Fit(float width, float height)
        {
            var scale = MapHudLayout.CanvasScale(width, height);
            _unit = Mathf.Max(0.01f, UiScale.Unit(height, scale < 0.0001f ? 1f : scale));
            _width = Mathf.RoundToInt(width);
            _height = Mathf.RoundToInt(height);
            Build();
        }

        void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += OnLocale;
        }

        void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            if (_shown == this)
                _shown = null;
        }

        void OnLocale(Locale locale)
        {
            _dirty = true;
        }

        void Update()
        {
            // Signed out, or the server had nothing to give: the card goes.
            if (_shown != this || !(TeamGift.Waits || TeamGift.Busy || TeamGift.TryReceipt(out _)))
                gameObject.SetActive(false);
            else if (Screen.width != _width || Screen.height != _height)
                Fit(Screen.width, Screen.height);
            else if (_dirty || _version != TeamGift.Version)
                Build();
        }

        void Claim()
        {
            if (TeamGift.Claim())
                Build();
        }

        void FindJob()
        {
            if (TeamGift.TryReceipt(out var receipt))
                MapJobsEquipmentSelection.Prefer(receipt.TruckId, receipt.DriverId);
            Close();
            var shell = MapCommandShell.Find(gameObject.scene);
            if (shell != null)
                shell.OpenJobs(MapJobCategory.Available);
            else
                AppNavigation.ShowTab(AppTab.Contracts);
        }

        void SeeFleet()
        {
            Close();
            AppNavigation.ShowTab(AppTab.Fleet);
        }

        void Later()
        {
            TeamGift.PutOff();
            gameObject.SetActive(false);
        }

        void Close()
        {
            TeamGift.Dismiss();
            gameObject.SetActive(false);
        }

        static string Line(string key)
        {
            return FacilityHud.Lookup(OpsContent.Table, key);
        }

        void Build()
        {
            _version = TeamGift.Version;
            // Its confetti goes with the old card.
            if (TryGetComponent<UiCelebration>(out var party))
            {
                party.Stop();
                if (Application.isPlaying)
                    Destroy(party);
                else
                    DestroyImmediate(party);
            }

            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var old = transform.GetChild(i).gameObject;
                old.transform.SetParent(null, false);
                if (Application.isPlaying)
                    Destroy(old);
                else
                    DestroyImmediate(old);
            }

            var first = _card == null;
            var came = TeamGift.TryReceipt(out var receipt);
            var u = _unit;
            _level = _body = _driver = null;
            _plate = null;
            _take = _see = _job = _later = null;
            var veil = OverlayWidgets.Image(transform, "Veil", OverlayWidgets.Dim, false, true);
            OverlayWidgets.Stretch(veil.rectTransform);
            _card = UiGlass.Panel(transform, "Card", u, out var fill);
            fill.color = OverlayWidgets.OpaqueCard;
            fill.raycastTarget = true;
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            _card.anchoredPosition = Vector2.zero;
            MapPanelCover.Mark(_card);
            if (first)
                UiPanelFade.Attach(_card.gameObject);

            var window = MapPackWidgets.Window(_card, "Scene", Inset, Inset, Width - Inset * 2f, PictureHeight, UiMetrics.RadiusCard, MapPackWidgets.Base, u);
            var picture = MapPackWidgets.Picture(window, "Picture", FleetPictures.Get(FleetPictures.ShopTruck), 0f, 0f, Width - Inset * 2f, PictureHeight, 0.5f, 0.5f, u);
            picture.uvRect = FleetPictures.Band(FleetPictures.ShopTruck, (Width - Inset * 2f) / PictureHeight);
            OverlayWidgets.Stretch(picture.rectTransform);

            var y = Inset + PictureHeight + 12f;
            const float inner = Width - Pad * 2f;
            if (!came && TeamGift.ReachedLevel > 0)
            {
                _level = UiGlass.Label(_card, "Level", UiType.PanelTitle, u);
                _level.text = Line(OpsContent.LevelUpTitle);
                _level.color = MapHudPalette.Cyan;
                _level.alignment = TextAnchor.MiddleCenter;
                MapPackWidgets.Put(_level.rectTransform, Pad, y, inner, TitleHeight, u);
                MapPackWidgets.FitLine(_level, UiType.Body.Size, u);
                y += TitleHeight + 2f;
            }

            _title = UiGlass.Label(_card, "Title", UiType.PanelTitle, u);
            _title.text = Line(came ? OpsContent.ShopBoughtTruck : OpsContent.TeamGiftTitle);
            _title.alignment = TextAnchor.MiddleCenter;
            MapPackWidgets.Put(_title.rectTransform, Pad, y, inner, TitleHeight, u);
            MapPackWidgets.FitLine(_title, UiType.Body.Size, u);
            y += TitleHeight + 6f;
            y = came ? Came(receipt, y, inner) : Waits(y, inner);
            _card.sizeDelta = new Vector2(Width * u, (y + Pad) * u);
            // The tables may still be loading: drawn again next frame.
            _dirty = _title.text.Length == 0;
        }

        /// <summary>The gift waits: what it is for, and the button; after a lost answer the line says to tap once more.</summary>
        float Waits(float y, float inner)
        {
            _body = UiGlass.Label(_card, "Body", UiType.Body, _unit);
            _body.alignment = TextAnchor.UpperCenter;
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Overflow;
            _body.text = TeamGift.MessageKey.Length > 0
                ? Line(TeamGift.MessageKey)
                : OverlayWidgets.Format(Line(OpsContent.TeamGiftBody), TeamGift.Level.ToString(LocaleService.CurrentCulture));
            MapPackWidgets.Put(_body.rectTransform, Pad, y, inner, 17f, _unit);
            var high = Mathf.Ceil(_body.preferredHeight / _unit) + 2f;
            MapPackWidgets.Put(_body.rectTransform, Pad, y, inner, high, _unit);
            y += high + 12f;
            _take = UiButtons.Primary(_card, "Take", _unit);
            var face = _take.GetComponent<UiButtonFace>();
            if (TeamGift.Busy)
                face.Load(Line(OpsContent.TeamGiftTake));
            else
                face.Label.text = Line(OpsContent.TeamGiftTake);
            _take.onClick.AddListener(Claim);
            if (TeamGift.MessageKey.Length == 0)
            {
                MapPackWidgets.Put((RectTransform)_take.transform, Pad, y, inner, UiMetrics.PrimaryHeight, _unit);
                return y + UiMetrics.PrimaryHeight;
            }

            // No answer: nobody is held here. "Later" goes back to the game, the gift asks again in a while.
            const float gap = 10f;
            var wide = (inner - gap) * 0.5f;
            _later = UiButtons.Secondary(_card, "Later", _unit);
            _later.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.OfflineLater);
            _later.onClick.AddListener(Later);
            MapPackWidgets.Put((RectTransform)_later.transform, Pad, y + UiMetrics.PrimaryHeight - UiMetrics.SecondaryHeight - UiMetrics.PrimaryEdge, wide, UiMetrics.SecondaryHeight, _unit);
            MapPackWidgets.Put((RectTransform)_take.transform, Pad + wide + gap, y, wide, UiMetrics.PrimaryHeight, _unit);
            return y + UiMetrics.PrimaryHeight;
        }

        /// <summary>They are here: the plate and the driver's name as one line in the middle, then "See in fleet" and "Find a job".</summary>
        float Came(MapShopReceipt receipt, float y, float inner)
        {
            const float gap = 10f;
            var plateW = 0f;
            if (receipt.Plate.Length > 0)
                MapFleetView.Title(_card, true, receipt.Plate, UiType.CardTitleStrong, NameHeight, _unit, out _plate, out plateW, receipt.PlateCountry);
            _driver = UiGlass.Label(_card, "Driver", UiType.CardTitleStrong, _unit);
            _driver.text = receipt.DriverName;
            _driver.alignment = TextAnchor.MiddleLeft;
            var most = inner - (plateW > 0f ? plateW + gap : 0f);
            MapPackWidgets.Put(_driver.rectTransform, 0f, y, most, NameHeight, _unit);
            MapPackWidgets.FitLine(_driver, UiType.MinPoints, _unit);
            var nameW = receipt.DriverName.Length > 0 ? Mathf.Min(most, MapTextFit.Width(_driver, _driver.text) / _unit + 1f) : 0f;
            var all = plateW + (plateW > 0f && nameW > 0f ? gap : 0f) + nameW;
            var x = (Width - all) * 0.5f;
            if (_plate != null)
                MapPackWidgets.Put(_plate, x, y, plateW, NameHeight, _unit);
            MapPackWidgets.Put(_driver.rectTransform, x + all - nameW, y, nameW, NameHeight, _unit);
            y += NameHeight + 14f;

            var wide = (inner - gap) * 0.5f;
            _see = UiButtons.Secondary(_card, "SeeFleet", _unit);
            _see.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.ShopSeeFleet);
            _see.onClick.AddListener(SeeFleet);
            MapPackWidgets.Put((RectTransform)_see.transform, Pad, y + UiMetrics.PrimaryHeight - UiMetrics.SecondaryHeight - UiMetrics.PrimaryEdge, wide, UiMetrics.SecondaryHeight, _unit);
            _job = UiButtons.Primary(_card, "FindJob", _unit);
            _job.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.ShopFindJob);
            _job.onClick.AddListener(FindJob);
            MapPackWidgets.Put((RectTransform)_job.transform, Pad + wide + gap, y, wide, UiMetrics.PrimaryHeight, _unit);
            return y + UiMetrics.PrimaryHeight;
        }
    }
}
