using LogistiCore.Facility;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The rules of the interface's motion (13 Dec "reward moments and UI feel"): how much of each effect the
    /// player's Effects quality allows, the easing curves and the display-only number count. Pure functions, no
    /// state, no allocation. The count only animates between two values the backend sent; it never computes a
    /// balance, a reward or XP.
    /// <list type="bullet">
    /// <item>Low (old devices): no flying coins, no confetti, no count (the new value shows at once), instant
    /// panel and screen transitions, colour-only button press, route lines drawn at once with a parked vehicle.</item>
    /// <item>Medium: about half the coins and confetti; every motion on.</item>
    /// <item>High: everything.</item>
    /// </list>
    /// </summary>
    public static class UiFeel
    {
        /// <summary>How long a top bar number takes to count to the backend's new value.</summary>
        public const float CountUpSeconds = 0.8f;

        /// <summary>Panel and screen fade (the brief asks for 150–200 ms).</summary>
        public const float TransitionSeconds = 0.18f;

        // The motion tokens of the art direction guide (chapter 8, approved 16 Dec). The ones no screen reads
        // yet are taken up as each screen moves to the new look.

        /// <summary>Everything that opens also closes, shorter, fading.</summary>
        public const float CloseSeconds = 0.12f;

        /// <summary>The tab bar sliding away and back.</summary>
        public const float TabBarSlideSeconds = 0.20f;

        /// <summary>A route preview appearing on the map.</summary>
        public const float RoutePreviewSeconds = 0.35f;

        /// <summary>A number falling to the backend's new value; silent.</summary>
        public const float CountDownSeconds = 0.4f;

        /// <summary>A toast stays this long (an error a little longer), comes in with the open time and fades out slower.</summary>
        public const float ToastSeconds = 3f;
        public const float ErrorToastSeconds = 4f;
        public const float ToastOutSeconds = 0.35f;

        /// <summary>A panel comes in from its own side over this many points.</summary>
        public const float PanelSlidePoints = 16f;

        /// <summary>Secondary and text buttons shrink to this when pressed; the icon button uses <see cref="UiPressFeel.PressedScale"/>.</summary>
        public const float SoftPressScale = 0.97f;

        /// <summary>One turn of the "working" mark.</summary>
        public const float SpinnerTurnSeconds = 0.8f;

        /// <summary>A loading state shows only after this long, so a fast answer does not flash.</summary>
        public const float LoadingDelaySeconds = 0.3f;

        public const int HighCoins = 10;
        public const int MediumCoins = 5;
        public const int HighXpPieces = 6;
        public const int MediumXpPieces = 3;
        public const int HighConfetti = 36;
        public const int MediumConfetti = 18;

        /// <summary>The quality in use, reading <paramref name="settings"/> (created on first use; one per caller, no static state).</summary>
        public static FacilityEffectsQuality Read(ref FacilityEffectsSettings settings)
        {
            if (settings == null)
                settings = new FacilityEffectsSettings();
            return settings.Current;
        }

        /// <summary>Coins that fly to the LGC slot for one reward.</summary>
        public static int Coins(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return HighCoins;
                case FacilityEffectsQuality.Medium: return MediumCoins;
                default: return 0;
            }
        }

        /// <summary>Pieces that fly to the level badge for the XP of one reward.</summary>
        public static int XpPieces(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return HighXpPieces;
                case FacilityEffectsQuality.Medium: return MediumXpPieces;
                default: return 0;
            }
        }

        /// <summary>Confetti pieces of the level-up burst.</summary>
        public static int Confetti(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return HighConfetti;
                case FacilityEffectsQuality.Medium: return MediumConfetti;
                default: return 0;
            }
        }

        /// <summary>Whether a top bar number counts to its new value (else it changes at once).</summary>
        public static bool CountUp(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        /// <summary>The badge scale-in and unlock reveal of the level-up screen (else shown at once).</summary>
        public static bool Celebration(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        /// <summary>Panel and screen fade length; 0 means instant.</summary>
        public static float Transition(FacilityEffectsQuality quality)
        {
            return quality == FacilityEffectsQuality.Low ? 0f : TransitionSeconds;
        }

        /// <summary>Whether a pressed button shrinks a little (Low keeps only the colour change).</summary>
        public static bool PressScale(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        /// <summary>Whether a map route draws itself from origin to destination (else it appears whole).</summary>
        public static bool RouteDraw(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        /// <summary>Whether the map's road events play their calm loops (else only the still icon shows).</summary>
        public static bool RoadEventMotion(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        /// <summary>Whether the vehicle icon moves along its route (else it waits half way).</summary>
        public static bool RouteVehicleMotion(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        public static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            var u = 1f - t;
            return 1f - u * u * u;
        }

        public static float EaseInOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            if (t < 0.5f)
                return 4f * t * t * t;
            var u = -2f * t + 2f;
            return 1f - u * u * u * 0.5f;
        }

        /// <summary>Ease-out with an overshoot that settles at exactly 1 (badge and card pop).</summary>
        public static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            var u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        /// <summary>
        /// The number shown at <paramref name="t"/> (0–1) of a count from <paramref name="from"/> to
        /// <paramref name="to"/>, eased out. Always between the two (never beyond the target), moves only
        /// towards the target as <paramref name="t"/> grows, and is exactly <paramref name="to"/> at 1.
        /// </summary>
        public static long CountValue(long from, long to, float t)
        {
            if (t <= 0f || float.IsNaN(t))
                return from;
            if (t >= 1f)
                return to;

            var span = (double)to - from;
            var step = span * EaseOutCubic(t);
            // Truncate towards the start so a partial step never shows the target early or overshoots it.
            var value = from + (long)(step >= 0d ? System.Math.Floor(step) : System.Math.Ceiling(step));
            var low = from < to ? from : to;
            var high = from < to ? to : from;
            if (value < low)
                return low;
            if (value > high)
                return high;
            return value;
        }

        /// <summary>A point on the quadratic curve from <paramref name="start"/> to <paramref name="end"/> bent towards <paramref name="control"/>.</summary>
        public static Vector2 Bezier(Vector2 start, Vector2 control, Vector2 end, float t)
        {
            if (t <= 0f)
                return start;
            if (t >= 1f)
                return end;
            var u = 1f - t;
            return u * u * start + 2f * u * t * control + t * t * end;
        }

        /// <summary>
        /// The bend of piece <paramref name="index"/> of <paramref name="count"/> flying from
        /// <paramref name="start"/> to <paramref name="end"/>: the pieces fan out on both sides of the straight
        /// line and lift a little, so they read as a spray rather than a queue. Deterministic.
        /// </summary>
        public static Vector2 FlyControl(Vector2 start, Vector2 end, int index, int count)
        {
            var mid = (start + end) * 0.5f;
            var along = end - start;
            var length = along.magnitude;
            if (length < 0.0001f)
                return mid;

            var normal = new Vector2(-along.y, along.x) / length;
            var spread = count > 1 ? index / (float)(count - 1) * 2f - 1f : 0f;
            var bend = length * (0.18f + 0.22f * spread);
            return mid + normal * bend + Vector2.up * (length * 0.08f);
        }

        /// <summary>A small, deterministic scatter around the source so the coins do not start on one pixel.</summary>
        public static Vector2 Scatter(int index, float radius)
        {
            // Golden-angle spiral: even spacing without a random generator.
            var angle = index * 2.39996323f;
            var r = radius * Mathf.Sqrt((index + 0.5f) / 10f);
            return new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
        }
    }
}
