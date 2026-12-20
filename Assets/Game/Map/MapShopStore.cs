using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// One source of truth for the Shop page: the last getMyAcquisitionOffers read (trusted) or, in the Editor and
    /// development builds, a synthetic override for tests and captures. Without either it is Unconfigured, and the
    /// screen shows <see cref="MapShopDemo"/> without putting it here. Runtime never invents offers.
    /// </summary>
    public static class MapShopStore
    {
        static bool _hasOverride;
        static MapShopSnapshot _override;
        static bool _hasTrusted;
        static MapShopSnapshot _trusted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ClearOverride();
            ClearTrusted();
        }

        public static bool HasOverride => _hasOverride;

        public static MapShopSnapshot Current
        {
            get
            {
                if (_hasOverride)
                    return _override;
                if (_hasTrusted)
                    return _trusted;
                return MapShopSnapshot.Unconfigured();
            }
        }

        public static void Override(MapShopSnapshot snapshot)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!snapshot.Synthetic)
                return;

            _override = snapshot;
            _hasOverride = true;
#endif
        }

        public static bool TryApplyTrusted(MapShopSnapshot snapshot)
        {
            if (snapshot.Synthetic || snapshot.Status == MapShopStatus.Unconfigured)
                return false;
            _trusted = snapshot;
            _hasTrusted = true;
            return true;
        }

        public static void ClearOverride()
        {
            _hasOverride = false;
            _override = default;
        }

        public static void ClearTrusted()
        {
            _hasTrusted = false;
            _trusted = default;
        }
    }
}
