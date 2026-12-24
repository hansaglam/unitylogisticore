using System.Collections;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Strict parsers for the facility read and command results (FACILITY_CONTRACT §0 v3.1 layout, §5, §12.6).
    /// Every field the contract requires must be present with the right type and range; unknown extra fields
    /// are ignored. Anything malformed rejects the whole result: a broken row is never hidden or repaired.
    /// Removed v2 types (waiting_area, storage_section) are unknown types and reject the result.
    /// The client never computes prices, durations, places or rules from these values; it only shows them.
    /// </summary>
    public static class ClientFacilityParser
    {
        const int MaxClosedZones = 8;
        const int MaxStructures = 16;
        const int MaxNextBuilds = 8;
        const int MaxIdLength = 128;
        const int MaxCellMeters = 16;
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
                state = ClientFacilityState.NotReady(serverTime, hasCompany, economyReady, currency, scale);
                return true;
            }

            if (!TryId(map, "catalogVersion", out var catalogVersion)
                || !TryId(map, "plotId", out var plotId)
                || !TryId(map, "facilityCityId", out var facilityCityId)
                || !TryInt(map, "cellMeters", 1, MaxCellMeters, out var cellMeters))
                return false;
            if (!ClientValue.TryMap(ClientValue.Get(map, "grid"), out var grid)
                || !TryInt(grid, "width", 1, ClientFacilityVocabulary.MaxGridSide, out var width)
                || !TryInt(grid, "height", 1, ClientFacilityVocabulary.MaxGridSide, out var height))
                return false;
            var plot = new ClientFacilityRect(0, 0, width, height);

            if (!ClientValue.TryMap(ClientValue.Get(map, "building"), out var buildingRow)
                || !TryRect(buildingRow, plot, out var building)
                || !TryExact(map, "dockFace", ClientFacilityVocabulary.DockFaceSouth))
                return false;
            if (!TryClosedZones(map, plot, out var closedZones))
                return false;
            if (!TryGate(map, plot, closedZones, out var gate))
                return false;
            if (!TryDockSlots(map, plot, building, closedZones, out var dockSlots))
                return false;
            if (!TryColdRoomSlot(map, plot, building, closedZones, dockSlots, out var coldRoomSlot))
                return false;
            if (!TryStructures(map, plot, out var structures))
                return false;
            if (!TryConstruction(map, structures, out var construction))
                return false;
            if (!TryCapacity(map, out var capacity))
                return false;
            if (!TryNextBuilds(map, out var nextBuilds))
                return false;
            if (!TryCancelRefund(map, out var cancelRefund))
                return false;

            state = new ClientFacilityState(
                serverTime, true, true, true, catalogVersion, plotId, width, height, cellMeters, facilityCityId,
                building, ClientFacilityVocabulary.DockFaceSouth, gate, dockSlots, coldRoomSlot, closedZones, structures,
                construction, capacity, nextBuilds, cancelRefund, currency, scale);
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
                || !TryId(map, "operationId", out var operationId)
                || !TrySlotFor(map, structureType, true, out var slot)
                || !ClientValue.TryMap(ClientValue.Get(map, "rect"), out var rectRow)
                || !TryRect(rectRow, new ClientFacilityRect(0, 0, ClientFacilityVocabulary.MaxGridSide, ClientFacilityVocabulary.MaxGridSide), out var rect))
                return false;
            result = new ClientFacilityPlaceResult(
                structureId, structureType, ordinal, ClientFacilityVocabulary.UnderConstruction,
                placedAt, finishAt, price, currency, scale, balance, operationId, slot, rect);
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

        static bool TryClosedZones(IDictionary map, ClientFacilityRect plot, out ClientFacilityClosedZone[] zones)
        {
            zones = null;
            if (!ClientValue.TryList(ClientValue.Get(map, "closedZones"), out var list) || list.Count < 1 || list.Count > MaxClosedZones)
                return false;
            var parsed = new ClientFacilityClosedZone[list.Count];
            var hasEntry = false;
            var hasExit = false;
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row)
                    || !TryId(row, "zoneId", out var zoneId)
                    || !TryRect(row, plot, out var rect))
                    return false;
                for (var j = 0; j < i; j++)
                {
                    if (parsed[j].ZoneId == zoneId)
                        return false;
                }

                hasEntry |= zoneId == ClientFacilityVocabulary.EntryLane;
                hasExit |= zoneId == ClientFacilityVocabulary.ExitLane;
                parsed[i] = new ClientFacilityClosedZone(zoneId, rect);
            }

            if (!hasEntry || !hasExit)
                return false;
            zones = parsed;
            return true;
        }

        /// <summary>
        /// The gate (v3.1): on the plot edge, every cell inside the entry or the exit lane, touching both lanes.
        /// </summary>
        static bool TryGate(IDictionary map, ClientFacilityRect plot, ClientFacilityClosedZone[] zones, out ClientFacilityRect gate)
        {
            gate = default;
            if (!ClientValue.TryMap(ClientValue.Get(map, "gate"), out var row) || !TryRect(row, plot, out gate))
                return false;
            if (gate.X != 0 && gate.Y != 0 && gate.XMax != plot.W && gate.YMax != plot.H)
                return false;
            var entry = default(ClientFacilityRect);
            var exit = default(ClientFacilityRect);
            for (var i = 0; i < zones.Length; i++)
            {
                if (zones[i].ZoneId == ClientFacilityVocabulary.EntryLane)
                    entry = zones[i].Rect;
                else if (zones[i].ZoneId == ClientFacilityVocabulary.ExitLane)
                    exit = zones[i].Rect;
            }

            if (!gate.Overlaps(entry) || !gate.Overlaps(exit))
                return false;
            for (var y = gate.Y; y < gate.YMax; y++)
            {
                for (var x = gate.X; x < gate.XMax; x++)
                {
                    if (!entry.ContainsCell(x, y) && !exit.ContainsCell(x, y))
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Exactly five slots numbered 1..5 in order; fixed slots come first and say "fixed"; a ramp rect never
        /// touches the building, a closed zone or another ramp. v3.1: every slot carries <c>wing</c>, null on a fixed slot
        /// and a rect on an extra slot that stays off the building, the closed zones, the ramps and the other wings.
        /// </summary>
        static bool TryDockSlots(
            IDictionary map,
            ClientFacilityRect plot,
            ClientFacilityRect building,
            ClientFacilityClosedZone[] closedZones,
            out ClientFacilityDockSlot[] slots)
        {
            slots = null;
            if (!ClientValue.TryList(ClientValue.Get(map, "dockSlots"), out var list) || list.Count != ClientFacilityVocabulary.DockSlotCount)
                return false;
            var parsed = new ClientFacilityDockSlot[list.Count];
            var fixedEnded = false;
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row)
                    || !TryInt(row, "slot", i + 1, i + 1, out var slot)
                    || !TryNestedRect(row, "ramp", plot, out var ramp)
                    || !TryNestedRect(row, "bay", plot, out var bay)
                    || !TryNestedRect(row, "waiting", plot, out var waiting)
                    || !TryBool(row, "fixed", out var isFixed)
                    || !row.Contains("wing")
                    || !ClientValue.TryString(ClientValue.Get(row, "state"), out var slotState)
                    || !ClientFacilityVocabulary.IsSlotState(slotState))
                    return false;
                if (isFixed != (slotState == ClientFacilityVocabulary.SlotFixed))
                    return false;
                if (isFixed && fixedEnded)
                    return false;
                fixedEnded |= !isFixed;
                if (ramp.Overlaps(building) || OverlapsAny(closedZones, ramp))
                    return false;

                var wing = default(ClientFacilityRect);
                var hasWing = row["wing"] != null;
                if (hasWing == isFixed)
                    return false;
                if (hasWing)
                {
                    if (!TryNestedRect(row, "wing", plot, out wing) || wing.Overlaps(building) || OverlapsAny(closedZones, wing) || wing.Overlaps(ramp))
                        return false;
                }

                for (var j = 0; j < i; j++)
                {
                    if (parsed[j].Ramp.Overlaps(ramp))
                        return false;
                    if (hasWing && (parsed[j].Ramp.Overlaps(wing) || (parsed[j].HasWing && parsed[j].Wing.Overlaps(wing))))
                        return false;
                    if (parsed[j].HasWing && parsed[j].Wing.Overlaps(ramp))
                        return false;
                }

                parsed[i] = new ClientFacilityDockSlot(slot, ramp, bay, waiting, isFixed, slotState, hasWing, wing);
            }

            slots = parsed;
            return true;
        }

        static bool TryColdRoomSlot(
            IDictionary map,
            ClientFacilityRect plot,
            ClientFacilityRect building,
            ClientFacilityClosedZone[] closedZones,
            ClientFacilityDockSlot[] dockSlots,
            out ClientFacilityColdRoomSlot slot)
        {
            slot = default;
            if (!ClientValue.TryMap(ClientValue.Get(map, "coldRoomSlot"), out var row)
                || !TryRect(row, plot, out var rect)
                || !ClientValue.TryString(ClientValue.Get(row, "state"), out var slotState)
                || (slotState != ClientFacilityVocabulary.SlotCompleted
                    && slotState != ClientFacilityVocabulary.SlotUnderConstruction
                    && slotState != ClientFacilityVocabulary.SlotEmpty))
                return false;
            if (rect.Overlaps(building) || OverlapsAny(closedZones, rect))
                return false;
            for (var i = 0; i < dockSlots.Length; i++)
            {
                if (dockSlots[i].Ramp.Overlaps(rect) || (dockSlots[i].HasWing && dockSlots[i].Wing.Overlaps(rect)))
                    return false;
            }

            slot = new ClientFacilityColdRoomSlot(rect, slotState);
            return true;
        }

        static bool OverlapsAny(ClientFacilityClosedZone[] zones, ClientFacilityRect rect)
        {
            for (var i = 0; i < zones.Length; i++)
            {
                if (zones[i].Rect.Overlaps(rect))
                    return true;
            }

            return false;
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
                    || !TrySlotFor(row, structureType, true, out var slot)
                    || !TryRect(row, plot, out var rect)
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
                    structureId, structureType, ordinal, slot, rect, status, placedAt, finishAt, completedAt, xpClaimable);
            }

            rows = parsed;
            return true;
        }

        /// <summary>
        /// The slot field: an extra ramp's dock slot 1..5 (required when <paramref name="required"/>); the cold room has
        /// none (null or absent). Returns 0 for "no slot".
        /// </summary>
        static bool TrySlotFor(IDictionary row, string structureType, bool required, out int slot)
        {
            slot = 0;
            if (structureType == ClientFacilityVocabulary.ExtraRamp && required)
                return TryInt(row, "slot", 1, ClientFacilityVocabulary.DockSlotCount, out slot);
            return !row.Contains("slot") || row["slot"] == null;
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
                || !TryInt(row, "loadingDocks", 1, ClientFacilityVocabulary.DockSlotCount, out var docks)
                || !TryInt(row, "queueSlots", docks, docks, out var queue)
                || !TryBool(row, "coldRoom", out var coldRoom))
                return false;
            capacity = new ClientFacilityCapacity(docks, queue, coldRoom);
            return true;
        }

        static bool TryNextBuilds(IDictionary map, out ClientFacilityNextBuild[] rows)
        {
            rows = null;
            if (!ClientValue.TryList(ClientValue.Get(map, "nextBuilds"), out var list) || list.Count > MaxNextBuilds)
                return false;
            var parsed = new ClientFacilityNextBuild[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                if (!ClientValue.TryMap(list[i], out var row)
                    || !TryStructureType(row, "structureType", out var type)
                    || !TryBool(row, "locked", out var locked)
                    || !TryBool(row, "limitReached", out var limitReached)
                    || !TryEffects(row, out var effects)
                    || !TryDepotBonus(row, limitReached, out var depotBonus))
                    return false;

                for (var j = 0; j < i; j++)
                {
                    if (parsed[j].StructureType == type)
                        return false;
                }

                var nextOrdinal = 0;
                var slot = 0;
                var price = "";
                long durationMs = 0;
                var requiredLevel = 0;
                if (limitReached)
                {
                    if (!IsNull(row, "nextOrdinal") || !IsNull(row, "price") || !IsNull(row, "durationMs")
                        || !IsNull(row, "requiredLevel") || locked || !TrySlotFor(row, type, false, out slot))
                        return false;
                }
                else if (!TryInt(row, "nextOrdinal", 1, MaxStructures, out nextOrdinal)
                    || !TrySlotFor(row, type, true, out slot)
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
                    type, nextOrdinal, slot, price, durationMs, requiredLevel, locked, limitReached, effects, depotBonus);
            }

            rows = parsed;
            return true;
        }

        /// <summary>depotBonus: absent or null reads as none (an older server); a broken one rejects the state like any other field.</summary>
        static bool TryDepotBonus(IDictionary row, bool limitReached, out ClientFacilityDepotBonus bonus)
        {
            bonus = default;
            var value = ClientValue.Get(row, "depotBonus");
            if (value == null)
                return true;
            if (limitReached
                || !ClientValue.TryMap(value, out var map)
                || !TryBonusChange(map, "standard", out var from, out var to)
                || !TryBonusChange(map, "coldChain", out var coldFrom, out var coldTo))
                return false;
            bonus = new ClientFacilityDepotBonus(from, to, coldFrom, coldTo);
            return true;
        }

        static bool TryBonusChange(IDictionary map, string key, out int from, out int to)
        {
            from = 0;
            to = 0;
            return ClientValue.TryMap(ClientValue.Get(map, key), out var row)
                && TryInt(row, "fromBps", 0, 10000, out from)
                && TryInt(row, "toBps", from, 10000, out to);
        }

        static bool TryEffects(IDictionary row, out ClientFacilityEffects effects)
        {
            effects = default;
            if (!ClientValue.TryMap(ClientValue.Get(row, "effects"), out var map))
                return false;
            if (!TryOptionalCount(map, ClientFacilityVocabulary.EffectLoadingDocks, out var docks)
                || !TryOptionalCount(map, ClientFacilityVocabulary.EffectQueueSlots, out var queue)
                || !TryOptionalCount(map, ClientFacilityVocabulary.EffectColdRoom, out var coldRoom))
                return false;
            effects = new ClientFacilityEffects(docks, queue, coldRoom);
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

        static bool TryNestedRect(IDictionary row, string key, ClientFacilityRect plot, out ClientFacilityRect rect)
        {
            rect = default;
            return ClientValue.TryMap(ClientValue.Get(row, key), out var nested) && TryRect(nested, plot, out rect);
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
