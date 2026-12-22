using System;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The count of one top bar number (LGC or XP) towards the value the backend sent last. Display only: the
    /// target always is the trusted read, and the count only shows numbers between the old shown value and it.
    /// <list type="bullet">
    /// <item>The first value of a company, a different company, a lower value or an unreadable one shows at once.</item>
    /// <item>A lower value counts down only after a purchase asked for it (<see cref="AllowDown"/>).</item>
    /// <item>A higher value counts over <see cref="UiFeel.CountUpSeconds"/> when the caller allows it (play mode,
    /// Effects quality not Low).</item>
    /// <item>A flying reward can hold the old number until its coins land (<see cref="Hold"/>).</item>
    /// </list>
    /// Every step's text is formatted once when the count starts (<see cref="Frames"/> strings), so advancing it
    /// each frame does not allocate.
    /// </summary>
    internal sealed class MapHudCountUp
    {
        /// <summary>Steps of one count, the last being the target's own text.</summary>
        public const int Frames = 24;

        /// <summary>The longest a reward may hold the old number when its coins never land.</summary>
        public const float MaxHoldSeconds = 2f;

        readonly Func<long, string> _format;
        readonly string[] _frames = new string[Frames];
        readonly long[] _values = new long[Frames];
        string _identity = string.Empty;
        bool _known;
        long _target;
        string _targetText = string.Empty;
        long _shown;
        string _shownText = string.Empty;
        bool _running;
        float _elapsed;
        bool _holding;
        bool _down;
        float _hold;

        public MapHudCountUp(Func<long, string> format)
        {
            _format = format;
        }

        /// <summary>True while a count runs or a hold waits.</summary>
        public bool Busy => _running || _holding;

        public bool Running => _running;
        public bool Holding => _holding;

        /// <summary>The trusted value's own text (what the slot shows when nothing runs).</summary>
        public string TargetText => _targetText;

        /// <summary>The text on screen now.</summary>
        public string ShownText => _shownText;

        /// <summary>The number on screen now.</summary>
        public long ShownValue => _shown;

        public long Target => _target;

        /// <summary>The next lower value was spent by the player: it counts down instead of jumping.</summary>
        public void AllowDown()
        {
            _down = true;
        }

        public bool DownAllowed => _down;

        /// <summary>No trusted value (signed out, failed read): forget everything.</summary>
        public void Reset()
        {
            _known = false;
            _down = false;
            _identity = string.Empty;
            _running = false;
            _holding = false;
            _shownText = string.Empty;
            _targetText = string.Empty;
        }

        /// <summary>
        /// A trusted value for <paramref name="identity"/> (the company). <paramref name="known"/> is false when the
        /// value could not be read as a number (then <paramref name="targetText"/> shows as it is). Returns the
        /// text to show now.
        /// </summary>
        public string Present(string identity, bool known, long value, string targetText, bool animate)
        {
            identity = identity ?? string.Empty;
            targetText = targetText ?? string.Empty;
            if (!known)
            {
                Reset();
                _shownText = targetText;
                _targetText = targetText;
                return targetText;
            }

            if (!_known || identity != _identity)
            {
                Snap(identity, value, targetText);
                return _shownText;
            }

            if (value == _target)
            {
                if (_targetText != targetText)
                {
                    // Same number in new words (language change): restart from the shown value in the new format.
                    _targetText = targetText;
                    if (_running)
                        Begin(_shown, value);
                    else if (!_holding)
                        _shownText = targetText;
                }

                return _shownText;
            }

            var from = _shown;
            _target = value;
            _targetText = targetText;
            var down = _down;
            _down = false;
            if (!animate || (value < from && !down))
            {
                _running = false;
                _holding = false;
                _shown = value;
                _shownText = targetText;
                return _shownText;
            }

            Begin(from, value);
            return _shownText;
        }

        /// <summary>Keeps the number on screen until <see cref="Release"/> or <paramref name="seconds"/> pass.</summary>
        public void Hold(float seconds)
        {
            if (!_known)
                return;
            _holding = true;
            _hold = Mathf.Clamp(seconds, 0f, MaxHoldSeconds);
        }

        /// <summary>Lets a held count run (the coins landed).</summary>
        public void Release()
        {
            _holding = false;
            _hold = 0f;
        }

        /// <summary>Advances the count; true when the shown text changed.</summary>
        public bool Tick(float seconds)
        {
            if (!(seconds > 0f) || float.IsInfinity(seconds))
                return false;

            if (_holding)
            {
                _hold -= seconds;
                if (_hold > 0f)
                    return false;
                _holding = false;
            }

            if (!_running)
                return false;

            _elapsed += seconds;
            var before = _shownText;
            var t = Mathf.Clamp01(_elapsed / UiFeel.CountUpSeconds);
            var index = Mathf.Clamp(Mathf.FloorToInt(t * (Frames - 1)), 0, Frames - 1);
            if (t >= 1f)
            {
                index = Frames - 1;
                _running = false;
            }

            _shown = _values[index];
            _shownText = index == Frames - 1 ? _targetText : _frames[index];
            return !ReferenceEquals(before, _shownText);
        }

        /// <summary>Ends a count at its target now.</summary>
        public void Finish()
        {
            _running = false;
            _holding = false;
            _shown = _target;
            _shownText = _targetText;
        }

        void Snap(string identity, long value, string targetText)
        {
            _known = true;
            _identity = identity;
            _target = value;
            _targetText = targetText;
            _shown = value;
            _shownText = targetText;
            _running = false;
            _holding = false;
        }

        void Begin(long from, long to)
        {
            for (var i = 0; i < Frames - 1; i++)
            {
                var value = UiFeel.CountValue(from, to, i / (float)(Frames - 1));
                _values[i] = value;
                _frames[i] = _format != null ? _format(value) : value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            _values[Frames - 1] = to;
            _frames[Frames - 1] = _targetText;
            _elapsed = 0f;
            _running = true;
            _shown = from;
            _shownText = _frames[0];
        }
    }
}
