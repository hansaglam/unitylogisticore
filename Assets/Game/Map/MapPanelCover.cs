using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Map
{
    /// <summary>
    /// Marks a panel or card that lies over the map while it is active (owner, 22 Dec): no city, sea, country or region
    /// name reads under it or is cut at its edge. The name layers read the open panels' screen rectangles with
    /// <see cref="Collect"/> as one more obstacle, beside the transport button, the tab bar and the road event chip.
    /// City dots stay. Reading them allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapPanelCover : MonoBehaviour
    {
        /// <summary>The most panels read at once: the two small cards of the map, a panel, a dialog over it, the guide's card, with one to spare.</summary>
        public const int Max = 6;

        static readonly List<MapPanelCover> Open = new List<MapPanelCover>(Max);
        static readonly Vector3[] Corners = new Vector3[4];

        Canvas _canvas;

        /// <summary>A small card that lives on the map (the goal card): names keep clear of it, but it is no open panel.</summary>
        internal bool Passive;

        /// <summary>Marks <paramref name="panel"/>; asking twice keeps the one it has.</summary>
        public static void Mark(Component panel)
        {
            if (panel != null && !panel.TryGetComponent<MapPanelCover>(out _))
                panel.gameObject.AddComponent<MapPanelCover>();
        }

        /// <summary>
        /// Writes the screen rectangles of the panels open in <paramref name="scene"/> into <paramref name="destination"/>
        /// from <paramref name="start"/> on, for a <paramref name="width"/>×<paramref name="height"/> screen, and returns
        /// the new count.
        /// </summary>
        internal static int Collect(Scene scene, float width, float height, Rect[] destination, int start)
        {
            var count = start;
            if (destination == null)
                return count;
            for (var i = 0; i < Open.Count && count < destination.Length && count - start < Max; i++)
            {
                var cover = Open[i];
                if (cover != null && cover.gameObject.scene == scene && cover.TryScreenRect(width, height, out var rect))
                    destination[count++] = rect;
            }

            return count;
        }

        /// <summary>True when <paramref name="rect"/> lies under, or is cut by, one of the first <paramref name="count"/> rectangles.</summary>
        internal static bool Touches(Rect rect, Rect[] covers, int count)
        {
            for (var i = 0; i < count && i < covers.Length; i++)
            {
                if (rect.Overlaps(covers[i]))
                    return true;
            }

            return false;
        }

        /// <summary>True when a marked panel other than <paramref name="except"/> (and <paramref name="also"/>) is open in <paramref name="scene"/>. No allocation.</summary>
        internal static bool AnyOpen(Scene scene, MapPanelCover except, MapPanelCover also = null)
        {
            for (var i = 0; i < Open.Count; i++)
            {
                if (Open[i] != null && !Open[i].Passive && Open[i] != except && (also == null || Open[i] != also) && Open[i].gameObject.scene == scene)
                    return true;
            }

            return false;
        }

        void OnEnable()
        {
            if (!Open.Contains(this))
                Open.Add(this);
        }

        void OnDisable()
        {
            Open.Remove(this);
        }

        // EditMode tests build panels without entering Play mode, where OnEnable does not run.
        internal static void OpenForTests(MapPanelCover cover, bool open)
        {
            if (open)
                cover.OnEnable();
            else
                cover.OnDisable();
        }

        internal bool TryScreenRect(float width, float height, out Rect rect)
        {
            rect = default;
            if (_canvas == null)
            {
                var parent = GetComponentInParent<Canvas>();
                if (parent == null)
                    return false;
                _canvas = parent.rootCanvas;
            }

            // A share of the root canvas, so the answer is right for any canvas scale.
            var root = (RectTransform)_canvas.transform;
            var full = root.rect;
            if (full.width < 1f || full.height < 1f)
                return false;
            ((RectTransform)transform).GetWorldCorners(Corners);
            var min = root.InverseTransformPoint(Corners[0]);
            var max = root.InverseTransformPoint(Corners[2]);
            rect = Rect.MinMaxRect(
                (min.x - full.xMin) / full.width * width,
                (min.y - full.yMin) / full.height * height,
                (max.x - full.xMin) / full.width * width,
                (max.y - full.yMin) / full.height * height);
            return rect.width >= 1f && rect.height >= 1f;
        }
    }
}
