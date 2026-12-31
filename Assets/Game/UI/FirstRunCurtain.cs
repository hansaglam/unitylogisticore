using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// First minutes (31 Dec, owner: "oyun demo gibi olmasın"): while a new player signs in, names the company and picks
    /// its headquarters there is nothing to read in the level, the Altın and the balance, no region to change and no tab
    /// to go to. They wait behind this curtain; the wordmark, the settings and the map stay. It lifts when the
    /// headquarters is there and the guide begins. <see cref="AppMoments"/> moves it on the world map;
    /// <see cref="FirstRunVeil"/> hides and shows what waits. Presentation only.
    /// </summary>
    public static class FirstRunCurtain
    {
        /// <summary>A step may name nothing for a moment between two screens: the curtain holds this long.</summary>
        public const float HoldSeconds = 0.35f;

        static float _low;

        public static bool Up { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Lift()
        {
            Up = false;
            _low = 0f;
        }

        /// <summary>
        /// What the curtain does for <paramref name="step"/>, with <paramref name="screen"/> true while the welcome, the
        /// name or the headquarters screen is open. The waits in between keep it as it is, so a returning player, who
        /// sees none of those screens, never has it.
        /// </summary>
        public static bool Next(bool up, FirstRunStep step, bool screen)
        {
            if (screen)
                return true;
            switch (step)
            {
                case FirstRunStep.WaitWelcome:
                case FirstRunStep.Welcome:
                case FirstRunStep.Company:
                case FirstRunStep.Headquarters:
                    return true;
                case FirstRunStep.WaitSignIn:
                case FirstRunStep.WaitSetup:
                case FirstRunStep.Wait:
                case FirstRunStep.Founder:
                case FirstRunStep.Connection:
                    return up;
                default:
                    return false;
            }
        }

        /// <summary>One look a frame from <see cref="AppMoments"/>.</summary>
        internal static void Follow(FirstRunStep step, bool screen, float seconds)
        {
            if (Next(Up, step, screen))
            {
                Up = true;
                _low = 0f;
                return;
            }

            if (!Up)
                return;
            _low += Mathf.Max(0f, seconds);
            if (_low >= HoldSeconds)
                Lift();
        }
    }

    /// <summary>Fades what it is put on out behind <see cref="FirstRunCurtain"/> and back in when it lifts; hidden, it takes no touch.</summary>
    [DisallowMultipleComponent]
    public sealed class FirstRunVeil : MonoBehaviour
    {
        public const float Seconds = 0.35f;

        CanvasGroup _group;

        /// <summary>Puts one on <paramref name="target"/>; null where a CanvasGroup already belongs to other code.</summary>
        public static FirstRunVeil Put(GameObject target)
        {
            if (target == null)
                return null;
            if (target.TryGetComponent<FirstRunVeil>(out var existing))
                return existing;
            if (target.TryGetComponent<CanvasGroup>(out _))
                return null;
            var veil = target.AddComponent<FirstRunVeil>();
            veil._group = target.AddComponent<CanvasGroup>();
            return veil;
        }

        // Shown again under a curtain (a chip that got its value): not for a frame.
        void OnEnable()
        {
            if (FirstRunCurtain.Up)
                Show(0f);
        }

        void LateUpdate()
        {
            Step(Time.unscaledDeltaTime);
        }

        internal void Step(float seconds)
        {
            if (_group == null)
                return;
            var to = FirstRunCurtain.Up ? 0f : 1f;
            if (_group.alpha != to)
                Show(Mathf.MoveTowards(_group.alpha, to, seconds / Seconds));
        }

        void Show(float alpha)
        {
            if (_group == null)
                return;
            _group.alpha = alpha;
            _group.blocksRaycasts = alpha > 0.5f;
        }
    }
}
