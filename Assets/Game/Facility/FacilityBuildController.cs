using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Facility
{
    public enum FacilityBuildCommandKind
    {
        Provision = 0,
        Place = 1,
        Cancel = 2,
        Claim = 3
    }

    public enum FacilityReadPhase
    {
        NotLoaded = 0,
        Loading = 1,
        Ready = 2,
        /// <summary>No state was read yet and the last read failed.</summary>
        Failed = 3
    }

    /// <summary>The outcome of one facility command, as the server (or the local gate) reported it.</summary>
    public readonly struct FacilityBuildCommandResult
    {
        public FacilityBuildCommandResult(
            FacilityBuildCommandKind kind,
            ClientCallableFault fault,
            string detailsCode,
            string structureId,
            bool uncertain,
            ClientFacilityPlaceResult place = default,
            ClientFacilityCancelResult cancel = default,
            ClientFacilityClaimResult claim = default,
            ClientFacilityProvisionResult provision = default)
        {
            Kind = kind;
            Fault = fault;
            DetailsCode = detailsCode ?? "";
            StructureId = structureId ?? "";
            Uncertain = uncertain;
            Place = place;
            Cancel = cancel;
            Claim = claim;
            Provision = provision;
        }

        public FacilityBuildCommandKind Kind { get; }
        public ClientCallableFault Fault { get; }
        /// <summary>The server's stable error code (FACILITY_CONTRACT §8), e.g. FACILITY_QUEUE_BUSY; empty when none.</summary>
        public string DetailsCode { get; }
        public string StructureId { get; }
        /// <summary>
        /// The response was lost or unreadable, so the server may have applied the command. The UI should say so;
        /// sending the same intent again (a player action) reuses the same idempotency key.
        /// </summary>
        public bool Uncertain { get; }
        public bool Ok => Fault == ClientCallableFault.None;
        public ClientFacilityPlaceResult Place { get; }
        public ClientFacilityCancelResult Cancel { get; }
        public ClientFacilityClaimResult Claim { get; }
        public ClientFacilityProvisionResult Provision { get; }

        /// <summary>The errors.* localization key for <see cref="DetailsCode"/>, or empty when there is no code.</summary>
        public string MessageKey => DetailsCode.Length > 0 ? ClientCallableErrors.MessageKey(DetailsCode) : "";
    }

    /// <summary>
    /// Build mode as plain C#, for a UI panel and the facility scene to drive. Holds the last
    /// getMyFacilityState snapshot, the selected structure type, the ghost (anchor cell and preview verdict) and the
    /// one command in flight.
    /// <list type="bullet">
    /// <item>CLIENT SENDS INTENT: <see cref="Confirm"/> sends placeStructure with the type and ordinal only
    /// (FACILITY_CONTRACT §0.6); the server assigns the place. Prices, durations, effects, locks and the place are shown
    /// from the read; nothing is computed here.</item>
    /// <item>Selecting a type drops the ghost on the place the read names for it (the next free dock slot's ramp, or the
    /// cold room slot). The ghost can be dragged, but it is green only there and red on any closed zone.</item>
    /// <item>The ghost verdict is a preview from the read geometry. The server decides; its error code comes back in
    /// <see cref="FacilityBuildCommandResult.DetailsCode"/>.</item>
    /// <item>One command at a time, one transport call per command, never retried. A lost response keeps the
    /// idempotency key so the same intent sent again by the player is a replay, not a second purchase.</item>
    /// <item>After every command the state is read again (a read, not a retry).</item>
    /// <item>Remaining construction time counts down locally from the read's remainingMs (presentation only); when it
    /// reaches zero the state is read once more so the server can report the completion.</item>
    /// </list>
    /// Ghost moves, rotation checks and <see cref="Tick"/> do not allocate.
    /// </summary>
    public sealed class FacilityBuildController
    {
        /// <summary>Extra wait after the local countdown ends before asking the server, so its clock has passed finishAt.</summary>
        public const double FinishRefreshGraceMs = 1000d;

        static readonly long[] NoTimes = new long[0];

        readonly IFacilityBuildBackend _backend;
        readonly Func<string> _newKey;

        ClientFacilityState _state = ClientFacilityState.Empty;
        FacilityReadPhase _readPhase;
        ClientCallableFault _readFault;
        bool _reading;
        bool _readAgain;
        double _sinceReadMs;
        long[] _remainingAtRead = NoTimes;
        long[] _durationMs = NoTimes;
        bool _finishRefreshDone;
        int _readGeneration;
        bool _rebindAfterCommand;

        bool _buildMode;
        string _selection = "";
        int _anchorX;
        int _anchorY;
        bool _hasGhost;
        FacilityPlacementVerdict _verdict = FacilityPlacementVerdict.NoFacility;

        bool _busy;
        FacilityBuildCommandKind _busyKind;
        string _pendingCallable = "";
        string _pendingSignature = "";
        string _pendingKey = "";
        FacilityBuildCommandResult _last;
        bool _hasLast;

        public FacilityBuildController(IFacilityBuildBackend backend)
            : this(backend, null)
        {
        }

        /// <param name="newKey">Idempotency key source; defaults to <see cref="ClientValue.NewIdempotencyKey"/>.</param>
        public FacilityBuildController(IFacilityBuildBackend backend, Func<string> newKey)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _newKey = newKey ?? (Func<string>)ClientValue.NewIdempotencyKey;
        }

        /// <summary>The snapshot, the read phase or the busy flag changed.</summary>
        public event Action StateChanged;

        /// <summary>Build mode was entered or left.</summary>
        public event Action ModeChanged;

        /// <summary>The selection, ghost cell, rotation or verdict changed.</summary>
        public event Action GhostChanged;

        /// <summary>A command finished (after <see cref="StateChanged"/>, before the follow-up read).</summary>
        public event Action<FacilityBuildCommandResult> CommandFinished;

        public ClientFacilityState State => _state;

        public IFacilityBuildBackend Backend => _backend;

        /// <summary>True when the backend is the local demo (no session or emulator): nothing it shows is the server's.</summary>
        public bool IsDemo => _backend is FacilityDemoBuildBackend || (_backend is FacilitySessionBuildBackend session && session.IsDemo);

        /// <summary>The plot in the world, for construction-site anchors; build mode sets its own.</summary>
        public FacilityPlotLayout Layout { get; set; } = FacilityPlotLayout.Default;
        public FacilityReadPhase ReadPhase => _readPhase;
        /// <summary>The fault of the last read; None after a successful read.</summary>
        public ClientCallableFault ReadFault => _readFault;
        public bool IsReading => _reading;

        public bool IsBuildMode => _buildMode;
        /// <summary>The selected structure type, or empty.</summary>
        public string Selection => _selection;
        public bool HasGhost => _hasGhost;
        public Vector2Int GhostAnchor => new Vector2Int(_anchorX, _anchorY);
        public FacilityPlacementVerdict GhostVerdict => _verdict;
        public bool GhostValid => _hasGhost && _verdict == FacilityPlacementVerdict.Valid;

        public bool IsBusy => _busy;
        public FacilityBuildCommandKind BusyKind => _busyKind;
        public bool HasLastResult => _hasLast;
        public FacilityBuildCommandResult LastResult => _last;

        /// <summary>True when the last command's response was lost; see <see cref="FacilityBuildCommandResult.Uncertain"/>.</summary>
        public bool HasUnconfirmedCommand => _pendingKey.Length > 0 && !_busy;

        /// <summary>The ghost's footprint: the size of the selected build's place, at the ghost's anchor. Meaningless without <see cref="HasGhost"/>.</summary>
        public ClientFacilityRect GhostRect
        {
            get
            {
                if (!_hasGhost || !TryGetSelectedTarget(out _, out var target))
                    return default;
                return new ClientFacilityRect(_anchorX, _anchorY, target.W, target.H);
            }
        }

        /// <summary>The place the read assigns to the selected build.</summary>
        public bool TryGetSelectedTarget(out ClientFacilityNextBuild build, out ClientFacilityRect target)
        {
            target = default;
            return TryGetSelectedBuild(out build) && _state.TryGetTarget(build, out target);
        }

        public bool TryGetSelectedBuild(out ClientFacilityNextBuild build)
        {
            build = default;
            return _selection.Length > 0 && _state.TryGetNextBuild(_selection, out build);
        }

        /// <summary>True while the read's active construction still has time left on the local countdown.</summary>
        public bool IsConstructionActive
        {
            get
            {
                var construction = _state.Construction;
                return construction.Active && construction.RemainingMs - _sinceReadMs > 0d;
            }
        }

        // ----- Reads -----

        /// <summary>Asks for a fresh getMyFacilityState. A request during a read is merged into one more read afterwards.</summary>
        public bool Refresh()
        {
            if (_reading)
            {
                _readAgain = true;
                return false;
            }

            _reading = true;
            if (_readPhase != FacilityReadPhase.Ready)
                _readPhase = FacilityReadPhase.Loading;
            StateChanged?.Invoke();
            var generation = _readGeneration;
            _backend.ReadState(outcome => OnRead(generation, outcome));
            return true;
        }

        /// <summary>
        /// The player signed in or out while the facility is open. When the backend's choice no longer fits the session
        /// (<see cref="FacilitySessionBuildBackend.Rebind"/>: the demo was chosen before sign-in, or the live sessions
        /// before sign-out), everything read or sent through the old backend is dropped (snapshot, countdowns, ghost,
        /// last result, an unconfirmed command's key) and the state is read again from the new one; a read still in
        /// flight on the old backend is ignored when it answers. While a command is in flight this waits until it has
        /// finished. Returns true when it rebound now. Never sends a command.
        /// </summary>
        public bool RebindBackend()
        {
            if (!(_backend is FacilitySessionBuildBackend session))
                return false;
            if (_busy)
            {
                _rebindAfterCommand = true;
                return false;
            }

            _rebindAfterCommand = false;
            if (!session.Rebind())
                return false;

            _readGeneration++;
            _reading = false;
            _readAgain = false;
            _state = ClientFacilityState.Empty;
            _readPhase = FacilityReadPhase.NotLoaded;
            _readFault = ClientCallableFault.None;
            _remainingAtRead = NoTimes;
            _durationMs = NoTimes;
            _sinceReadMs = 0d;
            _finishRefreshDone = false;
            _pendingCallable = "";
            _pendingSignature = "";
            _pendingKey = "";
            _last = default;
            _hasLast = false;
            ClearSelection();
            StateChanged?.Invoke();
            Refresh();
            return true;
        }

        void OnRead(int generation, ClientFacilityReadOutcome outcome)
        {
            // An answer from a backend that was replaced while the read was in flight.
            if (generation != _readGeneration)
                return;

            _reading = false;
            if (outcome.Ok)
            {
                Apply(outcome.State);
                _readPhase = FacilityReadPhase.Ready;
                _readFault = ClientCallableFault.None;
            }
            else
            {
                _readFault = outcome.Fault == ClientCallableFault.None ? ClientCallableFault.MalformedResponse : outcome.Fault;
                if (_readPhase != FacilityReadPhase.Ready)
                    _readPhase = FacilityReadPhase.Failed;
            }

            StateChanged?.Invoke();
            if (outcome.Ok && _hasGhost)
            {
                // The next build's place may have moved (a ramp was placed): the ghost follows it.
                if (TryGetSelectedTarget(out _, out var target))
                {
                    _anchorX = target.X;
                    _anchorY = target.Y;
                }

                ReevaluateGhost(true);
            }

            if (_readAgain)
            {
                _readAgain = false;
                Refresh();
            }
        }

        void Apply(ClientFacilityState state)
        {
            _state = state ?? ClientFacilityState.Empty;
            _sinceReadMs = 0d;
            _finishRefreshDone = false;

            var structures = _state.Structures;
            if (_remainingAtRead.Length != structures.Length)
            {
                _remainingAtRead = structures.Length == 0 ? NoTimes : new long[structures.Length];
                _durationMs = structures.Length == 0 ? NoTimes : new long[structures.Length];
            }

            var hasServerTime = ClientIsoTime.TryParse(_state.ServerTime, out var serverTime);
            for (var i = 0; i < structures.Length; i++)
            {
                var structure = structures[i];
                var hasPlaced = ClientIsoTime.TryParse(structure.PlacedAt, out var placed);
                var hasFinish = ClientIsoTime.TryParse(structure.FinishAt, out var finish);
                _durationMs[i] = hasPlaced && hasFinish ? Math.Max(0L, (long)(finish - placed).TotalMilliseconds) : 0L;

                if (structure.IsCompleted)
                    _remainingAtRead[i] = 0L;
                else if (_state.Construction.Active && _state.Construction.StructureId == structure.StructureId)
                    _remainingAtRead[i] = _state.Construction.RemainingMs;
                else if (hasServerTime && hasFinish)
                    _remainingAtRead[i] = Math.Max(0L, (long)(finish - serverTime).TotalMilliseconds);
                else
                    _remainingAtRead[i] = 0L;
            }
        }

        /// <summary>Advances the local countdown. Negative, NaN and infinite steps are ignored. Does not allocate.</summary>
        public void Tick(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f) || float.IsInfinity(deltaSeconds))
                return;

            var wasActive = IsConstructionActive;
            _sinceReadMs += deltaSeconds * 1000d;
            var construction = _state.Construction;
            if (wasActive && !IsConstructionActive && _hasGhost)
                ReevaluateGhost(false);

            if (construction.Active && !_finishRefreshDone
                && _sinceReadMs >= construction.RemainingMs + FinishRefreshGraceMs)
            {
                _finishRefreshDone = true;
                Refresh();
            }
        }

        /// <summary>Milliseconds of construction left for a placed structure on the local countdown; 0 when done or unknown.</summary>
        public long RemainingMs(string structureId)
        {
            var index = IndexOf(structureId);
            return index < 0 ? 0L : RemainingAt(index);
        }

        /// <summary>Construction progress 0..1 for a placed structure; 1 when completed.</summary>
        public float ConstructionProgress(string structureId)
        {
            var index = IndexOf(structureId);
            if (index < 0)
                return 0f;
            if (_state.Structures[index].IsCompleted)
                return 1f;
            var duration = _durationMs[index];
            if (duration <= 0L)
                return RemainingAt(index) > 0L ? 0f : 1f;
            return Mathf.Clamp01(1f - (float)((double)RemainingAt(index) / duration));
        }

        /// <summary>
        /// The site of the read's active construction: the slot's cells (an extra ramp's ramp and wing together, or the
        /// cold room slot), its world anchor above the top centre of the site for the UI's label, progress 0..1 and the
        /// milliseconds left on the local countdown. False when nothing is being built. Does not allocate.
        /// </summary>
        public bool TryGetConstructionSite(out ClientFacilityRect site, out Vector3 anchor, out float progress, out long remainingMs)
        {
            site = default;
            anchor = default;
            progress = 0f;
            remainingMs = 0L;
            var active = _state.Construction;
            if (!_state.FacilityReady || !active.Active || !_state.TryGetStructure(active.StructureId, out var structure))
                return false;

            site = SiteRect(_state, structure);
            var layout = Layout;
            anchor = layout.RectCenter(site) + Vector3.up * FacilityStructureModels.LabelHeight(structure.StructureType);
            progress = ConstructionProgress(structure.StructureId);
            remainingMs = RemainingMs(structure.StructureId);
            return true;
        }

        /// <summary>The cells a structure's site covers: an extra ramp with its slot's wing, else its own rect.</summary>
        public static ClientFacilityRect SiteRect(ClientFacilityState state, in ClientFacilityStructure structure)
        {
            var rect = structure.Rect;
            if (structure.StructureType != ClientFacilityVocabulary.ExtraRamp || state == null
                || !state.TryGetDockSlot(structure.Slot, out var slot) || !slot.HasWing)
                return rect;

            var wing = slot.Wing;
            var x = Math.Min(rect.X, wing.X);
            var y = Math.Min(rect.Y, wing.Y);
            return new ClientFacilityRect(x, y, Math.Max(rect.XMax, wing.XMax) - x, Math.Max(rect.YMax, wing.YMax) - y);
        }

        /// <summary>Completed by the server's status, or under construction with the local countdown at zero.</summary>
        public bool IsEffectivelyCompleted(string structureId)
        {
            var index = IndexOf(structureId);
            return index >= 0 && (_state.Structures[index].IsCompleted || RemainingAt(index) <= 0L);
        }

        /// <summary>
        /// True when a placed structure is shown built (its model, and for an extra ramp its wing and a usable ramp): the
        /// server reports it completed and its completion has been claimed. Until the claim succeeds it stays a
        /// construction site, even after its countdown has ended. Does not allocate.
        /// </summary>
        public bool IsBuilt(string structureId)
        {
            var index = IndexOf(structureId);
            return index >= 0 && _state.Structures[index].IsClaimed;
        }

        long RemainingAt(int index)
        {
            var left = _remainingAtRead[index] - _sinceReadMs;
            return left > 0d ? (long)Math.Ceiling(left) : 0L;
        }

        int IndexOf(string structureId)
        {
            if (string.IsNullOrEmpty(structureId))
                return -1;
            var structures = _state.Structures;
            for (var i = 0; i < structures.Length; i++)
            {
                if (structures[i].StructureId == structureId)
                    return i;
            }

            return -1;
        }

        // ----- Build mode and ghost -----

        public void EnterBuildMode()
        {
            if (_buildMode)
                return;
            _buildMode = true;
            ModeChanged?.Invoke();
            if (_readPhase != FacilityReadPhase.Ready && !_reading)
                Refresh();
        }

        public void ExitBuildMode()
        {
            if (!_buildMode)
                return;
            ClearSelection();
            _buildMode = false;
            ModeChanged?.Invoke();
        }

        /// <summary>
        /// Picks a structure type from the read's nextBuilds and drops the ghost on the place the read assigns to it.
        /// A locked or exhausted type can still be selected; the verdict says why it cannot be placed.
        /// </summary>
        public bool Select(string structureType)
        {
            if (!_buildMode || !_state.TryGetNextBuild(structureType, out var build))
                return false;

            _selection = build.StructureType;
            if (_state.TryGetTarget(build, out var target))
            {
                _anchorX = target.X;
                _anchorY = target.Y;
            }
            else
            {
                _anchorX = 0;
                _anchorY = 0;
            }

            _hasGhost = true;
            ReevaluateGhost(true);
            return true;
        }

        /// <summary>Puts the ghost back on the place the read assigns to the selected build.</summary>
        public bool SnapGhostToTarget()
        {
            if (!_hasGhost || !TryGetSelectedTarget(out _, out var target))
                return false;
            return MoveGhostTo(target.X, target.Y);
        }

        public void ClearSelection()
        {
            if (!_hasGhost && _selection.Length == 0)
                return;
            _selection = "";
            _hasGhost = false;
            _verdict = FacilityPlacementVerdict.NoFacility;
            GhostChanged?.Invoke();
        }

        /// <summary>Moves the ghost's top-left cell, clamped so the footprint stays on the plot. Does not allocate.</summary>
        public bool MoveGhostTo(int x, int y)
        {
            if (!_hasGhost || !TryGetSelectedTarget(out _, out var target))
                return false;
            Clamp(target, ref x, ref y);
            if (x == _anchorX && y == _anchorY)
                return false;
            _anchorX = x;
            _anchorY = y;
            ReevaluateGhost(true);
            return true;
        }

        /// <summary>
        /// Centers the ghost on a continuous plot point (see <see cref="FacilityPlotLayout.WorldToPlot"/>), snapping to
        /// cells. Returns true when the anchor moved. Does not allocate.
        /// </summary>
        public bool MoveGhostCenterTo(Vector2 plotPoint)
        {
            if (!_hasGhost || !TryGetSelectedTarget(out _, out var target))
                return false;
            if (float.IsNaN(plotPoint.x) || float.IsNaN(plotPoint.y) || float.IsInfinity(plotPoint.x) || float.IsInfinity(plotPoint.y))
                return false;
            return MoveGhostTo(
                Mathf.RoundToInt(Mathf.Clamp(plotPoint.x - target.W * 0.5f, -1000f, 1000f)),
                Mathf.RoundToInt(Mathf.Clamp(plotPoint.y - target.H * 0.5f, -1000f, 1000f)));
        }

        /// <summary>True when a plot point lies on the ghost's footprint (with an optional margin in cells).</summary>
        public bool GhostContains(Vector2 plotPoint, float marginCells)
        {
            if (!_hasGhost)
                return false;
            var rect = GhostRect;
            return plotPoint.x >= rect.X - marginCells && plotPoint.x <= rect.XMax + marginCells
                && plotPoint.y >= rect.Y - marginCells && plotPoint.y <= rect.YMax + marginCells;
        }

        void Clamp(ClientFacilityRect size, ref int x, ref int y)
        {
            var maxX = _state.GridWidth - size.W;
            var maxY = _state.GridHeight - size.H;
            x = maxX < 0 ? 0 : Mathf.Clamp(x, 0, maxX);
            y = maxY < 0 ? 0 : Mathf.Clamp(y, 0, maxY);
        }

        void ReevaluateGhost(bool notifyAlways)
        {
            var before = _verdict;
            _verdict = _hasGhost
                ? FacilityPlacementPreview.Evaluate(_state, _selection, GhostRect, IsConstructionActive)
                : FacilityPlacementVerdict.NoFacility;
            if (notifyAlways || before != _verdict)
                GhostChanged?.Invoke();
        }

        // ----- Commands -----

        /// <summary>
        /// Sends placeStructure (type and ordinal) when the ghost is green on its assigned place. Returns false (and sends nothing) when not in
        /// build mode, busy, without a selection or with a red ghost.
        /// </summary>
        public bool Confirm(Action<FacilityBuildCommandResult> completed = null)
        {
            if (!_buildMode || _busy || !_hasGhost || !_state.TryGetNextBuild(_selection, out var build) || !build.HasNext)
                return false;
            ReevaluateGhost(false);
            if (_verdict != FacilityPlacementVerdict.Valid)
                return false;

            var payload = ClientFacilityRequests.PlacePayload(build.StructureType, build.NextOrdinal);
            var signature = "place|" + build.StructureType + "|" + build.NextOrdinal;
            return Send(FacilityBuildCommandKind.Place, ClientFacilityCallables.PlaceStructure, payload, signature, "", completed);
        }

        /// <summary>Sends cancelConstruction (no rewarded-ad refund yet) for a structure the read shows under construction.</summary>
        public bool CancelConstruction(string structureId, Action<FacilityBuildCommandResult> completed = null)
        {
            if (_busy || !ClientFacilityVocabulary.IsStructureId(structureId))
                return false;
            var index = IndexOf(structureId);
            if (index < 0 || _state.Structures[index].IsCompleted)
                return false;
            return Send(FacilityBuildCommandKind.Cancel, ClientFacilityCallables.CancelConstruction,
                ClientFacilityRequests.StructurePayload(structureId), "cancel|" + structureId, structureId, completed);
        }

        /// <summary>Sends claimStructureCompletion for a structure whose XP the read offers, or whose countdown has ended.</summary>
        public bool ClaimCompletion(string structureId, Action<FacilityBuildCommandResult> completed = null)
        {
            if (_busy || !ClientFacilityVocabulary.IsStructureId(structureId))
                return false;
            var index = IndexOf(structureId);
            if (index < 0)
                return false;
            var structure = _state.Structures[index];
            var claimable = structure.XpClaimable || (!structure.IsCompleted && RemainingAt(index) <= 0L);
            if (!claimable)
                return false;
            return Send(FacilityBuildCommandKind.Claim, ClientFacilityCallables.ClaimStructureCompletion,
                ClientFacilityRequests.StructurePayload(structureId), "claim|" + structureId, structureId, completed);
        }

        /// <summary>Sends provisionCompanyStarterFacility when the read says the economy is ready but no facility exists.</summary>
        public bool ProvisionStarterFacility(Action<FacilityBuildCommandResult> completed = null)
        {
            if (_busy || _readPhase != FacilityReadPhase.Ready || !_state.EconomyReady || _state.FacilityReady)
                return false;
            return Send(FacilityBuildCommandKind.Provision, ClientFacilityCallables.ProvisionCompanyStarterFacility,
                ClientFacilityRequests.EmptyPayload(), "provision", "", completed);
        }

        bool Send(
            FacilityBuildCommandKind kind,
            string callable,
            Dictionary<string, object> payload,
            string signature,
            string structureId,
            Action<FacilityBuildCommandResult> completed)
        {
            var reuse = _pendingKey.Length > 0 && _pendingCallable == callable && _pendingSignature == signature;
            var key = reuse ? _pendingKey : _newKey();
            if (!ClientValue.IsSafeIdempotencyKey(key))
                return false;

            var request = ClientValue.CommandRequest(key, payload);
            _busy = true;
            _busyKind = kind;
            _pendingCallable = callable;
            _pendingSignature = signature;
            _pendingKey = key;
            StateChanged?.Invoke();

            var finished = false;
            _backend.Execute(callable, request, outcome =>
            {
                // The backend must answer once; a second answer is ignored rather than trusted.
                if (finished)
                    return;
                finished = true;
                Complete(kind, structureId, outcome, completed);
            });
            return true;
        }

        void Complete(
            FacilityBuildCommandKind kind,
            string structureId,
            ClientCommandOutcome outcome,
            Action<FacilityBuildCommandResult> completed)
        {
            _busy = false;
            var result = ToResult(kind, structureId, outcome);
            if (!result.Uncertain)
            {
                _pendingCallable = "";
                _pendingSignature = "";
                _pendingKey = "";
            }

            _last = result;
            _hasLast = true;
            StateChanged?.Invoke();
            completed?.Invoke(result);
            CommandFinished?.Invoke(result);
            // Building, giving up and opening move money or experience: the top bar and the goal read them again.
            if (result.Ok)
                Map.MapCompanyEconomyRead.RequestTrustedRefresh();
            if (_rebindAfterCommand && RebindBackend())
                return;
            Refresh();
        }

        static FacilityBuildCommandResult ToResult(FacilityBuildCommandKind kind, string structureId, ClientCommandOutcome outcome)
        {
            if (!outcome.Ok)
            {
                var uncertain = outcome.DetailsCode.Length == 0 && ClientFacilityCommandFaults.IsUncertain(outcome.Fault);
                return new FacilityBuildCommandResult(kind, outcome.Fault, outcome.DetailsCode, structureId, uncertain);
            }

            var raw = outcome.Envelope.Result;
            switch (kind)
            {
                case FacilityBuildCommandKind.Place:
                    if (ClientFacilityParser.TryParsePlace(raw, out var place))
                        return new FacilityBuildCommandResult(kind, ClientCallableFault.None, "", place.StructureId, false, place: place);
                    break;
                case FacilityBuildCommandKind.Cancel:
                    if (ClientFacilityParser.TryParseCancel(raw, out var cancel) && cancel.StructureId == structureId)
                        return new FacilityBuildCommandResult(kind, ClientCallableFault.None, "", structureId, false, cancel: cancel);
                    break;
                case FacilityBuildCommandKind.Claim:
                    if (ClientFacilityParser.TryParseClaim(raw, out var claim) && claim.StructureId == structureId)
                        return new FacilityBuildCommandResult(kind, ClientCallableFault.None, "", structureId, false, claim: claim);
                    break;
                case FacilityBuildCommandKind.Provision:
                    if (ClientFacilityParser.TryParseProvision(raw, out var provision))
                        return new FacilityBuildCommandResult(kind, ClientCallableFault.None, "", "", false, provision: provision);
                    break;
            }

            // The server answered but the answer is unreadable: it may have applied the command.
            return new FacilityBuildCommandResult(kind, ClientCallableFault.MalformedResponse, "", structureId, true);
        }
    }
}
