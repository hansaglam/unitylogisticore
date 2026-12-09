using System;
using System.Globalization;

namespace LogistiCore.UI
{
    /// <summary>
    /// One event parameter: a whole number or a short text. There is no float form on purpose: money is
    /// sent as minor units (long), never as a float. Parameters never carry a UID, token, e-mail, device
    /// id or any other personal data (docs/design/analytics-olaylari.md).
    /// </summary>
    internal readonly struct AnalyticsParam
    {
        /// <summary>Firebase's limit for a text parameter value; longer text is cut.</summary>
        public const int MaxTextLength = 100;

        public readonly string Key;
        public readonly bool IsText;
        public readonly long Number;
        public readonly string Text;

        AnalyticsParam(string key, bool isText, long number, string text)
        {
            Key = key ?? string.Empty;
            IsText = isText;
            Number = number;
            Text = text ?? string.Empty;
        }

        public static AnalyticsParam Int(string key, long value)
        {
            return new AnalyticsParam(key, false, value, string.Empty);
        }

        public static AnalyticsParam Flag(string key, bool value)
        {
            return new AnalyticsParam(key, false, value ? 1 : 0, string.Empty);
        }

        public static AnalyticsParam Str(string key, string value)
        {
            value = value ?? string.Empty;
            if (value.Length > MaxTextLength)
                value = value.Substring(0, MaxTextLength);
            return new AnalyticsParam(key, true, 0, value);
        }

        public override string ToString()
        {
            return IsText ? Key + "=" + Text : Key + "=" + Number.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>One recorded event: a snake_case name and its parameters.</summary>
    internal readonly struct AnalyticsEvent
    {
        static readonly AnalyticsParam[] NoParams = new AnalyticsParam[0];

        public readonly string Name;
        readonly AnalyticsParam[] _params;

        public AnalyticsEvent(string name, AnalyticsParam[] parameters)
        {
            Name = name ?? string.Empty;
            _params = parameters ?? NoParams;
        }

        public int ParamCount => _params != null ? _params.Length : 0;

        public AnalyticsParam Param(int index)
        {
            return _params[index];
        }

        public bool TryGet(string key, out AnalyticsParam value)
        {
            if (_params != null)
            {
                for (var i = 0; i < _params.Length; i++)
                {
                    if (_params[i].Key == key)
                    {
                        value = _params[i];
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }

        /// <summary>The number of <paramref name="key"/>, or <paramref name="fallback"/> when missing or text.</summary>
        public long Number(string key, long fallback = -1)
        {
            return TryGet(key, out var p) && !p.IsText ? p.Number : fallback;
        }

        /// <summary>The text of <paramref name="key"/>, or null when missing or a number.</summary>
        public string Text(string key)
        {
            return TryGet(key, out var p) && p.IsText ? p.Text : null;
        }

        public override string ToString()
        {
            if (ParamCount == 0)
                return Name;
            var parts = new string[_params.Length];
            for (var i = 0; i < _params.Length; i++)
                parts[i] = _params[i].ToString();
            return Name + " {" + string.Join(", ", parts) + "}";
        }
    }

    /// <summary>
    /// Where events go. The v2.0 client ships only <see cref="NoOpAnalyticsSink"/> (release) and
    /// <see cref="DebugAnalyticsSink"/> (editor, development builds, tests). A Firebase Analytics sink
    /// plugs in here later, once the owner approves the package (docs/design/analytics-olaylari.md).
    /// A sink must never throw into the UI and must never block.
    /// </summary>
    internal interface IAnalyticsSink
    {
        void Record(in AnalyticsEvent analyticsEvent);
    }

    /// <summary>Drops every event. The release default until a real sink is approved.</summary>
    internal sealed class NoOpAnalyticsSink : IAnalyticsSink
    {
        public void Record(in AnalyticsEvent analyticsEvent)
        {
        }
    }

    /// <summary>
    /// Keeps the last <see cref="Capacity"/> events in memory (tests read them) and, while playing in the
    /// editor or a development build, prints each one with GameLog.Info (compiled out of release players).
    /// </summary>
    internal sealed class DebugAnalyticsSink : IAnalyticsSink
    {
        public const int Capacity = 128;

        readonly AnalyticsEvent[] _ring = new AnalyticsEvent[Capacity];
        readonly bool _log;
        int _start;
        int _count;

        public DebugAnalyticsSink(bool log = false)
        {
            _log = log;
        }

        public int Count => _count;

        /// <summary>The <paramref name="index"/>-th kept event, oldest first.</summary>
        public AnalyticsEvent this[int index]
        {
            get
            {
                if (index < 0 || index >= _count)
                    throw new ArgumentOutOfRangeException(nameof(index));
                return _ring[(_start + index) % Capacity];
            }
        }

        public bool HasLast => _count > 0;
        public AnalyticsEvent Last => _count > 0 ? this[_count - 1] : default;

        public void Record(in AnalyticsEvent analyticsEvent)
        {
            if (_count < Capacity)
            {
                _ring[(_start + _count) % Capacity] = analyticsEvent;
                _count++;
            }
            else
            {
                _ring[_start] = analyticsEvent;
                _start = (_start + 1) % Capacity;
            }

            if (_log)
                Print(analyticsEvent);
        }

        /// <summary>Kept apart from <see cref="Record"/> so recording touches no engine call (pure tests).</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Print(in AnalyticsEvent analyticsEvent)
        {
            if (UnityEngine.Application.isPlaying)
                GameLog.Info("Analytics", analyticsEvent.ToString());
        }

        public int CountOf(string name)
        {
            var n = 0;
            for (var i = 0; i < _count; i++)
            {
                if (this[i].Name == name)
                    n++;
            }

            return n;
        }

        /// <summary>The newest kept event called <paramref name="name"/>.</summary>
        public bool TryGetLast(string name, out AnalyticsEvent found)
        {
            for (var i = _count - 1; i >= 0; i--)
            {
                if (this[i].Name == name)
                {
                    found = this[i];
                    return true;
                }
            }

            found = default;
            return false;
        }

        public void Clear()
        {
            _start = 0;
            _count = 0;
            Array.Clear(_ring, 0, _ring.Length);
        }
    }
}
