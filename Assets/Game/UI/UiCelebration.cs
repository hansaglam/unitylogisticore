using LogistiCore.Facility;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The level-up celebration of <see cref="RewardOverlay"/> for another card (Akış 6: the city unlock's done card):
    /// the badge scales in with the same ease and timings and the same confetti bursts from it, behind the card.
    /// Effects quality decides as for the level-up (<see cref="UiFeel.Celebration"/>, <see cref="UiFeel.Confetti"/>):
    /// on Low the badge is shown at once and there is no confetti. Unscaled time; no allocation per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiCelebration : MonoBehaviour
    {
        public const int MaxConfetti = RewardOverlay.MaxConfetti;

        readonly RectTransform[] _confetti = new RectTransform[MaxConfetti];
        readonly Vector2[] _start = new Vector2[MaxConfetti];
        readonly Vector2[] _velocity = new Vector2[MaxConfetti];
        readonly float[] _spin = new float[MaxConfetti];
        RectTransform _card;
        RectTransform _badge;
        bool _built;
        bool _running;
        int _count;
        float _time;
        float _gravity;

        /// <summary>True while the badge and the confetti move.</summary>
        public bool Running => _running;

        /// <summary>Confetti pieces of the running celebration (0 on Low or when it is over).</summary>
        public int ConfettiCount => _running ? _count : 0;

        public float BadgeScale => _badge != null ? _badge.localScale.x : 0f;

        internal bool ConfettiVisible(int index)
        {
            return index >= 0 && index < MaxConfetti && _confetti[index] != null && _confetti[index].gameObject.activeSelf;
        }

        /// <summary>The celebration on <paramref name="root"/> (an overlay holding the card).</summary>
        public static UiCelebration Attach(RectTransform root)
        {
            if (root == null)
                return null;
            var existing = root.GetComponent<UiCelebration>();
            return existing != null ? existing : root.gameObject.AddComponent<UiCelebration>();
        }

        /// <summary>Starts it for <paramref name="badge"/> on <paramref name="card"/> at <paramref name="quality"/>.</summary>
        public void Play(RectTransform card, RectTransform badge, FacilityEffectsQuality quality)
        {
            _card = card;
            _badge = badge;
            if (_card == null || _badge == null || !UiFeel.Celebration(quality))
            {
                Stop();
                return;
            }

            _count = Mathf.Min(MaxConfetti, UiFeel.Confetti(quality));
            if (_count > 0)
                Build();
            Seed();
            _time = 0f;
            _running = true;
            Apply();
        }

        /// <summary>Ends it in its final state: the badge at full size, no confetti.</summary>
        public void Stop()
        {
            _running = false;
            _time = RewardOverlay.CelebrationSeconds;
            if (_badge != null)
                _badge.localScale = Vector3.one;
            for (var i = 0; i < MaxConfetti; i++)
            {
                if (_confetti[i] != null && _confetti[i].gameObject.activeSelf)
                    _confetti[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Advances it by <paramref name="seconds"/> (tests drive it directly).</summary>
        internal void Step(float seconds)
        {
            if (!_running)
                return;
            _time += Mathf.Max(0f, seconds);
            Apply();
        }

        void Update()
        {
            if (_running)
                Step(Time.unscaledDeltaTime);
        }

        void OnDisable()
        {
            Stop();
        }

        void Apply()
        {
            if (_time >= RewardOverlay.CelebrationSeconds || _badge == null)
            {
                Stop();
                return;
            }

            var badge = Mathf.Clamp01((_time - RewardOverlay.BadgeDelaySeconds) / RewardOverlay.BadgeSeconds);
            var b = UiFeel.EaseOutBack(badge);
            _badge.localScale = new Vector3(b, b, 1f);
            var fade = Mathf.Clamp01((RewardOverlay.CelebrationSeconds - _time) / (RewardOverlay.CelebrationSeconds * 0.35f));
            for (var i = 0; i < _count; i++)
            {
                var piece = _confetti[i];
                piece.anchoredPosition = _start[i] + _velocity[i] * _time + new Vector2(0f, 0.5f * _gravity * _time * _time);
                piece.localRotation = Quaternion.Euler(0f, 0f, _spin[i] * _time);
                piece.localScale = new Vector3(fade, fade, 1f);
            }
        }

        /// <summary>RewardOverlay's fan: from the badge, upward ±75°, speeds and sizes from the card's height.</summary>
        void Seed()
        {
            var root = (RectTransform)transform;
            var origin = (Vector2)root.InverseTransformPoint(_badge.TransformPoint(_badge.rect.center)) - root.rect.center;
            var cardHeight = _card.rect.height > 1f ? _card.rect.height : 300f;
            _gravity = -cardHeight * 3.4f;
            var cardIndex = _card.GetSiblingIndex();
            for (var i = 0; i < MaxConfetti; i++)
            {
                var piece = _confetti[i];
                if (piece == null)
                    continue;
                var on = i < _count;
                if (piece.gameObject.activeSelf != on)
                    piece.gameObject.SetActive(on);
                if (!on)
                    continue;
                // Behind the card so its copy stays readable.
                if (piece.GetSiblingIndex() > cardIndex)
                    piece.SetSiblingIndex(cardIndex);
                var u = (i * 0.61803398f) % 1f;
                var v = (i * 0.75487767f) % 1f;
                var angle = (90f + (u * 2f - 1f) * 75f) * Mathf.Deg2Rad;
                var speed = cardHeight * (1.3f + 1.1f * v);
                _start[i] = origin;
                _velocity[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                _spin[i] = (v * 2f - 1f) * 720f;
                var unit = cardHeight * 0.03f;
                piece.sizeDelta = i % 3 == 0 ? new Vector2(unit, unit) : new Vector2(unit * 0.8f, unit * 1.5f);
                piece.anchoredPosition = origin;
            }
        }

        void Build()
        {
            if (_built)
                return;
            _built = true;
            var root = (RectTransform)transform;
            for (var i = 0; i < MaxConfetti; i++)
            {
                var face = OverlayWidgets.Image(root, "Confetti" + i, RewardOverlay.ConfettiInks[i % RewardOverlay.ConfettiInks.Length], false, false);
                var rect = face.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                face.gameObject.SetActive(false);
                _confetti[i] = rect;
            }
        }
    }
}
