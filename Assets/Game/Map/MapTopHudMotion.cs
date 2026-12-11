using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Motion of one top bar slot (the LGC balance or the level and XP): it advances the slot's display-only
    /// count (<see cref="MapHudCountUp"/>) and gives the slot a short pulse when reward coins land on it. Flying
    /// rewards find it on the slot (<see cref="MapTopHud.BalanceRootName"/>, <see cref="MapTopHud.LevelRootName"/>).
    /// Idle it is disabled, so it costs nothing per frame; the pulse only scales the slot for a moment and its
    /// laid-out size never changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapTopHudMotion : MonoBehaviour
    {
        public const float PulseSeconds = 0.28f;
        public const float PulseScale = 1.12f;

        MapTopHud _hud;
        bool _balance;
        float _pulse = PulseSeconds;

        internal static MapTopHudMotion Add(GameObject slot, MapTopHud hud, bool balance)
        {
            if (slot == null)
                return null;
            var motion = slot.GetComponent<MapTopHudMotion>();
            if (motion == null)
                motion = slot.AddComponent<MapTopHudMotion>();
            motion._hud = hud;
            motion._balance = balance;
            motion.enabled = false;
            return motion;
        }

        /// <summary>True for the LGC slot, false for the level slot.</summary>
        public bool IsBalance => _balance;

        public bool Pulsing => _pulse < PulseSeconds;

        /// <summary>Keeps the old number on screen while reward coins are on their way.</summary>
        public void Hold(float seconds)
        {
            if (_hud == null)
                return;
            _hud.HoldCount(_balance, seconds);
            Wake();
        }

        /// <summary>The coins landed: the number counts to the backend's value (if it already arrived) and the slot pulses.</summary>
        public void Land()
        {
            if (_hud != null)
                _hud.ReleaseCount(_balance);
            _pulse = 0f;
            Wake();
        }

        internal void Wake()
        {
            if (!enabled)
                enabled = true;
        }

        void OnDisable()
        {
            _pulse = PulseSeconds;
            transform.localScale = Vector3.one;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;
            if (!Step(Time.unscaledDeltaTime))
                enabled = false;
        }

        /// <summary>Advances the count and the pulse; false once both are idle.</summary>
        internal bool Step(float seconds)
        {
            var busy = _hud != null && _hud.TickCount(_balance, seconds);
            if (_pulse < PulseSeconds)
            {
                _pulse = Mathf.Min(PulseSeconds, _pulse + Mathf.Max(0f, seconds));
                var t = _pulse / PulseSeconds;
                // Up quickly, settle back to exactly 1.
                var s = 1f + (PulseScale - 1f) * Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                if (t >= 1f)
                    s = 1f;
                transform.localScale = new Vector3(s, s, 1f);
                busy |= _pulse < PulseSeconds;
            }

            return busy;
        }
    }
}
