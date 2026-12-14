using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Landscape geometry and type for the Contracts (Jobs) and Fleet panels, in points. The panel gets its
    /// canvas touch size from the management overlay (44 pt in canvas units), so canvas units per
    /// point are that size over 44. Deciding in points keeps a 3x phone (2868×1320) and a point-sized
    /// screen (932×430) on the same layout instead of splitting only on dense framebuffers.
    /// </summary>
    public static class MapJobsLayout
    {
        /// <summary>A panel at least this wide shows the list and the detail side by side.</summary>
        public const float SplitMinPoints = 520f;
        public const float ListShare = 0.40f;
        public const float ListMinPoints = 240f;
        public const float DetailMinPoints = 280f;

        /// <summary>The narrowest action button when the detail's actions share one row.</summary>
        public const float ActionMinPoints = 128f;
        public const float ActionGap = 8f;

        public const float RoutePoints = 17f;
        public const float TabPoints = 15f;
        public const float ValuePoints = 15f;
        public const float LabelPoints = 13f;
        public const float RewardPoints = 17f;

        /// <summary>The smallest type the panel draws, in points.</summary>
        public const float MinReadablePoints = 12f;

        /// <summary>
        /// fb13 (owner decision): a Contracts panel shorter than this, in points, is a short viewport (a landscape
        /// phone: about 180 pt at 844×390, 220 pt at 932×430). Its job detail opens with a compact head pinned at the
        /// top (the job on one line with its reward and offer countdown, then the step tabs) and starts its scrolled
        /// part with the route options. 1920×1080 (about 850 pt) and tablets keep the full detail.
        /// </summary>
        public const float CompactDetailMaxPoints = 320f;

        /// <summary>True when a panel <paramref name="panelCanvasHeight"/> canvas units high is a short viewport.</summary>
        public static bool CompactDetail(float panelCanvasHeight, float canvasPerPoint)
        {
            return panelCanvasHeight > 1f && panelCanvasHeight / Mathf.Max(0.0001f, canvasPerPoint) < CompactDetailMaxPoints;
        }

        public static float CanvasPerPoint(float canvasTouch)
        {
            return canvasTouch > 0.0001f ? canvasTouch / MapCommandLayout.MinTouchPixels : 1f;
        }

        public static bool Split(float panelCanvasWidth, float canvasPerPoint)
        {
            return panelCanvasWidth / Mathf.Max(0.0001f, canvasPerPoint) >= SplitMinPoints;
        }

        /// <summary>
        /// Share of the panel width the list keeps beside the detail: about 40%, never narrower than
        /// <see cref="ListMinPoints"/> and never leaving the detail less than <see cref="DetailMinPoints"/>.
        /// </summary>
        public static float ListFraction(float panelCanvasWidth, float canvasPerPoint)
        {
            var points = panelCanvasWidth / Mathf.Max(0.0001f, canvasPerPoint);
            if (points < 1f)
                return ListShare;

            var room = Mathf.Max(ListMinPoints, points - DetailMinPoints);
            var list = Mathf.Clamp(points * ListShare, ListMinPoints, room);
            return Mathf.Clamp(list / points, 0.25f, 0.6f);
        }

        /// <summary>True when <paramref name="count"/> action buttons fit side by side in the detail.</summary>
        public static bool ActionsInOneRow(float detailCanvasWidth, float canvasPerPoint, int count)
        {
            if (count < 2)
                return true;

            var points = detailCanvasWidth / Mathf.Max(0.0001f, canvasPerPoint);
            return points >= count * ActionMinPoints + (count - 1) * ActionGap;
        }

        /// <summary>
        /// A canvas font size that is at least <paramref name="points"/> on screen and never smaller
        /// than the size the panel used before (<paramref name="previous"/>).
        /// </summary>
        public static int Font(float points, float canvasPerPoint, int previous)
        {
            return Mathf.Max(previous, Mathf.RoundToInt(points * Mathf.Max(0.0001f, canvasPerPoint)));
        }
    }
}
