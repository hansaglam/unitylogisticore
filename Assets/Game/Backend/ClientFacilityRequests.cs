using System.Collections;
using System.Collections.Generic;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Request builders and allowlist validation for the facility callables (FACILITY_CONTRACT §5, §7).
    /// Payloads carry intent only: which structure, which cell, which rotation. Never a price, duration,
    /// level, company or UID. cancelConstruction is sent without adRewardId until rewarded ads are verified
    /// server-side (days 7–8).
    /// </summary>
    public static class ClientFacilityRequests
    {
        public static Dictionary<string, object> ReadRequest()
        {
            return new Dictionary<string, object> { { "protocolVersion", ClientProtocol.Version } };
        }

        public static Dictionary<string, object> PlacePayload(string structureType, int ordinal, int x, int y, int rotation)
        {
            return new Dictionary<string, object>
            {
                { "structureType", structureType },
                { "ordinal", ordinal },
                { "x", x },
                { "y", y },
                { "rotation", rotation }
            };
        }

        public static Dictionary<string, object> StructurePayload(string structureId)
        {
            return new Dictionary<string, object> { { "structureId", structureId } };
        }

        public static Dictionary<string, object> EmptyPayload()
        {
            return new Dictionary<string, object>();
        }

        /// <summary>A read request must be exactly <c>{protocolVersion:1}</c>.</summary>
        public static bool TryValidateReadRequest(IReadOnlyDictionary<string, object> request)
        {
            return request != null
                && request.Count == 1
                && request.TryGetValue("protocolVersion", out var versionRaw)
                && ClientValue.TryInt(versionRaw, out var version)
                && ClientProtocol.IsSupportedVersion(version);
        }

        /// <summary>The envelope and the callable's payload allowlist.</summary>
        public static bool TryValidateCommandRequest(string callable, IReadOnlyDictionary<string, object> request)
        {
            if (!ClientFacilityCallables.IsCommand(callable))
                return false;
            if (!TryValidateEnvelope(request, out var payload))
                return false;

            switch (callable)
            {
                case ClientFacilityCallables.ProvisionCompanyStarterFacility:
                    return payload.Count == 0;
                case ClientFacilityCallables.PlaceStructure:
                    return IsPlacePayload(payload);
                case ClientFacilityCallables.CancelConstruction:
                case ClientFacilityCallables.ClaimStructureCompletion:
                    return payload.Count == 1
                        && ClientValue.TryString(ClientValue.Get(payload, "structureId"), out var structureId)
                        && ClientFacilityVocabulary.IsStructureId(structureId);
                default:
                    return false;
            }
        }

        /// <summary>The protocol version of a command request, when it is the only thing wrong with it.</summary>
        internal static bool HasUnsupportedProtocol(IReadOnlyDictionary<string, object> request)
        {
            return request != null
                && request.TryGetValue("protocolVersion", out var versionRaw)
                && (!ClientValue.TryInt(versionRaw, out var version) || !ClientProtocol.IsSupportedVersion(version));
        }

        static bool TryValidateEnvelope(IReadOnlyDictionary<string, object> request, out IDictionary payload)
        {
            payload = null;
            if (request == null || request.Count != 3)
                return false;
            if (!request.TryGetValue("protocolVersion", out var versionRaw)
                || !ClientValue.TryInt(versionRaw, out var version)
                || !ClientProtocol.IsSupportedVersion(version))
                return false;
            if (!request.TryGetValue("idempotencyKey", out var keyRaw)
                || !ClientValue.TryString(keyRaw, out var key)
                || !ClientValue.IsSafeIdempotencyKey(key))
                return false;
            return request.TryGetValue("payload", out var payloadRaw) && ClientValue.TryMap(payloadRaw, out payload);
        }

        static bool IsPlacePayload(IDictionary payload)
        {
            if (payload.Count != 5)
                return false;
            if (!ClientValue.TryString(ClientValue.Get(payload, "structureType"), out var type)
                || !ClientFacilityVocabulary.IsStructureType(type))
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(payload, "ordinal"), out var ordinal) || ordinal < 1)
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(payload, "x"), out var x) || x < 0)
                return false;
            if (!ClientValue.TryInt(ClientValue.Get(payload, "y"), out var y) || y < 0)
                return false;
            return ClientValue.TryInt(ClientValue.Get(payload, "rotation"), out var rotation)
                && ClientFacilityVocabulary.IsRotation(rotation);
        }
    }
}
