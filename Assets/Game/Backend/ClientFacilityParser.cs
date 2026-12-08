using System.Collections;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Strict parsers for the facility read and command results (FACILITY_CONTRACT §5, §7, §12.6).
    /// Every field the contract requires must be present with the right type and range; unknown extra fields
    /// are ignored. Anything malformed rejects the whole result: a broken row is never hidden or repaired.
    /// The client never computes prices, durations or rules from these values; it only shows them.
    /// </summary>
    public static class ClientFacilityParser
    {
        const int MaxFixed = 8;
        const int MaxZonesPerKind = 8;
        const int MaxStructures = 16;
        const int MaxNextBuilds = 8;
        const int MaxIdLength = 128;
        const long MaxDurationMs = 604800000L;

        public static bool TryParseState(ClientEnvelope envelope, out ClientFacilityState state)
        {
            return TryParseState(envelope.Result, envelope.ServerTime, out state);
        }

        public static bool TryParseState(object raw, string serverTime, out ClientFacilityState state)
        {
            state = null;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            if (!TryBool(map, "hasCompany", out var hasCompany)
                || !TryBool(map, "economyReady", out var economyReady)
                || !TryBool(map, "facilityReady", out var facilityReady))
                return false;
            if (economyReady && !hasCompany)
                return false;
            if (facilityReady && !economyReady)
                return false;

            var currency = "";
            var scale = 0;
            if (economyReady || map.Contains("currency") || map.Contains("scale"))
            {
                if (!TryCurrency(map, out currency, out scale))
                    return false;
            }

            if (!facilityReady)
            {
                state = new ClientFacilityState(
                    serverTime, hasCompany, economyReady, false, "", "", 0, 0,
                    null, null, null, null, null, default, default, null, default, currency, scale);
                return true;
            }

            if (!TryId(map, "catalogVersion", out var catalogVersion) || !TryId(map, "plotId", out var plotId))
                return false;
            if (!ClientValue.TryMap(ClientValue.Get(map, "grid"), out var grid)
                || !TryInt(grid, "width", 1, ClientFacilityVocabulary.MaxGridSide, out var width)
                || !TryInt(grid, "height", 1, ClientFacilityVocabulary.MaxGridSide, out var height))
                return false;
            var plot = new ClientFacilityRect(0, 0, width, height);

            if (!TryFixed(map, plot, out var fixedRows))
                return false;
            if (!ClientValue.TryMap(ClientValue.Get(map, "zones"), out var zones)
                || !TryZones(zones, ClientFacilityVocabulary.ZoneDock, plot, out var dock)
                || !TryZones(zones, ClientFacilityVocabulary.ZoneYard, plot, out var yard)
                || !TryZones(zones, ClientFacilityVocabulary.ZoneStorage, plot, out var storage))
                return false;
            if (!TryStructures(map, plot, out var structures))
                return false;
            if (!TryConstruction(map, structures, out var construction))
                return false;
            if (!TryCapacity(map, out var capacity))
                return false;
            if (!TryNextBuilds(map, plot, out var nextBuilds))
                return false;
            if (!TryCancelRefund(map, out var cancelRefund))
                return false;

            state = new ClientFacilityState(
                serverTime, true, true, true, catalogVersion, plotId, width, height,
                fixedRows, dock, yard, storage, structures, construction, capacity, nextBuilds, cancelRefund,
                currency, scale);
            return true;
        }

        public static bool TryParsePlace(object raw, out ClientFacilityPlaceResult result)
        {
            result = default;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            if (!TryStructureId(map, "structureId", out var structureId)
                || !TryStructureType(map, "structureType", out var structureType)
                || !TryInt(map, "ordinal", 1, MaxStructures, out var ordinal)
                || !TryExact(map, "status", ClientFacilityVocabulary.UnderConstruction)
                || !TryTime(map, "placedAt", out var placedAt)
                || !TryTime(map, "finishAt", out var finishAt)
                || !TryCurrency(map, out var currency, out var scale)
                || !TryMinor(map, "price", currency, scale, out var price)
                || !TryMinor(map, "balance", currency, scale, out var balance)
                || !TryId(map, "operationId", out var operationId))
                return false;
            result = new ClientFacilityPlaceResult(
                structureId, structureType, ordinal, ClientFacilityVocabulary.UnderConstruction,
                placedAt, finishAt, price, currency, scale, balance, operationId);
            return true;
        }

        public static bool TryParseCancel(object raw, out ClientFacilityCancelResult result)
        {
            result = default;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            if (!TryStructureId(map, "structureId", out var structureId)
                || !TryExact(map, "status", ClientFacilityVocabulary.Cancelled)
                || !TryInt(map, "refundBps", 0, 10000, out var refundBps)
                || !TryBool(map, "adRefund", out var adRefund)
                || !TryCurrency(map, out var currency, out var scale)
                || !TryMinor(map, "refund", currency, scale, out var refund)
                || !TryMinor(map, "balance", currency, scale, out var balance)
                || !TryId(map, "operationId", out var operationId))
                return false;
            if (!map.Contains("adRefundsRemainingToday"))
                return false;
            var remainingRaw = map["adRefundsRemainingToday"];
            var remaining = -1;
            if (adRefund)
            {
                if (!ClientValue.TryInt(remainingRaw, out remaining) || remaining < 0 || remaining > 100)
                    return false;
            }
            else if (remainingRaw != null)
            {
                return false;
            }

            result = new ClientFacilityCancelResult(
                structureId, refund, refundBps, adRefund, remaining, currency, scale, balance, operationId);
            return true;
        }

        public static bool TryParseClaim(object raw, out ClientFacilityClaimResult result)
        {
            result = default;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            if (!TryStructureId(map, "structureId", out var structureId)
                || !TryExact(map, "status", ClientFacilityVocabulary.Completed)
                || !TryTime(map, "completedAt", out var completedAt)
                || !TryInt(map, "xp", 0, int.MaxValue, out var xp)
                || !TryInt(map, "level", 1, int.MaxValue, out var level)
                || !TryId(map, "operationId", out var operationId))
                return false;
            result = new ClientFacilityClaimResult(structureId, completedAt, xp, level, operationId);
            return true;
        }

        public static bool TryParseProvision(object raw, out ClientFacilityProvisionResult result)
        {
            result = default;
            if (!ClientValue.TryMap(raw, out var map))
                return false;
            if (!TryBool(map, "facilityReady", out var facilityReady)
                || !TryBool(map, "offlineReady", out var offlineReady)
                || !TryId(map, "catalogVersion", out var catalogVersion)
                || !TryId(map, "rulesVersion", out var rulesVersion))
                return false;
            if (!facilityReady)
                return false;
            result = new ClientFacilityProvisionResult(facilityReady, offlineReady, catalogVersion, rulesVersion);
            return true;
        }

        static bool TryFixed(IDictionary map, ClientFacilityRect plot, out ClientFacilityFixed[] rows)
        {
            rows = null;
            if (!ClientValue.TryList(ClientValue.Get(map, "fixed"), out var list) || list.Count < 1 || list.Count > MaxFixed)
                return false;
            var parsed = new ClientFacilityFixed[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row)
                    || !TryId(row, "fixedId", out var fixedId)
                    || !ClientValue.TryString(ClientValue.Get(row, "type"), out var type)
                    || (type != ClientFacilityVocabulary.FixedBuilding && type != ClientFacilityVocabulary.FixedRamp)
                    || !TryRect(row, plot, out var rect))
                    return false;
                for (var j = 0; j < i; j++)
                {
                    if (parsed[j].FixedId == fixedId || parsed[j].Rect.Overlaps(rect))
                        return false;
                }

                parsed[i] = new ClientFacilityFixed(fixedId, type, rect);
            }

            rows = parsed;
            return true;
        }

        static bool TryZones(IDictionary zones, string kind, ClientFacilityRect plot, out ClientFacilityRect[] rects)
        {
            rects = null;
            if (!ClientValue.TryList(ClientValue.Get(zones, kind), out var list) || list.Count < 1 || list.Count > MaxZonesPerKind)
                return false;
            var parsed = new ClientFacilityRect[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row) || !TryRect(row, plot, out parsed[i]))
                    return false;
            }

            rects = parsed;
            return true;
        }

        static bool TryStructures(IDictionary map, ClientFacilityRect plot, out ClientFacilityStructure[] rows)
        {
            rows = null;
            if (!ClientValue.TryList(ClientValue.Get(map, "structures"), out var list) || list.Count > MaxStructures)
                return false;
            var parsed = new ClientFacilityStructure[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row)
                    || !TryStructureId(row, "structureId", out var structureId)
                    || !TryStructureType(row, "structureType", out var structureType)
                    || !TryInt(row, "ordinal", 1, MaxStructures, out var ordinal)
                    || !TryRect(row, plot, out var rect)
                    || !TryInt(row, "rotation", 0, 270, out var rotation)
                    || !ClientFacilityVocabulary.IsRotation(rotation)
                    || !ClientValue.TryString(ClientValue.Get(row, "status"), out var status)
                    || !TryTime(row, "placedAt", out var placedAt)
                    || !TryTime(row, "finishAt", out var finishAt)
                    || !TryBool(row, "xpClaimable", out var xpClaimable))
                    return false;
                if (!row.Contains("completedAt"))
                    return false;

                var completedAt = "";
                if (status == ClientFacilityVocabulary.Completed)
                {
                    if (!TryTime(row, "completedAt", out completedAt))
                        return false;
                }
                else if (status == ClientFacilityVocabulary.UnderConstruction)
                {
                    if (row["completedAt"] != null || xpClaimable)
                        return false;
                }
                else
                {
                    return false;
                }

                for (var j = 0; j < i; j++)
                {
                    if (parsed[j].StructureId == structureId)
                        return false;
                }

                parsed[i] = new ClientFacilityStructure(
                    structureId, structureType, ordinal, rect.X, rect.Y, rotation, rect.W, rect.H,
                    status, placedAt, finishAt, completedAt, xpClaimable);
            }

            rows = parsed;
            return true;
        }

        static bool TryConstruction(IDictionary map, ClientFacilityStructure[] structures, out ClientFacilityConstruction construction)
        {
            construction = default;
            if (!map.Contains("construction"))
                return false;
            var raw = map["construction"];
            if (raw == null)
                return true;
            if (!ClientValue.TryMap(raw, out var row)
                || !TryStructureId(row, "structureId", out var structureId)
                || !TryTime(row, "finishAt", out var finishAt)
                || !TryLong(ClientValue.Get(row, "remainingMs"), out var remainingMs)
                || remainingMs < 0
                || remainingMs > MaxDurationMs)
                return false;

            var found = false;
            for (var i = 0; i < structures.Length; i++)
            {
                if (structures[i].StructureId == structureId)
                {
                    found = structures[i].Status == ClientFacilityVocabulary.UnderConstruction;
                    break;
                }
            }

            if (!found)
                return false;
            construction = new ClientFacilityConstruction(structureId, finishAt, remainingMs);
            return true;
        }

        static bool TryCapacity(IDictionary map, out ClientFacilityCapacity capacity)
        {
            capacity = default;
            if (!ClientValue.TryMap(ClientValue.Get(map, "capacity"), out var row)
                || !TryInt(row, "loadingDocks", 0, int.MaxValue, out var docks)
                || !TryInt(row, "queueSlots", 0, int.MaxValue, out var queue)
                || !TryInt(row, "storageUnits", 0, int.MaxValue, out var storage))
                return false;
            capacity = new ClientFacilityCapacity(docks, queue, storage);
            return true;
        }

        static bool TryNextBuilds(IDictionary map, ClientFacilityRect plot, out ClientFacilityNextBuild[] rows)
        {
            rows = null;
            if (!ClientValue.TryList(ClientValue.Get(map, "nextBuilds"), out var list) || list.Count > MaxNextBuilds)
                return false;
            var parsed = new ClientFacilityNextBuild[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row)
                    || !TryStructureType(row, "structureType", out var type)
                    || !ClientValue.TryString(ClientValue.Get(row, "zone"), out var zone)
                    || !ClientFacilityVocabulary.IsZone(zone)
                    || !TryInt(row, "w", 1, plot.W > plot.H ? plot.W : plot.H, out var w)
                    || !TryInt(row, "h", 1, plot.W > plot.H ? plot.W : plot.H, out var h)
                    || !TryRotations(row, out var rotations)
                    || !TryBool(row, "locked", out var locked)
                    || !TryBool(row, "limitReached", out var limitReached)
                    || !TryEffects(row, out var effects))
                    return false;

                for (var j = 0; j < i; j++)
                {
                    if (parsed[j].StructureType == type)
                        return false;
                }

                var nextOrdinal = 0;
                var price = "";
                long durationMs = 0;
                var requiredLevel = 0;
                if (limitReached)
                {
                    if (!IsNull(row, "nextOrdinal") || !IsNull(row, "price") || !IsNull(row, "durationMs")
                        || !IsNull(row, "requiredLevel") || locked)
                        return false;
                }
                else if (!TryInt(row, "nextOrdinal", 1, MaxStructures, out nextOrdinal)
                    || !ClientValue.TryString(ClientValue.Get(row, "price"), out price)
                    || !IsPositiveDigits(price)
                    || !TryLong(ClientValue.Get(row, "durationMs"), out durationMs)
                    || durationMs < 1000
                    || durationMs > MaxDurationMs
                    || !TryInt(row, "requiredLevel", 1, int.MaxValue, out requiredLevel))
                {
                    return false;
                }

                parsed[i] = new ClientFacilityNextBuild(
                    type, zone, nextOrdinal, price, durationMs, requiredLevel, w, h, rotations,
                    locked, limitReached, effects);
            }

            rows = parsed;
            return true;
        }

        static bool TryRotations(IDictionary row, out int[] rotations)
        {
            rotations = null;
            if (!ClientValue.TryList(ClientValue.Get(row, "allowedRotations"), out var list) || list.Count < 1 || list.Count > 4)
                return false;
            var parsed = new int[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryInt(list[i], out parsed[i]) || !ClientFacilityVocabulary.IsRotation(parsed[i]))
                    return false;
                for (var j = 0; j < i; j++)
                {
                    if (parsed[j] == parsed[i])
                        return false;
                }
            }

            rotations = parsed;
            return true;
        }

        static bool TryEffects(IDictionary row, out ClientFacilityEffects effects)
        {
            effects = default;
            if (!ClientValue.TryMap(ClientValue.Get(row, "effects"), out var map))
                return false;
            if (!TryOptionalCount(map, "loadingDocks", out var docks)
                || !TryOptionalCount(map, "rampLoadsPerHour", out var rampLoads)
                || !TryOptionalCount(map, "queueSlots", out var queue)
                || !TryOptionalCount(map, "arrivalPerHour", out var arrivals)
                || !TryOptionalCount(map, "storageUnits", out var storage))
                return false;
            var fee = "0";
            if (map.Contains("feePerLoadBonus")
                && (!ClientValue.TryString(map["feePerLoadBonus"], out fee) || !IsDigits(fee)))
                return false;
            effects = new ClientFacilityEffects(docks, rampLoads, queue, arrivals, storage, fee);
            return true;
        }

        static bool TryCancelRefund(IDictionary map, out ClientFacilityCancelRefund refund)
        {
            refund = default;
            if (!ClientValue.TryMap(ClientValue.Get(map, "cancelRefund"), out var row)
                || !TryInt(row, "refundBps", 0, 10000, out var refundBps)
                || !ClientValue.TryMap(ClientValue.Get(row, "ad"), out var ad)
                || !TryInt(ad, "refundBps", refundBps, 10000, out var adBps)
                || !TryInt(ad, "dailyLimit", 0, 100, out var dailyLimit)
                || !TryInt(ad, "usedToday", 0, 100, out var usedToday)
                || !TryInt(ad, "remainingToday", 0, dailyLimit, out var remainingToday)
                || !ClientValue.TryString(ClientValue.Get(ad, "verification"), out var verification)
                || (verification != ClientFacilityVocabulary.VerificationAvailable
                    && verification != ClientFacilityVocabulary.VerificationUnavailable))
                return false;
            refund = new ClientFacilityCancelRefund(
                refundBps, new ClientFacilityAdRefund(adBps, dailyLimit, usedToday, remainingToday, verification));
            return true;
        }

        static bool TryRect(IDictionary row, ClientFacilityRect plot, out ClientFacilityRect rect)
        {
            rect = default;
            if (!TryInt(row, "x", 0, plot.W - 1, out var x)
                || !TryInt(row, "y", 0, plot.H - 1, out var y)
                || !TryInt(row, "w", 1, plot.W, out var w)
                || !TryInt(row, "h", 1, plot.H, out var h))
                return false;
            rect = new ClientFacilityRect(x, y, w, h);
            return plot.Contains(rect);
        }

        static bool TryCurrency(IDictionary map, out string currency, out int scale)
        {
            scale = 0;
            if (!ClientValue.TryString(ClientValue.Get(map, "currency"), out currency)
                || !TryInt(map, "scale", 0, 6, out scale))
                return false;
            return ClientMoney.TryValidate("0", currency, scale);
        }

        static bool TryMinor(IDictionary map, string key, string currency, int scale, out string value)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out value)
                && ClientMoney.TryValidate(value, currency, scale);
        }

        static bool TryStructureId(IDictionary map, string key, out string value)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out value)
                && ClientFacilityVocabulary.IsStructureId(value);
        }

        static bool TryStructureType(IDictionary map, string key, out string value)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out value)
                && ClientFacilityVocabulary.IsStructureType(value);
        }

        static bool TryId(IDictionary map, string key, out string value)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out value)
                && value.Length > 0
                && value.Length <= MaxIdLength;
        }

        static bool TryExact(IDictionary map, string key, string expected)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out var value) && value == expected;
        }

        static bool TryTime(IDictionary map, string key, out string value)
        {
            return ClientValue.TryString(ClientValue.Get(map, key), out value)
                && value.Length > 0
                && ClientIsoTime.TryParse(value, out _);
        }

        static bool TryBool(IDictionary map, string key, out bool value)
        {
            return ClientValue.TryBool(ClientValue.Get(map, key), out value);
        }

        static bool TryInt(IDictionary map, string key, int min, int max, out int value)
        {
            return ClientValue.TryInt(ClientValue.Get(map, key), out value) && value >= min && value <= max;
        }

        static bool TryOptionalCount(IDictionary map, string key, out int value)
        {
            value = 0;
            if (!map.Contains(key))
                return true;
            return ClientValue.TryInt(map[key], out value) && value >= 0;
        }

        static bool TryLong(object raw, out long value)
        {
            if (raw is long l)
            {
                value = l;
                return true;
            }

            if (raw is int i)
            {
                value = i;
                return true;
            }

            value = 0;
            return false;
        }

        static bool IsNull(IDictionary map, string key)
        {
            return map.Contains(key) && map[key] == null;
        }

        static bool IsDigits(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] < '0' || value[i] > '9')
                    return false;
            }

            return true;
        }

        static bool IsPositiveDigits(string value)
        {
            if (!IsDigits(value))
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] != '0')
                    return true;
            }

            return false;
        }
    }
}
