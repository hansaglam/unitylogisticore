using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Contracts whose facility truck has already loaded and left, so the loop does not dock them again.
    /// Presentation memory only: it decides nothing about the contract (the backend still owns start,
    /// completion and rewards) and is never saved.
    /// <para>
    /// It belongs to one signed-in player: <see cref="Sync"/> with a different user id (or with none, after
    /// sign-out) empties it. <see cref="Session"/> is the play session's set, so leaving the Facility and
    /// coming back does not dock a served contract again; like the Map read-model stores it is plain static
    /// data, reset when play starts.
    /// </para>
    /// Lookups do not allocate; it holds at most <see cref="MaxCount"/> ids.
    /// </summary>
    public sealed class FacilityServedSet
    {
        public const int MaxCount = 256;

        static readonly FacilityServedSet SessionSet = new FacilityServedSet();

        readonly HashSet<string> _ids = new HashSet<string>(StringComparer.Ordinal);
        string _uid = string.Empty;

        /// <summary>The play session's set.</summary>
        public static FacilityServedSet Session => SessionSet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            SessionSet.Clear();
        }

        public int Count => _ids.Count;

        /// <summary>The user id the set belongs to; empty when signed out.</summary>
        public string Uid => _uid;

        /// <summary>
        /// Makes the set belong to <paramref name="uid"/>. Returns true, after emptying the set, when that is a
        /// different player or a sign-out.
        /// </summary>
        public bool Sync(string uid)
        {
            uid = uid ?? string.Empty;
            if (string.Equals(uid, _uid, StringComparison.Ordinal))
                return false;

            _ids.Clear();
            _uid = uid;
            return true;
        }

        public bool Contains(string contractId)
        {
            return !string.IsNullOrEmpty(contractId) && _ids.Contains(contractId);
        }

        public void Add(string contractId)
        {
            if (string.IsNullOrEmpty(contractId) || _ids.Contains(contractId))
                return;
            if (_ids.Count >= MaxCount)
                _ids.Clear();

            _ids.Add(contractId);
        }

        public void Clear()
        {
            _ids.Clear();
            _uid = string.Empty;
        }
    }
}
