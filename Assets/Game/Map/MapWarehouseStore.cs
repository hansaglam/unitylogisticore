using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Warehouse read model. Unity does not call getMyWarehouseState in this phase; the trusted snapshot is the player's
    /// facility from getMyFacilityState (MapFacilityWarehouseRead), the warehouse the backend's bonus reads.
    /// </summary>
    public static class MapWarehouseStore
    {
        static bool _hasOverride;
        static MapWarehouseSnapshot _override;
        static bool _hasTrusted;
        static MapWarehouseSnapshot _trusted;
        static int _version;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ClearOverride();
            ClearTrusted();
        }

        public static bool HasOverride => _hasOverride;

        /// <summary>Changes whenever the held snapshot changes, so a view can skip re-reading an unchanged store.</summary>
        public static int Version => _version;

        /// <summary>The override or trusted snapshot, without the backend fallback (no allocation).</summary>
        public static bool TryHeld(out MapWarehouseSnapshot snapshot)
        {
            snapshot = _hasOverride ? _override : _trusted;
            return _hasOverride || _hasTrusted;
        }

        public static MapWarehouseSnapshot Current
        {
            get
            {
                if (_hasOverride)
                    return _override;
                if (_hasTrusted)
                    return _trusted;
                return FromBackend(FirebaseClient.Current);
            }
        }

        public static MapWarehouseSnapshot FromBackend(ClientBackendStatus status)
        {
            switch (status.Phase)
            {
                case ClientBackendPhase.Starting:
                    return MapWarehouseSnapshot.Loading();
                case ClientBackendPhase.Failed:
                    return MapWarehouseSnapshot.Error();
                default:
                    return MapWarehouseSnapshot.Unconfigured();
            }
        }

        public static void Override(MapWarehouseSnapshot snapshot)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!snapshot.Synthetic)
                return;
            _override = snapshot;
            _hasOverride = true;
            _version++;
#endif
        }

        public static bool TryApplyTrusted(MapWarehouseSnapshot snapshot)
        {
            if (snapshot.Synthetic || snapshot.Status == MapWarehouseStatus.Unconfigured)
                return false;
            _trusted = snapshot;
            _hasTrusted = true;
            _version++;
            return true;
        }

        public static void Select(string warehouseId)
        {
            if (_hasOverride)
            {
                _override = _override.WithSelected(warehouseId);
                return;
            }

            if (_hasTrusted)
                _trusted = _trusted.WithSelected(warehouseId);
        }

        public static void ClearOverride()
        {
            _hasOverride = false;
            _override = default;
            _version++;
        }

        public static void ClearTrusted()
        {
            _hasTrusted = false;
            _trusted = default;
            _version++;
        }
    }
}
