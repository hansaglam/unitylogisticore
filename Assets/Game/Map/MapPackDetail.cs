using System;
using System.Collections.Generic;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The window a pack card opens: at the left the region's picture with what the pack holds, at the right what it does
    /// for this company, city by city ("Opens", "Open already" and its LGC, "Opened with Gold" and the Gold that comes
    /// back), the totals under them and the one amber button with the store's price. Every outcome, amount and total is the
    /// snapshot's (getMyStore <c>offer</c>); nothing is added up here. The button starts the purchase (<see cref="MapPackCheckout"/>).
    /// </summary>
    internal sealed class MapPackDetail
    {
        public const string Name = "PackDetail";
        const float MaxWidth = 720f;
        const float Pad = 14f;
        /// <summary>The least width beside the picture that holds a full totals line and a price button.</summary>
        const float OfferW = 374f;
        const float RowH = 34f;
        const float RowGap = 4f;
        const float ThumbW = 52f;

        public RectTransform Window { get; private set; }
        public Button Buy { get; private set; }
        public Button Close { get; private set; }
        public Text Total { get; private set; }
        public ScrollRect Scroll { get; private set; }
        public readonly List<Text> Labels = new List<Text>(32);

        float _unit;
        bool _owned;
        Action<string> _onBuy;
        MapPackShopSnapshot _shop;

        /// <summary>
        /// Builds the window into <paramref name="overlay"/>, whose top <paramref name="top"/> points belong to the top bar,
        /// in the middle of the room the safe area leaves.
        /// </summary>
        public static MapPackDetail Build(RectTransform overlay, float top, float unit, MapPackShopSnapshot shop, MapPack pack, Action onClose, Action<string> onBuy = null)
        {
            var detail = new MapPackDetail { _unit = unit, _shop = shop, _owned = pack.Owned, _onBuy = onBuy };
            var safe = OverlayWidgets.Node(overlay, "Safe");
            OverlayWidgets.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaRect>();
            var hostW = safe.rect.width / unit;
            var hostH = safe.rect.height / unit;
            // The safe area may start under the screen's top; the top bar's height is measured from the screen's.
            var inset = (overlay.rect.height * (1f - safe.anchorMax.y)) / unit;
            var topBar = Mathf.Max(0f, top - inset);
            var w = Mathf.Min(MaxWidth, hostW - UiMetrics.Edge * 2f);
            var h = Mathf.Min(326f, hostH - topBar - UiMetrics.Edge * 2f);
            detail.Window = UiGlass.Panel(safe, Name, unit, out var fill);
            fill.color = new Color(MapHudPalette.Ground.r, MapHudPalette.Ground.g, MapHudPalette.Ground.b, 1f);
            MapPackWidgets.Put(detail.Window, (hostW - w) * 0.5f, topBar + (hostH - topBar - h) * 0.5f, w, h, unit);
            MapPanelCover.Mark(detail.Window);
            // On a squarer screen (a tablet) the window is narrower: the picture gives way first, so the totals never reach the price.
            var pictureW = Mathf.Round(Mathf.Clamp(w - OfferW - Pad * 2f, w * 0.3f, w * 0.36f));
            detail.Picture(pack, pictureW, h);
            detail.Offer(pack, pictureW, w, h, onClose);
            return detail;
        }

        /// <summary>The region at the left, over the window's whole height: tag, name and what the pack holds.</summary>
        void Picture(MapPack pack, float w, float h)
        {
            var frame = MapPackWidgets.Window(Window, "PictureWindow", 1f, 1f, w - 1f, h - 2f, UiMetrics.RadiusPanel - 1f, MapPackWidgets.Base, _unit);
            var lgc = MapPackCopy.Amounts(pack.BaseMinor, 0, _shop);
            var count = 1 + (lgc.Length > 0 ? 1 : 0) + (pack.Gold > 0 ? 1 : 0) + (pack.HasBadge ? 1 : 0);
            const float line = 20f;
            var foot = 26f + 4f + count * line + Pad;
            MapPackWidgets.Scene(frame, pack.PackId, w - 1f, h - 2f - foot - 4f, h - 2f, 0.5f, _unit);
            if (pack.Featured)
                MapPackWidgets.Tag(Window, MapPackCopy.Line(OpsContent.StoreFeatured), 10f, 10f, _unit);
            var y = h - Pad - count * line - 4f - 26f;
            var name = Text(Window, "PackName", UiType.ScreenTitle, MapPackCopy.Name(pack.PackId), Pad, y, w - Pad * 2f, 26f);
            MapPackWidgets.FitLine(name, 15f, _unit);
            y += 30f;
            var style = new UiTextStyle(14f, 17f, true, MapHudPalette.Ink);
            MapPackWidgets.Stat(Window, "PackCities", UiIcons.City, MapPackCopy.Cities(pack.Cities.Length), style, Pad, y, line, _unit);
            y += line;
            // A restored pack brought no LGC again.
            if (lgc.Length > 0)
            {
                MapPackWidgets.Stat(Window, "PackLgc", UiIcons.Wallet, lgc, style, Pad, y, line, _unit);
                y += line;
            }

            if (pack.Gold > 0)
            {
                MapPackWidgets.Stat(Window, "PackGold", null, MapPackCopy.Gold(pack.Gold), style, Pad, y, line, _unit);
                y += line;
            }

            if (pack.HasBadge)
                MapPackWidgets.Stat(Window, "PackBadge", UiIcons.SpeedPremium, MapPackCopy.Line(OpsContent.StoreBadge), style, Pad, y, line, _unit);
        }

        void Offer(MapPack pack, float left, float w, float h, Action onClose)
        {
            var x = left + Pad;
            var inner = w - x - Pad;
            Close = UiButtons.Icon(Window, "PackClose", UiIcons.Close, _unit);
            MapPackWidgets.Put((RectTransform)Close.transform, w - 8f - UiMetrics.IconButtonBox, 8f, UiMetrics.IconButtonBox, UiMetrics.IconButtonBox, _unit);
            Close.GetComponent<UiButtonFace>().FitTouch();
            if (onClose != null)
                Close.onClick.AddListener(() => onClose());
            var title = Text(Window, "ForYou", UiType.PanelTitle, MapPackCopy.Line(OpsContent.StoreForYou), x, 9f, inner - UiMetrics.IconButtonBox - 8f, 24f);
            MapPackWidgets.FitLine(title, UiType.MinPoints, _unit);
            // The two things to know before buying: it is bought once, and the new cities' jobs do not all come at once.
            var once = Text(Window, "Once", UiType.Secondary, Say(pack, out var ink), x, 34f, inner - UiMetrics.IconButtonBox - 8f, 18f);
            once.color = ink;
            MapPackWidgets.FitLine(once, UiType.MinPoints, _unit);

            const float listTop = 58f;
            const float footH = 66f;
            var listH = h - listTop - footH;
            var list = OverlayWidgets.Node(Window, "PackCityList");
            MapPackWidgets.Put(list, x, listTop, inner, listH, _unit);
            list.gameObject.AddComponent<RectMask2D>();
            var hit = list.gameObject.AddComponent<Image>();
            hit.color = OverlayWidgets.Clear;
            var rows = OverlayWidgets.Node(list, "Rows");
            var count = pack.Cities.Length;
            // Six cities are all in sight; more scroll, in rows of the same height.
            var rowH = Mathf.Clamp((listH - RowGap * 5f) / 6f, 26f, RowH);
            var height = count * (rowH + RowGap) - RowGap;
            MapPackWidgets.Put(rows, 0f, 0f, inner, height, _unit);
            Scroll = list.gameObject.AddComponent<ScrollRect>();
            Scroll.viewport = list;
            Scroll.content = rows;
            Scroll.horizontal = false;
            Scroll.vertical = height > listH + 0.5f;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 24f;
            for (var i = 0; i < count; i++)
                City(rows, pack.Cities[i], i * (rowH + RowGap), inner, rowH);

            Foot(pack, x, h - footH, inner, footH);
        }

        /// <summary>The line under the title: what to know before buying, or where the pack or its payment is.</summary>
        string Say(MapPack pack, out Color ink)
        {
            ink = MapHudPalette.Cyan;
            if (pack.Owned)
                return MapPackCopy.Line(pack.Restored ? OpsContent.StoreRestoredLine : OpsContent.StoreOwnedLine);
            var phase = MapPackCopy.PhaseLine(_shop.PhaseOf(pack.ProductId));
            if (phase.Length > 0)
                return phase;
            if (_shop.MessageKey.Length > 0 && _shop.MessageProductId == pack.ProductId)
            {
                ink = MapHudPalette.Warn;
                return MapPackCopy.Line(_shop.MessageKey);
            }

            if (pack.Price.Length == 0)
            {
                ink = MapHudPalette.Warn;
                return MapPackCopy.Line(OpsContent.StoreNoPriceLine);
            }

            ink = UiType.Secondary.Color;
            return MapPackCopy.Line(pack.State == MapPackState.Refunded ? OpsContent.StoreRefundedLine : OpsContent.StoreOnce);
        }

        /// <summary>One city: its banner, its name and what the pack does for it.</summary>
        void City(RectTransform rows, MapPackCity city, float y, float w, float h)
        {
            var row = OverlayWidgets.Node(rows, "City-" + city.CityId);
            MapPackWidgets.Put(row, 0f, y, w, h, _unit);
            var plate = OverlayWidgets.Image(row, "Plate", MapPackWidgets.Base, false, false);
            UiShapes.Round(plate, UiShapes.Fill(), UiMetrics.RadiusBadge * _unit);
            OverlayWidgets.Stretch(plate.rectTransform);
            var thumb = MapPackWidgets.Window(row, "Thumb", 0f, 0f, ThumbW, h, UiMetrics.RadiusBadge, MapPackWidgets.Base, _unit);
            MapPackWidgets.City(thumb, "Banner", city.CityId, 0f, 0f, ThumbW, h, _unit);
            var x = ThumbW + 10f;
            var name = Text(row, "CityName", UiType.CardTitleStrong, MapPackCopy.CityName(city.CityId), x, 0f, 10f, h);
            var nameW = MapTextFit.Width(name, name.text) / _unit + 2f;
            MapPackWidgets.Put(name.rectTransform, x, 0f, nameW, h, _unit);

            const float pad = 10f;
            var right = w - pad;
            if (_owned)
            {
                Right(row, "Outcome", MapPackCopy.Line(city.Outcome == MapPackCityOutcome.Open ? OpsContent.StoreCityOpened : city.Outcome == MapPackCityOutcome.AlreadyOpen ? OpsContent.StoreCityIsOpen : OpsContent.StoreCityPaid), UiType.Section, MapHudPalette.InkSecondary, right, h);
                return;
            }

            if (city.Outcome == MapPackCityOutcome.Open)
            {
                Right(row, "Outcome", MapPackCopy.Line(OpsContent.StoreCityOpens), UiType.Section, MapHudPalette.Cyan, right, h);
                return;
            }

            var gold = city.Outcome == MapPackCityOutcome.GoldReturn;
            var value = gold
                ? MapPackCopy.Fill(OpsContent.StoreGoldBack, MapPackCopy.Number(city.GoldReturn))
                : MapPackCopy.Lgc(city.CreditMinor, _shop);
            right = Right(row, "Value", value, UiType.Section, MapHudPalette.Ink, right, h) - 4f - UiMetrics.IconRow;
            if (gold)
            {
                MapPackWidgets.Gold(row, "ValueIcon", right, (h - UiMetrics.IconRow) * 0.5f, UiMetrics.IconRow, _unit);
            }
            else
            {
                var icon = UiGlass.Icon(row, "ValueIcon", UiIcons.Wallet, UiMetrics.IconRow, MapHudPalette.InkSecondary, _unit);
                MapPackWidgets.Put(icon.rectTransform, right, (h - UiMetrics.IconRow) * 0.5f, UiMetrics.IconRow, UiMetrics.IconRow, _unit);
            }

            // The reason stands between the name and the value, and gives way to both.
            var why = Text(row, "Why", UiType.Secondary, MapPackCopy.Line(gold ? OpsContent.StoreCityByGold : OpsContent.StoreCityIsOpen), 0f, 0f, 10f, h);
            why.alignment = TextAnchor.MiddleRight;
            var from = x + nameW + 8f;
            MapPackWidgets.Put(why.rectTransform, from, 0f, right - 8f - from, h, _unit);
            MapPackWidgets.FitLine(why, UiType.MinPoints, _unit);
        }

        /// <summary>The totals, two lines, and the amber button beside them.</summary>
        void Foot(MapPack pack, float x, float y, float w, float h)
        {
            var buttonW = Mathf.Clamp(w * 0.36f, 120f, 156f);
            var room = w - buttonW - 20f;
            var deducted = _owned ? "" : MapPackCopy.Amounts(pack.DeductionMinor, pack.DeductionGold, _shop);
            var label = Text(Window, "TotalLabel", UiType.Secondary, deducted.Length > 0 ? MapPackCopy.Fill(OpsContent.StoreDeducted, deducted) : MapPackCopy.Line(OpsContent.StoreTotal), x, y + 8f, room, 18f);
            Total = label;
            var style = new UiTextStyle(15f, 18f, true, MapHudPalette.Ink);
            var probe = Text(Window, "Probe", style, "", 0f, 0f, 1f, 1f);
            // Left on (it shows nothing): a switched-off text measures without its canvas.
            Labels.Remove(probe);
            var cities = _owned
                ? MapPackCopy.Fill(pack.OpenCityCount == 1 ? OpsContent.StoreDoneCity : OpsContent.StoreDoneCities, MapPackCopy.Number(pack.OpenCityCount))
                : MapPackCopy.OpenCities(pack.OpenCityCount);
            var lgc = _owned ? MapPackCopy.Amounts(pack.TotalMinor, 0, _shop) : MapPackCopy.Lgc(pack.TotalMinor, _shop);
            var gold = pack.TotalGold > 0 ? MapPackCopy.Gold(pack.TotalGold) : "";
            const float between = 12f;
            float Need(UiTextStyle s)
            {
                return MapPackWidgets.StatWidth(probe, cities, s, _unit) + (lgc.Length > 0 ? between + MapPackWidgets.StatWidth(probe, lgc, s, _unit) : 0f)
                    + (gold.Length > 0 ? between + MapPackWidgets.StatWidth(probe, gold, s, _unit) : 0f);
            }

            // The whole line steps down together before it would reach the button.
            while (style.Size > UiType.MinPoints && Need(style) > room)
                style = new UiTextStyle(style.Size - 1f, style.Line, true, MapHudPalette.Ink);
            // At the smallest size the button gives way, down to a width that still holds a price.
            buttonW = Mathf.Clamp(w - 20f - Need(style), 112f, buttonW);
            if (deducted.Length > 0)
            {
                // "Total, 12.000 LGC taken off": the line has the room the button leaves.
                MapPackWidgets.Put(label.rectTransform, x, y + 8f, w - buttonW - 16f, 18f, _unit);
                MapPackWidgets.FitLine(label, UiType.MinPoints, _unit);
            }

            var top = y + h - 12f - UiMetrics.PrimaryHeight;
            if (_owned)
            {
                MapPackWidgets.OwnedPlate(Window, x + w - buttonW, top + 4f, buttonW, UiMetrics.SecondaryHeight, _unit);
            }
            else
            {
                Buy = MapPackWidgets.Price(Window, "PackBuy", MapPackCopy.Button(_shop, pack.ProductId, pack.Price), true, x + w - buttonW, top, buttonW, UiMetrics.PrimaryHeight, _unit, () =>
                {
                    AppAnalytics.Events.StoreBuyIntent(pack.ProductId);
                    _onBuy?.Invoke(pack.ProductId);
                });
                if (!_shop.CanBuy(pack))
                    Buy.GetComponent<UiButtonFace>().Disable(string.Empty);
            }

            var at = x;
            var lineY = y + 28f;
            at = MapPackWidgets.Stat(Window, "TotalCities", UiIcons.City, cities, style, at, lineY, 22f, _unit) + between;
            if (lgc.Length > 0)
                at = MapPackWidgets.Stat(Window, "TotalLgc", UiIcons.Wallet, lgc, style, at, lineY, 22f, _unit) + between;
            if (gold.Length > 0)
                MapPackWidgets.Stat(Window, "TotalGold", null, gold, style, at, lineY, 22f, _unit);
        }

        float Right(RectTransform row, string name, string text, UiTextStyle style, Color color, float right, float h)
        {
            var label = Text(row, name, style, text, 0f, 0f, 10f, h);
            label.color = color;
            var width = MapTextFit.Width(label, text) / _unit + 1f;
            MapPackWidgets.Put(label.rectTransform, right - width, 0f, width, h, _unit);
            return right - width;
        }

        Text Text(RectTransform parent, string name, UiTextStyle style, string text, float x, float y, float w, float h)
        {
            var label = UiGlass.Label(parent, name, style, _unit);
            label.text = text;
            MapPackWidgets.Put(label.rectTransform, x, y, w, h, _unit);
            Labels.Add(label);
            return label;
        }
    }
}
