using System;
using System.Collections.Generic;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The Shop's packs and Gold, a page each: the packs as picture cards, the recommended one large (owner, 25 Dec), and the Altın products as
    /// growing piles. A card shows only what is read at once: the region's picture, its name, how many
    /// cities, the LGC, the Altın and the badge it brings, and the store's price; a tap opens the city by city window
    /// (<see cref="MapPackDetail"/>). The Shop's trucks and drivers are the third page (<see cref="MapFleetView"/>).
    /// Every number is the snapshot's. Sizes are design points.
    /// </summary>
    internal sealed class MapPackShelf
    {
        const float Gap = 8f;
        const float Pad = 10f;
        const float TitleRow = 20f;

        /// <summary>Narrower than this (the panel that is not opened to full size) the cards stand one under another.</summary>
        const float NarrowPoints = 560f;

        /// <summary>From where the picture starts to go dark to the pack's name: the name stands clear of the picture.</summary>
        const float NameAir = 7f;

        RectTransform _rows;
        MapPackShopSnapshot _shop;
        float _unit;
        float _top;
        Text _probe;
        Action<string> _onPack;
        Action<string> _onGold;

        public readonly List<Button> PackButtons = new List<Button>(3);
        public readonly List<Button> GoldButtons = new List<Button>(3);
        public readonly List<RectTransform> Cards = new List<RectTransform>(6);

        /// <summary>Where the page ends, from the top of the list.</summary>
        public float Bottom { get; private set; }

        /// <summary>
        /// One page of the Shop: the packs, or with <paramref name="gold"/> the Altın products. On a phone's full panel
        /// a page fits <paramref name="visible"/> without scrolling.
        /// </summary>
        public static MapPackShelf Build(RectTransform rows, float w, float visible, float unit, MapPackShopSnapshot shop, bool gold,
            Action<string> onPack, Action<string> onGold)
        {
            var shelf = new MapPackShelf { _rows = rows, _shop = shop, _unit = unit, _onPack = onPack, _onGold = onGold };
            shelf._probe = UiGlass.Label(rows, "Probe", UiType.Secondary, unit);
            shelf._probe.text = "";
            shelf.Notice(w);
            if (gold)
                shelf.GoldPage(w, visible);
            else if (w < NarrowPoints)
                shelf.Stack(w);
            else
                shelf.Showcase(w, visible);
            return shelf;
        }

        // ---------------------------------------------------------------- one large, two beside it

        /// <summary>A refund said once, over the packs: what closed and what comes off the next purchase. In the shop only, never a window.</summary>
        void Notice(float w)
        {
            _top = 0f;
            var text = MapPackCopy.Refund(_shop);
            if (text.Length == 0)
                return;
            var strip = OverlayWidgets.Image(_rows, "RefundNotice", MapPackWidgets.Base, false, false);
            UiShapes.Round(strip, UiShapes.Fill(), UiMetrics.RadiusCard * _unit);
            var icon = UiGlass.Icon(strip.transform, "Icon", UiIcons.Notifications, UiMetrics.IconRow, MapHudPalette.Warn, _unit);
            MapPackWidgets.Put(icon.rectTransform, Pad, 8f, UiMetrics.IconRow, UiMetrics.IconRow, _unit);
            var label = UiGlass.Label(strip.transform, "Text", UiType.Secondary, _unit);
            label.color = MapHudPalette.Ink;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = text;
            var x = Pad + UiMetrics.IconRow + 8f;
            MapPackWidgets.Put(label.rectTransform, x, 7f, w - x - Pad, 18f, _unit);
            var h = Mathf.Ceil(label.preferredHeight / _unit) + 1f;
            MapPackWidgets.Put(label.rectTransform, x, 7f, w - x - Pad, h, _unit);
            MapPackWidgets.Put(strip.rectTransform, 0f, 0f, w, h + 14f, _unit);
            _top = h + 14f + Gap;
        }

        void Showcase(float w, float visible)
        {
            var h = Mathf.Clamp(visible - _top, 176f, 236f);
            var featured = 0;
            for (var i = 0; i < _shop.Packs.Length; i++)
            {
                if (_shop.Packs[i].Featured)
                    featured = i;
            }

            var others = _shop.Packs.Length - 1;
            var heroW = others > 0 ? w * 0.43f : w;
            if (_shop.Packs.Length > 0)
                Hero(_shop.Packs[featured], 0f, _top, heroW, h);
            var x = heroW + Gap;
            var cardW = others > 0 ? (w - heroW - Gap * others) / others : 0f;
            _statLines = 1;
            for (var i = 0; i < _shop.Packs.Length; i++)
            {
                if (i != featured)
                    _statLines = Mathf.Max(_statLines, StatLines(_shop.Packs[i], cardW - Pad * 2f, UiType.Section));
            }

            for (var i = 0; i < _shop.Packs.Length; i++)
            {
                if (i == featured)
                    continue;
                Tall(_shop.Packs[i], x, _top, cardW, h);
                x += cardW + Gap;
            }

            Bottom = _top + h;
        }

        /// <summary>What Altın does in one line, then its products: side by side, or one under another in a narrow panel.</summary>
        void GoldPage(float w, float visible)
        {
            GoldTitle(w);
            var y = _top + TitleRow + 6f;
            var narrow = w < NarrowPoints;
            var count = Mathf.Max(1, _shop.Products.Length);
            var cardW = narrow ? w : (w - Gap * (count - 1)) / count;
            var cardH = narrow ? 54f : Mathf.Clamp(visible - y, 128f, 188f);
            for (var i = 0; i < _shop.Products.Length; i++)
            {
                if (narrow)
                    GoldWide(_shop.Products[i], 0f, y + i * (cardH + Gap), cardW, cardH);
                else
                    GoldTall(_shop.Products[i], i * (cardW + Gap), y, cardW, cardH);
            }

            Bottom = y + (narrow ? count * (cardH + Gap) - Gap : cardH);
        }

        /// <summary>The recommended pack: a wide picture, the name over its foot, the values and the amber price.</summary>
        void Hero(MapPack pack, float x, float y, float w, float h)
        {
            const float buttonH = UiMetrics.PrimaryHeight;
            var buttonW = Mathf.Clamp(w * 0.36f, 108f, 132f);
            var room = w - Pad * 2f - buttonW - 8f;
            var foot = 32f + Mathf.Max(2, StatLines(pack, room, UiType.Section)) * 18f;
            var card = Card(pack, x, y, w, h, h - foot - NameAir, 0.46f, true);
            Named(card, pack, Pad, h - foot, w - Pad * 2f, UiType.PanelTitle);
            Stats(card, pack, Pad, h - foot + 22f, room, 18f, UiType.Section);
            Buy(card, pack, true, w - Pad - buttonW, h - Pad - buttonH, buttonW, buttonH);
        }

        /// <summary>A pack beside the recommended one: picture on top, then name, values and the price across.</summary>
        void Tall(MapPack pack, float x, float y, float w, float h)
        {
            var foot = 71f + _statLines * 18f;
            var card = Card(pack, x, y, w, h, h - foot - NameAir + 3f, 0.52f, false);
            Named(card, pack, Pad, h - foot + 3f, w - Pad * 2f, UiType.CardTitleStrong);
            Stats(card, pack, Pad, h - foot + 23f, w - Pad * 2f, 18f, UiType.Section);
            Buy(card, pack, false, Pad, h - 8f - UiMetrics.SecondaryHeight, w - Pad * 2f, UiMetrics.SecondaryHeight);
        }

        /// <summary>An Altın product: its pile, the amount and the price.</summary>
        void GoldTall(MapGoldProduct product, float x, float y, float w, float h)
        {
            var card = GoldCard(product, x, y, w, h);
            const float foot = 44f;
            const float reason = 16f;
            // A refund's reason has the card's whole width, over the amount and the price: beside the button it would be cut.
            var less = product.DeductionGold > 0;
            var room = h - foot - 4f - (less ? reason : 0f);
            var pileH = Mathf.Min(room, (w - 8f) / 1.5f);
            MapPackWidgets.Picture(card, "GoldPile", MapPackPictures.Pile(product.Gold), (w - pileH * 1.5f) * 0.5f, 4f + (room - pileH) * 0.5f, pileH * 1.5f, pileH, 0.5f, 0.5f, _unit);
            var buttonW = Mathf.Clamp(w * 0.48f, 84f, 116f);
            var amountW = w - Pad * 2f - buttonW - 6f;
            if (less)
            {
                Reason(card, product, Pad, h - foot - reason, w - Pad * 2f);
                AmountLine(card, product.TotalGold, Pad, h - foot, amountW, UiMetrics.SecondaryHeight);
            }
            else
            {
                AmountLine(card, product.Gold, Pad, h - foot, amountW, UiMetrics.SecondaryHeight);
            }

            BuyGold(card, product, w - 8f - buttonW, h - foot, buttonW);
        }

        // ---------------------------------------------------------------- the panel at its small size

        int _statLines = 1;

        /// <summary>The panel at its small size: every card in the panel's width, one under another, the recommended one first.</summary>
        void Stack(float w)
        {
            _statLines = 1;
            for (var i = 0; i < _shop.Packs.Length; i++)
                _statLines = Mathf.Max(_statLines, StatLines(_shop.Packs[i], w - Pad * 2f, UiType.Section));
            const float h = 156f;
            var y = _top;
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < _shop.Packs.Length; i++)
                {
                    if (_shop.Packs[i].Featured != (pass == 0))
                        continue;
                    Wide(_shop.Packs[i], 0f, y, w, h);
                    y += h + Gap;
                }
            }

            Bottom = y - Gap;
        }

        void Wide(MapPack pack, float x, float y, float w, float h)
        {
            // The name and the price side by side, what the pack brings under both, on one line (two in a narrow card).
            const float line = 17f;
            const float row = UiMetrics.PrimaryHeight;
            var foot = row + 3f + _statLines * line + 6f;
            var card = Card(pack, x, y, w, h, h - foot - 4f, 0.5f, pack.Featured);
            var buttonW = Mathf.Clamp(w * 0.4f, 84f, 100f);
            var top = h - foot;
            Named(card, pack, Pad, top + 10f, w - Pad - 8f - buttonW - 6f, UiType.CardTitleStrong);
            var buttonH = pack.Featured ? UiMetrics.PrimaryHeight : UiMetrics.SecondaryHeight;
            Buy(card, pack, pack.Featured, w - 8f - buttonW, top + (pack.Featured ? 0f : 2f), buttonW, buttonH);
            Stats(card, pack, Pad, top + row + 3f, w - Pad * 2f, line, UiType.Section);
        }

        void GoldWide(MapGoldProduct product, float x, float y, float w, float h)
        {
            var card = GoldCard(product, x, y, w, h);
            var pileH = h - 6f;
            var pileW = Mathf.Min(pileH * 1.5f, w * 0.3f);
            MapPackWidgets.Picture(card, "GoldPile", MapPackPictures.Pile(product.Gold), 2f, 3f + (pileH - pileW / 1.5f) * 0.5f, pileW, pileW / 1.5f, 0.5f, 0.5f, _unit);
            var buttonW = Mathf.Clamp(w * 0.38f, 80f, 100f);
            Amount(card, product, pileW + 4f, 0f, w - pileW - 4f - buttonW - 14f, h);
            BuyGold(card, product, w - 8f - buttonW, (h - UiMetrics.SecondaryHeight) * 0.5f, buttonW);
        }

        // ---------------------------------------------------------------- pieces

        /// <summary>What the product brings; after a refund, what is left of it and why, in a small line under it.</summary>
        void Amount(RectTransform card, MapGoldProduct product, float x, float y, float w, float h)
        {
            if (product.DeductionGold <= 0)
            {
                AmountLine(card, product.Gold, x, y, w, h);
                return;
            }

            const float line = 18f;
            var top = y + (h - line - ReasonHeight) * 0.5f;
            AmountLine(card, product.TotalGold, x, top, w, line);
            Reason(card, product, x, top + line, w);
        }

        const float ReasonHeight = 14f;

        void AmountLine(RectTransform card, int gold, float x, float y, float w, float h)
        {
            var name = UiGlass.Label(card, "GoldAmount", UiType.CardTitleStrong, _unit);
            name.text = MapPackCopy.Gold(gold);
            MapPackWidgets.Put(name.rectTransform, x, y, w, h, _unit);
            MapPackWidgets.FitLine(name, UiType.MinPoints, _unit);
        }

        void Reason(RectTransform card, MapGoldProduct product, float x, float y, float w)
        {
            var why = UiGlass.Label(card, "GoldLess", UiType.Secondary, _unit);
            why.text = MapPackCopy.Fill(OpsContent.StoreGoldLess, MapPackCopy.Number(product.DeductionGold));
            MapPackWidgets.Put(why.rectTransform, x, y, w, ReasonHeight, _unit);
            MapPackWidgets.FitLine(why, UiType.MinPoints, _unit);
        }

        /// <summary>
        /// A pack's button: it opens the pack's window, whatever it says. Amber stays with an offer that can be bought; a
        /// pack the company has shows "Yours" in its place.
        /// </summary>
        void Buy(RectTransform card, MapPack pack, bool main, float x, float y, float w, float h)
        {
            if (pack.Owned)
            {
                var plate = Mathf.Min(h, UiMetrics.SecondaryHeight);
                MapPackWidgets.OwnedPlate(card, x, y + (h - plate) * 0.5f, w, plate, _unit);
                return;
            }

            main &= _shop.CanBuy(pack);
            var tall = main ? h : Mathf.Min(h, UiMetrics.SecondaryHeight);
            PackButtons.Add(MapPackWidgets.Price(card, "PackPrice", MapPackCopy.Button(_shop, pack.ProductId, pack.Price), main, x, y + (h - tall) * 0.5f, w, tall, _unit, () => _onPack?.Invoke(pack.PackId)));
        }

        void BuyGold(RectTransform card, MapGoldProduct product, float x, float y, float w)
        {
            var button = MapPackWidgets.Price(card, "GoldPrice", MapPackCopy.Button(_shop, product.ProductId, product.Price), false, x, y, w, UiMetrics.SecondaryHeight, _unit, () =>
            {
                AppAnalytics.Events.StoreBuyIntent(product.ProductId);
                _onGold?.Invoke(product.ProductId);
            });
            if (!_shop.CanBuy(product))
                button.GetComponent<UiButtonFace>().Disable(string.Empty);
            GoldButtons.Add(button);
        }

        /// <summary>A pack's card: the picture on top fades into the dark foot; the whole card opens the window.</summary>
        RectTransform Card(MapPack pack, float x, float y, float w, float h, float pictureH, float focusX, bool main)
        {
            var card = OverlayWidgets.Node(_rows, "Pack-" + pack.PackId);
            MapPackWidgets.Put(card, x, y, w, h, _unit);
            var window = MapPackWidgets.Window(card, "Window", 0f, 0f, w, h, UiMetrics.RadiusPanel, MapPackWidgets.Base, _unit);
            // The road under the truck runs on beneath the foot, so the truck stands clear of the name.
            MapPackWidgets.Scene(window, pack.PackId, w, pictureH, h, focusX, _unit);
            var line = UiGlass.Outline(card, main ? MapHudPalette.Cyan : MapHudPalette.Line, UiMetrics.RadiusPanel, main ? UiMetrics.LineSelected : UiMetrics.LineWidth, _unit);
            line.fillCenter = false;
            var plate = window.GetComponent<Image>();
            plate.raycastTarget = true;
            MapPackWidgets.Tappable(card, plate, () => _onPack?.Invoke(pack.PackId));
            if (pack.Featured)
                MapPackWidgets.Tag(card, MapPackCopy.Line(OpsContent.StoreFeatured), 8f, 8f, _unit);
            // The badge is the one thing a pack brings that is not an amount: it is pinned to the
            // picture, at the right: the mountain's peak is at the left.
            if (pack.HasBadge)
                MapPackWidgets.BadgeTag(card, MapPackCopy.Line(OpsContent.StoreBadge), w - 8f, 8f, _unit);
            Cards.Add(card);
            return card;
        }

        RectTransform GoldCard(MapGoldProduct product, float x, float y, float w, float h)
        {
            var card = UiGlass.Card(_rows, "Gold-" + product.Gold, _unit, out var fill);
            fill.color = MapPackWidgets.Base;
            MapPackWidgets.Put(card, x, y, w, h, _unit);
            Cards.Add(card);
            return card;
        }

        void Named(RectTransform card, MapPack pack, float x, float y, float w, UiTextStyle style)
        {
            var name = UiGlass.Label(card, "PackName", style, _unit);
            name.text = MapPackCopy.Name(pack.PackId);
            MapPackWidgets.Put(name.rectTransform, x, y, w, style.Line + 2f, _unit);
            MapPackWidgets.FitLine(name, UiType.MinPoints, _unit);
        }

        const float between = 10f;

        /// <summary>How many lines <see cref="Stats"/> takes in this width.</summary>
        int StatLines(MapPack pack, float w, UiTextStyle style)
        {
            style = new UiTextStyle(style.Size, style.Line, true, MapHudPalette.Ink);
            var lines = 1;
            var at = 0f;
            void Add(string text)
            {
                var width = MapPackWidgets.StatWidth(_probe, text, style, _unit);
                if (at > 0f && at + width > w + 0.5f)
                {
                    at = 0f;
                    lines++;
                }

                at += width + between;
            }

            Add(MapPackCopy.Cities(pack.Cities.Length));
            if (pack.Gold > 0)
                Add(MapPackCopy.Gold(pack.Gold));
            if (MapPackCopy.Amounts(pack.BaseMinor, 0, _shop).Length > 0)
                Add(MapPackCopy.Lgc(pack.BaseMinor, _shop));
            return lines;
        }

        /// <summary>What the pack brings, in one line; a second line when the card is too narrow. Never cut.</summary>
        void Stats(RectTransform card, MapPack pack, float x, float y, float w, float line, UiTextStyle style)
        {
            style = new UiTextStyle(style.Size, style.Line, true, MapHudPalette.Ink);
            var at = x;
            void Add(string name, string icon, string text)
            {
                var width = MapPackWidgets.StatWidth(_probe, text, style, _unit);
                if (at > x && at + width > x + w + 0.5f)
                {
                    at = x;
                    y += line;
                }

                at = MapPackWidgets.Stat(card, name, icon, text, style, at, y, line, _unit) + between;
            }

            Add("PackCities", UiIcons.City, MapPackCopy.Cities(pack.Cities.Length));
            // Gold goes before the LGC: the two short values share a line where a card is narrow.
            if (pack.Gold > 0)
                Add("PackGold", null, MapPackCopy.Gold(pack.Gold));
            // A restored pack brought no LGC again.
            if (MapPackCopy.Amounts(pack.BaseMinor, 0, _shop).Length > 0)
                Add("PackLgc", UiIcons.Wallet, MapPackCopy.Lgc(pack.BaseMinor, _shop));
        }

        /// <summary>"Altın" and what it does, over the products.</summary>
        void GoldTitle(float w)
        {
            var title = UiGlass.Label(_rows, "GoldTitle", UiType.Section, _unit);
            title.color = MapHudPalette.Ink;
            title.text = MapPackCopy.Line(OpsContent.HudGold);
            var titleW = MapTextFit.Width(title, title.text) / _unit + 2f;
            const float sign = 18f;
            MapPackWidgets.Gold(_rows, "GoldTitleSign", 2f, _top + (TitleRow - sign) * 0.5f, sign, _unit);
            var from = 2f + sign + 5f;
            MapPackWidgets.Put(title.rectTransform, from, _top, titleW, TitleRow, _unit);
            GoldUse(from + titleW + 10f, _top, w - from - titleW - 10f);
        }

        void GoldUse(float x, float y, float w)
        {
            var use = UiGlass.Label(_rows, "GoldUse", UiType.Secondary, _unit);
            // A Gold purchase under way or one that brought nothing is told here, where its buttons are.
            for (var i = 0; i < _shop.Products.Length; i++)
            {
                var productId = _shop.Products[i].ProductId;
                var said = MapPackCopy.PhaseLine(_shop.PhaseOf(productId));
                var wrong = said.Length == 0 && _shop.MessageKey.Length > 0 && _shop.MessageProductId == productId;
                if (wrong)
                    said = MapPackCopy.Line(_shop.MessageKey);
                if (said.Length == 0)
                    continue;
                use.text = said;
                use.color = wrong ? MapHudPalette.Warn : MapHudPalette.Cyan;
                MapPackWidgets.Put(use.rectTransform, x, y, w, TitleRow, _unit);
                MapPackWidgets.FitLine(use, UiType.MinPoints, _unit);
                return;
            }

            // Closed for sale, the line says why instead of what Altın does.
            var sale = _shop.Products.Length > 0 ? _shop.Products[0].Sale : MapGoldSale.Available;
            use.text = sale == MapGoldSale.NothingToOpen ? MapPackCopy.Line(OpsContent.StoreGoldNothing)
                : sale == MapGoldSale.CoversAll ? MapPackCopy.Line(OpsContent.StoreGoldCovers)
                : MapPackCopy.Fill(OpsContent.StoreGoldUse, MapPackCopy.Number(_shop.CityGoldPrice));
            MapPackWidgets.Put(use.rectTransform, x, y, w, TitleRow, _unit);
            MapPackWidgets.FitLine(use, UiType.MinPoints, _unit);
        }
    }
}
