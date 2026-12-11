using LogistiCore.Facility;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The screen transition of a tab switch that loads another screen (map, Facility, Company): a full-screen
    /// cover in the shell's background colour that fades out over <see cref="UiFeel.TransitionSeconds"/> when the
    /// new screen first shows, so the switch reads as a soft cut instead of a jump. It never takes a tap and
    /// removes itself when done. Effects quality Low skips it. Long first frames are clamped so the fade stays
    /// visible after a scene load hitch.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiScreenCurtain : MonoBehaviour
    {
        public const string ObjectName = "ScreenCurtain";

        Image _cover;
        float _elapsed;
        float _duration;

        public float Alpha => _cover != null ? _cover.color.a : 0f;

        /// <summary>Opens the curtain over <paramref name="root"/>; null on Low (no curtain) or without a root.</summary>
        public static UiScreenCurtain Open(RectTransform root, FacilityEffectsQuality quality)
        {
            var seconds = UiFeel.Transition(quality);
            if (root == null || seconds <= 0f)
                return null;

            var existing = root.Find(ObjectName);
            if (existing != null && existing.TryGetComponent<UiScreenCurtain>(out var found))
                return found;

            var item = new GameObject(ObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ShellWidgets.Mark(item);
            var rect = (RectTransform)item.transform;
            rect.SetParent(root, false);
            OverlayWidgets.Stretch(rect);
            rect.SetAsLastSibling();
            var curtain = item.AddComponent<UiScreenCurtain>();
            curtain._cover = item.GetComponent<Image>();
            curtain._cover.raycastTarget = false;
            curtain._cover.color = ShellPalette.Background;
            curtain._duration = seconds;
            return curtain;
        }

        void Update()
        {
            if (!Application.isPlaying)
                return;
            if (!Step(Time.unscaledDeltaTime))
                Destroy(gameObject);
        }

        /// <summary>Advances the fade; false once the cover is gone.</summary>
        internal bool Step(float seconds)
        {
            _elapsed += Mathf.Clamp(seconds, 0f, 1f / 30f);
            var t = _duration > 0f ? Mathf.Clamp01(_elapsed / _duration) : 1f;
            var color = _cover.color;
            color.a = 1f - UiFeel.EaseInOutCubic(t);
            _cover.color = color;
            return t < 1f;
        }
    }
}
