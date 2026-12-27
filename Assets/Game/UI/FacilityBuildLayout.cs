using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the facility build panel. Everything sits inside the band between
    /// the shared top bar and the tab bar (<see cref="ShellFrameLayout.Frame"/>), which already
    /// respects the safe area. Sizes are design points on the one scale the whole game uses
    /// (<see cref="UiScale.Screen"/>), as in <see cref="FacilityHudLayout"/>. Every control's rect is its
    /// touch area, at least <see cref="TouchPoints"/> high and wide; the visible button inside it keeps
    /// the button kit's own height. The pieces stay small and at the bottom of the frame so the scene's
    /// middle and the ramp status at the top left stay visible:
    /// the Build button (bottom right), the construction chip (right above it: at the bottom left it lay over the gate
    /// and the truck driving in), the structure tray and the placement bar (bottom centre), and the cancel confirm (centred).
    /// </summary>
    public static class FacilityBuildLayout
    {
        public const float MarginPoints = UiMetrics.Edge;
        public const float TouchPoints = UiMetrics.MinTouch;

        public const float EntryWidthPoints = 96f;
        public const float EntryHeightPoints = 44f;

        /// <summary>Narrow enough to stay off a truck turning to its ramp on a 16:9 phone (<see cref="FacilityOpeningView"/>).</summary>
        public const float ChipWidthPoints = 262f;
        public const float ChipHeightPoints = 52f;
        public const float ChipPadPoints = 4f;
        public const float ChipButtonWidthPoints = 100f;
        public const float ChipGapPoints = 6f;

        /// <summary>One card per structure that can be built: the extra ramp and the cold room.</summary>
        public const int Columns = 2;
        public const float TrayPadPoints = 8f;
        public const float TrayHeaderPoints = 44f;
        public const float TrayCardHeightPoints = 126f;
        public const float TrayGapPoints = 6f;
        public const float TrayCardMaxWidthPoints = 224f;

        public const float BarHeightPoints = 56f;
        public const float BarMaxWidthPoints = 432f;
        public const float BarPadPoints = 6f;
        public const float BarGapPoints = 6f;
        public const float BarButtonWidthPoints = 92f;
        public const float BarPlaceWidthPoints = 124f;
        public const float BarStatusMinPoints = 150f;

        public const float ConfirmWidthPoints = 340f;
        public const float ConfirmPadPoints = 12f;
        public const float ConfirmTitlePoints = 24f;
        public const float ConfirmBodyPoints = 36f;
        public const float ConfirmGapPoints = 8f;
        public const float ConfirmButtonPoints = 44f;
        public const float ConfirmNotePoints = 18f;

        /// <summary>Two lines of body type: the busy message with its remaining time wraps.</summary>
        public const float MessageHeightPoints = 40f;
        public const float MessageMaxWidthPoints = 440f;
        public const float MessageGapPoints = 6f;

        public const float TitlePoints = 15f;
        public const float BodyPoints = 13f;
        public const float CaptionPoints = 12f;
        public const float ButtonPoints = 15f;
        public const float TimePoints = 14f;

        /// <summary>The smallest type the panel draws, in points.</summary>
        public const float MinReadablePoints = 12f;

        public static float ConfirmHeightPoints =>
            ConfirmPadPoints * 2f + ConfirmTitlePoints + ConfirmBodyPoints + ConfirmGapPoints * 2f
            + ConfirmButtonPoints * 2f + ConfirmNotePoints;

        public readonly struct Metrics
        {
            public readonly Rect Frame;
            public readonly Rect Inner;
            public readonly Rect Entry;
            public readonly Rect Chip;
            public readonly Rect ChipButton;
            public readonly Rect Tray;
            public readonly Rect TrayHeader;
            public readonly Rect TrayClose;
            public readonly Rect TrayMessage;
            public readonly Rect CardArea;
            public readonly float CardWidth;
            public readonly float CardGap;
            public readonly Rect Bar;
            public readonly Rect BarStatus;
            public readonly Rect BarCancel;
            public readonly Rect BarPlace;
            public readonly Rect Confirm;
            public readonly Rect ConfirmTitle;
            public readonly Rect ConfirmBody;
            public readonly Rect ConfirmAd;
            public readonly Rect ConfirmNote;
            public readonly Rect ConfirmKeep;
            public readonly Rect ConfirmCancel;
            public readonly Rect MessageOverBottom;
            public readonly Rect MessageOverBar;
            public readonly float Point;
            public readonly float CanvasScale;
            public readonly float Margin;
            public readonly float Touch;

            public Metrics(
                Rect frame,
                Rect inner,
                Rect entry,
                Rect chip,
                Rect chipButton,
                Rect tray,
                Rect trayHeader,
                Rect trayClose,
                Rect trayMessage,
                Rect cardArea,
                float cardWidth,
                float cardGap,
                Rect bar,
                Rect barStatus,
                Rect barCancel,
                Rect barPlace,
                Rect confirm,
                Rect confirmTitle,
                Rect confirmBody,
                Rect confirmAd,
                Rect confirmNote,
                Rect confirmKeep,
                Rect confirmCancel,
                Rect messageOverBottom,
                Rect messageOverBar,
                float point,
                float canvasScale,
                float margin,
                float touch)
            {
                Frame = frame;
                Inner = inner;
                Entry = entry;
                Chip = chip;
                ChipButton = chipButton;
                Tray = tray;
                TrayHeader = trayHeader;
                TrayClose = trayClose;
                TrayMessage = trayMessage;
                CardArea = cardArea;
                CardWidth = cardWidth;
                CardGap = cardGap;
                Bar = bar;
                BarStatus = barStatus;
                BarCancel = barCancel;
                BarPlace = barPlace;
                Confirm = confirm;
                ConfirmTitle = confirmTitle;
                ConfirmBody = confirmBody;
                ConfirmAd = confirmAd;
                ConfirmNote = confirmNote;
                ConfirmKeep = confirmKeep;
                ConfirmCancel = confirmCancel;
                MessageOverBottom = messageOverBottom;
                MessageOverBar = messageOverBar;
                Point = point;
                CanvasScale = canvasScale;
                Margin = margin;
                Touch = touch;
            }

            /// <summary>The screen rect of structure card <paramref name="index"/> (0..Columns-1) in the tray.</summary>
            public Rect Card(int index)
            {
                var i = Mathf.Clamp(index, 0, Columns - 1);
                return new Rect(CardArea.x + i * (CardWidth + CardGap), CardArea.y, CardWidth, CardArea.height);
            }

            /// <summary>Canvas units for a size given in points.</summary>
            public float Canvas(float points)
            {
                return points * Point / CanvasScale;
            }

            public int CanvasFont(float points)
            {
                return Mathf.Max(1, Mathf.RoundToInt(Canvas(points)));
            }
        }

        /// <param name="adRow">
        /// False when rewarded-ad options are hidden (<see cref="UiFeatures.RewardedAds"/>): the cancel
        /// confirm then has no ad button and no ad note, and is that much shorter.
        /// </param>
        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, bool adRow = true)
        {
            var frame = ShellFrameLayout.Frame(screenWidth, screenHeight, safeArea);
            var point = UiScale.Screen(screenHeight);
            var scale = ShellFrameLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;

            var margin = MarginPoints * point;
            if (margin * 2f > frame.width || margin * 2f > frame.height)
                margin = 0f;
            var inner = Rect.MinMaxRect(frame.xMin + margin, frame.yMin + margin, frame.xMax - margin, frame.yMax - margin);
            var touch = TouchPoints * point;

            // Build button, bottom right.
            var entryW = Mathf.Min(EntryWidthPoints * point, inner.width);
            var entryH = Mathf.Min(Mathf.Max(EntryHeightPoints * point, touch), inner.height);
            var entry = new Rect(inner.xMax - entryW, inner.yMin, entryW, entryH);

            // Construction chip, bottom right, above the row of the Build button.
            var chipW = Mathf.Min(ChipWidthPoints * point, inner.width);
            var chipH = Mathf.Min(ChipHeightPoints * point, inner.height);
            var chip = new Rect(inner.xMax - chipW, Mathf.Min(entry.yMax + ChipGapPoints * point, inner.yMax - chipH), chipW, chipH);
            var chipPad = Mathf.Min(ChipPadPoints * point, chipH * 0.1f);
            var chipButtonW = Mathf.Min(ChipButtonWidthPoints * point, chipW * 0.4f);
            var chipButton = new Rect(chip.xMax - chipPad - chipButtonW, chip.y + chipPad, chipButtonW, chipH - chipPad * 2f);

            // Structure tray, bottom centre: a header row and one card per structure.
            var pad = TrayPadPoints * point;
            var gap = TrayGapPoints * point;
            var trayH = Mathf.Min((TrayPadPoints * 2f + TrayHeaderPoints + TrayCardHeightPoints) * point, inner.height);
            var trayW = Mathf.Min(
                inner.width,
                (TrayPadPoints * 2f + Columns * TrayCardMaxWidthPoints + (Columns - 1) * TrayGapPoints) * point);
            var tray = new Rect(inner.center.x - trayW * 0.5f, inner.yMin, trayW, trayH);
            var headerH = Mathf.Min(TrayHeaderPoints * point, Mathf.Max(0f, trayH - pad * 2f));
            var header = new Rect(tray.x + pad, tray.yMax - pad - headerH, Mathf.Max(0f, trayW - pad * 2f), headerH);
            var close = new Rect(header.xMax - headerH, header.y, headerH, headerH);
            // The tray's line (why a new build must wait, or an error) floats just above the tray.
            var trayMessage = MessageAbove(inner, tray.yMax, point);
            var cardArea = Rect.MinMaxRect(tray.xMin + pad, tray.yMin + pad, tray.xMax - pad, Mathf.Max(tray.yMin + pad, header.yMin));
            var cardW = Mathf.Max(0f, (cardArea.width - (Columns - 1) * gap) / Columns);

            // Placement bar, bottom centre: status, Cancel, Place (no Rotate: the server assigns the place).
            var barPad = BarPadPoints * point;
            var barGap = BarGapPoints * point;
            var barH = Mathf.Min(Mathf.Max(BarHeightPoints * point, touch + barPad * 2f), inner.height);
            var barW = Mathf.Min(inner.width, BarMaxWidthPoints * point);
            var bar = new Rect(inner.center.x - barW * 0.5f, inner.yMin, barW, barH);
            var buttonW = BarButtonWidthPoints * point;
            var placeW = BarPlaceWidthPoints * point;
            var room = barW - barPad * 2f - barGap * 2f - BarStatusMinPoints * point;
            var want = buttonW + placeW;
            if (room < want && want > 0f)
            {
                var k = Mathf.Max(0f, room) / want;
                buttonW = Mathf.Max(touch, buttonW * k);
                placeW = Mathf.Max(touch, placeW * k);
            }

            var buttonH = Mathf.Max(0f, barH - barPad * 2f);
            var place = new Rect(bar.xMax - barPad - placeW, bar.y + barPad, placeW, buttonH);
            var cancel = new Rect(place.xMin - barGap - buttonW, bar.y + barPad, buttonW, buttonH);
            var status = Rect.MinMaxRect(bar.xMin + barPad, bar.yMin + barPad, Mathf.Max(bar.xMin + barPad, cancel.xMin - barGap), bar.yMax - barPad);

            // Cancel confirm, centred in the frame.
            var confirmW = Mathf.Min(ConfirmWidthPoints * point, inner.width);
            var confirmPoints = adRow
                ? ConfirmHeightPoints
                : ConfirmHeightPoints - ConfirmButtonPoints - ConfirmNotePoints - ConfirmGapPoints;
            var confirmH = Mathf.Min(confirmPoints * point, inner.height);
            var confirm = new Rect(inner.center.x - confirmW * 0.5f, inner.center.y - confirmH * 0.5f, confirmW, confirmH);
            var k2 = confirmPoints > 0f ? confirmH / (confirmPoints * point) : 1f;
            var cPad = ConfirmPadPoints * point * k2;
            var cGap = ConfirmGapPoints * point * k2;
            var y = confirm.yMax - cPad;
            var confirmTitle = Take(confirm, cPad, ref y, ConfirmTitlePoints * point * k2);
            var confirmBody = Take(confirm, cPad, ref y, ConfirmBodyPoints * point * k2);
            y -= cGap;
            var confirmAd = new Rect(confirm.x + cPad, y, 0f, 0f);
            var confirmNote = confirmAd;
            if (adRow)
            {
                confirmAd = Take(confirm, cPad, ref y, ConfirmButtonPoints * point * k2);
                confirmNote = Take(confirm, cPad, ref y, ConfirmNotePoints * point * k2);
                y -= cGap;
            }

            var row = Take(confirm, cPad, ref y, ConfirmButtonPoints * point * k2);
            var half = Mathf.Max(0f, (row.width - cGap) * 0.5f);
            var confirmKeep = new Rect(row.x, row.y, half, row.height);
            var confirmCancel = new Rect(row.xMax - half, row.y, half, row.height);

            // One message line above whatever sits at the bottom.
            var messageOverBottom = MessageAbove(inner, Mathf.Max(chip.yMax, entry.yMax), point);
            var messageOverBar = MessageAbove(inner, bar.yMax, point);

            return new Metrics(
                frame,
                inner,
                entry,
                chip,
                chipButton,
                tray,
                header,
                close,
                trayMessage,
                cardArea,
                cardW,
                gap,
                bar,
                status,
                cancel,
                place,
                confirm,
                confirmTitle,
                confirmBody,
                confirmAd,
                confirmNote,
                confirmKeep,
                confirmCancel,
                messageOverBottom,
                messageOverBar,
                point,
                scale,
                margin,
                touch);
        }

        /// <summary>A full-width row of the confirm box, taken from the top down.</summary>
        static Rect Take(Rect box, float pad, ref float top, float height)
        {
            var h = Mathf.Max(0f, Mathf.Min(height, top - box.yMin));
            var rect = new Rect(box.xMin + pad, top - h, Mathf.Max(0f, box.width - pad * 2f), h);
            top -= h;
            return rect;
        }

        static Rect MessageAbove(Rect inner, float bottomTop, float point)
        {
            var w = Mathf.Min(MessageMaxWidthPoints * point, inner.width);
            var h = Mathf.Min(MessageHeightPoints * point, inner.height);
            var y = Mathf.Min(bottomTop + MessageGapPoints * point, inner.yMax - h);
            return new Rect(inner.center.x - w * 0.5f, Mathf.Max(inner.yMin, y), w, h);
        }
    }
}
