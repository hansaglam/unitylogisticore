using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The growth stages in the scene (<see cref="FacilityGrowth"/>): built off by the scene setup, switched on by the
    /// Facility screen. Stages the player already knows just stand there (<see cref="Show"/>); new ones rise one after
    /// another with the same dust and flash as a finished building (<see cref="Appear"/>). Does nothing per frame otherwise.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityGrowthView : MonoBehaviour
    {
        public const string ObjectName = "Growth";

        /// <summary>The dust and the flash stay this small however long a stage is (the garden runs along the whole fence).</summary>
        const float MaxBurstHalf = 5f;

        /// <summary>Between two stages that open together.</summary>
        public const float StaggerSeconds = 0.35f;

        [SerializeField] Transform[] stages = Array.Empty<Transform>();
        [SerializeField] FacilityEffects effects;

        FacilityStructureAppear _appear;
        int _standing;
        int _due;
        float _wait;

        public int StageCount => stages.Length;

        /// <summary>How many stages stand or are about to rise.</summary>
        public int Shown => _due;

        internal Transform Stage(int stage) => stages[stage - 1];

        internal FacilityStructureAppear Rising
        {
            get
            {
                if (_appear == null)
                    _appear = new FacilityStructureAppear(new FacilityEffectsSettings()) { Bursts = effects };
                return _appear;
            }
            set => _appear = value;
        }

        internal void Configure(Transform[] parts)
        {
            stages = parts;
        }

        internal void ConfigureEffects(FacilityEffects facilityEffects)
        {
            effects = facilityEffects;
        }

        /// <summary>The first <paramref name="count"/> stages stand, the others are gone; what is already rising to that count goes on.</summary>
        public void Show(int count)
        {
            count = Mathf.Clamp(count, 0, stages.Length);
            if (count == _due)
                return;
            _appear?.FinishAll();
            for (var i = 0; i < stages.Length; i++)
                stages[i].gameObject.SetActive(i < count);
            _standing = count;
            _due = count;
        }

        /// <summary>The stages up to <paramref name="count"/> that do not stand yet rise one after another, the first at once.</summary>
        public void Appear(int count)
        {
            count = Mathf.Clamp(count, 0, stages.Length);
            if (count <= _due)
                return;
            _due = count;
            _wait = 0f;
        }

        void Update()
        {
            Step(Time.deltaTime);
        }

        internal void Step(float deltaSeconds)
        {
            _appear?.Tick(deltaSeconds);
            if (_standing >= _due)
                return;
            _wait -= deltaSeconds;
            if (_wait > 0f)
                return;
            _wait = StaggerSeconds;
            _standing++;
            var part = stages[_standing - 1];
            FacilityGrowthLayout.Place(_standing, out _, out var half, out _, out var top);
            // On Low quality nothing plays: the stage is simply there.
            if (!Rising.Play(part, null, part.position, Vector2.Min(half, Vector2.one * MaxBurstHalf), top))
                part.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            _appear?.FinishAll();
        }
    }
}
