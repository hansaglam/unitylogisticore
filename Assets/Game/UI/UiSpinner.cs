using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The turning "working" mark (<see cref="UiIcons.Spinner"/>): one clockwise turn in
    /// <see cref="UiFeel.SpinnerTurnSeconds"/>. The only thing in the interface that moves while nothing is
    /// touched, so it also turns on Low effects. Runs on unscaled time and does not allocate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiSpinner : MonoBehaviour
    {
        float _angle;

        /// <summary>Degrees, 0 down to -360.</summary>
        public float Angle
        {
            get => _angle;
            internal set
            {
                _angle = value % 360f;
                transform.localEulerAngles = new Vector3(0f, 0f, _angle);
            }
        }

        void Update()
        {
            if (!Application.isPlaying)
                return;
            Step(Time.unscaledDeltaTime);
        }

        internal void Step(float seconds)
        {
            Angle = _angle - 360f * Mathf.Max(0f, seconds) / UiFeel.SpinnerTurnSeconds;
        }
    }
}
