using System;
using System.Collections.Generic;
using Firebase.Analytics;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Whether analytics events may leave the device. Default off: Firebase Analytics sends to the project in
    /// the native config (GoogleService-Info.plist / google-services.json), which is not in the repo, and the
    /// client opens no production connection until the live switch is made with the owner (CLAUDE.md). The
    /// live build turns this on in one place; tests may turn it on and must turn it off again.
    /// </summary>
    internal static class AnalyticsUpload
    {
        internal static bool Enabled { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Enabled = false;
        }
    }

    /// <summary>
    /// Forwards the v2.0 event set to Firebase Analytics (10 Dec decision: only the session and return events).
    /// Every other event stays local. Numbers go as long, text as string; there is no float parameter. The
    /// send function is injected so tests run without Firebase; it never throws into the UI.
    /// </summary>
    internal sealed class FirebaseAnalyticsSink : IAnalyticsSink
    {
        /// <summary>The event names v2.0 sends. Everything else is dropped by this sink.</summary>
        internal static readonly string[] SentNames = { AnalyticsNames.SessionStart, AnalyticsNames.SessionReturn };

        readonly Action<string, AnalyticsParam[]> _send;
        bool _failureLogged;

        public FirebaseAnalyticsSink(Action<string, AnalyticsParam[]> send = null)
        {
            _send = send ?? FirebaseAnalyticsSend.Send;
        }

        public void Record(in AnalyticsEvent analyticsEvent)
        {
            if (Array.IndexOf(SentNames, analyticsEvent.Name) < 0)
                return;

            var parameters = new AnalyticsParam[analyticsEvent.ParamCount];
            for (var i = 0; i < parameters.Length; i++)
                parameters[i] = analyticsEvent.Param(i);

            try
            {
                _send(analyticsEvent.Name, parameters);
            }
            catch (Exception exception)
            {
                if (_failureLogged)
                    return;
                _failureLogged = true;
                GameLog.Error("Analytics", "Firebase Analytics send failed.", exception);
            }
        }
    }

    /// <summary>
    /// Holds events until Firebase is ready, then opens collection once and passes them on in order. Events are made
    /// from the first scene on, before the connection is: calling the SDK that early would start Firebase from the
    /// native file, ahead of <see cref="FirebaseClient"/>.
    /// </summary>
    internal sealed class AnalyticsWaitingLine
    {
        /// <summary>Events kept while Firebase starts; later ones are dropped, never the first.</summary>
        internal const int Most = 32;

        readonly Func<bool> _ready;
        readonly Action _open;
        readonly Action<string, AnalyticsParam[]> _log;
        readonly List<KeyValuePair<string, AnalyticsParam[]>> _waiting = new List<KeyValuePair<string, AnalyticsParam[]>>();
        bool _opened;

        internal AnalyticsWaitingLine(Func<bool> ready, Action open, Action<string, AnalyticsParam[]> log)
        {
            _ready = ready;
            _open = open;
            _log = log;
        }

        internal int Waiting => _waiting.Count;

        internal void Send(string name, AnalyticsParam[] parameters)
        {
            if (_waiting.Count < Most)
                _waiting.Add(new KeyValuePair<string, AnalyticsParam[]>(name, parameters));
            Flush();
        }

        internal void Flush()
        {
            if (_waiting.Count == 0 || !_ready())
                return;
            if (!_opened)
            {
                _open();
                _opened = true;
            }

            var ready = _waiting.ToArray();
            _waiting.Clear();
            for (var i = 0; i < ready.Length; i++)
                _log(ready[i].Key, ready[i].Value);
        }
    }

    /// <summary>
    /// The one place that calls the Firebase Analytics SDK. The app's own files keep collection off
    /// (AndroidManifest.xml, and Info.plist through IosBuildCapabilities), because the SDK starts by itself and would
    /// collect while <see cref="AnalyticsUpload.Enabled"/> is off; the first event sent turns it on. The advertising
    /// id and ad personalisation stay off for good: the game has no ads.
    /// </summary>
    internal static class FirebaseAnalyticsSend
    {
        static AnalyticsWaitingLine _line;
        static bool _listening;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _line = null;
            if (_listening)
                FirebaseClient.StatusChanged -= OnStatus;
            _listening = false;
        }

        public static void Send(string name, AnalyticsParam[] parameters)
        {
            if (_line == null)
                _line = new AnalyticsWaitingLine(
                    () => FirebaseClient.SdkAppReady, () => FirebaseAnalytics.SetAnalyticsCollectionEnabled(true), Log);
            if (!_listening)
            {
                FirebaseClient.StatusChanged += OnStatus;
                _listening = true;
            }

            _line.Send(name, parameters);
        }

        static void OnStatus(ClientBackendStatus status)
        {
            try
            {
                _line?.Flush();
            }
            catch (Exception exception)
            {
                GameLog.Error("Analytics", "Firebase Analytics send failed.", exception);
            }
        }

        static void Log(string name, AnalyticsParam[] parameters)
        {
            var firebase = new Parameter[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                firebase[i] = p.IsText ? new Parameter(p.Key, p.Text) : new Parameter(p.Key, p.Number);
            }

            FirebaseAnalytics.LogEvent(name, firebase);
        }
    }

    /// <summary>Records each event into several sinks in order (the debug log and the Firebase sink).</summary>
    internal sealed class CompositeAnalyticsSink : IAnalyticsSink
    {
        readonly IAnalyticsSink[] _sinks;

        public CompositeAnalyticsSink(params IAnalyticsSink[] sinks)
        {
            _sinks = sinks ?? new IAnalyticsSink[0];
        }

        public void Record(in AnalyticsEvent analyticsEvent)
        {
            for (var i = 0; i < _sinks.Length; i++)
                _sinks[i].Record(analyticsEvent);
        }

        public T Find<T>() where T : class, IAnalyticsSink
        {
            for (var i = 0; i < _sinks.Length; i++)
            {
                if (_sinks[i] is T found)
                    return found;
            }

            return null;
        }
    }
}
