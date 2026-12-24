using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Map;
using UnityEngine;
using BuildCancelTerms = LogistiCore.UI.FacilityBuildCancelTerms;
using BuildConstruction = LogistiCore.UI.FacilityBuildConstruction;
using BuildEffect = LogistiCore.UI.FacilityBuildEffect;
using BuildOption = LogistiCore.UI.FacilityBuildOption;
using BuildResult = LogistiCore.UI.FacilityBuildResult;
using BuildSource = LogistiCore.UI.IFacilityBuildSource;
using Validity = LogistiCore.UI.FacilityPlacementValidity;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Lets the build panel (<see cref="LogistiCore.UI.FacilityBuildPanel"/>) drive the real build controller.
    /// <list type="bullet">
    /// <item>Options, construction and cancel terms are the last getMyFacilityState read, passed through unchanged:
    /// prices stay minor-unit strings with the state's currency and scale; nothing is computed here.</item>
    /// <item>The remaining time is the controller's local countdown from the read's remainingMs.</item>
    /// <item>Placement preview calls move the ghost through build mode; the validity is the ghost's preview verdict.</item>
    /// <item>Place, cancel and claim send at most one controller command each and call <c>done</c> exactly once.
    /// A refused intent (nothing sent) reports the matching backend code. A cancel with an ad is never sent: the
    /// client has no server-verified ad reward id yet, so it reports AD_VERIFICATION_UNAVAILABLE.</item>
    /// </list>
    /// The polled getters do not allocate: options are rebuilt only when a new state is read.
    /// </summary>
    public sealed class FacilityBuildPanelAdapter : BuildSource
    {
        /// <summary>The code reported when a command's response was lost or unreadable and it may have applied.</summary>
        public const string ResponseLostCode = FacilityCommandFailures.ResponseLostCode;

        /// <summary>The code reported when a command failed without a backend code (offline, not signed in, no transport).</summary>
        public const string UnavailableCode = FacilityCommandFailures.UnavailableCode;

        /// <summary>The code reported when an intent is refused because another command is still pending.</summary>
        public const string BusyCode = "RETRY_LATER";

        static readonly BuildOption[] NoOptions = new BuildOption[0];
        static readonly BuildEffect[] NoEffects = new BuildEffect[0];

        readonly FacilityBuildController _controller;
        ClientFacilityState _optionsFor;
        BuildOption[] _options = NoOptions;

        public FacilityBuildPanelAdapter(FacilityBuildController controller)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        }

        public FacilityBuildController Controller => _controller;

        /// <summary>True on the local demo backend (no session or emulator).</summary>
        public bool IsDemo => _controller.IsDemo;

        public bool IsReady => _controller.ReadPhase == FacilityReadPhase.Ready && _controller.State.FacilityReady;

        public int OptionCount => Options().Length;

        public BuildOption GetOption(int index)
        {
            var options = Options();
            return index >= 0 && index < options.Length ? options[index] : default;
        }

        public bool TryGetConstruction(out BuildConstruction construction)
        {
            construction = default;
            var state = _controller.State;
            if (!state.FacilityReady)
                return false;

            var active = state.Construction;
            if (active.Active && state.TryGetStructure(active.StructureId, out var building))
            {
                var remaining = _controller.RemainingMs(building.StructureId);
                construction = new BuildConstruction(
                    building.StructureId, building.StructureType, remaining, remaining <= 0L, "", state.Currency, state.Scale);
                return true;
            }

            var structures = state.Structures;
            for (var i = 0; i < structures.Length; i++)
            {
                if (!structures[i].XpClaimable)
                    continue;
                construction = new BuildConstruction(
                    structures[i].StructureId, structures[i].StructureType, 0L, true, "", state.Currency, state.Scale);
                return true;
            }

            return false;
        }

        public BuildCancelTerms CancelTerms
        {
            get
            {
                var state = _controller.State;
                if (!state.FacilityReady)
                    return default;
                var refund = state.CancelRefund;
                return new BuildCancelTerms(
                    refund.RefundBps,
                    refund.Ad.RefundBps,
                    refund.Ad.Verification != ClientFacilityVocabulary.VerificationUnavailable,
                    refund.Ad.RemainingToday);
            }
        }

        public void BeginPlacement(string structureType)
        {
            _controller.EnterBuildMode();
            _controller.Select(structureType);
        }

        /// <summary>The world point above the slot under construction, for the UI's construction label.</summary>
        public bool TryGetConstructionAnchor(out Vector3 worldPosition)
        {
            return _controller.TryGetConstructionSite(out _, out worldPosition, out _, out _);
        }

        /// <summary>Progress 0..1 of the active construction on the local countdown; 0 when nothing is being built.</summary>
        public float ConstructionProgress => _controller.TryGetConstructionSite(out _, out _, out var progress, out _) ? progress : 0f;

        /// <summary>Milliseconds left on the active construction; 0 when nothing is being built.</summary>
        public long ConstructionRemainingMs => _controller.TryGetConstructionSite(out _, out _, out _, out var remaining) ? remaining : 0L;

        public void EndPlacement()
        {
            _controller.ClearSelection();
            _controller.ExitBuildMode();
        }

        public Validity PlacementValidity => ToValidity(_controller.HasGhost, _controller.GhostVerdict);

        public void Place(Action<BuildResult> done)
        {
            var once = new Once(done);
            if (_controller.IsBusy)
            {
                once.Fail(BusyCode);
                return;
            }

            if (!_controller.Confirm(once.Complete))
                once.Fail(RefusalCode(_controller.HasGhost, _controller.GhostVerdict));
        }

        public void CancelConstruction(bool withAd, Action<BuildResult> done)
        {
            var once = new Once(done);
            if (withAd)
            {
                once.Fail("AD_VERIFICATION_UNAVAILABLE");
                return;
            }

            if (_controller.IsBusy)
            {
                once.Fail(BusyCode);
                return;
            }

            var active = _controller.State.Construction;
            if (!active.Active || !_controller.CancelConstruction(active.StructureId, once.Complete))
                once.Fail("CONSTRUCTION_NOT_ACTIVE");
        }

        /// <summary>The level before a claim when the top bar has no trusted level: no level-up is shown.</summary>
        internal const int UnknownLevel = -1;

        /// <summary>
        /// The level before a claim (12 Dec decision, no contract change): the level the shell's top bar last read
        /// from getMyEconomyState (<see cref="MapCompanyStore"/>), taken when the claim is sent. The facility read
        /// carries no company level; without a trusted top-bar level it is <see cref="UnknownLevel"/>.
        /// </summary>
        internal static int TopBarLevel(bool trusted, int level)
        {
            return trusted && level > 0 ? level : UnknownLevel;
        }

        public void ClaimCompletion(Action<BuildResult> done)
        {
            var once = new Once(done, TopBarLevel(MapCompanyStore.HasTrusted, MapCompanyStore.Economy.Level));
            if (_controller.IsBusy)
            {
                once.Fail(BusyCode);
                return;
            }

            if (!TryGetConstruction(out var construction) || !construction.Claimable
                || !_controller.ClaimCompletion(construction.StructureId, once.Complete))
                once.Fail("CONSTRUCTION_NOT_FINISHED");
        }

        internal static Validity ToValidity(bool hasGhost, FacilityPlacementVerdict verdict)
        {
            if (!hasGhost || verdict == FacilityPlacementVerdict.NoFacility || verdict == FacilityPlacementVerdict.UnknownType)
                return Validity.Unknown;
            return verdict == FacilityPlacementVerdict.Valid ? Validity.Valid : Validity.Invalid;
        }

        /// <summary>The backend code matching the reason the controller refused to send a placement.</summary>
        internal static string RefusalCode(bool hasGhost, FacilityPlacementVerdict verdict)
        {
            if (!hasGhost)
                return "FACILITY_PLACEMENT_INVALID";
            switch (verdict)
            {
                case FacilityPlacementVerdict.Occupied:
                    return "FACILITY_CELL_OCCUPIED";
                case FacilityPlacementVerdict.QueueBusy:
                    return "FACILITY_QUEUE_BUSY";
                case FacilityPlacementVerdict.Locked:
                    return "FACILITY_LOCKED";
                case FacilityPlacementVerdict.LimitReached:
                    return "FACILITY_LIMIT_REACHED";
                case FacilityPlacementVerdict.NoFacility:
                case FacilityPlacementVerdict.UnknownType:
                    return "FACILITY_NOT_READY";
                default:
                    return "FACILITY_PLACEMENT_INVALID";
            }
        }

        internal static BuildResult ToResult(FacilityBuildCommandResult result, int levelBefore = UnknownLevel)
        {
            // A confirmed claim carries the backend's XP and level for the panel's "construction complete" popup, with
            // the top bar's last level as the level before (TopBarLevel). Unknown (-1): the XP but no level-up.
            if (result.Ok && result.Kind == FacilityBuildCommandKind.Claim)
                return BuildResult.Claimed(result.Claim.Xp, levelBefore, result.Claim.Level);
            if (result.Ok)
                return BuildResult.Success;
            // A session-gate refusal (ConnectionHold, no code) shows the live-commands hold like the invoker's LIVE_HOLD.
            return BuildResult.Failure(FacilityCommandFailures.Code(result.Fault, result.DetailsCode, result.Uncertain));
        }

        BuildOption[] Options()
        {
            var state = _controller.State;
            if (ReferenceEquals(state, _optionsFor))
                return _options;

            _optionsFor = state;
            var builds = state.FacilityReady ? state.NextBuilds : null;
            if (builds == null || builds.Length == 0)
            {
                _options = NoOptions;
                return _options;
            }

            var options = new BuildOption[builds.Length];
            for (var i = 0; i < builds.Length; i++)
            {
                state.TryGetTarget(builds[i], out var target);
                options[i] = ToOption(builds[i], target, state.Currency, state.Scale);
            }
            _options = options;
            return _options;
        }

        internal static BuildOption ToOption(ClientFacilityNextBuild build, ClientFacilityRect target, string currency, int scale)
        {
            return new BuildOption(
                build.StructureType,
                build.NextOrdinal,
                build.Price,
                currency,
                scale,
                build.DurationMs,
                build.RequiredLevel,
                target.W,
                target.H,
                build.Locked,
                build.LimitReached,
                ToEffects(build.Effects),
                build.Slot,
                build.DepotBonus.HasValue
                    ? new LogistiCore.UI.FacilityBuildDepotBonus(
                        build.DepotBonus.StandardFromBps,
                        build.DepotBonus.StandardToBps,
                        build.DepotBonus.ColdFromBps,
                        build.DepotBonus.ColdToBps)
                    : default);
        }

        /// <summary>The effects the backend lists (non-zero), in the contract's key order.</summary>
        internal static BuildEffect[] ToEffects(ClientFacilityEffects effects)
        {
            var list = new List<BuildEffect>(3);
            AddCount(list, ClientFacilityVocabulary.EffectLoadingDocks, effects.LoadingDocks);
            AddCount(list, ClientFacilityVocabulary.EffectQueueSlots, effects.QueueSlots);
            AddCount(list, ClientFacilityVocabulary.EffectColdRoom, effects.ColdRoom);
            return list.Count == 0 ? NoEffects : list.ToArray();
        }

        static void AddCount(List<BuildEffect> list, string id, int value)
        {
            if (value > 0)
                list.Add(new BuildEffect(id, value.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>Calls the panel's callback at most once, whichever path answers first.</summary>
        sealed class Once
        {
            Action<BuildResult> _done;
            readonly int _levelBefore;

            public Once(Action<BuildResult> done, int levelBefore = UnknownLevel)
            {
                _done = done;
                _levelBefore = levelBefore;
            }

            public void Complete(FacilityBuildCommandResult result)
            {
                Deliver(ToResult(result, _levelBefore));
            }

            public void Fail(string code)
            {
                Deliver(BuildResult.Failure(code));
            }

            void Deliver(BuildResult result)
            {
                var done = _done;
                if (done == null)
                    return;
                _done = null;
                done(result);
            }
        }
    }
}
