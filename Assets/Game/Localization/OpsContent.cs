using LogistiCore.Map;

namespace LogistiCore.Localization
{
    /// <summary>
    /// Player-facing copy for landscape management panels. Values live in the Ops string table.
    /// </summary>
    public static class OpsContent
    {
        public const string Table = "Ops";

        public const string TitleFleet = "ops.fleet.title";
        public const string TitleJobs = "ops.jobs.title";
        public const string TitleWarehouses = "ops.warehouses.title";
        public const string TitleRoad = "ops.road.title";
        public const string BodyFleet = "ops.fleet.unconnected";
        public const string BodyJobs = "ops.jobs.unconnected";
        public const string BodyWarehouses = "ops.warehouses.unconnected";
        public const string BodyRoad = "ops.road.unconnected";
        public const string Expand = "ops.action.expand";
        public const string Collapse = "ops.action.collapse";
        public const string Switch = "ops.action.switch";
        public const string StripLoading = "ops.strip.loading";
        public const string StripError = "ops.strip.error";
        public const string StripIdle = "ops.strip.idle";
        public const string StripSingle = "ops.strip.single";
        public const string StripMultiple = "ops.strip.multiple";
        /// <summary>{0} the trucks on the road now (MapOperationStrip.ActiveCount without the ones that wait for their reward).</summary>
        public const string StripTrucks = "ops.strip.trucks";
        public const string HudLevel = "ops.hud.level";
        public const string HudXp = "ops.hud.xp";
        public const string HudLevelShort = "ops.hud.level.short";
        public const string HudReputation = "ops.hud.reputation";
        public const string HudUnavailable = "ops.hud.unavailable";
        public const string HudLoading = "ops.hud.loading";
        public const string HudGold = "ops.hud.gold";
        public const string FacilityRampTitle = "ops.facility.ramp.title";
        public const string FacilityRampFree = "ops.facility.ramp.free";
        public const string FacilityRampArriving = "ops.facility.ramp.arriving";
        public const string FacilityRampLoading = "ops.facility.ramp.loading";
        public const string FacilityRampDeparting = "ops.facility.ramp.departing";
        public const string FacilityShipmentTitle = "ops.facility.shipment.title";
        public const string FacilityShipmentNone = "ops.facility.shipment.none";
        public const string FacilityShipmentContract = "ops.facility.shipment.contract";
        public const string FacilityShipmentCargo = "ops.facility.shipment.cargo";
        public const string FacilityShipmentDestination = "ops.facility.shipment.destination";
        public const string FacilityShipmentAmount = "ops.facility.shipment.amount";
        public const string FacilityShipmentUnits = "ops.facility.shipment.units";
        public const string FacilityDemo = "ops.facility.demo";
        public const string FacilityGaugeLoading = "ops.facility.gauge.loading";
        public const string FacilityGaugeDocking = "ops.facility.gauge.docking";
        public const string FacilityGaugeFree = "ops.facility.gauge.free";
        public const string FacilityGaugeWaiting = "ops.facility.gauge.waiting";
        public const string FacilityConstructionLabel = "ops.facility.construction.label";
        public const string FacilityConstructionProgress = "ops.facility.construction.progress";
        public const string FacilityRampsTitle = "ops.facility.ramps.title";
        public const string FacilityRampsLoading = "ops.facility.ramps.loading";
        public const string FacilityRampsDocking = "ops.facility.ramps.docking";
        public const string FacilityRampsFree = "ops.facility.ramps.free";
        public const string FacilityRampsWaiting = "ops.facility.ramps.waiting";

        // 24 Dec: the facility info card (a tap on a ramp, a ramp place or the building).
        public const string FacilityInfoRamp = "ops.facility.info.ramp";
        public const string FacilityInfoPlace = "ops.facility.info.place";
        public const string FacilityInfoBuilding = "ops.facility.info.building";
        public const string FacilityInfoDocking = "ops.facility.info.docking";
        public const string FacilityInfoHurry = "ops.facility.info.hurry";
        public const string FacilityInfoHurryNote = "ops.facility.info.hurry_note";
        public const string FacilityInfoFreeNote = "ops.facility.info.free_note";
        public const string FacilityInfoWaiting = "ops.facility.info.waiting";
        public const string FacilityInfoWaitingNote = "ops.facility.info.waiting_note";
        public const string FacilityInfoLater = "ops.facility.info.later";
        public const string FacilityInfoPrice = "ops.facility.info.price";
        public const string FacilityInfoTime = "ops.facility.info.time";
        public const string FacilityInfoLevel = "ops.facility.info.level";
        public const string FacilityInfoGain = "ops.facility.info.gain";
        public const string FacilityInfoBonusNote = "ops.facility.info.bonus_note";

        /// <summary>Facility growth (24 December): {0} the next part, {1} "7/10".</summary>
        public const string FacilityGrowthNext = "ops.facility.growth.next";

        /// <summary>{0}: the parts that opened.</summary>
        public const string FacilityGrowthOpened = "ops.facility.growth.opened";
        public const string FacilityGrowthFlag = "ops.facility.growth.flag";
        public const string FacilityGrowthGarden = "ops.facility.growth.garden";
        public const string FacilityGrowthEntrance = "ops.facility.growth.entrance";
        public const string FacilityGrowthRestCorner = "ops.facility.growth.rest_corner";
        public const string FacilityGrowthSolar = "ops.facility.growth.solar";

        public const string FleetDutyActive = "ops.fleet.duty.active";
        public const string FleetDutyOnDelivery = "ops.fleet.duty.on_delivery";
        public const string FleetDutyMaintenance = "ops.fleet.duty.maintenance";
        public const string FleetDutyIdle = "ops.fleet.duty.idle";
        public const string FleetDriver = "ops.fleet.driver";
        public const string FleetDriverNone = "ops.fleet.driver.none";
        public const string FleetOperation = "ops.fleet.operation";
        public const string FleetOperationRoute = "ops.fleet.operation.route";
        public const string FleetOperationFacility = "ops.fleet.operation.facility";
        public const string FleetOperationWorkshop = "ops.fleet.operation.workshop";
        public const string FleetOperationNone = "ops.fleet.operation.none";
        public const string FleetLocation = "ops.fleet.location";
        public const string FleetFollow = "ops.fleet.follow";
        public const string FleetAssignDriver = "ops.fleet.assign_driver";
        public const string FleetMaintenance = "ops.fleet.maintenance";
        public const string FleetActionsHold = "ops.fleet.actions.hold";
        public const string FleetDemo = "ops.fleet.demo";
        public const string StaffOpen = "ops.staff.open";
        public const string StaffTitle = "ops.staff.title";
        public const string StaffHeadcount = "ops.staff.headcount";
        public const string StaffSalaries = "ops.staff.salaries";
        public const string StaffHired = "ops.staff.hired";
        public const string StaffNone = "ops.staff.none";
        public const string StaffHireTitle = "ops.staff.hire_title";
        public const string StaffRoleWorker = "ops.staff.role.warehouse_worker";
        public const string StaffRoleOperator = "ops.staff.role.forklift_operator";
        public const string StaffRoleManager = "ops.staff.role.warehouse_manager";
        public const string StaffRoleCount = "ops.staff.role_count";
        public const string StaffLevel = "ops.staff.level";
        public const string StaffRequires = "ops.staff.requires";
        public const string StaffHirePrice = "ops.staff.hire_price";
        public const string StaffSalary = "ops.staff.salary";
        public const string StaffEffectPrep = "ops.staff.effect.prep";
        public const string StaffEffectRamp = "ops.staff.effect.ramp";
        public const string StaffEffectManager = "ops.staff.effect.manager";
        public const string StaffHire = "ops.staff.hire";
        public const string StaffFire = "ops.staff.fire";
        public const string StaffBlockedLocked = "ops.staff.blocked.locked";
        public const string StaffBlockedLimit = "ops.staff.blocked.limit_reached";
        public const string StaffBlockedFunds = "ops.staff.blocked.insufficient_funds";
        public const string StaffUnlocks = "ops.staff.unlocks";
        public const string StaffUnavailable = "ops.staff.unavailable";
        public const string StaffFireConfirmTitle = "ops.staff.fire_confirm.title";
        public const string StaffFireConfirmBody = "ops.staff.fire_confirm.body";
        public const string StaffFireConfirmKeep = "ops.staff.fire_confirm.keep";
        public const string StaffLimitHint = "ops.staff.limit_hint";
        public const string StaffHold = "ops.staff.hold";
        public const string StaffBusy = "ops.staff.busy";
        public const string StaffDone = "ops.staff.done";
        public const string OfflineTitle = "ops.offline.title";
        public const string OfflineGross = "ops.offline.gross";
        public const string OfflineSalaries = "ops.offline.salaries";
        public const string OfflinePending = "ops.offline.pending";
        public const string OfflineSince = "ops.offline.since";
        public const string OfflineLimit = "ops.offline.limit";
        public const string OfflineFull = "ops.offline.full";
        public const string OfflineFullManager = "ops.offline.full_manager";
        public const string OfflineCollect = "ops.offline.collect";
        public const string OfflineCollected = "ops.offline.collected";
        public const string OfflineLater = "ops.offline.later";
        public const string OfflineOpen = "ops.offline.open";
        public const string OfflineNoStaff = "ops.offline.no_staff";
        public const string StaffLoading = "ops.staff.loading";
        public const string GoalLabel = "ops.goal.label";
        public const string GoalFirstDelivery = "ops.goal.first_delivery";
        public const string GoalFirstStaff = "ops.goal.first_staff";
        public const string GoalTruck = "ops.goal.truck";
        public const string GoalFirstRamp = "ops.goal.first_ramp";
        public const string GoalRamp = "ops.goal.ramp";
        public const string GoalCity = "ops.goal.city";
        public const string GoalColdRoom = "ops.goal.cold_room";
        public const string GoalLevel = "ops.goal.level";
        public const string GoalNextLevel = "ops.goal.next_level";
        public const string GoalGift = "ops.goal.gift";
        public const string GoalXp = "ops.goal.xp";
        public const string GoalBuilding = "ops.goal.building";
        public const string GoalDaily = "ops.goal.daily";
        public const string GoalQuest = "ops.goal.quest";
        public const string GoalDone = "ops.goal.done";
        public const string FounderTitle = "ops.founder.title";
        public const string FounderBody = "ops.founder.body";
        public const string FounderGold = "ops.founder.gold";
        public const string FounderStart = "ops.founder.start";
        public const string FounderBadge = "ops.founder.badge";
        public const string CompanyLeaderboardNotice = "ops.company.leaderboard_notice";
        public const string CompanyScoreTotal = "ops.company.score.total";
        public const string CompanyScoreWeekly = "ops.company.score.weekly";
        public const string CompanyDaily = "ops.company.daily";
        public const string CompanyDailyReady = "ops.company.daily.ready";
        public const string CompanyLevel = "ops.company.level";
        public const string CompanyXp = "ops.company.xp";
        public const string CompanyHq = "ops.company.hq";
        public const string CompanyFounded = "ops.company.founded";
        public const string CompanyError = "ops.company.error";
        public const string DailyTitle = "ops.daily.title";
        public const string DailyLoginTitle = "ops.daily.login.title";
        public const string DailyLoginDay = "ops.daily.login.day";
        public const string DailyLoginToday = "ops.daily.login.today";
        public const string DailyLoginStreak = "ops.daily.login.streak";
        public const string DailyLoginStreakNone = "ops.daily.login.streak_none";
        public const string DailyLoginClaim = "ops.daily.login.claim";
        public const string DailyLoginClaimed = "ops.daily.login.claimed";
        public const string DailyLoginTomorrow = "ops.daily.login.tomorrow";
        public const string DailyQuestsTitle = "ops.daily.quests.title";
        public const string DailyReset = "ops.daily.reset";
        public const string DailyProgress = "ops.daily.progress";
        public const string DailyRewardXp = "ops.daily.reward_xp";
        public const string DailyClaim = "ops.daily.claim";
        public const string DailyClaimed = "ops.daily.claimed";
        public const string DailyInProgress = "ops.daily.in_progress";
        public const string DailyEasy = "ops.daily.difficulty.easy";
        public const string DailyMedium = "ops.daily.difficulty.medium";
        public const string DailyHard = "ops.daily.difficulty.hard";
        public const string DailyQuestDelivery = "ops.daily.quest.delivery";
        public const string DailyQuestDeliveryLong = "ops.daily.quest.delivery_long";
        public const string DailyQuestCity = "ops.daily.quest.city";
        public const string DailyQuestBuild = "ops.daily.quest.build";
        public const string DailyQuestStaff = "ops.daily.quest.staff";
        public const string DailyQuestFleet = "ops.daily.quest.fleet";
        public const string DailyQuestOther = "ops.daily.quest.other";
        public const string DailyLoading = "ops.daily.loading";
        public const string DailyUnavailable = "ops.daily.unavailable";
        public const string DailyLoadError = "ops.daily.load_error";
        public const string DailyBusy = "ops.daily.busy";
        public const string DailyDone = "ops.daily.done";
        public const string ErrorDailyQuestsNotReady = "errors.daily_quests_not_ready";
        public const string ErrorQuestNotComplete = "errors.quest_not_complete";
        public const string ErrorQuestAlreadyClaimed = "errors.quest_already_claimed";
        public const string ErrorQuestExpired = "errors.quest_expired";
        public const string ErrorLoginRewardClaimed = "errors.login_reward_claimed";
        public const string DailyUncertain = "ops.daily.uncertain";
        public const string FacilityCargoElectronics = "ops.facility.cargo.electronics";
        public const string FacilityCargoFood = "ops.facility.cargo.food";
        public const string FacilityCargoMachinery = "ops.facility.cargo.machinery";
        public const string BuildOpen = "ops.build.open";
        public const string BuildTitle = "ops.build.title";
        public const string BuildStructureExtraRamp = "ops.build.structure.extra_ramp";
        public const string BuildStructureColdRoom = "ops.build.structure.cold_room";
        public const string BuildTime = "ops.build.time";
        public const string BuildEffectLoadingDocks = "ops.build.effect.loading_docks";
        public const string BuildEffectRampLoadsPerHour = "ops.build.effect.ramp_loads_per_hour";
        public const string BuildEffectQueueSlots = "ops.build.effect.queue_slots";
        public const string BuildEffectArrivalPerHour = "ops.build.effect.arrival_per_hour";
        public const string BuildEffectStorageUnits = "ops.build.effect.storage_units";
        public const string BuildEffectFeePerLoadBonus = "ops.build.effect.fee_per_load_bonus";
        public const string BuildEffectColdRoom = "ops.build.effect.cold_room";
        public const string BuildDepotBonus = "ops.build.depot_bonus";
        public const string BuildDepotBonusCold = "ops.build.depot_bonus_cold";
        public const string BuildDepotBonusNote = "ops.build.depot_bonus_note";
        public const string BuildDemo = "ops.build.demo";
        public const string BuildDemoValue = "ops.build.demo_value";
        public const string BuildLocked = "ops.build.locked";
        public const string BuildLimitReached = "ops.build.limit_reached";
        public const string BuildEmpty = "ops.build.empty";
        public const string BuildPlace = "ops.build.place";
        public const string BuildCancel = "ops.build.cancel";
        public const string BuildValid = "ops.build.valid";
        public const string BuildInvalid = "ops.build.invalid";
        public const string BuildChooseSpot = "ops.build.choose_spot";
        public const string BuildRemaining = "ops.build.remaining";
        public const string BuildFinished = "ops.build.finished";
        public const string BuildClaim = "ops.build.claim";
        public const string BuildBusy = "ops.build.busy";
        public const string BuildError = "ops.build.error";
        public const string BuildConfirmTitle = "ops.build.confirm.title";
        public const string BuildConfirmRefund = "ops.build.confirm.refund";
        public const string BuildConfirmRefundAmount = "ops.build.confirm.refund_amount";
        public const string BuildConfirmAd = "ops.build.confirm.ad";
        public const string BuildConfirmAdUnavailable = "ops.build.confirm.ad_unavailable";
        public const string BuildConfirmAdRemaining = "ops.build.confirm.ad_remaining";
        public const string BuildConfirmKeep = "ops.build.confirm.keep";
        public const string BuildConfirmCancel = "ops.build.confirm.cancel";
        public const string ResultTitle = "ops.result.title";
        public const string ResultReward = "ops.result.reward";
        public const string ResultDuration = "ops.result.duration";
        public const string ResultCompanyScore = "ops.result.company_score";
        public const string ResultContinue = "ops.result.continue";
        // Collecting a delivery's reward (22 Dec).
        public const string ClaimArrived = "ops.claim.arrived";
        public const string ClaimCollect = "ops.claim.collect";
        public const string ClaimWaiting = "ops.claim.waiting";
        public const string ClaimShow = "ops.claim.show";
        public const string ClaimLost = "ops.claim.lost";
        public const string ClaimChecking = "ops.claim.checking";
        public const string ClaimNewJob = "ops.claim.new_job";
        public const string JobsResult = "ops.jobs.result";
        public const string ResultNet = "ops.result.net";
        public const string ResultGross = "ops.result.gross";
        public const string ResultFuel = "ops.result.fuel";
        public const string ResultDriver = "ops.result.driver";
        public const string ResultMaintenance = "ops.result.maintenance";
        public const string ResultToll = "ops.result.toll";
        public const string ResultWarehouseBonus = "ops.result.warehouse_bonus";
        public const string ResultWarehouseBonusShare = "ops.result.warehouse_bonus_share";

        /// <summary>İ6: the backend's speed premium row on the result card (already in the net).</summary>
        public const string ResultSpeedPremium = "ops.result.speed_premium";
        public const string ResultSpeedPremiumShare = "ops.result.speed_premium_share";

        /// <summary>Cold cargo (soğuk yük): on contract rows, the contract detail and the facility shipment card.</summary>
        public const string ColdChain = "ops.cargo.cold_chain";

        // Backend error messageKeys (errors.<code>, ClientCallableErrors.MessageKey). They live in
        // the Ops table; the key is the backend's messageKey verbatim.
        public const string ErrorFacilityNotReady = "errors.facility_not_ready";
        public const string ErrorFacilityLocked = "errors.facility_locked";
        public const string ErrorFacilityLimitReached = "errors.facility_limit_reached";
        public const string ErrorFacilityPlacementInvalid = "errors.facility_placement_invalid";
        public const string ErrorFacilityCellOccupied = "errors.facility_cell_occupied";
        public const string ErrorFacilityQueueBusy = "errors.facility_queue_busy";
        public const string ErrorFacilityStale = "errors.facility_stale";
        public const string ErrorConstructionNotActive = "errors.construction_not_active";
        public const string ErrorConstructionNotFinished = "errors.construction_not_finished";
        public const string ErrorOfflineEarningsNotReady = "errors.offline_earnings_not_ready";
        public const string ErrorOfflineEarningsStale = "errors.offline_earnings_stale";
        public const string ErrorAdVerificationUnavailable = "errors.ad_verification_unavailable";
        public const string ErrorAdRefundLimitReached = "errors.ad_refund_limit_reached";
        public const string ErrorStaffNotReady = "errors.staff_not_ready";
        public const string ErrorStaffStale = "errors.staff_stale";
        public const string ErrorStaffLocked = "errors.staff_locked";
        public const string ErrorStaffLimitReached = "errors.staff_limit_reached";
        public const string ErrorStaffNotFound = "errors.staff_not_found";
        public const string ErrorInsufficientFunds = "errors.insufficient_funds";
        /// <summary>
        /// A command refused on the client because live commands are on hold (LIVE_HOLD, test mode). The
        /// details code is the client's own, so ClientCallableErrors.MessageKey("LIVE_HOLD") lands here.
        /// </summary>
        public const string ErrorLiveHold = "errors.live_hold";
        /// <summary>
        /// COMMAND_RATE_LIMITED (security audit F-1/D-10): the backend refused a command because this
        /// player sent too many in a minute. The command did not run; the player may try again by hand.
        /// </summary>
        public const string ErrorCommandRateLimited = "errors.command_rate_limited";
        /// <summary>
        /// READ_RATE_LIMITED: a read refused by the backend's per-UID read limit. Shown in place of a
        /// screen's generic "could not load" line; the read is not retried in a loop.
        /// </summary>
        public const string ErrorReadRateLimited = "errors.read_rate_limited";
        public const string FleetLoading = "ops.fleet.loading";
        public const string FleetEmpty = "ops.fleet.empty";
        public const string FleetError = "ops.fleet.error";
        public const string FleetReady = "ops.fleet.ready";
        public const string FleetAvailable = "ops.fleet.available";
        public const string FleetBusy = "ops.fleet.busy";
        public const string FleetOutOfService = "ops.fleet.out_of_service";
        public const string FleetUnknown = "ops.fleet.unknown";
        public const string FleetKindTruck = "ops.fleet.kind.truck";
        public const string FleetKindDriver = "ops.fleet.kind.driver";
        public const string FleetKindTrailer = "ops.fleet.kind.trailer";
        public const string FleetAssigned = "ops.fleet.assigned";
        public const string FleetUnassigned = "ops.fleet.unassigned";
        public const string FleetCapacity = "ops.fleet.capacity";
        public const string FleetLocationUnknown = "ops.fleet.location.unknown";
        public const string FleetLocationRoad = "ops.fleet.location.road";
        public const string FleetLocationCity = "ops.fleet.location.city";
        public const string FleetLocationGps = "ops.fleet.location.gps";
        public const string FleetShowCity = "ops.fleet.action.show_city";
        public const string FleetShowGps = "ops.fleet.action.show_position";
        public const string FleetBack = "ops.fleet.action.back";
        public const string JobsLoading = "ops.jobs.loading";
        public const string JobsEmpty = "ops.jobs.empty";
        public const string JobsNext = "ops.jobs.next";
        public const string JobsNextSoon = "ops.jobs.next_soon";
        public const string JobsError = "ops.jobs.error";
        public const string JobsReady = "ops.jobs.ready";
        public const string JobsCategoryEmpty = "ops.jobs.category.empty";
        public const string JobsAvailable = "ops.jobs.available";
        public const string JobsActive = "ops.jobs.active";
        public const string JobsHistory = "ops.jobs.history";
        public const string JobsOffered = "ops.jobs.status.offered";
        public const string JobsAccepted = "ops.jobs.status.accepted";
        public const string JobsInProgress = "ops.jobs.status.in_progress";
        public const string JobsCompleted = "ops.jobs.status.completed";
        public const string JobsFailed = "ops.jobs.status.failed";
        public const string JobsUnknown = "ops.jobs.status.unknown";
        public const string JobsExpired = "ops.jobs.expired";
        public const string JobsCargo = "ops.jobs.cargo";
        public const string JobsCargoUnknown = "ops.jobs.cargo.unknown";
        public const string JobsCargoGeneralFreight = "ops.jobs.cargo.lc_dev_general_freight_v1";
        // FB12: the backend's cargo ids (fixed with the backend; it sends exactly these).
        public const string JobsCargoGeneral = "ops.jobs.cargo.lc_cargo_general_v1";
        public const string JobsCargoTextiles = "ops.jobs.cargo.lc_cargo_textiles_v1";
        public const string JobsCargoMachinery = "ops.jobs.cargo.lc_cargo_machinery_v1";
        public const string JobsCargoBuilding = "ops.jobs.cargo.lc_cargo_building_v1";
        public const string JobsCargoFurniture = "ops.jobs.cargo.lc_cargo_furniture_v1";
        public const string JobsCargoFrozenFood = "ops.jobs.cargo.lc_cargo_frozen_food_v1";
        public const string JobsCargoFreshProduce = "ops.jobs.cargo.lc_cargo_fresh_produce_v1";
        public const string JobsCargoDairy = "ops.jobs.cargo.lc_cargo_dairy_v1";
        public const string JobsCargoPharma = "ops.jobs.cargo.lc_cargo_pharma_v1";
        public const string JobsCargoDryFood = "ops.jobs.cargo.lc_cargo_dry_food_v1";
        public const string JobsStatusField = "ops.jobs.field.status";
        public const string JobsReward = "ops.jobs.reward";
        public const string JobsRewardUnavailable = "ops.jobs.reward.unavailable";
        public const string JobsVehicle = "ops.jobs.vehicle";
        public const string JobsRequirements = "ops.jobs.requirements";
        public const string JobsDeliveryActive = "ops.jobs.delivery.active";
        public const string JobsDeliveryCompleted = "ops.jobs.delivery.completed";
        public const string JobsOriginUnknown = "ops.jobs.origin.unknown";
        public const string JobsDestinationUnknown = "ops.jobs.destination.unknown";
        public const string JobsShowOrigin = "ops.jobs.action.show_origin";
        public const string JobsShowDestination = "ops.jobs.action.show_destination";
        public const string JobsBack = "ops.jobs.action.back";
        public const string JobsCloseDetail = "ops.jobs.action.close_detail";
        public const string JobsAccept = "ops.jobs.action.accept";
        public const string JobsAcceptBusy = "ops.jobs.accept.busy";
        public const string JobsAcceptUncertain = "ops.jobs.accept.uncertain";
        public const string JobsAcceptUnavailable = "ops.jobs.accept.unavailable";
        public const string JobsAcceptUnauthenticated = "ops.jobs.accept.unauthenticated";
        public const string JobsAcceptDenied = "ops.jobs.accept.denied";
        public const string JobsAcceptInvalid = "ops.jobs.accept.invalid";
        public const string JobsAcceptConflict = "ops.jobs.accept.conflict";
        public const string JobsAcceptExpired = "ops.jobs.accept.expired";
        public const string JobsAcceptNotOffered = "ops.jobs.accept.not_offered";
        public const string JobsAcceptIneligible = "ops.jobs.accept.ineligible";
        public const string JobsAcceptQuota = "ops.jobs.accept.quota";

        /// <summary>fb12 2: the notice at the accept button after the backend accepted the contract.</summary>
        public const string JobsAcceptDone = "ops.jobs.accept.done";
        public const string JobsEquipment = "ops.jobs.equipment";
        public const string JobsEquipmentAvailable = "ops.jobs.equipment.available";
        public const string JobsEquipmentUnavailable = "ops.jobs.equipment.unavailable";
        public const string JobsEquipmentMissing = "ops.jobs.equipment.missing";
        public const string JobsEquipmentAssigned = "ops.jobs.equipment.assigned";
        public const string JobsEquipmentMismatch = "ops.jobs.equipment.mismatch";
        public const string JobsEquipmentSelect = "ops.jobs.equipment.select";
        public const string JobsEquipmentSelected = "ops.jobs.equipment.selected";
        public const string JobsEquipmentOnRoad = "ops.jobs.equipment.on_road";
        public const string JobsEquipmentUnsuited = "ops.jobs.equipment.unsuited";
        public const string JobsNoFreeTruck = "ops.jobs.no_free_truck";
        public const string JobsNoFreeDriver = "ops.jobs.no_free_driver";
        public const string JobsEquipmentBusy = "ops.jobs.equipment.busy";
        public const string WarehousesLoading = "ops.warehouses.loading";
        public const string WarehousesEmpty = "ops.warehouses.empty";
        public const string WarehousesError = "ops.warehouses.error";
        public const string WarehousesReady = "ops.warehouses.ready";
        public const string WarehousesOperational = "ops.warehouses.operational";
        public const string WarehousesOutOfService = "ops.warehouses.out_of_service";
        public const string WarehousesUnknown = "ops.warehouses.unknown";
        public const string WarehousesOwned = "ops.warehouses.owned";
        public const string WarehousesCapacity = "ops.warehouses.capacity";
        public const string WarehousesUsedUnknown = "ops.warehouses.used.unknown";
        public const string WarehousesLocation = "ops.warehouses.location";
        public const string WarehousesCityUnknown = "ops.warehouses.city.unknown";
        public const string WarehousesLevel = "ops.warehouses.level";
        public const string WarehousesType = "ops.warehouses.type";
        public const string WarehousesShowCity = "ops.warehouses.action.show_city";
        public const string WarehousesShowPosition = "ops.warehouses.action.show_position";
        public const string WarehousesBack = "ops.warehouses.action.back";
        public const string RoadLoading = "ops.road.loading";
        public const string RoadEmpty = "ops.road.empty";
        public const string RoadError = "ops.road.error";
        public const string RoadReady = "ops.road.ready";
        public const string RoadActive = "ops.road.status.active";
        public const string RoadUnknown = "ops.road.status.unknown";
        public const string RoadTruckUnknown = "ops.road.truck.unknown";
        public const string RoadArrivalUnknown = "ops.road.arrival.unknown";
        public const string RoadShowOrigin = "ops.road.action.show_origin";
        public const string RoadShowDestination = "ops.road.action.show_destination";
        public const string RoadBack = "ops.road.action.back";

        public const string LongestTitle = "Lagerhäuser";
        public const string LongestBody = "Keine Live-Fuhrparkverbindung.";
        public const string LongestExpand = "Erweitern";
        public const string LongestCollapse = "Kompakt";
        public const string LongestStrip = "Operationen konnten nicht geladen werden.";
        public const string LongestFleet = "Filodaten konnten nicht geladen werden.";
        public const string LongestJobs = "Auftragsdaten konnten nicht geladen werden.";
        public const string LongestWarehouses = "Lagerdaten konnten nicht geladen werden.";
        public const string LongestRoad = "Lieferdaten konnten nicht geladen werden.";

        public const string RewardTitle = "ops.reward.title";
        public const string RewardTitleLogin = "ops.reward.title.login";
        public const string RewardTitleQuest = "ops.reward.title.quest";
        public const string RewardTitleConstruction = "ops.reward.title.construction";
        public const string RewardTitleDelivery = "ops.reward.title.delivery";
        public const string RewardTitleCity = "ops.reward.title.city";
        public const string RewardContinue = "ops.reward.continue";
        public const string RewardDemo = "ops.reward.demo";
        public const string LevelUpTitle = "ops.levelup.title";
        public const string LevelUpLevel = "ops.levelup.level";
        public const string LevelUpUnlocks = "ops.levelup.unlocks";
        public const string LevelUpNone = "ops.levelup.none";
        public const string TutorialStep = "ops.tutorial.step";
        public const string TutorialSkip = "ops.tutorial.skip";
        public const string TutorialNext = "ops.tutorial.next";
        public const string TutorialDone = "ops.tutorial.done";
        public const string TutorialMapTitle = "ops.tutorial.map.title";
        public const string TutorialMapBody = "ops.tutorial.map.body";
        public const string TutorialContractsTitle = "ops.tutorial.contracts.title";
        public const string TutorialContractsBody = "ops.tutorial.contracts.body";
        public const string TutorialFacilityTitle = "ops.tutorial.facility.title";
        public const string TutorialFacilityBody = "ops.tutorial.facility.body";
        public const string TutorialFleetTitle = "ops.tutorial.fleet.title";
        public const string TutorialFleetBody = "ops.tutorial.fleet.body";
        public const string TutorialCompanyTitle = "ops.tutorial.company.title";
        public const string TutorialCompanyBody = "ops.tutorial.company.body";

        // The first job, learnt by doing it (MapFirstJobGuide).
        public const string FirstJobOpenTitle = "ops.firstjob.open.title";
        public const string FirstJobOpenBody = "ops.firstjob.open.body";
        public const string FirstJobPickTitle = "ops.firstjob.pick.title";
        public const string FirstJobPickBody = "ops.firstjob.pick.body";
        public const string FirstJobAcceptTitle = "ops.firstjob.accept.title";
        public const string FirstJobAcceptBody = "ops.firstjob.accept.body";
        public const string FirstJobDepartTitle = "ops.firstjob.depart.title";
        public const string FirstJobDepartBody = "ops.firstjob.depart.body";
        public const string FirstJobWatchTitle = "ops.firstjob.watch.title";
        public const string FirstJobRoadBody = "ops.firstjob.road.body";
        public const string FirstJobWatchBody = "ops.firstjob.watch.body";
        public const string FirstJobRewardTitle = "ops.firstjob.reward.title";
        public const string FirstJobRewardBody = "ops.firstjob.reward.body";

        // "Collect your reward" (RewardGuide, 2 Jan 2027).
        public const string RewardGuidePayTitle = "ops.rewardguide.pay.title";
        public const string RewardGuidePayBody = "ops.rewardguide.pay.body";
        public const string RewardGuideDailyTitle = "ops.rewardguide.daily.title";
        public const string RewardGuideOpenBody = "ops.rewardguide.open.body";
        public const string RewardGuideTapBody = "ops.rewardguide.tap.body";
        public const string RewardGuideLoginTitle = "ops.rewardguide.login.title";
        public const string RewardGuideLoginBody = "ops.rewardguide.login.body";
        public const string RewardGuideQuestsTitle = "ops.rewardguide.quests.title";
        public const string RewardGuideQuestsBody = "ops.rewardguide.quests.body";
        public const string RewardGuideQuestTitle = "ops.rewardguide.quest.title";
        public const string BadgesTitle = "ops.badges.title";
        public const string BadgeNew = "ops.badges.new";
        public const string BadgeFirstName = "ops.badges.first.name";
        public const string BadgeFirstHow = "ops.badges.first.how";
        public const string BadgeTrucksName = "ops.badges.trucks.name";
        public const string BadgeTrucksHow = "ops.badges.trucks.how";
        public const string BadgeCityName = "ops.badges.city.name";
        public const string BadgeCityHow = "ops.badges.city.how";
        public const string BadgeColdName = "ops.badges.cold.name";
        public const string BadgeColdHow = "ops.badges.cold.how";
        public const string BadgeDeliveriesName = "ops.badges.deliveries.name";
        public const string BadgeDeliveriesHow = "ops.badges.deliveries.how";
        public const string BadgeRampsName = "ops.badges.ramps.name";
        public const string BadgeRampsHow = "ops.badges.ramps.how";
        public const string BadgeRegionName = "ops.badges.region.name";
        public const string BadgeRegionHow = "ops.badges.region.how";
        public const string BadgeDaysName = "ops.badges.days.name";
        public const string BadgeDaysHow = "ops.badges.days.how";
        public const string BadgeAllName = "ops.badges.all.name";
        public const string BadgeAllHow = "ops.badges.all.how";

        // İ4 city panel and job card route flow; İ3 route choice, road events and reroute.
        public const string CityPlate = "ops.city.plate";
        /// <summary>Followed by the region's catalogue name (ege, ic_anadolu…).</summary>
        public const string CityRegionPrefix = "ops.city.region.";
        public const string CityRegionMarmara = "ops.city.region.marmara";
        public const string CityRegionEge = "ops.city.region.ege";
        public const string CityRegionAkdeniz = "ops.city.region.akdeniz";
        public const string CityRegionIcAnadolu = "ops.city.region.ic_anadolu";
        public const string CityRegionKaradeniz = "ops.city.region.karadeniz";
        public const string CityRegionDoguAnadolu = "ops.city.region.dogu_anadolu";
        public const string CityRegionGuneydoguAnadolu = "ops.city.region.guneydogu_anadolu";
        public const string CityWarehouseYes = "ops.city.warehouse.yes";
        public const string CityWarehouseNo = "ops.city.warehouse.no";

        /// <summary>
        /// fb15 (owner): the warehouse line on a phone's short city panel, one line with no word left alone on line 2
        /// ("Burada deponuz var" wrapped "var" under it). 1920×1080 keeps <see cref="CityWarehouseYes"/>.
        /// </summary>
        public const string CityWarehouseYesShort = "ops.city.warehouse.yes_short";

        /// <summary>fb15: <see cref="CityWarehouseNo"/> on a phone's short city panel.</summary>
        public const string CityWarehouseNoShort = "ops.city.warehouse.no_short";
        public const string CityWarehouseUnknown = "ops.city.warehouse.unknown";
        public const string CityWarehouseHint = "ops.city.warehouse.hint";
        public const string CityOffers = "ops.city.offers";
        public const string CityOffersEmpty = "ops.city.offers.empty";
        public const string CityOffersUnavailable = "ops.city.offers.unavailable";
        public const string CityOffersMore = "ops.city.offers.more";
        public const string RouteTitle = "ops.route.title";
        public const string RouteStepRoute = "ops.route.step.route";
        public const string RouteStepAssign = "ops.route.step.assign";
        public const string RouteStepDepart = "ops.route.step.depart";
        public const string RouteKindShortest = "ops.route.kind.shortest";
        public const string RouteKindFastest = "ops.route.kind.fastest";
        public const string RouteKindNoMotorway = "ops.route.kind.nomotorway";
        public const string RouteKindUnknown = "ops.route.kind.unknown";
        public const string RouteToll = "ops.route.toll";
        /// <summary>The toll inside a route card, after its icon ("Otoyol 458 LGC"; owner, 21 Dec).</summary>
        public const string RouteTollShort = "ops.route.toll.short";
        public const string RouteNet = "ops.route.net";
        public const string RouteXp = "ops.route.xp";

        /// <summary>İ6: "Speed premium +X" on a route option; the amount is the backend's, already in the net.</summary>
        public const string RouteSpeedPremium = "ops.route.speed_premium";

        /// <summary>İ6: the mark on a job's single route (no other route to pick; it is preselected).</summary>
        public const string RouteOnly = "ops.route.only";
        public const string RouteMountain = "ops.route.mountain";
        public const string RouteEvents = "ops.route.events";
        public const string RouteSelected = "ops.route.selected";
        public const string RouteChooseFirst = "ops.route.choose_first";
        public const string RouteNeedEquipment = "ops.route.need_equipment";
        public const string RouteDepart = "ops.route.depart";
        public const string RouteSending = "ops.route.sending";
        public const string RouteDeparted = "ops.route.departed";
        public const string RouteUncertain = "ops.route.uncertain";
        public const string RouteDemo = "ops.route.demo";
        public const string RouteDemoOpen = "ops.route.demo.open";
        public const string RouteDemoClose = "ops.route.demo.close";
        public const string RouteArrival = "ops.route.arrival";
        public const string RouteArrivalLater = "ops.route.arrival_later";
        public const string RouteArrivalReady = "ops.route.arrival_ready";
        public const string RouteDelay = "ops.route.delay";
        /// <summary>A clear road on the delivery's route: the time it saved ("Yol bomboş: −12sn").</summary>
        public const string RouteDelayEarlier = "ops.route.delay_earlier";
        public const string RoutePassed = "ops.route.passed";
        public const string RouteAhead = "ops.route.ahead";
        public const string RouteEventRoadWorks = "ops.route.event.road_works";
        public const string RouteEventAccident = "ops.route.event.accident";
        public const string RouteEventSnow = "ops.route.event.snow";
        public const string RouteEventPassClosure = "ops.route.event.pass_closure";
        public const string RouteEventUnknown = "ops.route.event.unknown";

        /// <summary>İ10's good surprise <c>clear_road</c>: the road is empty, the drive is shorter.</summary>
        public const string RouteEventClearRoad = "ops.route.event.clear_road";
        public const string RouteEventFog = "ops.route.event.fog";
        public const string RouteEventStorm = "ops.route.event.storm";
        public const string RouteEventFlock = "ops.route.event.flock";
        public const string RouteEventTraffic = "ops.route.event.traffic";
        public const string RouteEventConvoy = "ops.route.event.wedding_convoy";
        public const string RouteReroute = "ops.route.reroute";
        public const string RouteRerouteTitle = "ops.route.reroute.title";
        public const string RouteRerouteUsed = "ops.route.reroute.used";
        public const string RouteRerouteNone = "ops.route.reroute.none";
        public const string RouteRerouteLost = "ops.route.reroute.lost";
        public const string RouteRerouteCancel = "ops.route.reroute.cancel";
        public const string RouteRerouted = "ops.route.rerouted";
        public const string ErrorRouteNotAvailable = "errors.route_not_available";
        public const string ErrorRerouteLimitReached = "errors.reroute_limit_reached";

        // İ4 road junction names (route nodes that are not cities).
        public const string JunctionGebze = "ops.junction.gebze";
        public const string JunctionPozanti = "ops.junction.pozanti";
        public const string JunctionSivrihisar = "ops.junction.sivrihisar";
        public const string JunctionBozuyuk = "ops.junction.bozuyuk";
        public const string JunctionGerede = "ops.junction.gerede";
        public const string JunctionTosya = "ops.junction.tosya";
        public const string JunctionMerzifon = "ops.junction.merzifon";

        // Owner feedback on İ4 (city cards, road event chip)
        public const string CityOfferRoutes = "ops.city.offer.routes";

        /// <summary>Owner decision (fb4): the small tag on a city card whose job has exactly one route.</summary>
        public const string CityOfferSingleRoute = "ops.city.offer.single_route";
        public const string RoadEventChip = "ops.route.event.chip";

        /// <summary>İ10: the chip of a clear road, "{0} · −{1}" with the time it saves (the DTO's negative minutes).</summary>
        public const string RoadEventChipEarlier = "ops.route.event.chip_earlier";

        // Görev 10 and 11: the facility moments and the road and facility quests.
        public const string DailyQuestRoadAvoid = "ops.daily.quest.road_avoid";
        public const string DailyQuestRoadReroute = "ops.daily.quest.road_reroute";
        public const string DailyQuestRoadWinter = "ops.daily.quest.road_winter";
        public const string DailyQuestFacility = "ops.daily.quest.facility";
        public const string FacilityMomentUnconfirmed = "ops.facility.moment.unconfirmed";
        public const string ErrorMomentNotActive = "errors.moment_not_active";
        public const string ErrorMomentAlreadyResolved = "errors.moment_already_resolved";
        public const string ErrorMomentDailyLimit = "errors.moment_daily_limit";

        // Görev 9: the road decision strip and the one-line delay note ("Bolu Dağı'nda kar yüzünden 1 dk geç vardı").
        public const string RoadDecisionEnters = "ops.road.decision.enters";
        public const string RoadDecisionContinue = "ops.road.decision.continue";
        public const string RoadDecisionLater = "ops.road.decision.later";
        public const string RoadDecisionEarlier = "ops.road.decision.earlier";
        public const string RoadDecisionCosts = "ops.road.decision.costs";
        public const string RoadDecisionNoRoute = "ops.road.decision.no_route";
        public const string RoadDecisionNoneLeft = "ops.road.decision.none_left";
        public const string RoadNoteLate = "ops.road.note.late";
        public const string RoadNoteEarly = "ops.road.note.early";
        public const string RoadNoteWillLate = "ops.road.note.will_late";
        public const string RoadNoteWillEarly = "ops.road.note.will_early";
        public const string RoadCauseSnow = "ops.road.cause.snow";
        public const string RoadCauseRoadWorks = "ops.road.cause.road_works";
        public const string RoadCauseAccident = "ops.road.cause.accident";
        public const string RoadCausePassClosure = "ops.road.cause.pass_closure";
        public const string RoadCauseUnknown = "ops.road.cause.unknown";
        public const string RoadAtBetween = "ops.road.at.between";
        public const string RoadAtUnknown = "ops.road.at.unknown";
        public const string RoadAtBoluDagi = "ops.road.at.tr.bolu_dagi";
        public const string RoadAtIlgaz = "ops.road.at.tr.ilgaz";
        public const string RoadAtAlacabel = "ops.road.at.tr.alacabel";
        public const string RoadAtSertavul = "ops.road.at.tr.sertavul";
        public const string RoadAtGulek = "ops.road.at.tr.gulek";
        public const string RoadAtSahara = "ops.road.at.tr.sahara";
        public const string RoadAtTahir = "ops.road.at.tr.tahir";
        public const string RoadAtZigana = "ops.road.at.tr.zigana";
        public const string RoadAtKop = "ops.road.at.tr.kop";
        public const string RoadAtSipikor = "ops.road.at.tr.sipikor";
        public const string RoadAtEgribel = "ops.road.at.tr.egribel";
        public const string RoadAtGuzeldere = "ops.road.at.tr.guzeldere";
        public const string RoadAtIstanbulBridges = "ops.road.at.tr.istanbul_bridges";

        /// <summary>Görev 8: a pick met ROUTE_NOT_AVAILABLE (an event changed while choosing); the options were read again.</summary>
        public const string RouteRoadChanged = "ops.route.road_changed";

        // Rewarded ads (29 Dec, AD_REWARD_CONTRACT)
        public const string AdOpening = "ops.ad.opening";
        public const string AdConfirming = "ops.ad.confirming";
        public const string AdLate = "ops.ad.late";
        public const string AdStopped = "ops.ad.stopped";
        public const string AdFailed = "ops.ad.failed";
        public const string AdWatch = "ops.ad.watch";
        public const string AdTake = "ops.ad.take";
        public const string AdCity = "ops.ad.city";
        public const string AdCityTake = "ops.ad.city_take";
        public const string AdCityBody = "ops.ad.city_body";
        public const string AdClose = "ops.ad.close";
        public const string CityOpenTitleAd = "ops.city.open_title_ad";
        public const string ErrorAdRewardLimitReached = "errors.ad_reward_limit_reached";

        // Road moments, the road report and the road diary (26 Dec, ROAD_MOMENTS_CONTRACT)
        public const string BuildTab = "ops.build.tab";
        public const string BuildRampNumber = "ops.build.ramp_number";
        public const string StaffLevelShort = "ops.staff.level_short";
        public const string StaffCardPrep = "ops.staff.card.prep";
        public const string StaffCardRamp = "ops.staff.card.ramp";
        public const string StaffCardSalary = "ops.staff.card.salary";
        public const string StaffLoadsPerHour = "ops.staff.loads_per_hour";
        public const string StaffPayPerHour = "ops.staff.pay_per_hour";

        // Road moments, the road report and the road diary (26 Dec, ROAD_MOMENTS_CONTRACT)
        public const string ArrivalNoticeChannel = "ops.arrival.channel";
        public const string ArrivalNoticeOne = "ops.arrival.one";
        public const string ArrivalNoticeOneBody = "ops.arrival.one_body";
        public const string ArrivalNoticeMany = "ops.arrival.many";
        public const string ArrivalNoticeManyBody = "ops.arrival.many_body";

        // Road moments, the road report and the road diary (26 Dec, ROAD_MOMENTS_CONTRACT)
        public const string MomentCrowdMost = "ops.moment.crowd.most";
        public const string MomentCrowdSplit = "ops.moment.crowd.split";
        public const string MomentCrowdFew = "ops.moment.crowd.few";

        // Road moments, the road report and the road diary (26 Dec, ROAD_MOMENTS_CONTRACT)
        public const string DeleteAppleNote = "ops.account.delete_apple";

        // Road moments, the road report and the road diary (26 Dec, ROAD_MOMENTS_CONTRACT)
        public const string StaffNeedsOperator = "ops.staff.needs_operator";
        public const string StaffNeedsWorker = "ops.staff.needs_worker";
        public const string StaffNeedsBoth = "ops.staff.needs_both";

        // Road moments, the road report and the road diary (26 Dec, ROAD_MOMENTS_CONTRACT)
        public const string MomentStrandedTitle = "ops.moment.stranded.title";
        public const string MomentStrandedStory = "ops.moment.stranded.story";
        public const string MomentStrandedHelp = "ops.moment.stranded.help";
        public const string MomentStrandedTow = "ops.moment.stranded.tow";
        public const string MomentStrandedHelped = "ops.moment.stranded.helped";
        public const string MomentPassed = "ops.moment.passed";
        public const string MomentConvoyTitle = "ops.moment.convoy.title";
        public const string MomentConvoyStory = "ops.moment.convoy.story";
        public const string MomentConvoyJoin = "ops.moment.convoy.join";
        public const string MomentConvoyOvertake = "ops.moment.convoy.overtake";
        public const string MomentConvoyJoined = "ops.moment.convoy.joined";
        public const string MomentConvoyWon = "ops.moment.convoy.won";
        public const string MomentConvoyLost = "ops.moment.convoy.lost";
        public const string MomentTireTitle = "ops.moment.tire.title";
        public const string MomentTireStory = "ops.moment.tire.story";
        public const string MomentTireChange = "ops.moment.tire.change";
        public const string MomentTireRoadside = "ops.moment.tire.roadside";
        public const string MomentTireChanged = "ops.moment.tire.changed";
        public const string MomentTireHelped = "ops.moment.tire.helped";
        public const string MomentParcelTitle = "ops.moment.parcel.title";
        public const string MomentParcelStory = "ops.moment.parcel.story";
        public const string MomentParcelTake = "ops.moment.parcel.take";
        public const string MomentParcelSqueeze = "ops.moment.parcel.squeeze";
        public const string MomentParcelTaken = "ops.moment.parcel.taken";
        public const string MomentDriver = "ops.moment.driver";
        public const string MomentElse = "ops.moment.else";
        public const string MomentLuck = "ops.moment.luck";
        public const string MomentLeft = "ops.moment.left";
        public const string MomentLost = "ops.moment.lost";
        public const string MomentOver = "ops.moment.over";
        public const string MomentStrandedShort = "ops.moment.stranded.short";
        public const string MomentConvoyShort = "ops.moment.convoy.short";
        public const string MomentTireShort = "ops.moment.tire.short";
        public const string MomentParcelShort = "ops.moment.parcel.short";
        public const string MomentStrandedTowed = "ops.moment.stranded.towed";
        public const string MomentParcelWon = "ops.moment.parcel.won";
        public const string MomentParcelLost = "ops.moment.parcel.lost";
        public const string MomentShortcutTitle = "ops.moment.shortcut.title";
        public const string MomentShortcutStory = "ops.moment.shortcut.story";
        public const string MomentShortcutTake = "ops.moment.shortcut.take";
        public const string MomentShortcutToll = "ops.moment.shortcut.toll";
        public const string MomentShortcutWon = "ops.moment.shortcut.won";
        public const string MomentShortcutLost = "ops.moment.shortcut.lost";
        public const string MomentShortcutPaid = "ops.moment.shortcut.paid";
        public const string MomentShortcutShort = "ops.moment.shortcut.short";
        public const string MomentRestTitle = "ops.moment.rest.title";
        public const string MomentRestStory = "ops.moment.rest.story";
        public const string MomentRestTea = "ops.moment.rest.tea";
        public const string MomentRestCoffee = "ops.moment.rest.coffee";
        public const string MomentRestRested = "ops.moment.rest.rested";
        public const string MomentRestAwake = "ops.moment.rest.awake";
        public const string MomentRestShort = "ops.moment.rest.short";
        public const string MomentLoadTitle = "ops.moment.load.title";
        public const string MomentLoadStory = "ops.moment.load.story";
        public const string MomentLoadTie = "ops.moment.load.tie";
        public const string MomentLoadRisk = "ops.moment.load.risk";
        public const string MomentLoadTied = "ops.moment.load.tied";
        public const string MomentLoadWon = "ops.moment.load.won";
        public const string MomentLoadLost = "ops.moment.load.lost";
        public const string MomentLoadShort = "ops.moment.load.short";
        public const string MomentFuelTitle = "ops.moment.fuel.title";
        public const string MomentFuelStory = "ops.moment.fuel.story";
        public const string MomentFuelQueue = "ops.moment.fuel.queue";
        public const string MomentFuelHaggle = "ops.moment.fuel.haggle";
        public const string MomentFuelQueued = "ops.moment.fuel.queued";
        public const string MomentFuelWon = "ops.moment.fuel.won";
        public const string MomentFuelLost = "ops.moment.fuel.lost";
        public const string MomentFuelShort = "ops.moment.fuel.short";
        public const string MomentSooner = "ops.moment.sooner";
        public const string MomentLater = "ops.moment.later";
        public const string DiaryRerouted = "ops.diary.rerouted";
        public const string TrafficTitle = "ops.traffic.title";
        public const string TrafficMine = "ops.traffic.mine";
        public const string TrafficClear = "ops.traffic.clear";
        public const string TrafficCount = "ops.traffic.count";
        public const string TrafficMineHead = "ops.traffic.head.mine";
        public const string TrafficOtherHead = "ops.traffic.head.other";
        public const string TrafficEnds = "ops.traffic.ends";
        public const string TrafficEndsSoon = "ops.traffic.ends.soon";
        public const string TrafficArea = "ops.traffic.area";
        public const string TrafficUpTo = "ops.traffic.upto";
        public const string TrafficRoads = "ops.traffic.roads";

        // City panel (2nd İ4 test): the backend warehouse bonus of the jobs leaving the city, shown as it is.
        public const string CityWarehouseBonus = "ops.city.warehouse.bonus";

        // City panel, visual identity step 5 (16 Dec): the warehouse row, the bonus badge, the link to every job
        // and the one primary button.
        public const string CityWarehouseOwn = "ops.city.warehouse.own";
        public const string CityWarehouseRamps = "ops.city.warehouse.ramps";
        public const string CityWarehouseBonusBadge = "ops.city.warehouse.bonus_badge";
        public const string CityAllJobs = "ops.city.all_jobs";
        public const string CityGoToJob = "ops.city.go";

        // Owner feedback 2 (fb2): countdowns instead of raw times, step tabs
        public const string CountdownOfferEnds = "ops.countdown.offer_ends";
        public const string CountdownUnderMinute = "ops.countdown.under_minute";
        public const string CountdownExpired = "ops.countdown.expired";
        public const string CountdownArrival = "ops.countdown.arrival";
        public const string CountdownArrivalDue = "ops.countdown.arrival_due";
        public const string RouteStepAssignLocked = "ops.route.step.assign_locked";
        public const string RouteStepDepartLocked = "ops.route.step.depart_locked";

        // Owner decision (fb3): arrival countdown with the Türkiye clock time in detail screens
        public const string CountdownArrivalClock = "ops.countdown.arrival_clock";

        // Owner decision (13 Dec): the depart step's "Change" goes back to the truck & driver picker
        public const string RouteCrewChange = "ops.route.crew.change";

        // Owner feedback fb8 8: the top bar's demo company (no live session) is marked as demo
        public const string HudDemo = "ops.hud.demo";

        // Owner test fb14: the phone's one-line job head names its countdown as the offer's ("Teklif 14 dk"), so it is
        // not read as the travel time. {0} is LocalizedFormatting.Countdown.
        public const string CountdownOfferShort = "ops.countdown.offer_short";

        // Visual identity step 7 (18 Dec, proposal round 1): the Fleet screen as list + detail and the Shop inside it.
        public const string FleetTabTrucks = "ops.fleet.tab.trucks";
        public const string FleetTabDrivers = "ops.fleet.tab.drivers";
        public const string FleetTabTrailers = "ops.fleet.tab.trailers";
        public const string FleetCountTrucks = "ops.fleet.count.trucks";
        public const string FleetCountDrivers = "ops.fleet.count.drivers";
        public const string FleetCountIdle = "ops.fleet.count.idle";
        public const string FleetBuy = "ops.fleet.buy";
        public const string FleetShowOnMap = "ops.fleet.show_on_map";
        public const string FleetLabelTruck = "ops.fleet.label.truck";
        public const string FleetLabelDriver = "ops.fleet.label.driver";
        public const string FleetLabelTrailer = "ops.fleet.label.trailer";
        public const string FleetRoute = "ops.fleet.route";
        public const string FleetArrival = "ops.fleet.arrival";
        public const string FleetTruckNone = "ops.fleet.truck.none";
        public const string FleetTrailerNone = "ops.fleet.trailer.none";
        public const string FleetRouteNone = "ops.fleet.route.none";
        public const string FleetEmptyTrailers = "ops.fleet.empty.trailers";
        public const string FleetEmptyShopLink = "ops.fleet.empty.shop_link";
        public const string FleetErrorTitle = "ops.fleet.error.title";
        public const string FleetRetry = "ops.fleet.retry";
        public const string ShopTitle = "ops.shop.title";
        public const string ShopTruckDriver = "ops.shop.item.truck_driver";
        public const string ShopLocked = "ops.shop.locked";
        public const string ShopInsufficient = "ops.shop.insufficient";
        public const string ShopConfirmTitle = "ops.shop.confirm.title";
        public const string ShopConfirmBody = "ops.shop.confirm.body";
        public const string ShopCancel = "ops.shop.cancel";
        public const string ShopEmpty = "ops.shop.empty";
        public const string ShopError = "ops.shop.error";
        // Round 2 (18 Dec): the shop row states the offer read can give, and its loading line.
        public const string ShopStarterPending = "ops.shop.starter_pending";
        public const string ShopUnavailable = "ops.shop.unavailable";
        public const string ShopLoading = "ops.shop.loading";
        public const string ShopFundsMessage = "ops.shop.funds_message";
        public const string ShopExpiredMessage = "ops.shop.expired_message";
        public const string ShopConsumedMessage = "ops.shop.consumed_message";
        public const string ShopBoughtTruck = "ops.shop.bought.truck";
        public const string ShopBoughtDriver = "ops.shop.bought.driver";
        public const string ShopFindJob = "ops.shop.find_job";
        public const string ShopSeeFleet = "ops.shop.see_fleet";

        // The Shop's packs and Gold (25 Dec design round; docs/design/satis-paketi-plani.md section 11, step 3).
        public const string StorePackAegean = "ops.store.pack.aegean";
        public const string StorePackBlackSea = "ops.store.pack.black_sea";
        public const string StorePackAnatolia = "ops.store.pack.anatolia";
        public const string StoreFeatured = "ops.store.featured";
        public const string StoreCities = "ops.store.cities";
        public const string StoreCityOne = "ops.store.city_one";
        public const string StoreGoldAmount = "ops.store.gold_amount";
        public const string StoreGoldUse = "ops.store.gold_use";
        public const string StoreBadge = "ops.store.badge";
        public const string StoreForYou = "ops.store.for_you";
        public const string StoreOnce = "ops.store.once";
        public const string StoreOwned = "ops.store.owned";
        public const string StoreOwnedLine = "ops.store.owned.line";
        public const string StoreRestoredLine = "ops.store.restored.line";
        public const string StoreRefundedLine = "ops.store.refunded.line";
        public const string StoreVerifying = "ops.store.verifying";
        public const string StoreVerifyingLine = "ops.store.verifying.line";
        public const string StorePending = "ops.store.pending";
        public const string StorePendingLine = "ops.store.pending.line";
        public const string StoreOpening = "ops.store.opening";
        public const string StoreOpeningLine = "ops.store.opening.line";
        public const string StoreWaiting = "ops.store.waiting";
        public const string StoreWaitingLine = "ops.store.waiting.line";
        public const string StoreMessageFailed = "ops.store.message.failed";
        public const string StoreMessageNotAllowed = "ops.store.message.not_allowed";
        public const string StoreMessageUsed = "ops.store.message.used";
        public const string StoreMessageRefunded = "ops.store.message.refunded";
        public const string StoreMessageInvalid = "ops.store.message.invalid";
        public const string StoreMessageOwned = "ops.store.message.owned";
        public const string StoreMessageRestoreLimit = "ops.store.message.restore_limit";
        public const string StoreGoldLess = "ops.store.gold.less";
        public const string StoreRestore = "ops.store.restore";
        public const string StoreRestoreBusy = "ops.store.restore.busy";
        public const string StoreRestoreDone = "ops.store.restore.done";
        public const string StoreRestoreNothing = "ops.store.restore.nothing";
        public const string StoreRestoreFailed = "ops.store.restore.failed";
        public const string StoreNoPrice = "ops.store.no_price";
        public const string StoreNoPriceLine = "ops.store.no_price.line";
        public const string StoreDeducted = "ops.store.deducted";
        public const string StoreCityOpened = "ops.store.city.opened";
        public const string StoreCityPaid = "ops.store.city.paid";
        public const string StoreGoldNothing = "ops.store.gold.nothing";
        public const string StoreGoldCovers = "ops.store.gold.covers";
        public const string StoreError = "ops.store.error";
        public const string StoreRefundPack = "ops.store.refund.pack";
        public const string StoreRefundGold = "ops.store.refund.gold";
        public const string StoreRefundCity = "ops.store.refund.city";
        public const string StoreRefundCities = "ops.store.refund.cities";
        public const string StoreRefundOwed = "ops.store.refund.owed";
        public const string StoreDonePack = "ops.store.done.pack";
        public const string StoreDoneGold = "ops.store.done.gold";
        public const string StoreDoneCity = "ops.store.done.city";
        public const string StoreDoneCities = "ops.store.done.cities";
        public const string StoreDoneMap = "ops.store.done.map";
        public const string StoreGuestTitle = "ops.store.guest.title";
        public const string StoreGuestBody = "ops.store.guest.body";
        public const string StoreGuestGold = "ops.store.guest.gold";
        public const string StoreGuestLink = "ops.store.guest.link";
        public const string StoreGuestBuy = "ops.store.guest.buy";
        public const string StoreDeleteWarning = "ops.store.delete_warning";
        public const string CityGoldBody = "ops.city.gold_body";
        public const string CityUnlockGoldShort = "ops.city.unlock.gold_short";
        public const string StoreCityOpens = "ops.store.city.opens";
        public const string StoreCityIsOpen = "ops.store.city.is_open";
        public const string StoreCityByGold = "ops.store.city.by_gold";
        public const string StoreGoldBack = "ops.store.gold_back";
        public const string StoreTotal = "ops.store.total";
        public const string StoreOpens = "ops.store.opens";
        public const string StoreOpensOne = "ops.store.opens_one";
        public const string StoreTabPacks = "ops.store.tab.packs";
        public const string StoreTabFleet = "ops.store.tab.fleet";
        public const string CityOpenTitle = "ops.city.open_title";
        public const string CityLgcAtLevel = "ops.city.lgc_at_level";
        public const string CityInPack = "ops.city.in_pack";

        // Ş9 (21 Dec): the headquarters screen, chosen once.
        public const string HqTitle = "ops.hq.title";
        public const string HqBody = "ops.hq.body";
        public const string HqSearch = "ops.hq.search";
        public const string HqNone = "ops.hq.none";
        public const string HqPick = "ops.hq.pick";
        public const string HqChoose = "ops.hq.choose";
        public const string HqConfirmTitle = "ops.hq.confirm_title";
        public const string HqConfirmBody = "ops.hq.confirm_body";
        public const string HqConfirmYes = "ops.hq.confirm_yes";
        public const string HqConfirmNo = "ops.hq.confirm_no";
        public const string HqBusy = "ops.hq.busy";
        public const string HqFailed = "ops.hq.failed";
        public const string HqOffline = "ops.hq.offline";
        public const string HqDoneTitle = "ops.hq.done_title";
        public const string HqDoneBody = "ops.hq.done_body";
        public const string HqDoneBodyNone = "ops.hq.done_body_none";
        public const string HqContinue = "ops.hq.continue";

        // Ş10 (21 Dec): a locked city's panel row, its Unlock button and the unlock dialog.
        public const string CityLockedPlain = "ops.city.locked_plain";
        public const string CityLocked = "ops.city.locked";
        public const string CityLockedEmpty = "ops.city.locked_empty";
        public const string CityUnlock = "ops.city.unlock";
        public const string CityUnlockTitle = "ops.city.unlock_title";
        public const string CityUnlockBody = "ops.city.unlock_body";
        public const string CityUnlockBonus = "ops.city.unlock_bonus";
        public const string CityUnlockYes = "ops.city.unlock_yes";
        public const string CityUnlockNo = "ops.city.unlock_no";
        public const string CityUnlockBusy = "ops.city.unlock_busy";
        public const string CityUnlockDoneTitle = "ops.city.unlock_done_title";
        public const string CityUnlockDoneBody = "ops.city.unlock_done_body";
        public const string CityUnlockOk = "ops.city.unlock_ok";
        public const string CityUnlockLevel = "ops.city.unlock_level";
        public const string CityUnlockFunds = "ops.city.unlock_funds";
        public const string CityUnlockFailed = "ops.city.unlock_failed";

        // Ş11 (contract §9): the job card's first-delivery bonus line; {0} is the backend's amount with its currency.
        public const string JobsCityBonus = "ops.jobs.city_bonus";

        // Akış 4: below the city's level, the panel's disabled button
        public const string CityUnlockAtLevel = "ops.city.unlock_at_level";

        /// <summary>City character, the city panel's line: "Known for: {dry cargo} · {cold cargo}".</summary>
        public const string CityTypical = "ops.city.typical";

        /// <summary>The same as a small label over the two names, beside the picture on a phone.</summary>
        public const string CityTypicalTitle = "ops.city.typical_title";

        // Akış 5: the new-city bonus mark on a Jobs list card
        public const string JobsCityBonusShort = "ops.jobs.city_bonus_short";

        // The Jobs screen that starts from the trucks (owner, 26 Dec).
        public const string JobsBoardSend = "ops.jobs.board.send";
        public const string JobsBoardCount = "ops.jobs.board.count";
        public const string JobsBoardWaiting = "ops.jobs.board.waiting";
        public const string JobsBoardNone = "ops.jobs.board.none";
        public const string JobsBoardRest = "ops.jobs.board.rest";
        public const string JobsBoardTrucks = "ops.jobs.board.trucks";
        public const string JobsBoardFrom = "ops.jobs.board.from";
        public const string JobsBoardTo = "ops.jobs.board.to";
        public const string JobsBoardBuy = "ops.jobs.board.buy";
        public const string JobsBoardNoPast = "ops.jobs.board.no_past";
        public const string FirstJobPickCardBody = "ops.firstjob.pick.card.body";

        // Akış 7: the HQ screen's free-neighbour preview, from getMyCityState headquartersOptions
        public const string HqFreePreview = "ops.hq.free_preview";

        // Akış 10: a locked city's panel instead of the jobs list (loaded or not)
        public const string CityLockedJobs = "ops.city.locked_jobs";

        // First minutes (31 Dec): the chosen city's face and the done card once the read after the choice named the bonuses
        public const string HqOther = "ops.hq.other";
        public const string HqFreeTitle = "ops.hq.free_title";
        public const string HqDoneBodyBonus = "ops.hq.done_body_bonus";

        // First setup (22 Dec, second round): the company name screen and its setup states.
        public const string SetupTitle = "ops.setup.title";
        public const string SetupBody = "ops.setup.body";
        public const string SetupHint = "ops.setup.hint";
        public const string SetupSuggestion = "ops.setup.suggestion";
        public const string SetupSuggestionB = "ops.setup.suggestion.b";
        public const string SetupSuggestionC = "ops.setup.suggestion.c";
        public const string SetupSuggestionD = "ops.setup.suggestion.d";
        public const string SetupSuggestionE = "ops.setup.suggestion.e";
        public const string SetupSuggestionF = "ops.setup.suggestion.f";
        public const string SetupContinue = "ops.setup.continue";
        public const string SetupBusy = "ops.setup.busy";
        public const string SetupFailedTitle = "ops.setup.failed_title";
        public const string SetupFailed = "ops.setup.failed";
        public const string SetupRetry = "ops.setup.retry";
        // 31 Dec: what is being made ready while the first run waits for the server.
        public const string SetupWaitTitle = "ops.setup.wait.title";
        public const string SetupWaitBody = "ops.setup.wait.body";
        public const string SetupWaitConnect = "ops.setup.wait.connect";
        public const string SetupWaitFleet = "ops.setup.wait.fleet";
        public const string SetupWaitFacility = "ops.setup.wait.facility";
        public const string SetupWaitCities = "ops.setup.wait.cities";
        public const string ConnectionTitle = "ops.connection.title";
        public const string ConnectionBody = "ops.connection.body";
        public const string ConnectionOfflineTitle = "ops.connection.offline.title";
        public const string ConnectionOfflineBody = "ops.connection.offline.body";
        public const string ConnectionTrying = "ops.connection.trying";
        public const string HelpTitle = "ops.help.title";
        public const string HelpBody = "ops.help.body";
        public const string HelpPlayer = "ops.help.player";
        public const string HelpCopy = "ops.help.copy";
        public const string HelpCopied = "ops.help.copied";
        public const string HelpWrite = "ops.help.write";
        public const string HelpPrivacy = "ops.help.privacy";
        public const string KeepCompanyBody = "ops.help.keep_company";
        public const string SetupNameTooShort = "ops.setup.name_too_short";
        public const string SetupNameTooLong = "ops.setup.name_too_long";
        public const string SetupNameInvalidCharacters = "ops.setup.name_invalid_characters";
        public const string SetupNameBlocked = "ops.setup.name_blocked";

        // The company's name changed from the Company screen (2 Jan 2027).
        public const string RenameOpen = "ops.rename.open";
        public const string RenameTitle = "ops.rename.title";
        public const string RenameFree = "ops.rename.free";
        public const string RenamePaid = "ops.rename.paid";
        public const string RenameLater = "ops.rename.later";
        public const string RenamePrice = "ops.rename.price";
        public const string RenameCancel = "ops.rename.cancel";
        public const string RenameBusy = "ops.rename.busy";
        public const string RenameFailed = "ops.rename.failed";
        public const string TeamGiftTitle = "ops.team_gift.title";
        public const string TeamGiftBody = "ops.team_gift.body";
        public const string TeamGiftTake = "ops.team_gift.take";
        public const string TeamGiftFailed = "ops.team_gift.failed";

        public static readonly string[] Keys =
        {
            TitleFleet,
            TitleJobs,
            TitleWarehouses,
            TitleRoad,
            BodyFleet,
            BodyJobs,
            BodyWarehouses,
            BodyRoad,
            Expand,
            Collapse,
            Switch,
            StripLoading,
            StripError,
            StripIdle,
            StripSingle,
            StripMultiple,
            StripTrucks,
            FleetLoading,
            FleetEmpty,
            FleetError,
            FleetReady,
            FleetAvailable,
            FleetBusy,
            FleetOutOfService,
            FleetUnknown,
            FleetKindTruck,
            FleetKindDriver,
            FleetKindTrailer,
            FleetAssigned,
            FleetUnassigned,
            FleetCapacity,
            FleetLocationUnknown,
            FleetLocationRoad,
            FleetLocationCity,
            FleetLocationGps,
            FleetShowCity,
            FleetShowGps,
            FleetBack,
            JobsLoading,
            JobsEmpty,
            JobsNext,
            JobsNextSoon,
            JobsError,
            JobsReady,
            JobsCategoryEmpty,
            JobsAvailable,
            JobsActive,
            JobsHistory,
            JobsOffered,
            JobsAccepted,
            JobsInProgress,
            JobsCompleted,
            JobsFailed,
            JobsUnknown,
            JobsExpired,
            JobsCargo,
            JobsCargoUnknown,
            JobsCargoGeneralFreight,
            JobsCargoGeneral,
            JobsCargoTextiles,
            JobsCargoMachinery,
            JobsCargoBuilding,
            JobsCargoFurniture,
            JobsCargoFrozenFood,
            JobsCargoFreshProduce,
            JobsCargoDairy,
            JobsCargoPharma,
            JobsCargoDryFood,
            JobsStatusField,
            JobsReward,
            JobsRewardUnavailable,
            JobsVehicle,
            JobsRequirements,
            JobsDeliveryActive,
            JobsDeliveryCompleted,
            JobsOriginUnknown,
            JobsDestinationUnknown,
            JobsShowOrigin,
            JobsShowDestination,
            JobsBack,
            JobsCloseDetail,
            JobsAccept,
            JobsAcceptBusy,
            JobsAcceptUncertain,
            JobsAcceptUnavailable,
            JobsAcceptUnauthenticated,
            JobsAcceptDenied,
            JobsAcceptInvalid,
            JobsAcceptConflict,
            JobsAcceptExpired,
            JobsAcceptNotOffered,
            JobsAcceptIneligible,
            JobsAcceptQuota,
            JobsAcceptDone,
            JobsEquipment,
            JobsEquipmentAvailable,
            JobsEquipmentUnavailable,
            JobsEquipmentMissing,
            JobsEquipmentAssigned,
            JobsEquipmentMismatch,
            JobsEquipmentSelect,
            JobsEquipmentSelected,
            JobsEquipmentOnRoad,
            JobsEquipmentUnsuited,
            JobsNoFreeTruck,
            JobsNoFreeDriver,
            JobsEquipmentBusy,
            WarehousesLoading,
            WarehousesEmpty,
            WarehousesError,
            WarehousesReady,
            WarehousesOperational,
            WarehousesOutOfService,
            WarehousesUnknown,
            WarehousesOwned,
            WarehousesCapacity,
            WarehousesUsedUnknown,
            WarehousesLocation,
            WarehousesCityUnknown,
            WarehousesLevel,
            WarehousesType,
            WarehousesShowCity,
            WarehousesShowPosition,
            WarehousesBack,
            RoadLoading,
            RoadEmpty,
            RoadError,
            RoadReady,
            RoadActive,
            RoadUnknown,
            RoadTruckUnknown,
            RoadArrivalUnknown,
            RoadShowOrigin,
            RoadShowDestination,
            RoadBack,
            HudLevel,
            HudXp,
            HudLevelShort,
            HudReputation,
            HudUnavailable,
            HudLoading,
            HudGold,
            FacilityRampTitle,
            FacilityRampFree,
            FacilityRampArriving,
            FacilityRampLoading,
            FacilityRampDeparting,
            FacilityShipmentTitle,
            FacilityShipmentNone,
            FacilityShipmentContract,
            FacilityShipmentCargo,
            FacilityShipmentDestination,
            FacilityShipmentAmount,
            FacilityShipmentUnits,
            FacilityDemo,
            FacilityGaugeLoading,
            FacilityGaugeDocking,
            FacilityGaugeFree,
            FacilityGaugeWaiting,
            FacilityConstructionLabel,
            FacilityConstructionProgress,
            FacilityCargoElectronics,
            FacilityCargoFood,
            FacilityCargoMachinery,
            BuildOpen,
            BuildTitle,
            BuildStructureExtraRamp,
            BuildStructureColdRoom,
            BuildTime,
            BuildEffectLoadingDocks,
            BuildEffectRampLoadsPerHour,
            BuildEffectQueueSlots,
            BuildEffectArrivalPerHour,
            BuildEffectStorageUnits,
            BuildEffectFeePerLoadBonus,
            BuildEffectColdRoom,
            BuildDepotBonus,
            BuildDepotBonusCold,
            BuildDepotBonusNote,
            BuildDemo,
            BuildDemoValue,
            BuildLocked,
            BuildLimitReached,
            BuildEmpty,
            BuildPlace,
            BuildCancel,
            BuildValid,
            BuildInvalid,
            BuildChooseSpot,
            BuildRemaining,
            BuildFinished,
            BuildClaim,
            BuildBusy,
            BuildError,
            BuildConfirmTitle,
            BuildConfirmRefund,
            BuildConfirmRefundAmount,
            BuildConfirmAd,
            BuildConfirmAdUnavailable,
            BuildConfirmAdRemaining,
            BuildConfirmKeep,
            BuildConfirmCancel,
            ResultTitle,
            ResultReward,
            ResultDuration,
            ResultCompanyScore,
            ResultContinue,
            ClaimArrived,
            ClaimCollect,
            ClaimWaiting,
            ClaimShow,
            ClaimLost,
            ClaimChecking,
            ClaimNewJob,
            JobsResult,
            ResultNet,
            ResultGross,
            ResultFuel,
            ResultDriver,
            ResultMaintenance,
            ResultToll,
            ResultWarehouseBonus,
            ResultWarehouseBonusShare,
            ResultSpeedPremium,
            ResultSpeedPremiumShare,
            ColdChain,
            ErrorFacilityNotReady,
            ErrorFacilityLocked,
            ErrorFacilityLimitReached,
            ErrorFacilityPlacementInvalid,
            ErrorFacilityCellOccupied,
            ErrorFacilityQueueBusy,
            ErrorFacilityStale,
            ErrorConstructionNotActive,
            ErrorConstructionNotFinished,
            ErrorOfflineEarningsNotReady,
            ErrorOfflineEarningsStale,
            ErrorAdVerificationUnavailable,
            ErrorAdRefundLimitReached,
            ErrorStaffNotReady,
            ErrorStaffStale,
            ErrorStaffLocked,
            ErrorStaffLimitReached,
            ErrorStaffNotFound,
            ErrorInsufficientFunds,
            ErrorLiveHold,
            ErrorCommandRateLimited,
            ErrorReadRateLimited,
            FacilityRampsTitle,
            FacilityRampsLoading,
            FacilityRampsDocking,
            FacilityRampsFree,
            FacilityRampsWaiting,
            FacilityInfoRamp,
            FacilityInfoPlace,
            FacilityInfoBuilding,
            FacilityInfoDocking,
            FacilityInfoHurry,
            FacilityInfoHurryNote,
            FacilityInfoFreeNote,
            FacilityInfoWaiting,
            FacilityInfoWaitingNote,
            FacilityInfoLater,
            FacilityInfoPrice,
            FacilityInfoTime,
            FacilityInfoLevel,
            FacilityInfoGain,
            FacilityInfoBonusNote,
            FacilityGrowthNext,
            FacilityGrowthOpened,
            FacilityGrowthFlag,
            FacilityGrowthGarden,
            FacilityGrowthEntrance,
            FacilityGrowthRestCorner,
            FacilityGrowthSolar,
            FleetDutyActive,
            FleetDutyOnDelivery,
            FleetDutyMaintenance,
            FleetDutyIdle,
            FleetDriver,
            FleetDriverNone,
            FleetOperation,
            FleetOperationRoute,
            FleetOperationFacility,
            FleetOperationWorkshop,
            FleetOperationNone,
            FleetLocation,
            FleetFollow,
            FleetAssignDriver,
            FleetMaintenance,
            FleetActionsHold,
            FleetDemo,
            StaffOpen,
            StaffTitle,
            StaffHeadcount,
            StaffSalaries,
            StaffHired,
            StaffNone,
            StaffHireTitle,
            StaffRoleWorker,
            StaffRoleOperator,
            StaffRoleManager,
            StaffRoleCount,
            StaffLevel,
            StaffRequires,
            StaffHirePrice,
            StaffSalary,
            StaffEffectPrep,
            StaffEffectRamp,
            StaffEffectManager,
            StaffHire,
            StaffFire,
            StaffBlockedLocked,
            StaffBlockedLimit,
            StaffBlockedFunds,
            StaffUnlocks,
            StaffUnavailable,
            StaffFireConfirmTitle,
            StaffFireConfirmBody,
            StaffFireConfirmKeep,
            StaffLimitHint,
            StaffHold,
            StaffBusy,
            StaffDone,
            OfflineTitle,
            OfflineGross,
            OfflineSalaries,
            OfflinePending,
            OfflineSince,
            OfflineLimit,
            OfflineFull,
            OfflineFullManager,
            OfflineCollect,
            OfflineCollected,
            OfflineLater,
            OfflineOpen,
            OfflineNoStaff,
            StaffLoading,
            GoalLabel,
            GoalFirstDelivery,
            GoalFirstStaff,
            GoalTruck,
            GoalFirstRamp,
            GoalRamp,
            GoalCity,
            GoalColdRoom,
            GoalLevel,
            GoalNextLevel,
            GoalGift,
            GoalXp,
            GoalBuilding,
            GoalDaily,
            GoalQuest,
            GoalDone,
            FounderTitle,
            FounderBody,
            FounderGold,
            FounderStart,
            FounderBadge,
            CompanyLeaderboardNotice,
            CompanyScoreTotal,
            CompanyScoreWeekly,
            CompanyDaily,
            CompanyDailyReady,
            CompanyLevel,
            CompanyXp,
            CompanyHq,
            CompanyFounded,
            CompanyError,
            DailyTitle,
            DailyLoginTitle,
            DailyLoginDay,
            DailyLoginToday,
            DailyLoginStreak,
            DailyLoginStreakNone,
            DailyLoginClaim,
            DailyLoginClaimed,
            DailyLoginTomorrow,
            DailyQuestsTitle,
            DailyReset,
            DailyProgress,
            DailyRewardXp,
            DailyClaim,
            DailyClaimed,
            DailyInProgress,
            DailyEasy,
            DailyMedium,
            DailyHard,
            DailyQuestDelivery,
            DailyQuestDeliveryLong,
            DailyQuestCity,
            DailyQuestBuild,
            DailyQuestStaff,
            DailyQuestFleet,
            DailyQuestOther,
            DailyLoading,
            DailyUnavailable,
            DailyLoadError,
            DailyBusy,
            DailyDone,
            ErrorDailyQuestsNotReady,
            ErrorQuestNotComplete,
            ErrorQuestAlreadyClaimed,
            ErrorQuestExpired,
            ErrorLoginRewardClaimed,
            DailyUncertain,
            RewardTitle,
            RewardTitleLogin,
            RewardTitleQuest,
            RewardTitleConstruction,
            RewardTitleDelivery,
            RewardTitleCity,
            RewardContinue,
            RewardDemo,
            LevelUpTitle,
            LevelUpLevel,
            LevelUpUnlocks,
            LevelUpNone,
            TutorialStep,
            TutorialSkip,
            TutorialNext,
            TutorialDone,
            TutorialMapTitle,
            TutorialMapBody,
            TutorialContractsTitle,
            TutorialContractsBody,
            TutorialFacilityTitle,
            TutorialFacilityBody,
            TutorialFleetTitle,
            TutorialFleetBody,
            TutorialCompanyTitle,
            TutorialCompanyBody,
            FirstJobOpenTitle,
            FirstJobOpenBody,
            FirstJobPickTitle,
            FirstJobPickBody,
            FirstJobAcceptTitle,
            FirstJobAcceptBody,
            FirstJobDepartTitle,
            FirstJobDepartBody,
            FirstJobWatchTitle,
            FirstJobRoadBody,
            FirstJobWatchBody,
            FirstJobRewardTitle,
            FirstJobRewardBody,
            RewardGuidePayTitle,
            RewardGuidePayBody,
            RewardGuideDailyTitle,
            RewardGuideOpenBody,
            RewardGuideTapBody,
            RewardGuideLoginTitle,
            RewardGuideLoginBody,
            RewardGuideQuestsTitle,
            RewardGuideQuestsBody,
            RewardGuideQuestTitle,
            BadgesTitle,
            BadgeNew,
            BadgeFirstName,
            BadgeFirstHow,
            BadgeTrucksName,
            BadgeTrucksHow,
            BadgeCityName,
            BadgeCityHow,
            BadgeColdName,
            BadgeColdHow,
            BadgeDeliveriesName,
            BadgeDeliveriesHow,
            BadgeRampsName,
            BadgeRampsHow,
            BadgeRegionName,
            BadgeRegionHow,
            BadgeDaysName,
            BadgeDaysHow,
            BadgeAllName,
            BadgeAllHow,
            CityPlate,
            CityRegionMarmara,
            CityRegionEge,
            CityRegionAkdeniz,
            CityRegionIcAnadolu,
            CityRegionKaradeniz,
            CityRegionDoguAnadolu,
            CityRegionGuneydoguAnadolu,
            CityWarehouseYes,
            CityWarehouseNo,
            CityWarehouseYesShort,
            CityWarehouseNoShort,
            CityWarehouseUnknown,
            CityWarehouseHint,
            CityOffers,
            CityOffersEmpty,
            CityOffersUnavailable,
            CityOffersMore,
            RouteTitle,
            RouteStepRoute,
            RouteStepAssign,
            RouteStepDepart,
            RouteKindShortest,
            RouteKindFastest,
            RouteKindNoMotorway,
            RouteKindUnknown,
            RouteToll,
            RouteTollShort,
            RouteNet,
            RouteXp,
            RouteSpeedPremium,
            RouteOnly,
            RouteMountain,
            RouteEvents,
            RouteSelected,
            RouteChooseFirst,
            RouteNeedEquipment,
            RouteDepart,
            RouteSending,
            RouteDeparted,
            RouteUncertain,
            RouteDemo,
            RouteDemoOpen,
            RouteDemoClose,
            RouteArrival,
            RouteArrivalLater,
            RouteArrivalReady,
            RouteDelay,
            RouteDelayEarlier,
            RoutePassed,
            RouteAhead,
            RouteEventRoadWorks,
            RouteEventAccident,
            RouteEventSnow,
            RouteEventPassClosure,
            RouteEventUnknown,
            RouteEventClearRoad,
            RouteEventFog,
            RouteEventStorm,
            RouteEventFlock,
            RouteEventTraffic,
            RouteEventConvoy,
            RouteReroute,
            RouteRerouteTitle,
            RouteRerouteUsed,
            RouteRerouteNone,
            RouteRerouteLost,
            RouteRerouteCancel,
            RouteRerouted,
            ErrorRouteNotAvailable,
            ErrorRerouteLimitReached,
            JunctionGebze,
            JunctionPozanti,
            JunctionSivrihisar,
            JunctionBozuyuk,
            JunctionGerede,
            JunctionTosya,
            JunctionMerzifon,
            CityOfferRoutes,
            CityOfferSingleRoute,
            RoadEventChip,
            RoadEventChipEarlier,
            DailyQuestRoadAvoid,
            DailyQuestRoadReroute,
            DailyQuestRoadWinter,
            DailyQuestFacility,
            FacilityMomentUnconfirmed,
            ErrorMomentNotActive,
            ErrorMomentAlreadyResolved,
            ErrorMomentDailyLimit,
            RoadDecisionEnters,
            RoadDecisionContinue,
            RoadDecisionLater,
            RoadDecisionEarlier,
            RoadDecisionCosts,
            RoadDecisionNoRoute,
            RoadDecisionNoneLeft,
            RoadNoteLate,
            RoadNoteEarly,
            RoadNoteWillLate,
            RoadNoteWillEarly,
            RoadCauseSnow,
            RoadCauseRoadWorks,
            RoadCauseAccident,
            RoadCausePassClosure,
            RoadCauseUnknown,
            RoadAtBetween,
            RoadAtUnknown,
            RoadAtBoluDagi,
            RoadAtIlgaz,
            RoadAtAlacabel,
            RoadAtSertavul,
            RoadAtGulek,
            RoadAtSahara,
            RoadAtTahir,
            RoadAtZigana,
            RoadAtKop,
            RoadAtSipikor,
            RoadAtEgribel,
            RoadAtGuzeldere,
            RoadAtIstanbulBridges,
            RouteRoadChanged,
            AdOpening,
            AdConfirming,
            AdLate,
            AdStopped,
            AdFailed,
            AdWatch,
            AdTake,
            AdCity,
            AdCityTake,
            AdCityBody,
            AdClose,
            CityOpenTitleAd,
            ErrorAdRewardLimitReached,
            BuildTab,
            BuildRampNumber,
            StaffLevelShort,
            StaffCardPrep,
            StaffCardRamp,
            StaffCardSalary,
            StaffLoadsPerHour,
            StaffPayPerHour,
            ArrivalNoticeChannel,
            ArrivalNoticeOne,
            ArrivalNoticeOneBody,
            ArrivalNoticeMany,
            ArrivalNoticeManyBody,
            MomentCrowdMost,
            MomentCrowdSplit,
            MomentCrowdFew,
            DeleteAppleNote,
            StaffNeedsOperator,
            StaffNeedsWorker,
            StaffNeedsBoth,
            MomentStrandedTitle,
            MomentStrandedStory,
            MomentStrandedHelp,
            MomentStrandedTow,
            MomentStrandedHelped,
            MomentPassed,
            MomentConvoyTitle,
            MomentConvoyStory,
            MomentConvoyJoin,
            MomentConvoyOvertake,
            MomentConvoyJoined,
            MomentConvoyWon,
            MomentConvoyLost,
            MomentTireTitle,
            MomentTireStory,
            MomentTireChange,
            MomentTireRoadside,
            MomentTireChanged,
            MomentTireHelped,
            MomentParcelTitle,
            MomentParcelStory,
            MomentParcelTake,
            MomentParcelSqueeze,
            MomentParcelTaken,
            MomentDriver,
            MomentElse,
            MomentLuck,
            MomentLeft,
            MomentLost,
            MomentOver,
            MomentStrandedShort,
            MomentConvoyShort,
            MomentTireShort,
            MomentParcelShort,
            MomentStrandedTowed,
            MomentParcelWon,
            MomentParcelLost,
            MomentShortcutTitle,
            MomentShortcutStory,
            MomentShortcutTake,
            MomentShortcutToll,
            MomentShortcutWon,
            MomentShortcutLost,
            MomentShortcutPaid,
            MomentShortcutShort,
            MomentRestTitle,
            MomentRestStory,
            MomentRestTea,
            MomentRestCoffee,
            MomentRestRested,
            MomentRestAwake,
            MomentRestShort,
            MomentLoadTitle,
            MomentLoadStory,
            MomentLoadTie,
            MomentLoadRisk,
            MomentLoadTied,
            MomentLoadWon,
            MomentLoadLost,
            MomentLoadShort,
            MomentFuelTitle,
            MomentFuelStory,
            MomentFuelQueue,
            MomentFuelHaggle,
            MomentFuelQueued,
            MomentFuelWon,
            MomentFuelLost,
            MomentFuelShort,
            MomentSooner,
            MomentLater,
            DiaryRerouted,
            TrafficTitle,
            TrafficMine,
            TrafficClear,
            TrafficCount,
            TrafficMineHead,
            TrafficOtherHead,
            TrafficEnds,
            TrafficEndsSoon,
            TrafficArea,
            TrafficUpTo,
            TrafficRoads,
            CityWarehouseBonus,
            CityWarehouseOwn,
            CityWarehouseRamps,
            CityWarehouseBonusBadge,
            CityAllJobs,
            CityGoToJob,
            CountdownOfferEnds,
            CountdownUnderMinute,
            CountdownExpired,
            CountdownArrival,
            CountdownArrivalDue,
            RouteStepAssignLocked,
            RouteStepDepartLocked,
            CountdownArrivalClock,
            RouteCrewChange,
            HudDemo,
            CountdownOfferShort,
            FleetTabTrucks,
            FleetTabDrivers,
            FleetTabTrailers,
            FleetCountTrucks,
            FleetCountDrivers,
            FleetCountIdle,
            FleetBuy,
            FleetShowOnMap,
            FleetLabelTruck,
            FleetLabelDriver,
            FleetLabelTrailer,
            FleetRoute,
            FleetArrival,
            FleetTruckNone,
            FleetTrailerNone,
            FleetRouteNone,
            FleetEmptyTrailers,
            FleetEmptyShopLink,
            FleetErrorTitle,
            FleetRetry,
            ShopTitle,
            ShopTruckDriver,
            ShopLocked,
            ShopInsufficient,
            ShopConfirmTitle,
            ShopConfirmBody,
            ShopCancel,
            ShopEmpty,
            ShopError,
            ShopStarterPending,
            ShopUnavailable,
            ShopLoading,
            ShopFundsMessage,
            ShopExpiredMessage,
            ShopConsumedMessage,
            ShopBoughtTruck,
            ShopBoughtDriver,
            ShopFindJob,
            ShopSeeFleet,
            StorePackAegean,
            StorePackBlackSea,
            StorePackAnatolia,
            StoreFeatured,
            StoreCities,
            StoreCityOne,
            StoreGoldAmount,
            StoreGoldUse,
            StoreBadge,
            StoreForYou,
            StoreOnce,
            StoreOwned,
            StoreOwnedLine,
            StoreRestoredLine,
            StoreRefundedLine,
            StoreVerifying,
            StoreVerifyingLine,
            StorePending,
            StorePendingLine,
            StoreOpening,
            StoreOpeningLine,
            StoreWaiting,
            StoreWaitingLine,
            StoreMessageFailed,
            StoreMessageNotAllowed,
            StoreMessageUsed,
            StoreMessageRefunded,
            StoreMessageInvalid,
            StoreMessageOwned,
            StoreMessageRestoreLimit,
            StoreGoldLess,
            StoreRestore,
            StoreRestoreBusy,
            StoreRestoreDone,
            StoreRestoreNothing,
            StoreRestoreFailed,
            StoreNoPrice,
            StoreNoPriceLine,
            StoreDeducted,
            StoreCityOpened,
            StoreCityPaid,
            StoreGoldNothing,
            StoreGoldCovers,
            StoreError,
            StoreRefundPack,
            StoreRefundGold,
            StoreRefundCity,
            StoreRefundCities,
            StoreRefundOwed,
            StoreDonePack,
            StoreDoneGold,
            StoreDoneCity,
            StoreDoneCities,
            StoreDoneMap,
            StoreGuestTitle,
            StoreGuestBody,
            StoreGuestGold,
            StoreGuestLink,
            StoreGuestBuy,
            StoreDeleteWarning,
            CityGoldBody,
            CityUnlockGoldShort,
            StoreCityOpens,
            StoreCityIsOpen,
            StoreCityByGold,
            StoreGoldBack,
            StoreTotal,
            StoreOpens,
            StoreOpensOne,
            StoreTabPacks,
            StoreTabFleet,
            CityOpenTitle,
            CityLgcAtLevel,
            CityInPack,
            HqTitle,
            HqBody,
            HqSearch,
            HqNone,
            HqPick,
            HqChoose,
            HqConfirmTitle,
            HqConfirmBody,
            HqConfirmYes,
            HqConfirmNo,
            HqBusy,
            HqFailed,
            HqOffline,
            HqDoneTitle,
            HqDoneBody,
            HqDoneBodyNone,
            HqContinue,
            CityLocked,
            CityLockedPlain,
            CityLockedEmpty,
            CityUnlock,
            CityUnlockTitle,
            CityUnlockBody,
            CityUnlockBonus,
            CityUnlockYes,
            CityUnlockNo,
            CityUnlockBusy,
            CityUnlockDoneTitle,
            CityUnlockDoneBody,
            CityUnlockOk,
            CityUnlockLevel,
            CityUnlockFunds,
            CityUnlockFailed,
            JobsCityBonus,
            CityUnlockAtLevel,
            CityTypical,
            CityTypicalTitle,
            JobsCityBonusShort,
            JobsBoardSend,
            JobsBoardCount,
            JobsBoardWaiting,
            JobsBoardNone,
            JobsBoardRest,
            JobsBoardTrucks,
            JobsBoardFrom,
            JobsBoardTo,
            JobsBoardBuy,
            JobsBoardNoPast,
            FirstJobPickCardBody,
            HqFreePreview,
            CityLockedJobs,
            HqOther,
            HqFreeTitle,
            HqDoneBodyBonus,
            SetupTitle,
            SetupBody,
            SetupHint,
            SetupSuggestion,
            SetupSuggestionB,
            SetupSuggestionC,
            SetupSuggestionD,
            SetupSuggestionE,
            SetupSuggestionF,
            SetupContinue,
            SetupBusy,
            SetupFailedTitle,
            SetupFailed,
            SetupRetry,
            SetupWaitTitle,
            SetupWaitBody,
            SetupWaitConnect,
            SetupWaitFleet,
            SetupWaitFacility,
            SetupWaitCities,
            ConnectionTitle,
            ConnectionBody,
            ConnectionOfflineTitle,
            ConnectionOfflineBody,
            ConnectionTrying,
            HelpTitle,
            HelpBody,
            HelpPlayer,
            HelpCopy,
            HelpCopied,
            HelpWrite,
            HelpPrivacy,
            KeepCompanyBody,
            SetupNameTooShort,
            SetupNameTooLong,
            SetupNameInvalidCharacters,
            SetupNameBlocked,
            RenameOpen,
            RenameTitle,
            RenameFree,
            RenamePaid,
            RenameLater,
            RenamePrice,
            RenameCancel,
            RenameBusy,
            RenameFailed,
            TeamGiftTitle,
            TeamGiftBody,
            TeamGiftTake,
            TeamGiftFailed,
        };

        public readonly struct Line
        {
            public readonly string Key;
            public readonly string English;
            public readonly string Turkish;
            public readonly string German;

            public Line(string key, string english, string turkish, string german)
            {
                Key = key;
                English = english;
                Turkish = turkish;
                German = german;
            }
        }

        public static readonly Line[] Lines =
        {
            new Line(TitleFleet, "Fleet", "Filo", "Flotte"),
            new Line(TitleJobs, "Jobs", "İşler", "Aufträge"),
            new Line(TitleWarehouses, "Facility", "Tesis", "Anlage"),
            new Line(TitleRoad, "Road", "Karayolu", "Straße"),
            new Line(BodyFleet, "No live fleet data connection.", "Canlı filo verisi bağlantısı yok.", "Keine Live-Fuhrparkverbindung."),
            new Line(BodyJobs, "No live contracts connection.", "Canlı sözleşme bağlantısı yok.", "Keine Live-Auftragsverbindung."),
            new Line(BodyWarehouses, "No live warehouse connection.", "Canlı depo bağlantısı yok.", "Keine Live-Lagerverbindung."),
            new Line(BodyRoad, "No live delivery connection.", "Canlı teslimat bağlantısı yok.", "Keine Live-Lieferverbindung."),
            new Line(Expand, "Expand", "Genişlet", "Erweitern"),
            new Line(Collapse, "Compact", "Daralt", "Kompakt"),
            new Line(Switch, "Modules", "Modüller", "Module"),
            new Line(StripLoading, "Checking operations…", "Operasyonlar kontrol ediliyor…", "Operationen werden geprüft…"),
            new Line(StripError, "Operations could not be loaded.", "Operasyonlar yüklenemedi.", "Operationen konnten nicht geladen werden."),
            new Line(StripIdle, "No active operations.", "Aktif operasyon yok.", "Keine aktiven Operationen."),
            new Line(StripSingle, "One active operation.", "Bir aktif operasyon.", "Eine aktive Operation."),
            new Line(StripMultiple, "Several active operations.", "Birden fazla aktif operasyon.", "Mehrere aktive Operationen."),
            new Line(StripTrucks, "Trucks on the road: {0}", "{0} tır yolda", "Lkw unterwegs: {0}"),
            new Line(FleetLoading, "Loading fleet…", "Filo yükleniyor…", "Flotte wird geladen…"),
            new Line(FleetEmpty, "No vehicles in this fleet.", "Bu filoda araç yok.", "Keine Fahrzeuge in dieser Flotte."),
            new Line(FleetError, "Fleet data could not be loaded.", "Filo verisi yüklenemedi.", "Filodaten konnten nicht geladen werden."),
            new Line(FleetReady, "Owned trucks and drivers are listed.", "Sahip olunan tır ve şoförler listeleniyor.", "Eigene Lkw und Fahrer sind aufgeführt."),
            new Line(FleetAvailable, "Available", "Müsait", "Verfügbar"),
            new Line(FleetBusy, "On assignment", "Görevde", "Im Einsatz"),
            new Line(FleetOutOfService, "Out of service", "Hizmet dışı", "Außer Betrieb"),
            new Line(FleetUnknown, "Unknown", "Bilinmiyor", "Unbekannt"),
            new Line(FleetKindTruck, "Truck", "Tır", "Lkw"),
            new Line(FleetKindDriver, "Driver", "Şoför", "Fahrer"),
            new Line(FleetKindTrailer, "Trailer", "Dorse", "Anhänger"),
            new Line(FleetAssigned, "Currently assigned", "Şu an görevde", "Derzeit zugewiesen"),
            new Line(FleetUnassigned, "No current assignment", "Aktif görev yok", "Keine aktuelle Zuweisung"),
            new Line(FleetCapacity, "Capacity", "Kapasite", "Kapazität"),
            new Line(FleetLocationUnknown, "Location unknown", "Konum bilinmiyor", "Standort unbekannt"),
            new Line(FleetLocationRoad, "On the road", "Yolda", "Unterwegs"),
            new Line(FleetLocationCity, "City location on file", "Kayıtlı şehir konumu", "Stadtstandort bekannt"),
            new Line(FleetLocationGps, "Reported vehicle position", "Bildirilen araç konumu", "Gemeldete Fahrzeugposition"),
            new Line(FleetShowCity, "Show city", "Şehri göster", "Stadt zeigen"),
            new Line(FleetShowGps, "Show position", "Konumu göster", "Position zeigen"),
            new Line(FleetBack, "Fleet list", "Filo listesi", "Fuhrparkliste"),
            new Line(JobsLoading, "Loading contracts…", "Sözleşmeler yükleniyor…", "Aufträge werden geladen…"),
            new Line(JobsEmpty, "No jobs right now.", "Şu an iş yok.", "Gerade keine Aufträge."),
            new Line(JobsNext, "New jobs in {0}", "Yeni işler {0} sonra", "Neue Aufträge in {0}"),
            new Line(JobsNextSoon, "New jobs any moment", "Yeni işler birazdan", "Gleich neue Aufträge"),
            new Line(JobsError, "Contract data could not be loaded.", "Sözleşme verisi yüklenemedi.", "Auftragsdaten konnten nicht geladen werden."),
            new Line(JobsReady, "Contract snapshot loaded.", "Sözleşme özeti yüklendi.", "Auftragsstand geladen."),
            new Line(JobsCategoryEmpty, "No contracts in this category.", "Bu kategoride sözleşme yok.", "Keine Aufträge in dieser Kategorie."),
            new Line(JobsAvailable, "Available", "Açık", "Verfügbar"),
            new Line(JobsActive, "Active", "Aktif", "Aktiv"),
            new Line(JobsHistory, "History", "Geçmiş", "Verlauf"),
            new Line(JobsOffered, "Offered", "Teklif", "Angeboten"),
            new Line(JobsAccepted, "Accepted", "Kabul", "Angenommen"),
            new Line(JobsInProgress, "In progress", "Devam ediyor", "In Bearbeitung"),
            new Line(JobsCompleted, "Completed", "Tamamlandı", "Abgeschlossen"),
            new Line(JobsFailed, "Failed", "Başarısız", "Fehlgeschlagen"),
            new Line(JobsUnknown, "Unknown status", "Bilinmeyen durum", "Unbekannter Status"),
            new Line(JobsExpired, "Offer expired", "Teklif süresi doldu", "Angebot abgelaufen"),
            new Line(JobsCargo, "Cargo", "Yük", "Fracht"),
            new Line(JobsCargoUnknown, "Unknown cargo", "Bilinmeyen yük", "Unbekannte Fracht"),
            new Line(JobsCargoGeneralFreight, "General Freight", "Genel Yük", "Stückgut"),
            new Line(JobsCargoGeneral, "General cargo", "Genel yük", "Stückgut"),
            new Line(JobsCargoTextiles, "Textiles", "Tekstil", "Textilien"),
            new Line(JobsCargoMachinery, "Machine parts", "Makine parçası", "Maschinenteile"),
            new Line(JobsCargoBuilding, "Building materials", "Yapı malzemesi", "Baustoffe"),
            new Line(JobsCargoFurniture, "Furniture", "Mobilya", "Möbel"),
            new Line(JobsCargoFrozenFood, "Frozen food", "Dondurulmuş gıda", "Tiefkühlkost"),
            new Line(JobsCargoFreshProduce, "Fresh produce", "Taze meyve-sebze", "Frisches Obst und Gemüse"),
            new Line(JobsCargoDairy, "Dairy", "Süt ürünleri", "Milchprodukte"),
            new Line(JobsCargoPharma, "Medicines", "İlaç", "Arzneimittel"),
            new Line(JobsCargoDryFood, "Dry food", "Kuru gıda", "Trockenware"),
            new Line(JobsStatusField, "Status", "Durum", "Status"),
            new Line(JobsReward, "Reward", "Ödül", "Prämie"),
            new Line(JobsRewardUnavailable, "Reward is not in this snapshot.", "Ödül bu özette yok.", "Prämie ist in diesem Stand nicht enthalten."),
            new Line(JobsVehicle, "Assigned vehicle", "Atanan araç", "Zugewiesenes Fahrzeug"),
            new Line(JobsRequirements, "Requirements", "Gereksinimler", "Anforderungen"),
            new Line(JobsDeliveryActive, "Delivery active", "Teslimat aktif", "Lieferung aktiv"),
            new Line(JobsDeliveryCompleted, "Delivery completed", "Teslimat tamamlandı", "Lieferung abgeschlossen"),
            new Line(JobsOriginUnknown, "Origin unknown", "Kalkış bilinmiyor", "Startort unbekannt"),
            new Line(JobsDestinationUnknown, "Destination unknown", "Varış bilinmiyor", "Zielort unbekannt"),
            new Line(JobsShowOrigin, "Show origin", "Kalkışı göster", "Startort zeigen"),
            new Line(JobsShowDestination, "Show destination", "Varışı göster", "Zielort zeigen"),
            new Line(JobsBack, "Contract list", "Sözleşme listesi", "Auftragsliste"),
            new Line(JobsCloseDetail, "Close details", "Detayı kapat", "Details schließen"),
            new Line(JobsAccept, "Accept", "Kabul Et", "Annehmen"),
            new Line(JobsAcceptBusy, "Accepting contract…", "Sözleşme kabul ediliyor…", "Auftrag wird angenommen…"),
            new Line(JobsAcceptUncertain, "Acceptance result is not confirmed.", "Kabul sonucu doğrulanmadı.", "Annahmeergebnis ist unbestätigt."),
            new Line(JobsAcceptUnavailable, "This contract cannot be accepted now.", "Bu sözleşme şu an kabul edilemez.", "Dieser Auftrag kann jetzt nicht angenommen werden."),
            new Line(JobsAcceptUnauthenticated, "Sign in is required to accept.", "Kabul için oturum gerekli.", "Zum Annehmen ist eine Anmeldung nötig."),
            new Line(JobsAcceptDenied, "Acceptance is not allowed.", "Kabul izni yok.", "Annahme ist nicht erlaubt."),
            new Line(JobsAcceptInvalid, "This accept request is not valid.", "Bu kabul isteği geçerli değil.", "Diese Annahmeanfrage ist ungültig."),
            new Line(JobsAcceptConflict, "This accept request already exists.", "Bu kabul isteği zaten var.", "Diese Annahmeanfrage existiert bereits."),
            new Line(JobsAcceptExpired, "This offer is no longer available.", "Bu teklif artık geçerli değil.", "Dieses Angebot ist nicht mehr verfügbar."),
            new Line(JobsAcceptNotOffered, "This contract cannot be accepted.", "Bu sözleşme kabul edilemez.", "Dieser Auftrag kann nicht angenommen werden."),
            new Line(JobsAcceptIneligible, "Fleet is not eligible for this contract.", "Filo bu sözleşme için uygun değil.", "Die Flotte ist für diesen Auftrag nicht geeignet."),
            new Line(JobsAcceptQuota, "No more contracts can be accepted now.", "Şu an başka sözleşme kabul edilemez.", "Es können jetzt keine weiteren Aufträge angenommen werden."),
            new Line(JobsAcceptDone, "Contract accepted.", "Sözleşme kabul edildi.", "Auftrag angenommen."),
            new Line(JobsEquipment, "Equipment", "Ekipman", "Ausrüstung"),
            new Line(JobsEquipmentAvailable, "Available", "Müsait", "Verfügbar"),
            new Line(JobsEquipmentUnavailable, "Unavailable", "Müsait değil", "Nicht verfügbar"),
            new Line(JobsEquipmentMissing, "Not in this fleet", "Bu filoda yok", "Nicht in dieser Flotte"),
            new Line(JobsEquipmentAssigned, "On assignment", "Görevde", "Im Einsatz"),
            new Line(JobsEquipmentMismatch, "Type mismatch", "Tür uyuşmuyor", "Typ stimmt nicht"),
            new Line(JobsEquipmentSelect, "Select", "Seç", "Wählen"),
            new Line(JobsEquipmentSelected, "Selected", "Seçildi", "Gewählt"),
            new Line(JobsEquipmentOnRoad, "On the road", "Yolda", "Unterwegs"),
            new Line(JobsEquipmentUnsuited, "Not suitable for this job", "Bu işe uygun değil", "Für diesen Auftrag nicht geeignet"),
            new Line(JobsNoFreeTruck, "You have no free truck.", "Boşta tırın yok.", "Du hast keinen freien Lkw."),
            new Line(JobsNoFreeDriver, "You have no free driver.", "Boşta şoförün yok.", "Du hast keinen freien Fahrer."),
            new Line(JobsEquipmentBusy, "That truck or driver is on another job. Pick another one.", "Bu tır ya da şoför başka işte. Başkasını seç.", "Dieser Lkw oder Fahrer ist auf einem anderen Auftrag. Wähle einen anderen."),
            new Line(WarehousesLoading, "Loading warehouses…", "Depolar yükleniyor…", "Lager werden geladen…"),
            new Line(WarehousesEmpty, "You have no warehouse yet.", "Henüz depon yok.", "Du hast noch kein Lager."),
            new Line(WarehousesError, "Warehouse data could not be loaded.", "Depo verisi yüklenemedi.", "Lagerdaten konnten nicht geladen werden."),
            new Line(WarehousesReady, "Warehouse snapshot loaded.", "Depo özeti yüklendi.", "Lagerstand geladen."),
            new Line(WarehousesOperational, "Operational", "Çalışır", "Betriebsbereit"),
            new Line(WarehousesOutOfService, "Out of service", "Hizmet dışı", "Außer Betrieb"),
            new Line(WarehousesUnknown, "Unknown status", "Bilinmeyen durum", "Unbekannter Status"),
            new Line(WarehousesOwned, "Owned warehouse", "Sahip olunan depo", "Eigenes Lager"),
            new Line(WarehousesCapacity, "Capacity", "Kapasite", "Kapazität"),
            new Line(WarehousesUsedUnknown, "Used capacity unavailable", "Kullanılan kapasite yok", "Belegte Kapazität unbekannt"),
            new Line(WarehousesLocation, "Location", "Konum", "Standort"),
            new Line(WarehousesCityUnknown, "City unknown", "Şehir bilinmiyor", "Stadt unbekannt"),
            new Line(WarehousesLevel, "Level", "Seviye", "Stufe"),
            new Line(WarehousesType, "Type", "Tür", "Typ"),
            new Line(WarehousesShowCity, "Show city", "Şehri göster", "Stadt zeigen"),
            new Line(WarehousesShowPosition, "Show position", "Konumu göster", "Position zeigen"),
            new Line(WarehousesBack, "Warehouse list", "Depo listesi", "Lagerliste"),
            new Line(RoadLoading, "Loading deliveries…", "Teslimatlar yükleniyor…", "Lieferungen werden geladen…"),
            new Line(RoadEmpty, "No active road deliveries.", "Aktif karayolu teslimatı yok.", "Keine aktiven Straßenlieferungen."),
            new Line(RoadError, "Delivery data could not be loaded.", "Teslimat verisi yüklenemedi.", "Lieferdaten konnten nicht geladen werden."),
            new Line(RoadReady, "Active road deliveries.", "Aktif karayolu teslimatları.", "Aktive Straßenlieferungen."),
            new Line(RoadActive, "Active", "Aktif", "Aktiv"),
            new Line(RoadUnknown, "Unknown delivery status", "Bilinmeyen teslimat durumu", "Unbekannter Lieferstatus"),
            new Line(RoadTruckUnknown, "Truck unknown", "Tır bilinmiyor", "Lkw unbekannt"),
            new Line(RoadArrivalUnknown, "Arrival time not provided", "Varış zamanı yok", "Ankunftszeit nicht angegeben"),
            new Line(RoadShowOrigin, "Show origin", "Kalkışı göster", "Start zeigen"),
            new Line(RoadShowDestination, "Show destination", "Varışı göster", "Ziel zeigen"),
            new Line(RoadBack, "Delivery list", "Teslimat listesi", "Lieferliste"),
            new Line(HudLevel, "Level", "Seviye", "Stufe"),
            new Line(HudXp, "XP", "XP", "XP"),
            new Line(HudLevelShort, "Lv", "Sv", "St."),
            new Line(HudReputation, "Reputation", "İtibar", "Ruf"),
            new Line(HudUnavailable, "Unavailable", "Kullanılamıyor", "Nicht verfügbar"),
            new Line(HudLoading, "Loading…", "Yükleniyor…", "Wird geladen…"),
            new Line(HudGold, "Gold", "Altın", "Gold"),
            new Line(FacilityRampTitle, "Ramp", "Rampa", "Rampe"),
            new Line(FacilityRampFree, "Free", "Boş", "Frei"),
            new Line(FacilityRampArriving, "Arriving", "Geliyor", "Fährt an"),
            new Line(FacilityRampLoading, "Loading", "Yükleniyor", "Wird beladen"),
            new Line(FacilityRampDeparting, "Departing", "Ayrılıyor", "Fährt ab"),
            new Line(FacilityShipmentTitle, "At the ramp", "Rampadaki yük", "An der Rampe"),
            new Line(FacilityShipmentNone, "Ramps are empty", "Rampalar boş", "Rampen sind leer"),
            new Line(FacilityShipmentContract, "Contract", "Sözleşme", "Auftrag"),
            new Line(FacilityShipmentCargo, "Cargo", "Kargo", "Fracht"),
            new Line(FacilityShipmentDestination, "Destination", "Varış", "Ziel"),
            new Line(FacilityShipmentAmount, "Amount", "Miktar", "Menge"),
            new Line(FacilityShipmentUnits, "units", "birim", "Einheiten"),
            new Line(FacilityDemo, "Demo", "Demo", "Demo"),
            new Line(FacilityGaugeLoading, "R{0} · {1}", "R{0} · {1}", "R{0} · {1}"),
            new Line(FacilityGaugeDocking, "R{0} · Docking", "R{0} · Yanaşıyor", "R{0} · Andocken"),
            new Line(FacilityGaugeFree, "R{0} · Free", "R{0} · Boş", "R{0} · Frei"),
            new Line(FacilityGaugeWaiting, "R{0} · Ready", "R{0} · Hazır", "R{0} · Bereit"),
            new Line(FacilityConstructionLabel, "{0} · {1}", "{0} · {1}", "{0} · {1}"),
            new Line(FacilityConstructionProgress, "Building · {0}", "İnşaat · {0}", "Bau · {0}"),
            new Line(FacilityRampsTitle, "Ramps · {0}", "Rampalar · {0}", "Rampen · {0}"),
            new Line(FacilityRampsLoading, "{0} loading", "{0} yükleniyor", "{0} in Beladung"),
            new Line(FacilityRampsDocking, "{0} docking", "{0} yanaşıyor", "{0} beim Andocken"),
            new Line(FacilityRampsFree, "{0} free", "{0} boş", "{0} frei"),
            new Line(FacilityRampsWaiting, "{0} ready", "{0} hazır", "{0} bereit"),
            new Line(FacilityInfoRamp, "Ramp {0}", "Rampa {0}", "Rampe {0}"),
            new Line(FacilityInfoPlace, "Ramp place {0}", "Rampa yeri {0}", "Rampenplatz {0}"),
            new Line(FacilityInfoBuilding, "Warehouse", "Depo binası", "Lagerhalle"),
            new Line(FacilityInfoDocking, "Truck is docking", "Tır yanaşıyor", "Lkw dockt an"),
            new Line(FacilityInfoHurry, "Faster", "Hızlandır", "Schneller"),
            new Line(FacilityInfoHurryNote, "The ramp is free sooner.", "Rampa daha erken boşalır.", "Die Rampe wird früher frei."),
            new Line(FacilityInfoFreeNote, "No truck at this ramp right now.", "Şu an bu rampada tır yok.", "An dieser Rampe steht gerade kein Lkw."),
            new Line(FacilityInfoWaiting, "Your truck is waiting for you", "Tırın seni bekliyor", "Dein Lkw wartet auf dich"),
            new Line(FacilityInfoWaitingNote, "Find it a job and it leaves from here.", "Ona bir iş bul, buradan yola çıksın.", "Gib ihm einen Auftrag."),
            new Line(FacilityInfoLater, "Ramp {0} is built first.", "Önce {0}. rampa yapılır.", "Zuerst wird Rampe {0} gebaut."),
            new Line(FacilityInfoPrice, "Price", "Fiyat", "Preis"),
            new Line(FacilityInfoTime, "Build time", "İnşaat süresi", "Bauzeit"),
            new Line(FacilityInfoLevel, "Company level needed", "Gereken şirket seviyesi", "Nötige Firmenstufe"),
            new Line(FacilityInfoGain, "Adds", "Kazandırır", "Bringt"),
            new Line(FacilityInfoBonusNote, "Bonus only for loads leaving your HQ city", "Yalnız merkez şehrinden çıkan yüklerde", "Bonus nur für Fracht ab deinem Hauptsitz"),
            new Line(FacilityGrowthNext, "Next: {0} · {1} deliveries", "Sıradaki: {0} · {1} teslimat", "Nächstes: {0} · {1} Lieferungen"),
            new Line(FacilityGrowthOpened, "Your facility grew: {0}", "Tesisin gelişti: {0}", "Dein Standort wächst: {0}"),
            new Line(FacilityGrowthFlag, "Flag", "Bayrak", "Fahne"),
            new Line(FacilityGrowthGarden, "Garden", "Bahçe", "Garten"),
            new Line(FacilityGrowthEntrance, "Lit entrance", "Işıklı giriş", "Lichttor"),
            new Line(FacilityGrowthRestCorner, "Rest corner", "Dinlenme köşesi", "Pausenecke"),
            new Line(FacilityGrowthSolar, "Solar panels", "Güneş panelleri", "Solardach"),
            new Line(FleetDutyActive, "Active", "Aktif", "Aktiv"),
            new Line(FleetDutyOnDelivery, "On delivery", "Sevkiyatta", "Unterwegs"),
            new Line(FleetDutyMaintenance, "In maintenance", "Bakımda", "In Wartung"),
            new Line(FleetDutyIdle, "Idle", "Boşta", "Frei"),
            new Line(FleetDriver, "Driver", "Şoför", "Fahrer"),
            new Line(FleetDriverNone, "No driver assigned", "Atanmış şoför yok", "Kein Fahrer zugewiesen"),
            new Line(FleetOperation, "Current operation", "Mevcut operasyon", "Aktueller Einsatz"),
            new Line(FleetOperationRoute, "{0} \u2192 {1}", "{0} \u2192 {1}", "{0} \u2192 {1}"),
            new Line(FleetOperationFacility, "Loading at the facility", "Tesiste yükleniyor", "Wird in der Anlage beladen"),
            new Line(FleetOperationWorkshop, "In the workshop", "Serviste", "In der Werkstatt"),
            new Line(FleetOperationNone, "No operation", "Operasyon yok", "Kein Einsatz"),
            new Line(FleetLocation, "Location", "Konum", "Standort"),
            new Line(FleetFollow, "Follow", "Takip Et", "Folgen"),
            new Line(FleetAssignDriver, "Assign driver", "Şoför ata", "Fahrer zuweisen"),
            new Line(FleetMaintenance, "Maintenance", "Bakım", "Wartung"),
            new Line(FleetActionsHold, "Driver assignment and maintenance open with live play.", "Şoför atama ve bakım canlı oyunla açılır.", "Fahrerzuweisung und Wartung kommen mit dem Live-Spiel."),
            new Line(FleetDemo, "Demo fleet: no live connection.", "Demo filo: canlı bağlantı yok.", "Demo-Flotte: keine Live-Verbindung."),
            new Line(StaffOpen, "Staff", "Personel", "Personal"),
            new Line(StaffTitle, "Staff", "Personel", "Personal"),
            new Line(StaffHeadcount, "Hired {0} / {1}", "Çalışan {0} / {1}", "Angestellt {0} / {1}"),
            new Line(StaffSalaries, "Salaries {0} per hour", "Maaşlar saatte {0}", "Gehälter {0} pro Stunde"),
            new Line(StaffHired, "Your staff", "Personelin", "Dein Personal"),
            new Line(StaffNone, "No staff yet. Hire your first worker.", "Henüz personel yok. İlk çalışanını işe al.", "Noch kein Personal. Stelle die erste Kraft ein."),
            new Line(StaffHireTitle, "Hire", "İşe al", "Einstellen"),
            new Line(StaffRoleWorker, "Warehouse worker", "Depo işçisi", "Lagerarbeiter"),
            new Line(StaffRoleOperator, "Forklift operator", "Forklift operatörü", "Staplerfahrer"),
            new Line(StaffRoleManager, "Warehouse manager", "Depo müdürü", "Lagerleiter"),
            new Line(StaffRoleCount, "{0} / {1} hired", "{0} / {1} çalışan", "{0} / {1} besetzt"),
            new Line(StaffLevel, "Level {0}", "Seviye {0}", "Stufe {0}"),
            new Line(StaffRequires, "Company level {0}", "Şirket seviyesi {0}", "Firmenstufe {0}"),
            new Line(StaffHirePrice, "Hire {0}", "İşe alım {0}", "Einstellung {0}"),
            new Line(StaffSalary, "{0} per hour", "Saatte {0}", "{0} pro Stunde"),
            new Line(StaffEffectPrep, "Preparation: {0} loads per hour", "Hazırlık: saatte {0} yük", "Vorbereitung: {0} Ladungen/Std."),
            new Line(StaffEffectRamp, "Loading: {0} loads per hour", "Yükleme: saatte {0} yük", "Beladung: {0} Ladungen/Std."),
            new Line(StaffEffectManager, "Longer offline earnings", "Çevrimdışı kazanç süresi uzar", "Längere Offline-Einnahmen"),
            new Line(StaffHire, "Hire", "İşe al", "Einstellen"),
            new Line(StaffFire, "Dismiss", "Çıkar", "Entlassen"),
            new Line(StaffBlockedLocked, "Locked", "Kilitli", "Gesperrt"),
            new Line(StaffBlockedLimit, "Limit reached", "Sınır doldu", "Limit erreicht"),
            new Line(StaffBlockedFunds, "Not enough LGC", "LGC yetersiz", "Zu wenig LGC"),
            new Line(StaffUnlocks, "Unlocks at company level {0}", "Şirket seviyesi {0} olunca açılır", "Ab Firmenstufe {0}"),
            new Line(StaffUnavailable, "Staff details can't be loaded right now.", "Personel bilgisi şu an alınamıyor.", "Personaldaten sind gerade nicht abrufbar."),
            new Line(StaffFireConfirmTitle, "Dismiss {0}?", "{0} işten çıkarılsın mı?", "{0} entlassen?"),
            new Line(StaffFireConfirmBody, "This cannot be undone.", "Bu işlem geri alınamaz.", "Das lässt sich nicht rückgängig machen."),
            new Line(StaffFireConfirmKeep, "Keep", "Vazgeç", "Behalten"),
            new Line(StaffLimitHint, "More ramps and a cold room raise the limits.", "Ek rampa ve soğuk oda sınırları artırır.", "Mehr Rampen und ein Kühlraum erhöhen die Grenzen."),
            new Line(StaffHold, "Hiring and dismissal open with live play.", "İşe alım ve çıkarma canlı oyunla açılır.", "Einstellen und Entlassen kommen mit dem Live-Spiel."),
            new Line(StaffBusy, "Sending\u2026", "Gönderiliyor\u2026", "Wird gesendet\u2026"),
            new Line(StaffDone, "Staff updated.", "Personel güncellendi.", "Personal aktualisiert."),
            new Line(OfflineTitle, "Your facility earned", "Tesisin çalıştı", "Dein Betrieb hat gearbeitet"),
            new Line(OfflineGross, "Gross income", "Brüt gelir", "Bruttoeinnahmen"),
            new Line(OfflineSalaries, "Salaries", "Maaşlar", "Gehälter"),
            new Line(OfflinePending, "Saved before", "Önceden biriken", "Zuvor angesammelt"),
            new Line(OfflineSince, "Since last collection", "Son toplamadan beri", "Seit der letzten Abholung"),
            new Line(OfflineLimit, "Time limit", "Süre sınırı", "Zeitlimit"),
            new Line(OfflineFull, "Time is up.", "Süre doldu.", "Die Zeit ist voll."),
            new Line(OfflineFullManager, "Time is up. A warehouse manager extends it.", "Süre doldu. Depo müdürü süreyi uzatır.", "Die Zeit ist voll. Ein Lagerleiter verlängert sie."),
            new Line(OfflineCollect, "Collect", "Topla", "Abholen"),
            new Line(OfflineCollected, "Collected", "Toplandı", "Abgeholt"),
            new Line(OfflineLater, "Later", "Sonra", "Später"),
            new Line(OfflineOpen, "Saved earnings", "Biriken kazanç", "Angesparte Einnahmen"),
            new Line(OfflineNoStaff, "Hire staff and start earning", "Personel al, tesisin kazanmaya başlasın", "Stelle Personal ein und verdiene"),
            new Line(StaffLoading, "Loading staff…", "Personel yükleniyor…", "Personal wird geladen…"),
            new Line(GoalLabel, "Next goal", "Sonraki hedef", "Nächstes Ziel"),
            new Line(GoalFirstDelivery, "Make your first delivery", "İlk teslimatını yap", "Erste Lieferung abschließen"),
            new Line(GoalFirstStaff, "Hire your first staff", "İlk personelini işe al", "Erstes Personal einstellen"),
            new Line(GoalTruck, "Buy truck {0}", "{0}. tırını al", "{0}. Lkw kaufen"),
            new Line(GoalFirstRamp, "Build your first extra ramp", "İlk ek rampayı kur", "Erste Zusatzrampe bauen"),
            new Line(GoalRamp, "Build ramp {0}", "{0}. rampayı kur", "{0}. Rampe bauen"),
            new Line(GoalCity, "Open {0}", "Şehri aç: {0}", "{0} öffnen"),
            new Line(GoalColdRoom, "Build the cold room", "Soğuk odayı kur", "Kühlraum bauen"),
            new Line(GoalLevel, "Reach level {0}", "Seviye {0} ulaş", "Stufe {0} erreichen"),
            new Line(GoalNextLevel, "Next level: {0}", "Sıradaki seviye: {0}", "Nächste Stufe: {0}"),
            new Line(GoalGift, "Level {0}: a free truck", "Seviye {0}: hediye tır", "Stufe {0}: Gratis-Lkw"),
            new Line(GoalXp, "{0} / {1} XP", "{0} / {1} XP", "{0} / {1} XP"),
            new Line(GoalBuilding, "Under construction", "Yapımı sürüyor", "Im Bau"),
            new Line(GoalDaily, "Your daily reward is ready", "Günlük ödülün hazır", "Tagesbelohnung ist bereit"),
            new Line(GoalQuest, "A quest reward is ready", "Görev ödülün hazır", "Aufgabenlohn ist bereit"),
            new Line(GoalDone, "Goal reached", "Hedef tamamlandı", "Ziel erreicht"),
            new Line(FounderTitle, "Welcome back, Founder!", "Tekrar hoş geldin, Kurucu!", "Willkommen zurück, Gründer!"),
            new Line(FounderBody, "LogistiCore has been rebuilt, so everyone starts fresh. As one of our first players, you get {0} and the Founder badge.", "LogistiCore baştan yapıldı, bu yüzden herkes sıfırdan başlıyor. İlk oyuncularımızdan olduğun için {0} ve Kurucu rozeti senin.", "LogistiCore wurde neu gebaut, deshalb fangen alle von vorn an. Als Dank an unsere ersten Spieler bekommst du {0} und das Gründer-Abzeichen."),
            new Line(FounderGold, "Gold opens locked cities.", "Altınla kilitli şehir açarsın.", "Mit Gold schaltest du gesperrte Städte frei."),
            new Line(FounderStart, "Start", "Başla", "Los geht's"),
            new Line(FounderBadge, "Founder", "Kurucu", "Gründer"),
            new Line(CompanyLeaderboardNotice, "The weekly leaderboard returns soon with a new season.", "Haftalık sıralama yeni sezonla yakında dönüyor.", "Die Wochenrangliste kehrt bald mit einer neuen Saison zurück."),
            new Line(CompanyScoreTotal, "Company Score", "Şirket Puanı", "Firmenpunkte"),
            new Line(CompanyScoreWeekly, "This week", "Bu hafta", "Diese Woche"),
            new Line(CompanyDaily, "Daily rewards", "Günlük ödüller", "Tägliche Belohnungen"),
            new Line(CompanyDailyReady, "{0} ready to collect", "{0} ödül seni bekliyor", "{0} abholbereit"),
            new Line(CompanyLevel, "Level {0}", "Seviye {0}", "Stufe {0}"),
            new Line(CompanyXp, "{0} XP", "{0} XP", "{0} XP"),
            new Line(CompanyHq, "Headquarters", "Merkez", "Hauptsitz"),
            new Line(CompanyFounded, "Founded", "Kuruluş", "Gegründet"),
            new Line(CompanyError, "Company data couldn't be loaded.", "Şirket verisi alınamadı.", "Firmendaten konnten nicht geladen werden."),
            new Line(DailyTitle, "Daily rewards", "Günlük ödüller", "Tägliche Belohnungen"),
            new Line(DailyLoginTitle, "Login reward", "Giriş ödülü", "Login-Belohnung"),
            new Line(DailyLoginDay, "Day {0}", "{0}. gün", "Tag {0}"),
            new Line(DailyLoginToday, "Today", "Bugün", "Heute"),
            new Line(DailyLoginStreak, "Streak: day {0} of {1}", "Seri: {1} günün {0}. günü", "Serie: Tag {0} von {1}"),
            new Line(DailyLoginStreakNone, "Claim today to start a streak", "Seriyi başlatmak için bugün al", "Hol sie heute ab, um eine Serie zu starten"),
            new Line(DailyLoginClaim, "Claim {0}", "{0} al", "{0} abholen"),
            new Line(DailyLoginClaimed, "Claimed today. Come back tomorrow.", "Bugün alındı. Yarın tekrar gel.", "Heute abgeholt. Komm morgen wieder."),
            new Line(DailyLoginTomorrow, "Tomorrow {0}", "Yarın {0}", "Morgen {0}"),
            new Line(DailyQuestsTitle, "Daily quests", "Günlük görevler", "Tägliche Aufgaben"),
            new Line(DailyReset, "New day in {0}", "Yeni gün {0} sonra", "Neuer Tag in {0}"),
            new Line(DailyProgress, "{0}/{1}", "{0}/{1}", "{0}/{1}"),
            new Line(DailyRewardXp, "+{0} XP", "+{0} XP", "+{0} EP"),
            new Line(DailyClaim, "Claim", "Al", "Abholen"),
            new Line(DailyClaimed, "Claimed", "Alındı", "Abgeholt"),
            new Line(DailyInProgress, "In progress", "Sürüyor", "Läuft"),
            new Line(DailyEasy, "Easy", "Kolay", "Leicht"),
            new Line(DailyMedium, "Medium", "Orta", "Mittel"),
            new Line(DailyHard, "Hard", "Zor", "Schwer"),
            new Line(DailyQuestDelivery, "Complete deliveries", "Teslimat yap", "Lieferungen abschließen"),
            new Line(DailyQuestDeliveryLong, "Complete deliveries of {0} km or more", "{0} km ve üzeri teslimat yap", "Lieferungen ab {0} km abschließen"),
            new Line(DailyQuestCity, "Deliver to or from {0}", "{0} çıkışlı ya da varışlı teslimat yap", "Liefere von oder nach {0}"),
            new Line(DailyQuestBuild, "Finish a construction", "Bir inşaatı tamamla", "Schließe einen Bau ab"),
            new Line(DailyQuestStaff, "Hire staff", "Personel işe al", "Stelle Personal ein"),
            new Line(DailyQuestFleet, "Grow your fleet", "Filonu büyüt", "Vergrößere deine Flotte"),
            new Line(DailyQuestOther, "Daily quest", "Günlük görev", "Tagesaufgabe"),
            new Line(DailyLoading, "Loading daily rewards\u2026", "Günlük ödüller yükleniyor\u2026", "Tägliche Belohnungen werden geladen\u2026"),
            new Line(DailyUnavailable, "Daily rewards are not available yet.", "Günlük ödüller henüz hazır değil.", "Tägliche Belohnungen sind noch nicht verfügbar."),
            new Line(DailyLoadError, "Daily rewards could not be loaded.", "Günlük ödüller yüklenemedi.", "Tägliche Belohnungen konnten nicht geladen werden."),
            new Line(DailyBusy, "Sending\u2026", "Gönderiliyor\u2026", "Wird gesendet\u2026"),
            new Line(DailyDone, "Reward claimed.", "Ödül alındı.", "Belohnung abgeholt."),
            new Line(ErrorDailyQuestsNotReady, "Daily quests aren't ready yet.", "Günlük görevler henüz hazır değil.", "Tägliche Aufgaben sind noch nicht bereit."),
            new Line(ErrorQuestNotComplete, "This quest isn't complete yet.", "Bu görev henüz tamamlanmadı.", "Diese Aufgabe ist noch nicht erledigt."),
            new Line(ErrorQuestAlreadyClaimed, "You've already claimed this reward.", "Bu ödülü zaten aldın.", "Du hast diese Belohnung schon abgeholt."),
            new Line(ErrorQuestExpired, "A new day started. Refresh and try again.", "Yeni gün başladı. Yenileyip tekrar dene.", "Ein neuer Tag hat begonnen. Aktualisiere und versuche es erneut."),
            new Line(ErrorLoginRewardClaimed, "You've already claimed today's login reward.", "Bugünün giriş ödülünü zaten aldın.", "Du hast die heutige Login-Belohnung schon abgeholt."),
            new Line(DailyUncertain, "The claim wasn't confirmed. Check again before retrying.", "Ödül alma doğrulanmadı. Tekrar denemeden önce kontrol et.", "Die Abholung ist unbestätigt. Prüfe es, bevor du es erneut versuchst."),
            new Line(FacilityCargoElectronics, "Electronics", "Elektronik", "Elektronik"),
            new Line(FacilityCargoFood, "Food", "Gıda", "Lebensmittel"),
            new Line(FacilityCargoMachinery, "Machinery", "Makine", "Maschinen"),
            new Line(BuildOpen, "Build", "İnşa", "Bauen"),
            new Line(BuildTitle, "Build", "İnşa et", "Bauen"),
            new Line(BuildStructureExtraRamp, "Extra ramp", "Ek rampa", "Zusätzliche Rampe"),
            new Line(BuildStructureColdRoom, "Cold room", "Soğuk oda", "Kühlraum"),
            new Line(BuildTime, "Time {0}", "Süre {0}", "Dauer {0}"),
            new Line(BuildEffectLoadingDocks, "+{0} ramp", "+{0} rampa", "+{0} Rampe"),
            new Line(BuildEffectRampLoadsPerHour, "Loads per hour +{0}", "Saatlik yükleme +{0}", "Ladungen pro Stunde +{0}"),
            new Line(BuildEffectQueueSlots, "+{0} waiting spot", "+{0} bekleme yeri", "+{0} Warteplatz"),
            new Line(BuildEffectArrivalPerHour, "Arrivals per hour +{0}", "Saatlik varış +{0}", "Ankünfte pro Stunde +{0}"),
            new Line(BuildEffectStorageUnits, "Storage +{0} units", "Depolama +{0} birim", "Lager +{0} Einheiten"),
            new Line(BuildEffectFeePerLoadBonus, "Fee per load +{0}", "Yükleme ücreti +{0}", "Ladegebühr +{0}"),
            new Line(BuildEffectColdRoom, "Cold room", "Soğuk oda", "Kühlraum"),
            new Line(BuildDepotBonus, "Warehouse bonus {0}", "Depo bonusu {0}", "Lagerbonus {0}"),
            new Line(BuildDepotBonusCold, "Cold cargo bonus {0}", "Soğuk yük bonusu {0}", "Kühlfracht-Bonus {0}"),
            new Line(BuildDepotBonusNote, "The bonus applies only to loads leaving your headquarters city.", "Bonus yalnız merkez şehrinden çıkan yüklerde geçerli.", "Der Bonus gilt nur für Fracht aus der Stadt deines Hauptsitzes."),
            new Line(BuildDemo, "Demo · sample values", "Demo · örnek değerler", "Demo · Beispielwerte"),
            new Line(BuildDemoValue, "Demo value", "Demo değer", "Demowert"),
            new Line(BuildLocked, "Requires level {0}", "Seviye {0} gerekli", "Ab Stufe {0}"),
            new Line(BuildLimitReached, "Limit reached", "Sınıra ulaşıldı", "Limit erreicht"),
            new Line(BuildEmpty, "No build data yet", "Henüz inşa verisi yok", "Noch keine Baudaten"),
            new Line(BuildPlace, "Place", "Yerleştir", "Platzieren"),
            new Line(BuildCancel, "Cancel", "İptal", "Abbrechen"),
            new Line(BuildValid, "Can place here", "Buraya yerleştirilebilir", "Hier platzierbar"),
            new Line(BuildInvalid, "Can't place here", "Buraya yerleştirilemez", "Hier nicht platzierbar"),
            new Line(BuildChooseSpot, "Choose a spot", "Bir yer seç", "Platz wählen"),
            new Line(BuildRemaining, "{0} left", "{0} kaldı", "noch {0}"),
            new Line(BuildFinished, "Build complete", "İnşaat bitti", "Bau fertig"),
            new Line(BuildClaim, "Claim", "Teslim al", "Abholen"),
            new Line(BuildBusy, "Working…", "İşleniyor…", "Wird bearbeitet…"),
            new Line(BuildError, "Something went wrong. Try again.", "Bir sorun oluştu. Tekrar dene.", "Etwas ist schiefgelaufen. Versuche es erneut."),
            new Line(BuildConfirmTitle, "Cancel construction?", "İnşaat iptal edilsin mi?", "Bau abbrechen?"),
            new Line(BuildConfirmRefund, "You get {0} of the price back.", "Bedelin {0} kadarı iade edilir.", "Du erhältst {0} des Preises zurück."),
            new Line(BuildConfirmRefundAmount, "Refund: {0}", "İade: {0}", "Erstattung: {0}"),
            new Line(BuildConfirmAd, "Watch an ad: {0} back", "Reklam izle: {0} iade", "Werbung ansehen: {0} zurück"),
            new Line(BuildConfirmAdUnavailable, "Ad refunds aren't available yet.", "Reklamlı iade henüz kullanılamıyor.", "Erstattung per Werbung ist noch nicht verfügbar."),
            new Line(BuildConfirmAdRemaining, "{0} ad refunds left today", "Bugün {0} reklamlı iade hakkın kaldı", "Heute noch {0} Werbe-Erstattungen"),
            new Line(BuildConfirmKeep, "Keep building", "İnşaata devam", "Weiterbauen"),
            new Line(BuildConfirmCancel, "Cancel, {0} back", "İptal et, {0} iade", "Abbruch, {0} zurück"),
            new Line(ResultTitle, "Delivery complete", "Teslimat tamamlandı", "Lieferung abgeschlossen"),
            new Line(ResultReward, "Reward", "Ödül", "Vergütung"),
            new Line(ResultDuration, "Trip time", "Yolculuk süresi", "Fahrtzeit"),
            new Line(ResultCompanyScore, "Company Score", "Şirket Puanı", "Firmenpunkte"),
            new Line(ResultContinue, "Continue", "Devam", "Weiter"),
            new Line(ClaimArrived, "{0} arrived in {1}", "{0} {1} vardı", "{0} ist in {1} angekommen"),
            new Line(ClaimCollect, "Collect reward", "Ödülü al", "Belohnung holen"),
            new Line(ClaimWaiting, "{0} rewards waiting", "{0} ödül bekliyor", "{0} Belohnungen warten"),
            new Line(ClaimShow, "View jobs", "İşlere git", "Zu den Aufträgen"),
            new Line(ClaimLost, "No answer. Tap again; it is never paid twice.", "Yanıt gelmedi. Yeniden dokun, iki kez ödenmez.", "Keine Antwort. Tippe erneut, es wird nie doppelt gezahlt."),
            new Line(ClaimChecking, "Checking…", "Kontrol ediliyor…", "Wird geprüft…"),
            new Line(ClaimNewJob, "Find a new job", "Yeni iş bul", "Neuen Auftrag finden"),
            new Line(JobsResult, "View result", "Sonucu gör", "Ergebnis ansehen"),
            new Line(ResultNet, "Net earnings", "Net kazanç", "Nettoertrag"),
            new Line(ResultGross, "Gross reward", "Brüt ödül", "Bruttovergütung"),
            new Line(ResultFuel, "Fuel", "Yakıt", "Kraftstoff"),
            new Line(ResultDriver, "Driver", "Şoför", "Fahrer"),
            new Line(ResultMaintenance, "Maintenance", "Bakım", "Wartung"),
            new Line(ResultToll, "Tolls", "Otoyol", "Maut"),
            new Line(ResultWarehouseBonus, "Warehouse bonus", "Depo bonusu", "Lagerbonus"),
            new Line(ResultWarehouseBonusShare, "Warehouse bonus {0}", "Depo bonusu {0}", "Lagerbonus {0}"),
            new Line(ResultSpeedPremium, "Speed premium", "Hız primi", "Tempoprämie"),
            new Line(ResultSpeedPremiumShare, "Speed premium {0}", "Hız primi {0}", "Tempoprämie {0}"),
            new Line(ColdChain, "Cold cargo", "Soğuk yük", "Kühlfracht"),
            new Line(ErrorFacilityNotReady, "This facility isn't ready yet.", "Bu tesis henüz hazır değil.", "Diese Anlage ist noch nicht bereit."),
            new Line(ErrorFacilityLocked, "This facility is still locked.", "Bu tesis henüz kilitli.", "Diese Anlage ist noch gesperrt."),
            new Line(ErrorFacilityLimitReached, "You've reached the facility limit.", "Tesis sınırına ulaştın.", "Du hast das Anlagenlimit erreicht."),
            new Line(ErrorFacilityPlacementInvalid, "It can't be placed there.", "Buraya yerleştirilemez.", "Hier kann nicht gebaut werden."),
            new Line(ErrorFacilityCellOccupied, "That spot is already taken.", "Bu alan zaten dolu.", "Dieser Platz ist schon belegt."),
            new Line(ErrorFacilityQueueBusy, "A construction is in progress. You can start a new one when it finishes (time left: {0})", "Bir inşaat sürüyor. Bittiğinde yenisini başlatabilirsin (kalan süre: {0})", "Ein Bau läuft gerade. Du kannst einen neuen starten, sobald er fertig ist (Restzeit: {0})"),
            new Line(ErrorFacilityStale, "The facility changed. Refresh and try again.", "Tesis değişti. Yenileyip tekrar dene.", "Die Anlage hat sich geändert. Aktualisiere und versuche es erneut."),
            new Line(ErrorConstructionNotActive, "No construction is in progress.", "Devam eden bir inşaat yok.", "Es läuft gerade kein Bau."),
            new Line(ErrorConstructionNotFinished, "Construction isn't finished yet.", "İnşaat henüz bitmedi.", "Der Bau ist noch nicht fertig."),
            new Line(ErrorOfflineEarningsNotReady, "Offline earnings aren't ready yet.", "Çevrimdışı kazanç henüz hazır değil.", "Offline-Einnahmen sind noch nicht bereit."),
            new Line(ErrorOfflineEarningsStale, "Offline earnings changed. Refresh and try again.", "Çevrimdışı kazanç değişti. Yenileyip tekrar dene.", "Offline-Einnahmen haben sich geändert. Aktualisiere und versuche es erneut."),
            new Line(ErrorAdVerificationUnavailable, "Ad check isn't available right now.", "Reklam doğrulaması şu an kullanılamıyor.", "Die Werbeprüfung ist gerade nicht verfügbar."),
            new Line(ErrorAdRefundLimitReached, "You've used today's ad refunds.", "Bugünkü reklamlı iade hakkını kullandın.", "Du hast die heutigen Werbe-Erstattungen schon genutzt."),
            new Line(ErrorStaffNotReady, "Staff isn't ready yet.", "Personel henüz hazır değil.", "Das Personal ist noch nicht bereit."),
            new Line(ErrorStaffStale, "Staff changed. Refresh and try again.", "Personel değişti. Yenileyip tekrar dene.", "Das Personal hat sich geändert. Aktualisiere und versuche es erneut."),
            new Line(ErrorStaffLocked, "This role is still locked.", "Bu görev henüz kilitli.", "Diese Rolle ist noch gesperrt."),
            new Line(ErrorStaffLimitReached, "You've reached the staff limit.", "Personel sınırına ulaştın.", "Du hast das Personallimit erreicht."),
            new Line(ErrorStaffNotFound, "This staff member wasn't found.", "Bu çalışan bulunamadı.", "Dieser Mitarbeiter wurde nicht gefunden."),
            new Line(ErrorInsufficientFunds, "You don't have enough money for this.", "Bunun için yeterli paran yok.", "Dafür hast du nicht genug Geld."),
            new Line(ErrorLiveHold, "Live commands are off (test mode)", "Canlı komutlar kapalı (test modu)", "Live-Befehle sind aus (Testmodus)"),
            new Line(ErrorCommandRateLimited, "You're going too fast. Wait a moment and try again.", "Çok hızlı gidiyorsun. Biraz bekleyip tekrar dene.", "Du bist zu schnell. Warte einen Moment und versuche es erneut."),
            new Line(ErrorReadRateLimited, "Too many requests. Try again in a moment.", "Çok fazla istek var. Biraz sonra tekrar dene.", "Zu viele Anfragen. Versuche es gleich noch einmal."),
            new Line(RewardTitle, "Reward", "Ödül", "Belohnung"),
            new Line(RewardTitleLogin, "Daily reward", "Günlük ödül", "Tagesbelohnung"),
            new Line(RewardTitleQuest, "Quest complete", "Görev tamamlandı", "Aufgabe erledigt"),
            new Line(RewardTitleConstruction, "Construction complete", "İnşaat tamamlandı", "Bau abgeschlossen"),
            new Line(RewardTitleDelivery, "Delivery complete", "Teslimat tamamlandı", "Lieferung abgeschlossen"),
            new Line(RewardTitleCity, "Now you know this city", "Şehri tanıdın", "Diese Stadt kennst du jetzt"),
            new Line(RewardContinue, "Tap to continue", "Devam etmek için dokun", "Tippen zum Fortfahren"),
            new Line(RewardDemo, "Demo: no live connection.", "Demo: canlı bağlantı yok.", "Demo: keine Live-Verbindung."),
            new Line(LevelUpTitle, "Level up!", "Seviye atladın!", "Stufenaufstieg!"),
            new Line(LevelUpLevel, "Level {0}", "Seviye {0}", "Stufe {0}"),
            new Line(LevelUpUnlocks, "Now available", "Artık açık", "Jetzt verfügbar"),
            new Line(LevelUpNone, "Keep delivering to unlock more.", "Daha fazlasını açmak için teslimata devam et.", "Liefere weiter, um mehr freizuschalten."),
            new Line(TutorialStep, "{0} / {1}", "{0} / {1}", "{0} / {1}"),
            new Line(TutorialSkip, "Skip", "Geç", "Überspringen"),
            new Line(TutorialNext, "Next", "İleri", "Weiter"),
            new Line(TutorialDone, "Let's go", "Başlayalım", "Los geht's"),
            new Line(TutorialMapTitle, "World map", "Dünya haritası", "Weltkarte"),
            new Line(TutorialMapBody, "Your headquarters is {0}. Contracts start at your headquarters and go to open cities. Each city you unlock makes your jobs more varied.", "Şirketinin merkezi {0}. Sözleşmeler merkezinden çıkar ve açık şehirlere gider. Yeni şehir açtıkça işlerin çeşitlenir.", "Dein Hauptsitz ist {0}. Aufträge starten an deinem Hauptsitz und gehen in offene Städte. Mit jeder neuen Stadt werden deine Aufträge vielfältiger."),
            new Line(TutorialContractsTitle, "Accept a contract", "Sözleşme al", "Auftrag annehmen"),
            new Line(TutorialContractsBody, "Open Jobs, pick a load, choose its road, then send your truck off.", "İşler'i aç, bir yük seç, rotanı belirle, sonra tırını yola çıkar.", "Öffne Aufträge, wähle eine Ladung und eine Route und schick deinen Lkw los."),
            new Line(TutorialFacilityTitle, "Facility", "Tesis", "Anlage"),
            new Line(TutorialFacilityBody, "Your facility starts with {0} ramps. Build more ramps (up to {1}) and a cold room.", "Tesisin {0} rampayla başlar. Ek rampa (en fazla {1}) ve soğuk oda inşa et.", "Deine Anlage startet mit {0} Rampen. Baue weitere Rampen (bis {1}) und einen Kühlraum."),
            new Line(TutorialFleetTitle, "Fleet", "Filo", "Flotte"),
            new Line(TutorialFleetBody, "See your trucks and drivers and follow each delivery on the map.", "Tırlarını ve şoförlerini gör, her teslimatı haritada takip et.", "Sieh deine Lkw und Fahrer und verfolge jede Lieferung auf der Karte."),
            new Line(TutorialCompanyTitle, "Company and daily rewards", "Şirket ve günlük ödüller", "Firma und Tagesbelohnungen"),
            new Line(TutorialCompanyBody, "Claim your daily reward, finish daily quests and grow your Company Score.", "Günlük ödülünü al, günlük görevleri bitir ve Şirket Puanını büyüt.", "Hol dir die Tagesbelohnung, erledige Tagesaufgaben und steigere deine Firmenpunkte."),
            new Line(FirstJobOpenTitle, "Your first job is ready", "İlk işin hazır", "Dein erster Auftrag ist bereit"),
            new Line(FirstJobOpenBody, "Open {0}: loads from {1} are waiting.", "{0} ekranını aç: {1} çıkışlı yükler seni bekliyor.", "Öffne {0}: Ladungen aus {1} warten auf dich."),
            new Line(FirstJobPickTitle, "Pick a job", "Bir iş seç", "Wähle einen Auftrag"),
            new Line(FirstJobPickBody, "The pay is on the right. Any of them will do.", "Kazancın sağda yazıyor. İstediğini seçebilirsin.", "Rechts steht der Lohn. Nimm, welchen du willst."),
            new Line(FirstJobAcceptTitle, "Choose the road", "Yolunu seç", "Wähle die Route"),
            new Line(FirstJobAcceptBody, "Pick a route, then tap “{0}”.", "Rotanı seç, sonra “{0}” düğmesine bas.", "Wähle eine Route und tippe auf „{0}“."),
            new Line(FirstJobDepartTitle, "The truck is loaded", "Tırın yüklendi", "Der Lkw ist beladen"),
            new Line(FirstJobDepartBody, "Truck and driver are ready. Tap “{0}”.", "Tır ve şoför hazır. “{0}” düğmesine bas.", "Lkw und Fahrer sind bereit. Tippe auf „{0}“."),
            new Line(FirstJobWatchTitle, "Your truck is on the road", "Tırın yolda", "Dein Lkw ist unterwegs"),
            new Line(FirstJobRoadBody, "Tap {0} and watch it drive.", "{0} sekmesine dokun, yolculuğunu izle.", "Tippe auf {0} und sieh ihm zu."),
            new Line(FirstJobWatchBody, "It drives on even when you close the game. Collect your pay when it arrives.", "Oyunu kapatsan da yoluna devam eder. Varınca ödülünü alırsın.", "Er fährt weiter, auch wenn du das Spiel schließt. Nach der Ankunft wartet dein Lohn."),
            new Line(FirstJobRewardTitle, "A gift while you wait", "Beklerken bir hediye", "Ein Geschenk fürs Warten"),
            new Line(FirstJobRewardBody, "Your first daily reward is in {0}.", "İlk günlük ödülün {0} ekranında.", "Deine erste Tagesbelohnung wartet unter {0}."),
            new Line(RewardGuidePayTitle, "Your first pay is here", "İlk kazancın hazır", "Dein erster Lohn ist da"),
            new Line(RewardGuidePayBody, "Tap “{0}” and the money is yours.", "“{0}” düğmesine dokun, para senin olsun.", "Tippe auf „{0}“ und das Geld gehört dir."),
            new Line(RewardGuideDailyTitle, "Today's reward is waiting", "Bugünün ödülü seni bekliyor", "Die Belohnung von heute wartet"),
            new Line(RewardGuideOpenBody, "Open {0} and collect it.", "{0} ekranını aç, ödülünü al.", "Öffne {0} und hol sie dir."),
            new Line(RewardGuideTapBody, "Tap “{0}”.", "“{0}” yazan yere dokun.", "Tippe auf „{0}“."),
            new Line(RewardGuideLoginTitle, "This one is yours", "Bu ödül senin", "Die hier gehört dir"),
            new Line(RewardGuideLoginBody, "Collect it now. Another one waits tomorrow.", "Şimdi al. Yarın yenisi seni bekliyor.", "Hol sie dir jetzt. Morgen wartet die nächste."),
            new Line(RewardGuideQuestsTitle, "Today's quests", "Bugünün görevleri", "Die Aufgaben von heute"),
            new Line(RewardGuideQuestsBody, "Finish one and collect its reward here.", "Birini bitirince ödülünü buradan alırsın.", "Erledige eine und hol dir hier die Belohnung."),
            new Line(RewardGuideQuestTitle, "You finished a quest", "Bir görevi bitirdin", "Du hast eine Aufgabe geschafft"),
            new Line(BadgesTitle, "Achievements", "Başarımlar", "Erfolge"),
            new Line(BadgeNew, "New", "Yeni", "Neu"),
            new Line(BadgeFirstName, "First delivery", "İlk teslimat", "Erste Lieferung"),
            new Line(BadgeFirstHow, "Deliver your first load.", "İlk yükünü teslim et.", "Liefere deine erste Ladung aus."),
            new Line(BadgeTrucksName, "{0} trucks", "{0} tır", "{0} Lkw"),
            new Line(BadgeTrucksHow, "Grow your fleet to {0} trucks.", "Filonu {0} tıra çıkar.", "Vergrößere deine Flotte auf {0} Lkw."),
            new Line(BadgeCityName, "A new city", "Yeni bir şehir", "Eine neue Stadt"),
            new Line(BadgeCityHow, "Open a new city on the map.", "Haritada yeni bir şehir aç.", "Öffne eine neue Stadt auf der Karte."),
            new Line(BadgeColdName, "Cold room", "Soğuk oda", "Kühlraum"),
            new Line(BadgeColdHow, "Build the cold room at your facility.", "Tesisine soğuk oda kur.", "Baue den Kühlraum in deiner Anlage."),
            new Line(BadgeDeliveriesName, "{0} deliveries", "{0} teslimat", "{0} Lieferungen"),
            new Line(BadgeDeliveriesHow, "Deliver {0} loads in all.", "Toplam {0} yük teslim et.", "Liefere insgesamt {0} Ladungen aus."),
            new Line(BadgeRampsName, "{0} ramps", "{0} rampa", "{0} Rampen"),
            new Line(BadgeRampsHow, "Grow your facility to {0} ramps.", "Tesisini {0} rampaya büyüt.", "Baue deine Anlage auf {0} Rampen aus."),
            new Line(BadgeRegionName, "A whole region", "Bütün bir bölge", "Ganze Region"),
            new Line(BadgeRegionHow, "Open every city of a region. Closest: {0}.", "Bir bölgenin bütün şehirlerini aç. En yakını: {0}.", "Öffne alle Städte einer Region. Am nächsten: {0}."),
            new Line(BadgeDaysName, "{0} days", "{0} gün", "{0} Tage"),
            new Line(BadgeDaysHow, "Collect the login reward on {0} days. They need not be in a row.", "{0} gün giriş ödülünü al. Arka arkaya olması gerekmez.", "Hole die Anmeldebelohnung an {0} Tagen. Nicht unbedingt hintereinander."),
            new Line(BadgeAllName, "All {0} cities", "{0} şehrin hepsi", "Alle {0} Städte"),
            new Line(BadgeAllHow, "Open every city in Türkiye.", "Türkiye'nin bütün şehirlerini aç.", "Öffne jede Stadt der Türkei."),
            new Line(CityPlate, "Plate {0}", "Plaka {0}", "Kennzeichen {0}"),
            new Line(CityRegionMarmara, "Marmara Region", "Marmara Bölgesi", "Marmararegion"),
            new Line(CityRegionEge, "Aegean Region", "Ege Bölgesi", "Ägäisregion"),
            new Line(CityRegionAkdeniz, "Mediterranean Region", "Akdeniz Bölgesi", "Mittelmeerregion"),
            new Line(CityRegionIcAnadolu, "Central Anatolia", "İç Anadolu Bölgesi", "Zentralanatolien"),
            new Line(CityRegionKaradeniz, "Black Sea Region", "Karadeniz Bölgesi", "Schwarzmeerregion"),
            new Line(CityRegionDoguAnadolu, "Eastern Anatolia", "Doğu Anadolu Bölgesi", "Ostanatolien"),
            new Line(CityRegionGuneydoguAnadolu, "Southeastern Anatolia", "Güneydoğu Anadolu Bölgesi", "Südostanatolien"),
            new Line(CityWarehouseYes, "Your warehouse is here", "Burada deponuz var", "Hier ist dein Lager"),
            new Line(CityWarehouseNo, "No warehouse here", "Burada deponuz yok", "Hier hast du kein Lager"),
            new Line(CityWarehouseYesShort, "Your warehouse", "Deponuz var", "Dein Lager"),
            new Line(CityWarehouseNoShort, "No warehouse", "Deponuz yok", "Kein Lager"),
            new Line(CityWarehouseUnknown, "Warehouse status isn't loaded", "Depo durumu yüklenmedi", "Lagerstatus nicht geladen"),
            new Line(CityWarehouseHint, "Jobs leaving a city with your warehouse earn a bonus.", "Deponuzun olduğu şehirden çıkan işler bonus kazandırır.", "Aufträge ab einer Stadt mit deinem Lager bringen einen Bonus."),
            new Line(CityOffers, "Jobs from this city", "Bu şehirden çıkan işler", "Aufträge von hier"),
            new Line(CityOffersEmpty, "No open jobs from this city right now.", "Şu an bu şehirden çıkan açık iş yok.", "Gerade gibt es keine offenen Aufträge aus dieser Stadt."),
            new Line(CityOffersUnavailable, "Jobs aren't loaded.", "İşler yüklenmedi.", "Aufträge sind nicht geladen."),
            new Line(CityOffersMore, "+{0} more in Jobs", "+{0} iş daha İşler'de", "+{0} weitere unter Aufträge"),
            new Line(RouteTitle, "Choose a route", "Rota seç", "Route wählen"),
            new Line(RouteStepRoute, "Route", "Rota", "Route"),
            new Line(RouteStepAssign, "Truck & driver", "Araç ve şoför", "Lkw & Fahrer"),
            new Line(RouteStepDepart, "Depart", "Yola çık", "Losfahren"),
            new Line(RouteKindShortest, "Shortest", "En kısa", "Kürzeste"),
            new Line(RouteKindFastest, "Fastest", "En hızlı", "Schnellste"),
            new Line(RouteKindNoMotorway, "No motorway", "Otoyolsuz", "Ohne Autobahn"),
            new Line(RouteKindUnknown, "Route", "Rota", "Route"),
            new Line(RouteToll, "Toll {0}", "Otoyol ücreti {0}", "Maut {0}"),
            new Line(RouteTollShort, "Toll {0}", "Otoyol {0}", "Maut {0}"),
            new Line(RouteNet, "Net {0}", "Net {0}", "Netto {0}"),
            new Line(RouteXp, "{0} XP", "{0} XP", "{0} XP"),
            new Line(RouteSpeedPremium, "Speed premium {0}", "Hız primi {0}", "Tempoprämie {0}"),
            new Line(RouteOnly, "Only route", "Tek rota", "Einzige Route"),
            new Line(RouteMountain, "Mountain pass", "Dağ geçidi", "Bergpass"),
            new Line(RouteEvents, "Road events on this route: {0}", "Bu rotadaki yol olayları: {0}", "Ereignisse auf dieser Route: {0}"),
            new Line(RouteSelected, "Selected", "Seçildi", "Gewählt"),
            new Line(RouteChooseFirst, "Choose a route first.", "Önce bir rota seç.", "Wähle zuerst eine Route."),
            new Line(RouteNeedEquipment, "Pick a truck and a driver.", "Bir tır ve şoför seç.", "Wähle einen Lkw und einen Fahrer."),
            new Line(RouteDepart, "Depart", "Yola çık", "Losfahren"),
            new Line(RouteSending, "Sending…", "Gönderiliyor…", "Wird gesendet…"),
            new Line(RouteDeparted, "On the way.", "Yola çıktı.", "Unterwegs."),
            new Line(RouteUncertain, "No answer yet. Check the list before you try again.", "Henüz yanıt yok. Tekrar denemeden önce listeye bak.", "Noch keine Antwort. Prüfe die Liste, bevor du es erneut versuchst."),
            new Line(RouteDemo, "Demo · sample data, nothing is sent", "Demo · örnek veri, sunucuya bir şey gönderilmez", "Demo · Beispieldaten, nichts wird gesendet"),
            new Line(RouteDemoOpen, "Try the route demo", "Rota demosunu dene", "Routen-Demo testen"),
            new Line(RouteDemoClose, "End demo", "Demoyu bitir", "Demo beenden"),
            new Line(RouteArrival, "Arrival {0}", "Varış {0}", "Ankunft {0}"),
            new Line(RouteArrivalLater, "Arrival moved later", "Varış ertelendi", "Ankunft verschoben"),
            new Line(RouteArrivalReady, "Arrived", "Vardı", "Angekommen"),
            new Line(RouteDelay, "{0}: +{1}", "{0}: +{1}", "{0}: +{1}"),
            new Line(RouteDelayEarlier, "{0}: −{1}", "{0}: −{1}", "{0}: −{1}"),
            new Line(RoutePassed, "Last passed: {0}", "Son geçilen: {0}", "Zuletzt passiert: {0}"),
            new Line(RouteAhead, "Ahead on your route", "Rotanda ileride", "Vor dir auf der Route"),
            new Line(RouteEventRoadWorks, "Road works", "Yol çalışması", "Baustelle"),
            new Line(RouteEventAccident, "Accident", "Kaza", "Unfall"),
            new Line(RouteEventSnow, "Snow", "Kar", "Schnee"),
            new Line(RouteEventPassClosure, "Pass closed", "Geçit kapalı", "Pass gesperrt"),
            new Line(RouteEventUnknown, "Road event", "Yol olayı", "Straßenereignis"),
            new Line(RouteEventClearRoad, "Clear road", "Yol bomboş", "Freie Fahrt"),
            new Line(RouteEventFog, "Fog", "Sis", "Nebel"),
            new Line(RouteEventStorm, "Thunderstorm", "Sağanak", "Gewitter"),
            new Line(RouteEventFlock, "Sheep on the road", "Koyun sürüsü", "Schafe"),
            new Line(RouteEventTraffic, "Heavy traffic", "Yoğun trafik", "Dichter Verkehr"),
            new Line(RouteEventConvoy, "Wedding convoy", "Düğün konvoyu", "Hochzeitszug"),
            new Line(RouteReroute, "Change route", "Rotayı değiştir", "Route ändern"),
            new Line(RouteRerouteTitle, "Routes from {0}", "{0} çıkışlı rotalar", "Routen ab {0}"),
            new Line(RouteRerouteUsed, "Route changes used: {0} / {1}", "Kullanılan rota değişikliği: {0} / {1}", "Genutzte Routenwechsel: {0} / {1}"),
            new Line(RouteRerouteNone, "No other route from here right now.", "Şu an buradan başka rota yok.", "Von hier gibt es gerade keine andere Route."),
            new Line(RouteRerouteLost, "Progress on the current road is lost.", "Bulunduğun yoldaki ilerleme kaybolur.", "Der Fortschritt auf der aktuellen Straße geht verloren."),
            new Line(RouteRerouteCancel, "Cancel", "Vazgeç", "Abbrechen"),
            new Line(RouteRerouted, "Route changed.", "Rota değişti.", "Route geändert."),
            new Line(ErrorRouteNotAvailable, "This route isn't available any more. Pick another one.", "Bu rota artık kullanılamıyor. Başka bir rota seç.", "Diese Route ist nicht mehr verfügbar. Wähle eine andere."),
            new Line(ErrorRerouteLimitReached, "You've used every route change for this delivery.", "Bu teslimat için tüm rota değiştirme haklarını kullandın.", "Du hast alle Routenwechsel für diese Lieferung genutzt."),
            new Line(JunctionGebze, "Gebze", "Gebze", "Gebze"),
            new Line(JunctionPozanti, "Pozantı", "Pozantı", "Pozantı"),
            new Line(JunctionSivrihisar, "Sivrihisar", "Sivrihisar", "Sivrihisar"),
            new Line(JunctionBozuyuk, "Bozüyük", "Bozüyük", "Bozüyük"),
            new Line(JunctionGerede, "Gerede", "Gerede", "Gerede"),
            new Line(JunctionTosya, "Tosya", "Tosya", "Tosya"),
            new Line(JunctionMerzifon, "Merzifon", "Merzifon", "Merzifon"),
            new Line(CityOfferRoutes, "{0} routes", "{0} rota", "{0} Routen"),
            new Line(CityOfferSingleRoute, "Single route", "Tek rota", "Eine Route"),
            new Line(RoadEventChip, "{0} · +{1}", "{0} · +{1}", "{0} · +{1}"),
            new Line(RoadEventChipEarlier, "{0} · −{1}", "{0} · −{1}", "{0} · −{1}"),
            new Line(DailyQuestRoadAvoid, "Depart on a route around a road event", "Olayı atlatan rotayla yola çık", "Starte auf einer Route um ein Ereignis"),
            new Line(DailyQuestRoadReroute, "Change route to avoid a road event", "Rota değiştirip olaydan kaç", "Weiche unterwegs einem Ereignis aus"),
            new Line(DailyQuestRoadWinter, "Deliver over a mountain pass in winter", "Kışın dağ geçidinden teslimat yap", "Liefere im Winter über einen Pass"),
            new Line(DailyQuestFacility, "Solve problems at the facility", "Tesiste sorun çöz", "Löse Probleme in der Anlage"),
            new Line(FacilityMomentUnconfirmed, "No answer yet, so no reward is shown. Try again.", "Yanıt gelmedi, ödül gösterilmedi. Tekrar dene.", "Keine Antwort, daher keine Belohnung. Versuch es erneut."),
            new Line(ErrorMomentNotActive, "This is no longer waiting.", "Bu iş artık beklemiyor.", "Das wartet nicht mehr."),
            new Line(ErrorMomentAlreadyResolved, "This is already solved.", "Bu iş zaten çözüldü.", "Das ist schon gelöst."),
            new Line(ErrorMomentDailyLimit, "Everything at the facility is done for today.", "Tesiste bugünlük iş bitti.", "Für heute ist in der Anlage alles erledigt."),
            new Line(RoadDecisionEnters, "{0} · enters in {1}", "{0} · girişine {1}", "{0} · Einfahrt in {1}"),
            new Line(RoadDecisionContinue, "Keep going", "Devam et", "Weiterfahren"),
            new Line(RoadDecisionLater, "Arrival +{0}", "Varış +{0}", "Ankunft +{0}"),
            new Line(RoadDecisionEarlier, "Arrival −{0}", "Varış −{0}", "Ankunft −{0}"),
            new Line(RoadDecisionCosts, "Costs {0}", "Gider {0}", "Kosten {0}"),
            new Line(RoadDecisionNoRoute, "No route avoids it.", "Bu olayı atlatan yol yok.", "Keine Route umgeht es."),
            new Line(RoadDecisionNoneLeft, "No route changes left.", "Rota değiştirme hakkı bitti.", "Keine Routenwechsel mehr."),
            new Line(RoadNoteLate, "Arrived {2} late: {1} {0}", "{0} {1} yüzünden {2} geç vardı", "{2} später angekommen: {1} {0}"),
            new Line(RoadNoteEarly, "Arrived {1} early: clear road {0}", "{0} boş yol sayesinde {1} erken vardı", "{1} früher angekommen: freie Fahrt {0}"),
            new Line(RoadNoteWillLate, "Arriving {2} late: {1} {0}", "{0} {1} yüzünden {2} geç varacak", "Kommt {2} später an: {1} {0}"),
            new Line(RoadNoteWillEarly, "Arriving {1} early: clear road {0}", "{0} boş yol sayesinde {1} erken varacak", "Kommt {1} früher an: freie Fahrt {0}"),
            new Line(RoadCauseSnow, "snow", "kar", "Schnee"),
            new Line(RoadCauseRoadWorks, "road works", "yol çalışması", "Baustelle"),
            new Line(RoadCauseAccident, "accident", "kaza", "Unfall"),
            new Line(RoadCausePassClosure, "closed pass", "kapalı geçit", "gesperrter Pass"),
            new Line(RoadCauseUnknown, "road event", "yol olayı", "Straßenereignis"),
            new Line(RoadAtBetween, "on {0}", "{0} arasında", "auf {0}"),
            new Line(RoadAtUnknown, "on the road", "Yolda", "unterwegs"),
            new Line(RoadAtBoluDagi, "at Bolu Mountain", "Bolu Dağı'nda", "am Bolu-Berg"),
            new Line(RoadAtIlgaz, "at Ilgaz Mountain", "Ilgaz Dağı'nda", "am Ilgaz-Berg"),
            new Line(RoadAtAlacabel, "at Alacabel Pass", "Alacabel Geçidi'nde", "am Alacabel-Pass"),
            new Line(RoadAtSertavul, "at Sertavul Pass", "Sertavul Geçidi'nde", "am Sertavul-Pass"),
            new Line(RoadAtGulek, "at the Cilician Gates", "Gülek Boğazı'nda", "an der Kilikischen Pforte"),
            new Line(RoadAtSahara, "at Sahara Pass", "Sahara Geçidi'nde", "am Sahara-Pass"),
            new Line(RoadAtTahir, "at Tahir Pass", "Tahir Geçidi'nde", "am Tahir-Pass"),
            new Line(RoadAtZigana, "at Zigana Pass", "Zigana Geçidi'nde", "am Zigana-Pass"),
            new Line(RoadAtKop, "at Kop Pass", "Kop Geçidi'nde", "am Kop-Pass"),
            new Line(RoadAtSipikor, "at Sipikör Pass", "Sipikör Geçidi'nde", "am Sipikör-Pass"),
            new Line(RoadAtEgribel, "at Eğribel Pass", "Eğribel Geçidi'nde", "am Eğribel-Pass"),
            new Line(RoadAtGuzeldere, "at Güzeldere Pass", "Güzeldere Geçidi'nde", "am Güzeldere-Pass"),
            new Line(RoadAtIstanbulBridges, "on the Istanbul bridges", "İstanbul köprülerinde", "auf den Istanbuler Brücken"),
            new Line(RouteRoadChanged, "Road conditions changed. Pick your route again.", "Yol durumu değişti, rotanı yeniden seç.", "Die Straßenlage hat sich geändert. Wähle deine Route neu."),
            new Line(AdOpening, "Opening the ad…", "Reklam açılıyor…", "Werbung wird geöffnet…"),
            new Line(AdConfirming, "Confirming your reward…", "Ödülün onaylanıyor…", "Belohnung wird bestätigt…"),
            new Line(AdLate, "Still being confirmed. Your reward won't be lost.", "Hâlâ onaylanıyor. Ödülün kaybolmaz.", "Wird noch bestätigt. Deine Belohnung geht nicht verloren."),
            new Line(AdStopped, "The ad wasn't finished, so there is no reward.", "Reklam bitmeden kapandı, ödül verilmedi.", "Werbung nicht zu Ende gesehen, keine Belohnung."),
            new Line(AdFailed, "The ad couldn't be opened. Try again later.", "Reklam açılamadı. Birazdan tekrar dene.", "Werbung nicht verfügbar. Versuche es später."),
            new Line(AdWatch, "Watch an ad: +{0}", "Reklam izle: +{0}", "Werbung ansehen: +{0}"),
            new Line(AdTake, "Collect +{0}", "+{0} al", "+{0} abholen"),
            new Line(AdCity, "Watch an ad: open for {0}", "Reklam izle, {0} ile aç", "Werbung ansehen: für {0} öffnen"),
            new Line(AdCityTake, "Open for {0}", "{0} ile aç", "Für {0} öffnen"),
            new Line(AdCityBody, "The price you pick is paid from your balance. Then you can take jobs from and to this city.", "Seçtiğin fiyat bakiyenden ödenir. Sonra bu şehirden ve bu şehre iş alabilirsin.", "Der gewählte Preis wird von deinem Guthaben bezahlt. Danach kannst du Aufträge von und nach dieser Stadt nehmen."),
            new Line(AdClose, "Close", "Kapat", "Schließen"),
            new Line(CityOpenTitleAd, "Open this city · half price with an ad", "Bu şehri aç · reklamla yarı fiyatına", "Öffnen · mit Werbung zum halben Preis"),
            new Line(ErrorAdRewardLimitReached, "Today's ad here is used. Come back tomorrow.", "Bugünkü reklam hakkını kullandın. Yarın tekrar gel.", "Heutige Werbung ist genutzt. Komm morgen wieder."),
            new Line(BuildTab, "Build", "İnşaat", "Bau"),
            new Line(BuildRampNumber, "Ramp {0}", "{0}. rampa", "Rampe {0}"),
            new Line(StaffLevelShort, "Lv {0}", "Sv {0}", "St. {0}"),
            new Line(StaffCardPrep, "Prepares {0} loads/h", "Saatte {0} yük hazırlar", "Packt {0} Ladungen/Std."),
            new Line(StaffCardRamp, "Puts {0} loads/h on trucks", "Saatte {0} yük yükler", "Verlädt {0} Ladungen/Std."),
            new Line(StaffCardSalary, "Salary {0}/h", "Maaş saatte {0}", "Gehalt {0}/Std."),
            new Line(StaffLoadsPerHour, "{0} loads/h", "Saatte {0} yük", "{0} Ladungen/Std."),
            new Line(StaffPayPerHour, "{0}/h", "Saatte {0}", "{0}/Std."),
            new Line(ArrivalNoticeChannel, "Arrivals", "Varışlar", "Ankünfte"),
            new Line(ArrivalNoticeOne, "Your truck is arriving", "Tırın varıyor", "Dein Lkw kommt an"),
            new Line(ArrivalNoticeOneBody, "{0} · Come and collect your reward", "{0} · Ödülünü almaya gel", "{0} · Hol dir deine Belohnung"),
            new Line(ArrivalNoticeMany, "{0} trucks are arriving", "{0} tırın varıyor", "{0} Lkw kommen an"),
            new Line(ArrivalNoticeManyBody, "Come and collect your rewards", "Ödüllerini almaya gel", "Hol dir deine Belohnungen"),
            new Line(MomentCrowdMost, "Most drivers chose the same", "Çoğu sürücü senin gibi seçti", "Die meisten wählten dasselbe"),
            new Line(MomentCrowdSplit, "Drivers are split on this", "Sürücüler ikiye bölündü", "Die Fahrer sind gespalten"),
            new Line(MomentCrowdFew, "Most drivers chose otherwise", "Çoğu sürücü ötekini seçti", "Die meisten wählten anders"),
            new Line(DeleteAppleNote, "Apple asks you to confirm once more, so the link to your Apple account ends too.", "Apple hesabınla bağlantı da kesilsin diye Apple bir kez daha onay ister.", "Apple fragt noch einmal nach, damit auch die Verbindung zu deinem Apple-Konto endet."),
            new Line(StaffNeedsOperator, "Add a forklift operator to earn while you are away.", "Forklift operatörü de alınca sen yokken kazanırsın.", "Mit einem Staplerfahrer verdienst du auch offline."),
            new Line(StaffNeedsWorker, "Add a warehouse worker to earn while you are away.", "Depo işçisi de alınca sen yokken kazanırsın.", "Mit einem Lagerarbeiter verdienst du auch offline."),
            new Line(StaffNeedsBoth, "A worker and an operator together earn while you are away.", "İşçi ve operatör birlikte, sen yokken kazandırır.", "Lagerarbeiter und Staplerfahrer verdienen auch offline."),
            new Line(MomentStrandedTitle, "A broken-down car", "Yolda kalmış bir araç", "Ein Auto mit Panne"),
            new Line(MomentStrandedStory, "{0} sees someone waving at the roadside.", "{0} yol kenarında el sallayan birini gördü.", "{0} sieht jemanden am Straßenrand winken."),
            new Line(MomentStrandedHelp, "Lend a hand", "Yardım et", "Helfen"),
            new Line(MomentStrandedTow, "Call a tow truck", "Çekici çağır", "Abschlepper rufen"),
            new Line(MomentStrandedHelped, "The car runs again. They wave goodbye.", "Araç yeniden çalıştı, arkandan el salladılar.", "Das Auto läuft wieder. Sie winken dir nach."),
            new Line(MomentPassed, "{0} drove on.", "{0} yoluna devam etti.", "{0} ist weitergefahren."),
            new Line(MomentConvoyTitle, "A wedding convoy", "Düğün konvoyu", "Ein Hochzeitskonvoi"),
            new Line(MomentConvoyStory, "{0} has caught up with a wedding convoy.", "{0} bir düğün konvoyuna yetişti.", "{0} fährt hinter einem Hochzeitskonvoi."),
            new Line(MomentConvoyJoin, "Honk along", "Kornayla katıl", "Mithupen"),
            new Line(MomentConvoyOvertake, "Overtake", "Sollayıp geç", "Überholen"),
            new Line(MomentConvoyJoined, "The bride and groom waved!", "Gelinle damat el salladı!", "Das Brautpaar hat gewinkt!"),
            new Line(MomentConvoyWon, "Past the convoy, clear road ahead.", "Konvoyu geçtin, yol açık.", "Am Konvoi vorbei, freie Fahrt."),
            new Line(MomentConvoyLost, "It was a long convoy. You stayed behind it.", "Konvoy uzunmuş, arkada kaldın.", "Der Konvoi war lang. Du bliebst dahinter."),
            new Line(MomentTireTitle, "A flat tyre", "Lastik patladı", "Reifenpanne"),
            new Line(MomentTireStory, "{0} has pulled over. One tyre is flat.", "{0} sağa çekti, lastiklerden biri inmiş.", "{0} hat angehalten. Ein Reifen ist platt."),
            new Line(MomentTireChange, "Change it yourself", "Kendin değiştir", "Selbst wechseln"),
            new Line(MomentTireRoadside, "Call roadside help", "Yol yardımı çağır", "Pannenhilfe rufen"),
            new Line(MomentTireChanged, "The spare is on. You keep the repair money.", "Stepne takıldı, tamir parası sende kaldı.", "Ersatzrad drauf. Das Reparaturgeld bleibt dir."),
            new Line(MomentTireHelped, "New tyre, well set: the truck runs faster.", "Usta lastiği taktı, tır daha hızlı gidiyor.", "Neuer Reifen, der Lkw fährt schneller."),
            new Line(MomentParcelTitle, "A parcel on the way", "Yol üstünde ek koli", "Ein Paket am Weg"),
            new Line(MomentParcelStory, "A parcel for {0} is waiting, but space is tight.", "{0} için bir koli bekliyor ama kasada yer dar.", "Ein Paket für {0} wartet, aber der Platz ist knapp."),
            new Line(MomentParcelTake, "Make room", "Yer aç, al", "Platz machen"),
            new Line(MomentParcelSqueeze, "Squeeze it in", "Araya sıkıştır", "Reinquetschen"),
            new Line(MomentParcelTaken, "You made room. The parcel is on board.", "Yer açtın, koli kasada.", "Platz gemacht. Das Paket ist an Bord."),
            new Line(MomentDriver, "Your driver", "Sürücün", "Dein Fahrer"),
            new Line(MomentElse, "else {0}", "yoksa {0}", "sonst {0}"),
            new Line(MomentLuck, "{0} chance: {1}", "{0} şans: {1}", "Zu {0}: {1}"),
            new Line(MomentLeft, "{0} · {1} left", "{0} · {1} kaldı", "{0} · noch {1}"),
            new Line(MomentLost, "No answer. Tap again; it never counts twice.", "Yanıt gelmedi. Yeniden dokun, iki kez sayılmaz.", "Keine Antwort. Tippe erneut, es zählt nie doppelt."),
            new Line(MomentOver, "This moment has passed.", "Bu an geçti, tır yoluna devam etti.", "Dieser Moment ist vorbei."),
            new Line(MomentStrandedShort, "Broken-down car", "Yolda kalan araç", "Autopanne"),
            new Line(MomentConvoyShort, "Wedding convoy", "Düğün konvoyu", "Hochzeitskonvoi"),
            new Line(MomentTireShort, "Flat tyre", "Patlayan lastik", "Reifenpanne"),
            new Line(MomentParcelShort, "Extra parcel", "Ek koli", "Extra-Paket"),
            new Line(MomentStrandedTowed, "The tow truck is on its way. They thank you.", "Çekici yolda, sana teşekkür ettiler.", "Der Abschlepper kommt. Sie danken dir."),
            new Line(MomentParcelWon, "It fits! You lost no time.", "Koli sığdı, hiç zaman kaybetmedin.", "Es passt! Keine Zeit verloren."),
            new Line(MomentParcelLost, "The parcel was crushed. You paid for it.", "Koli ezildi, parasını ödedin.", "Das Paket ist zerdrückt. Du hast es bezahlt."),
            new Line(MomentShortcutTitle, "A shortcut", "Kestirme yol", "Eine Abkürzung"),
            new Line(MomentShortcutStory, "{0} sees a village road that looks shorter.", "{0} daha kısa görünen bir köy yolu gördü.", "{0} sieht eine Dorfstraße, die kürzer wirkt."),
            new Line(MomentShortcutTake, "Village road", "Köy yoluna gir", "Dorfstraße"),
            new Line(MomentShortcutToll, "Toll road", "Paralı yola çık", "Mautstraße"),
            new Line(MomentShortcutWon, "The village road was empty. You saved fuel too.", "Köy yolu boştu, yakıttan da kazandın.", "Die Dorfstraße war frei. Du sparst auch Diesel."),
            new Line(MomentShortcutLost, "The road was rough and cost you time.", "Yol bozuk çıktı, zaman kaybettin.", "Die Straße war schlecht und hat Zeit gekostet."),
            new Line(MomentShortcutPaid, "The toll road was clear all the way.", "Paralı yol bomboştu.", "Die Mautstraße war ganz frei."),
            new Line(MomentShortcutShort, "Shortcut", "Kestirme yol", "Abkürzung"),
            new Line(MomentRestTitle, "Time for a break", "Mola zamanı", "Zeit für eine Pause"),
            new Line(MomentRestStory, "{0} has been driving for hours and is yawning.", "{0} saatlerdir yolda, esnemeye başladı.", "{0} fährt seit Stunden und gähnt."),
            new Line(MomentRestTea, "Stop for tea", "Çay molası ver", "Teepause machen"),
            new Line(MomentRestCoffee, "Buy a coffee", "Kahve ısmarla", "Kaffee spendieren"),
            new Line(MomentRestRested, "The tea did good. Your driver is rested.", "Çay iyi geldi, sürücün dinlendi.", "Der Tee tat gut, dein Fahrer ist ausgeruht."),
            new Line(MomentRestAwake, "The coffee helped: wide awake again.", "Kahve iyi geldi, uykusu açıldı.", "Der Kaffee hilft: wieder hellwach."),
            new Line(MomentRestShort, "Break", "Mola", "Pause"),
            new Line(MomentLoadTitle, "A loose load", "Yük gevşemiş", "Lose Ladung"),
            new Line(MomentLoadStory, "{0} sees the tarpaulin flapping in the mirror.", "{0} aynada brandanın sallandığını gördü.", "{0} sieht im Spiegel die Plane flattern."),
            new Line(MomentLoadTie, "Stop and tie it", "Durup bağla", "Anhalten, festzurren"),
            new Line(MomentLoadRisk, "Keep going", "Hiç durma", "Einfach weiter"),
            new Line(MomentLoadTied, "The load is safe. The customer left a tip.", "Yük sağlam, müşteri bahşiş verdi.", "Die Ladung sitzt. Der Kunde gab Trinkgeld."),
            new Line(MomentLoadWon, "Lucky! The load stayed in place.", "Şansın yaver gitti, yük yerinde kaldı.", "Glück gehabt! Die Ladung blieb an ihrem Platz."),
            new Line(MomentLoadLost, "A box fell off. You paid for it.", "Bir koli düştü, parasını ödedin.", "Eine Kiste fiel herunter. Du hast sie bezahlt."),
            new Line(MomentLoadShort, "Loose load", "Gevşek yük", "Lose Ladung"),
            new Line(MomentFuelTitle, "Cheap diesel", "Ucuz mazot", "Günstiger Diesel"),
            new Line(MomentFuelStory, "{0} sees a cheap station with a long queue.", "{0} ucuz bir istasyon gördü, önünde kuyruk var.", "{0} sieht eine günstige Tankstelle mit Schlange."),
            new Line(MomentFuelQueue, "Join the queue", "Sıraya gir", "Anstellen"),
            new Line(MomentFuelHaggle, "Haggle elsewhere", "Başka yerde pazarlık", "Woanders handeln"),
            new Line(MomentFuelQueued, "The tank is full, and it was cheap.", "Depo ucuza doldu.", "Der Tank ist voll, und günstig war es."),
            new Line(MomentFuelWon, "The haggling worked, without a queue.", "Pazarlık tuttu, sıra da beklemedin.", "Der Handel klappte, ganz ohne Schlange."),
            new Line(MomentFuelLost, "Long talk, no discount.", "Pazarlık uzadı, indirim çıkmadı.", "Lange geredet, kein Rabatt."),
            new Line(MomentFuelShort, "Cheap diesel", "Ucuz mazot", "Günstiger Diesel"),
            new Line(MomentSooner, "{0} sooner", "{0} erken", "{0} früher"),
            new Line(MomentLater, "{0} later", "{0} geç", "{0} später"),
            new Line(DiaryRerouted, "Route changed", "Rota değişti", "Route geändert"),
            new Line(TrafficTitle, "Road report", "Yol durumu", "Straßenlage"),
            new Line(TrafficMine, "{0} on your way", "Yolunda {0} olay", "{0} auf deiner Strecke"),
            new Line(TrafficClear, "Your way is clear", "Yolun açık", "Deine Strecke ist frei"),
            new Line(TrafficCount, "{0} on the roads", "Yollarda {0} olay", "{0} auf den Straßen"),
            new Line(TrafficMineHead, "On your way", "Senin yolunda", "Auf deiner Strecke"),
            new Line(TrafficOtherHead, "Other roads", "Diğer yollar", "Andere Straßen"),
            new Line(TrafficEnds, "ends in {0}", "{0} sonra biter", "endet in {0}"),
            new Line(TrafficEndsSoon, "ending now", "birazdan biter", "endet gleich"),
            new Line(TrafficArea, "Around {0}", "{0} çevresi", "Rund um {0}"),
            new Line(TrafficUpTo, "up to {0}", "en çok {0}", "bis zu {0}"),
            new Line(TrafficRoads, "{0} roads", "{0} yol", "{0} Straßen"),
            new Line(CityWarehouseBonus, "Warehouse bonus: {0} on net profit", "Depo bonusu: net kâra {0}", "Lagerbonus: {0} auf den Nettogewinn"),
            new Line(CityWarehouseOwn, "Your warehouse", "Deponuz", "Dein Lager"),
            new Line(CityWarehouseRamps, "{0} ramps", "{0} rampa", "{0} Rampen"),
            new Line(CityWarehouseBonusBadge, "{0} net profit bonus", "{0} net kâr bonusu", "{0} Bonus auf den Nettogewinn"),
            new Line(CityAllJobs, "All jobs ›", "Tüm işler ›", "Alle Aufträge ›"),
            new Line(CityGoToJob, "Go to job", "İşe Git", "Zum Auftrag"),
            new Line(CountdownOfferEnds, "Offer ends in {0}", "Teklif bitişine {0}", "Angebot endet in {0}"),
            new Line(CountdownUnderMinute, "less than {0}", "{0}'dan az", "weniger als {0}"),
            new Line(CountdownExpired, "Expired", "Süresi doldu", "Abgelaufen"),
            new Line(CountdownArrival, "Arrives in {0}", "Varışa {0}", "Ankunft in {0}"),
            new Line(CountdownArrivalDue, "Arriving now", "Varmak üzere", "Kommt gleich an"),
            new Line(RouteStepAssignLocked, "Truck and driver are picked once the contract is accepted.", "Araç ve şoför, sözleşme kabul edilince seçilir.", "Lkw und Fahrer wählst du, sobald der Auftrag angenommen ist."),
            new Line(RouteStepDepartLocked, "Accept the contract and pick a truck and driver first.", "Önce sözleşmeyi kabul et, sonra araç ve şoför seç.", "Nimm zuerst den Auftrag an und wähle Lkw und Fahrer."),
            new Line(CountdownArrivalClock, "{0} ({1})", "{0} ({1})", "{0} ({1})"),
            new Line(RouteCrewChange, "Change", "Değiştir", "Ändern"),
            new Line(HudDemo, "Demo", "Demo", "Demo"),
            new Line(CountdownOfferShort, "Offer {0}", "Teklif {0}", "Angebot {0}"),
            new Line(FleetTabTrucks, "Trucks", "Tırlar", "Lkw"),
            new Line(FleetTabDrivers, "Drivers", "Şoförler", "Fahrer"),
            new Line(FleetTabTrailers, "Trailers", "Dorseler", "Anhänger"),
            new Line(FleetCountTrucks, "{0} trucks", "{0} tır", "{0} Lkw"),
            new Line(FleetCountDrivers, "{0} drivers", "{0} şoför", "{0} Fahrer"),
            new Line(FleetCountIdle, "{0} idle", "{0} boşta", "{0} frei"),
            new Line(FleetBuy, "Buy", "Satın al", "Kaufen"),
            new Line(FleetShowOnMap, "Show on map", "Haritada göster", "Auf der Karte zeigen"),
            new Line(FleetLabelTruck, "Truck", "Tır", "Lkw"),
            new Line(FleetLabelDriver, "Driver", "Şoför", "Fahrer"),
            new Line(FleetLabelTrailer, "Trailer", "Dorse", "Anhänger"),
            new Line(FleetRoute, "Route", "Rota", "Route"),
            new Line(FleetArrival, "Arrival", "Varış", "Ankunft"),
            new Line(FleetTruckNone, "No truck", "Tır yok", "Kein Lkw"),
            new Line(FleetTrailerNone, "No trailer", "Dorse yok", "Kein Anhänger"),
            new Line(FleetRouteNone, "Not on the road", "Yolda değil", "Nicht unterwegs"),
            new Line(FleetEmptyTrailers, "No trailers yet", "Henüz dorsen yok", "Noch keine Anhänger"),
            new Line(FleetEmptyShopLink, "See the shop \u203A", "Mağazaya bak \u203A", "Zum Shop \u203A"),
            new Line(FleetErrorTitle, "Fleet couldn't load", "Filo yüklenemedi", "Flotte konnte nicht geladen werden"),
            new Line(FleetRetry, "Try again", "Tekrar Dene", "Erneut versuchen"),
            new Line(ShopTitle, "Shop", "Mağaza", "Shop"),
            new Line(ShopTruckDriver, "Truck + driver", "Tır + şoför", "Lkw + Fahrer"),
            new Line(ShopLocked, "Level {0} required", "Seviye {0} gerekli", "Stufe {0} erforderlich"),
            new Line(ShopInsufficient, "Not enough LGC", "LGC yetersiz", "Nicht genug LGC"),
            new Line(ShopConfirmTitle, "Purchase", "Satın alma", "Kauf"),
            new Line(ShopConfirmBody, "{0} \u2014 {1}. Buy it?", "{0} \u2014 {1}. Satın alınsın mı?", "{0} \u2014 {1}. Kaufen?"),
            new Line(ShopCancel, "Cancel", "Vazgeç", "Abbrechen"),
            new Line(ShopEmpty, "Nothing to buy right now", "Şu an satılık bir şey yok", "Gerade gibt es nichts zu kaufen"),
            new Line(ShopError, "Shop couldn't load", "Mağaza yüklenemedi", "Shop konnte nicht geladen werden"),
            new Line(ShopStarterPending, "Starter fleet is being set up", "Başlangıç filosu hazırlanıyor", "Startflotte wird eingerichtet"),
            new Line(ShopUnavailable, "Not available right now", "Şu an alınamaz", "Derzeit nicht verfügbar"),
            new Line(ShopLoading, "Loading offers…", "Teklifler yükleniyor…", "Angebote werden geladen…"),
            new Line(ShopFundsMessage, "Not enough LGC. Complete deliveries to earn more.", "LGC yetmiyor. Teslimat yaparak kazanabilirsin.", "Nicht genug LGC. Verdiene mehr mit Lieferungen."),
            new Line(ShopExpiredMessage, "This offer has expired. A new one is on its way.", "Bu teklifin süresi doldu. Yenisi geliyor.", "Dieses Angebot ist abgelaufen. Ein neues kommt gleich."),
            new Line(ShopConsumedMessage, "This offer was already bought. Check your fleet.", "Bu teklif zaten alındı. Filona bakabilirsin.", "Dieses Angebot wurde schon gekauft. Sieh in deiner Flotte nach."),
            new Line(ShopBoughtTruck, "Your new truck is ready", "Yeni tırın hazır", "Dein neuer Lkw ist bereit"),
            new Line(ShopBoughtDriver, "Your new driver is ready", "Yeni şoförün hazır", "Dein neuer Fahrer ist bereit"),
            new Line(ShopFindJob, "Find a job", "İş bul", "Auftrag finden"),
            new Line(ShopSeeFleet, "See in fleet", "Filoda gör", "In der Flotte zeigen"),
            new Line(StorePackAegean, "Aegean Line", "Ege Hattı", "Ägäis-Linie"),
            new Line(StorePackBlackSea, "Black Sea Line", "Karadeniz Hattı", "Schwarzmeer-Linie"),
            new Line(StorePackAnatolia, "Anatolian Line", "Anadolu Hattı", "Anatolien-Linie"),
            new Line(StoreFeatured, "Recommended", "Önerilen", "Empfohlen"),
            new Line(StoreCities, "{0} cities", "{0} şehir", "{0} Städte"),
            new Line(StoreCityOne, "{0} city", "{0} şehir", "{0} Stadt"),
            new Line(StoreGoldAmount, "{0} Gold", "{0} Altın", "{0} Gold"),
            new Line(StoreGoldUse, "{0} Gold opens any locked city", "{0} Altın bir kilitli şehri açar", "{0} Gold öffnen eine gesperrte Stadt"),
            new Line(StoreBadge, "Badge", "Rozet", "Abzeichen"),
            new Line(StoreOwned, "Yours", "Senin", "Gekauft"),
            new Line(StoreOwnedLine, "This pack is yours", "Bu paket senin", "Dieses Paket gehört dir"),
            new Line(StoreRestoredLine, "Restored · LGC and Gold are not given again", "Geri yüklendi · LGC ve Altın yeniden verilmez", "Wiederhergestellt · LGC und Gold gibt es nicht erneut"),
            new Line(StoreRefundedLine, "Refunded · you can buy it again", "İade edildi · yeniden alabilirsin", "Erstattet · du kannst es erneut kaufen"),
            new Line(StoreVerifying, "Checking", "Doğrulanıyor", "Wird geprüft"),
            new Line(StoreVerifyingLine, "Your payment is being checked, it takes a few seconds", "Ödemen doğrulanıyor, birkaç saniye sürer", "Deine Zahlung wird geprüft, das dauert einige Sekunden"),
            new Line(StorePending, "Pending", "Onay bekliyor", "Ausstehend"),
            new Line(StorePendingLine, "It arrives by itself once the payment is approved", "Ödemen onaylanınca kendiliğinden gelir", "Kommt von selbst, sobald die Zahlung freigegeben ist"),
            new Line(StoreOpening, "Opening", "Açılıyor", "Öffnet"),
            new Line(StoreOpeningLine, "The store is opening", "Mağaza açılıyor", "Der Store wird geöffnet"),
            new Line(StoreWaiting, "On its way", "Hazırlanıyor", "Unterwegs"),
            new Line(StoreWaitingLine, "Your payment came through, it arrives once we reach the server", "Ödemen alındı, sunucuya ulaşınca gelir", "Deine Zahlung ist da, es folgt bei der nächsten Verbindung"),
            new Line(StoreMessageFailed, "The purchase was not completed", "Satın alma tamamlanmadı", "Der Kauf wurde nicht abgeschlossen"),
            new Line(StoreMessageNotAllowed, "Purchases are switched off on this device", "Bu cihazda satın alma kapalı", "Käufe sind auf diesem Gerät deaktiviert"),
            new Line(StoreMessageUsed, "This purchase was already used", "Bu alım daha önce kullanılmış", "Dieser Kauf wurde schon eingelöst"),
            new Line(StoreMessageRefunded, "This purchase was refunded", "Bu alım iade edilmiş", "Dieser Kauf wurde erstattet"),
            new Line(StoreMessageInvalid, "The store did not confirm this payment", "Mağaza bu ödemeyi doğrulamadı", "Der Store hat die Zahlung nicht bestätigt"),
            new Line(StoreMessageOwned, "You already have this pack", "Bu paket zaten sende", "Du hast dieses Paket schon"),
            new Line(StoreMessageRestoreLimit, "This pack cannot be restored again", "Bu paket bir daha geri yüklenemez", "Dieses Paket lässt sich nicht mehr wiederherstellen"),
            new Line(StoreGoldLess, "{0} off (refund)", "İadeden {0} düşüldü", "Erstattung: \u2212{0}"),
            new Line(StoreRestore, "Restore purchases", "Satın alımları geri yükle", "Käufe wiederherstellen"),
            new Line(StoreRestoreBusy, "Restoring…", "Geri yükleniyor…", "Wird geladen…"),
            new Line(StoreRestoreDone, "Purchases restored", "Satın alımların geri geldi", "Käufe wiederhergestellt"),
            new Line(StoreRestoreNothing, "Nothing to restore", "Geri yüklenecek alım yok", "Keine Käufe gefunden"),
            new Line(StoreRestoreFailed, "Not restored, try again", "Olmadı, tekrar dene", "Fehler, erneut versuchen"),
            new Line(StoreNoPrice, "No price", "Fiyat yok", "Kein Preis"),
            new Line(StoreNoPriceLine, "The store gave no price, try again a little later", "Mağazadan fiyat gelmedi, biraz sonra yeniden dene", "Der Store nennt keinen Preis, versuch es später erneut"),
            new Line(StoreDeducted, "Total · {0} off for a refund", "Toplam · iadeden {0} düşüldü", "Gesamt · {0} Abzug (Erstattung)"),
            new Line(StoreCityOpened, "Opened", "Açıldı", "Geöffnet"),
            new Line(StoreCityPaid, "Paid out", "Karşılığı verildi", "Gutgeschrieben"),
            new Line(StoreGoldNothing, "Every city is open, you need no more Gold", "Bütün şehirler açık, Altına gerek kalmadı", "Alle Städte sind offen, du brauchst kein Gold mehr"),
            new Line(StoreGoldCovers, "Your Gold is enough for every city left", "Altının kalan bütün şehirlere yetiyor", "Dein Gold reicht für alle übrigen Städte"),
            new Line(StoreError, "The packs could not be loaded", "Paketler yüklenemedi", "Pakete konnten nicht geladen werden"),
            new Line(StoreRefundPack, "{0} was refunded.", "{0} iade edildi.", "Die {0} wurde erstattet."),
            new Line(StoreRefundGold, "A Gold purchase was refunded.", "Bir Altın alımın iade edildi.", "Ein Goldkauf wurde erstattet."),
            new Line(StoreRefundCity, "{0} city is locked again.", "{0} şehir yeniden kilitlendi.", "{0} Stadt ist wieder gesperrt."),
            new Line(StoreRefundCities, "{0} cities are locked again.", "{0} şehir yeniden kilitlendi.", "{0} Städte sind wieder gesperrt."),
            new Line(StoreRefundOwed, "{0} comes off your next purchase.", "{0} sonraki alımından düşülecek.", "{0} werden beim nächsten Kauf abgezogen."),
            new Line(StoreDonePack, "The {0} is yours!", "{0} senin!", "Die {0} gehört dir!"),
            new Line(StoreDoneGold, "Your Gold is here!", "Altının geldi!", "Dein Gold ist da!"),
            new Line(StoreDoneCity, "{0} new city", "{0} yeni şehir", "{0} neue Stadt"),
            new Line(StoreDoneCities, "{0} new cities", "{0} yeni şehir", "{0} neue Städte"),
            new Line(StoreDoneMap, "See on the map", "Haritada gör", "Auf der Karte zeigen"),
            new Line(StoreGuestTitle, "You are playing as a guest", "Misafir oynuyorsun", "Du spielst als Gast"),
            new Line(StoreGuestBody, "If you change phones, your company stays behind. Link your account and it comes with you.", "Telefonun değişirse şirketin gelmez. Hesabını bağlarsan seninle gelir.", "Bei einem neuen Handy bleibt deine Firma zurück. Verbinde dein Konto, dann kommt sie mit."),
            new Line(StoreGuestGold, "Gold cannot be restored.", "Altın geri yüklenmez.", "Gold lässt sich nicht wiederherstellen."),
            new Line(StoreGuestLink, "Link my account first", "Önce hesabımı bağla", "Erst Konto verbinden"),
            new Line(StoreGuestBuy, "Buy as guest", "Misafir olarak al", "Als Gast kaufen"),
            new Line(StoreDeleteWarning, "Your Gold and your purchases are deleted too, without a refund.", "Altının ve satın aldıkların da silinir, para iadesi yapılmaz.", "Auch dein Gold und deine Käufe werden gelöscht, ohne Erstattung."),
            new Line(CityGoldBody, "Opens now for {0}, at any level. You have {1}.", "{0} ile hemen açılır, seviye şartı yok. Cüzdanında {1} var.", "Öffnet sofort für {0}, ohne Stufe. Du hast {1}."),
            new Line(CityUnlockGoldShort, "You do not have enough Gold.", "Altının yetmiyor.", "Dein Gold reicht nicht."),
            new Line(StoreOnce, "Bought once · jobs from the new cities come one by one", "Bir kez alınır · Yeni şehirlerin işleri sırayla gelir", "Einmaliger Kauf · Aufträge aus neuen Städten folgen nach und nach"),
            new Line(StoreForYou, "With this pack", "Bu paketle", "Mit diesem Paket"),
            new Line(StoreCityOpens, "Opens", "Açılacak", "Wird geöffnet"),
            new Line(StoreCityIsOpen, "Already open", "Zaten açık", "Schon offen"),
            new Line(StoreCityByGold, "Opened with Gold", "Altınla açılmış", "Mit Gold geöffnet"),
            new Line(StoreGoldBack, "{0} Gold comes back", "{0} Altın geri gelir", "{0} Gold zurück"),
            new Line(StoreTotal, "Total", "Toplam", "Gesamt"),
            new Line(StoreOpens, "{0} cities open", "{0} şehir açılır", "{0} neue Städte"),
            new Line(StoreOpensOne, "{0} city opens", "{0} şehir açılır", "{0} neue Stadt"),
            new Line(StoreTabPacks, "Packs", "Paketler", "Pakete"),
            new Line(StoreTabFleet, "Trucks and drivers", "Tır ve şoför", "Lkw und Fahrer"),
            new Line(CityOpenTitle, "Open this city", "Bu şehri aç", "Diese Stadt öffnen"),
            new Line(CityLgcAtLevel, "LGC from level {0} · Gold any time", "LGC {0}. seviyede · Altınla şimdi", "LGC ab Stufe {0} · Gold sofort"),
            new Line(CityInPack, "Included in {0}", "Bu şehir {0} paketinde", "Im Paket {0}"),
            new Line(HqTitle, "Choose your headquarters", "Merkez şehrini seç", "Wähle deinen Hauptsitz"),
            new Line(HqBody, "Chosen once. Your facility is built here, and the two nearest cities open for free.", "Bir kez seçilir. Tesisin burada kurulur, en yakın iki şehir ücretsiz açılır.", "Wird einmal gewählt. Deine Anlage entsteht hier, die zwei nächsten Städte öffnen kostenlos."),
            new Line(HqSearch, "Search city", "Şehir ara", "Stadt suchen"),
            new Line(HqNone, "No city found", "Şehir bulunamadı", "Keine Stadt gefunden"),
            new Line(HqPick, "Pick a city", "Bir şehir seç", "Wähle eine Stadt"),
            new Line(HqChoose, "Make {0} my HQ", "{0} merkezim olsun", "{0} als Hauptsitz"),
            new Line(HqConfirmTitle, "{0} as your headquarters?", "{0} merkezin olsun mu?", "{0} als Hauptsitz?"),
            new Line(HqConfirmBody, "This choice is final. Your facility is built in {0} and your trucks start from there.", "Bu seçim geri alınamaz. Tesisin {0} şehrinde kurulur, tırların oradan yola çıkar.", "Diese Wahl ist endgültig. Deine Anlage entsteht in {0}, deine Lkw starten von dort."),
            new Line(HqConfirmYes, "Confirm", "Onayla", "Bestätigen"),
            new Line(HqConfirmNo, "Back", "Vazgeç", "Zurück"),
            new Line(HqBusy, "Saving…", "Kaydediliyor…", "Wird gespeichert…"),
            new Line(HqFailed, "Your headquarters was not saved. Try again.", "Merkez kaydedilemedi. Tekrar dene.", "Hauptsitz nicht gespeichert. Versuche es erneut."),
            new Line(HqOffline, "No connection to the game server. Try again later.", "Oyun sunucusuna bağlanılamadı. Daha sonra tekrar dene.", "Keine Verbindung zum Spielserver. Versuche es später erneut."),
            new Line(HqDoneTitle, "Your headquarters: {0}", "Merkezin: {0}", "Dein Hauptsitz: {0}"),
            new Line(HqDoneBody, "{0} and {1} are now open for free.", "{0} ve {1} ücretsiz açıldı.", "{0} und {1} sind jetzt kostenlos geöffnet."),
            new Line(HqDoneBodyNone, "Your facility is here now.", "Tesisin artık burada.", "Deine Anlage ist jetzt hier."),
            new Line(HqContinue, "Continue", "Devam", "Weiter"),
            new Line(CityLockedPlain, "Locked", "Kilitli", "Gesperrt"),
            new Line(CityLocked, "Locked · level {0}", "Kilitli · {0}. seviye", "Gesperrt · Stufe {0}"),
            new Line(CityLockedEmpty, "Unlock this city to take jobs here.", "Buradan iş almak için şehri aç.", "Schalte die Stadt frei, um hier Aufträge zu nehmen."),
            new Line(CityUnlock, "Unlock · {0}", "Aç · {0}", "Freischalten · {0}"),
            new Line(CityUnlockTitle, "Unlock {0}?", "{0} açılsın mı?", "{0} freischalten?"),
            new Line(CityUnlockBody, "{0} is paid from your balance. Then you can take jobs from and to this city.", "Bakiyenden {0} ödenir. Sonra bu şehirden ve bu şehre iş alabilirsin.", "{0} werden von deinem Guthaben bezahlt. Danach kannst du Aufträge von und nach dieser Stadt nehmen."),
            new Line(CityUnlockBonus, "First delivery here: +{0} bonus.", "Bu şehre ilk sevkiyatta +{0} bonus.", "Erste Lieferung hierher: +{0} Bonus."),
            new Line(CityUnlockYes, "Unlock", "Aç", "Freischalten"),
            new Line(CityUnlockNo, "Back", "Vazgeç", "Zurück"),
            new Line(CityUnlockBusy, "Unlocking…", "Açılıyor…", "Wird freigeschaltet…"),
            new Line(CityUnlockDoneTitle, "{0} is open!", "{0} açıldı!", "{0} ist frei!"),
            new Line(CityUnlockDoneBody, "You can now take jobs from and to {0}.", "Artık {0} şehrinden ve şehrine iş alabilirsin.", "Du kannst jetzt Aufträge von und nach {0} nehmen."),
            new Line(CityUnlockOk, "Great", "Harika", "Super"),
            new Line(CityUnlockLevel, "Reach level {0} to unlock this city.", "Bu şehri açmak için {0}. seviyeye ulaş.", "Erreiche Stufe {0}, um diese Stadt freizuschalten."),
            new Line(CityUnlockFunds, "Not enough LGC for this city yet.", "Bu şehir için henüz yeterli LGC yok.", "Noch nicht genug LGC für diese Stadt."),
            new Line(CityUnlockFailed, "The city was not unlocked. Try again.", "Şehir açılamadı. Tekrar dene.", "Die Stadt wurde nicht freigeschaltet. Versuche es erneut."),
            new Line(JobsCityBonus, "New city bonus: +{0} · first delivery only", "Yeni şehir bonusu: +{0} · yalnız bu şehre ilk sevkiyatta", "Neue-Stadt-Bonus: +{0} · nur bei der ersten Lieferung"),
            new Line(CityUnlockAtLevel, "Opens at level {0}", "{0}. seviyede açılır", "Ab Stufe {0} freischaltbar"),
            new Line(CityTypical, "Known for: {0} · {1}", "Öne çıkan: {0} · {1}", "Typisch: {0} · {1}"),
            new Line(CityTypicalTitle, "Known for", "Öne çıkan", "Typisch"),
            new Line(JobsCityBonusShort, "+{0} bonus", "+{0} bonus", "+{0} Bonus"),
            new Line(JobsBoardSend, "Send {0}", "{0} yola çıksın", "{0} losschicken"),
            new Line(JobsBoardCount, "jobs: {0}", "{0} iş", "Aufträge: {0}"),
            new Line(JobsBoardWaiting, "Not left yet", "Yola çıkmadı", "Noch nicht los"),
            new Line(JobsBoardNone, "No job for this truck", "Bu tıra uygun iş yok", "Kein Auftrag für diesen Lkw"),
            new Line(JobsBoardRest, "It can take a job once it is ready.", "Hazır olunca yeniden iş alabilir.", "Sobald er bereit ist, kann er wieder fahren."),
            new Line(JobsBoardTrucks, "My trucks", "Tırlarım", "Meine Lkw"),
            new Line(JobsBoardFrom, "From", "Kalkış", "Start"),
            new Line(JobsBoardTo, "To", "Varış", "Ziel"),
            new Line(JobsBoardBuy, "Buy a truck", "Yeni tır al", "Lkw kaufen"),
            new Line(JobsBoardNoPast, "No past jobs yet.", "Henüz geçmiş işin yok.", "Noch keine früheren Aufträge."),
            new Line(FirstJobPickCardBody, "The pay is on each card. Any of them will do.", "Kazancın kartın üstünde yazıyor. İstediğini seçebilirsin.", "Der Lohn steht auf der Karte. Nimm, welchen du willst."),
            new Line(HqFreePreview, "Opens free: {0}, {1}", "Ücretsiz açılacak: {0}, {1}", "Kostenlos dazu: {0}, {1}"),
            new Line(CityLockedJobs, "Unlock this city to take jobs from here", "Bu şehri açınca buradan iş alabilirsin", "Schalte diese Stadt frei, um hier Aufträge anzunehmen"),
            new Line(HqOther, "Another city", "Başka şehir", "Andere Stadt"),
            new Line(HqFreeTitle, "These two open for free", "Bu iki şehir ücretsiz açılır", "Diese zwei öffnen kostenlos"),
            new Line(HqDoneBodyBonus, "{0} and {1} are open for free. Their first delivery pays a bonus.", "{0} ve {1} ücretsiz açıldı. İlk sevkiyatları bonus kazandırır.", "{0} und {1} sind kostenlos offen. Die erste Lieferung bringt einen Bonus."),
            new Line(SetupTitle, "Name your company", "Şirketine bir ad ver", "Gib deinem Unternehmen einen Namen"),
            new Line(SetupBody, "It goes up on your depot's sign.", "Deponun tabelasında bu ad yazacak.", "Er kommt auf das Schild deines Depots."),
            new Line(SetupHint, "Type a name", "Bir ad yaz", "Namen eingeben"),
            new Line(SetupSuggestion, "Star Logistics", "Yıldız Lojistik", "Stern Logistik"),
            new Line(SetupSuggestionB, "North Haul", "Kuzey Kargo", "Nordwind"),
            new Line(SetupSuggestionC, "Blue Road", "Mavi Yol", "Blauweg"),
            new Line(SetupSuggestionD, "Windward", "Rüzgar Kargo", "Fernweg"),
            new Line(SetupSuggestionE, "Red Lorry", "Kızıl Tır", "Roter Laster"),
            new Line(SetupSuggestionF, "Long Road", "Uzun Yol", "Silberweg"),
            new Line(SetupContinue, "Continue", "Devam", "Weiter"),
            new Line(SetupBusy, "Setting up your company…", "Şirketin kuruluyor…", "Dein Unternehmen wird eingerichtet…"),
            new Line(SetupFailedTitle, "Setting up your company", "Şirketin kuruluyor", "Dein Unternehmen wird eingerichtet"),
            new Line(SetupFailed, "Setup didn't finish. Check your connection and try again.", "Kurulum tamamlanamadı. Bağlantını kontrol edip tekrar dene.", "Die Einrichtung ist nicht fertig geworden. Prüfe deine Verbindung und versuche es erneut."),
            new Line(SetupRetry, "Try again", "Tekrar dene", "Erneut versuchen"),
            new Line(SetupWaitTitle, "Getting your company ready", "Şirketin hazırlanıyor", "Dein Unternehmen wird vorbereitet"),
            new Line(SetupWaitBody, "This can take a moment. The game goes on by itself.", "Bu biraz sürebilir. Hazır olunca oyun kendiliğinden devam eder.", "Das kann einen Moment dauern. Sobald alles bereit ist, geht es von selbst weiter."),
            new Line(SetupWaitConnect, "Connecting to the server…", "Sunucuya bağlanıyoruz…", "Verbindung zum Server…"),
            new Line(SetupWaitFleet, "Getting your truck ready…", "Tırın hazırlanıyor…", "Dein Lkw wird vorbereitet…"),
            new Line(SetupWaitFacility, "Getting your facility ready…", "Tesisin hazırlanıyor…", "Deine Anlage wird vorbereitet…"),
            new Line(SetupWaitCities, "Getting the map ready…", "Harita hazırlanıyor…", "Die Karte wird vorbereitet…"),
            new Line(ConnectionTitle, "We cannot reach the server", "Sunucuya ulaşamıyoruz", "Der Server antwortet nicht"),
            new Line(ConnectionBody, "Your progress is safe on the server. We keep trying; the game goes on by itself as soon as it answers.", "İlerlemen sunucuda güvende. Biz denemeye devam ediyoruz; sunucu yanıt verince oyun kendiliğinden sürer.", "Dein Fortschritt ist auf dem Server sicher. Wir versuchen es weiter; sobald er antwortet, geht das Spiel von selbst weiter."),
            new Line(ConnectionOfflineTitle, "No internet connection", "İnternet bağlantısı yok", "Keine Internetverbindung"),
            new Line(ConnectionOfflineBody, "The game needs the internet. Your progress is safe on the server; check your connection.", "Oyun internetle çalışır. İlerlemen sunucuda güvende; bağlantını kontrol et.", "Das Spiel braucht das Internet. Dein Fortschritt ist auf dem Server sicher; prüfe deine Verbindung."),
            new Line(ConnectionTrying, "Trying to connect…", "Bağlanmayı deniyoruz…", "Verbindung wird aufgebaut…"),
            new Line(HelpTitle, "Help", "Yardım", "Hilfe"),
            new Line(HelpBody, "Something wrong, or an idea for the game? Write to us. With your player number we find your company at once.", "Bir sorun mu var, oyun için bir fikrin mi? Bize yaz. Oyuncu numaranla şirketini hemen buluruz.", "Ein Problem oder eine Idee fürs Spiel? Schreib uns. Mit deiner Spielernummer finden wir deine Firma sofort."),
            new Line(HelpPlayer, "Player number", "Oyuncu numaran", "Spielernummer"),
            new Line(HelpCopy, "Copy", "Kopyala", "Kopieren"),
            new Line(HelpCopied, "Copied", "Kopyalandı", "Kopiert"),
            new Line(HelpWrite, "Write an e-mail", "E-posta yaz", "E-Mail schreiben"),
            new Line(HelpPrivacy, "Privacy policy", "Gizlilik politikası", "Datenschutz"),
            new Line(KeepCompanyBody, "Your company is growing. As a guest it lives on this phone only; sign in and it stays yours on every device.", "Şirketin büyüyor. Misafir oynarken yalnız bu telefonda durur; giriş yaparsan her cihazda senin kalır.", "Deine Firma wächst. Als Gast lebt sie nur auf diesem Handy; melde dich an, dann bleibt sie auf jedem Gerät deine."),
            new Line(SetupNameTooShort, "The name needs at least {0} characters.", "Ad en az {0} karakter olmalı.", "Der Name braucht mindestens {0} Zeichen."),
            new Line(SetupNameTooLong, "The name can have at most {0} characters.", "Ad en fazla {0} karakter olabilir.", "Der Name darf höchstens {0} Zeichen haben."),
            new Line(SetupNameInvalidCharacters, "Letters, digits and spaces only.", "Yalnız harf, rakam ve boşluk.", "Nur Buchstaben, Ziffern und Leerzeichen."),
            new Line(SetupNameBlocked, "This name can't be used.", "Bu ad kullanılamaz.", "Dieser Name kann nicht verwendet werden."),
            new Line(RenameOpen, "Change name", "Adı değiştir", "Umbenennen"),
            new Line(RenameTitle, "A new name for your company", "Şirketine yeni bir ad", "Ein neuer Name"),
            new Line(RenameFree, "Change for free", "Ücretsiz değiştir", "Kostenlos ändern"),
            new Line(RenamePaid, "Change", "Değiştir", "Ändern"),
            new Line(RenameLater, "The first change is free, every later one is {0}.", "İlk değişiklik ücretsiz, sonrakilerin her biri {0}.", "Die erste Änderung ist kostenlos, jede weitere kostet {0}."),
            new Line(RenamePrice, "Your depot's sign changes too. Price: {0}.", "Deponun tabelası da değişir. Bedeli {0}.", "Auch das Schild deines Depots ändert sich. Preis: {0}."),
            new Line(RenameCancel, "Not now", "Vazgeç", "Abbrechen"),
            new Line(RenameBusy, "Changing the name…", "Ad değişiyor…", "Name wird geändert…"),
            new Line(TeamGiftTitle, "Your team is growing", "Ekibin büyüyor", "Dein Team wächst"),
            new Line(TeamGiftBody, "You reached level {0}. This truck and its driver are your gift.", "Seviye {0} oldun. Bu tır ve şoförü sana hediye.", "Du hast Stufe {0} erreicht. Dieser Lkw und sein Fahrer sind dein Geschenk."),
            new Line(TeamGiftTake, "Welcome them", "Ekibe al", "Ins Team holen"),
            new Line(TeamGiftFailed, "No answer. Tap once more.", "Yanıt gelmedi. Bir kez daha dokun.", "Keine Antwort. Tippe noch einmal."),
            new Line(RenameFailed, "The name did not change. Try again.", "Ad değişmedi. Tekrar dene.", "Der Name wurde nicht geändert. Versuche es erneut."),
        };

        /// <summary>The backend refused with a reason the game can say: an answer, never "no answer yet".</summary>
        public static bool IsAnswer(string detailsCode)
        {
            var key = CommandErrorKey(detailsCode);
            return key != JobsAcceptUnavailable && key != JobsAcceptUncertain;
        }

        public static string CommandErrorKey(string detailsCode)
        {
            switch (detailsCode)
            {
                case "UNAUTHENTICATED":
                    return JobsAcceptUnauthenticated;
                case "PERMISSION_DENIED":
                    return JobsAcceptDenied;
                case "INVALID_ARGUMENT":
                    return JobsAcceptInvalid;
                case "IDEMPOTENCY_CONFLICT":
                    return JobsAcceptConflict;
                case "OFFER_EXPIRED":
                case "CONTRACT_EXPIRED":
                    return JobsAcceptExpired;
                case "CONTRACT_NOT_OFFERED":
                    return JobsAcceptNotOffered;
                case "CONTRACT_INELIGIBLE":
                    return JobsAcceptIneligible;
                case "NO_AVAILABLE_TRUCK":
                    return JobsNoFreeTruck;
                case "NO_AVAILABLE_DRIVER":
                    return JobsNoFreeDriver;
                case "EQUIPMENT_BUSY":
                    return JobsEquipmentBusy;
                case "CONTRACT_QUOTA_REACHED":
                    return JobsAcceptQuota;
                case "RETRY_LATER":
                    return JobsAcceptUncertain;
                case "LIVE_HOLD":
                    return ErrorLiveHold;
                case "COMMAND_RATE_LIMITED":
                    return ErrorCommandRateLimited;
                case "ROUTE_NOT_AVAILABLE":
                    return ErrorRouteNotAvailable;
                case "REROUTE_LIMIT_REACHED":
                    return ErrorRerouteLimitReached;
                default:
                    return JobsAcceptUnavailable;
            }
        }

        /// <summary>A screen's read-error line: the rate-limit copy when the read was rate limited, else its own.</summary>
        public static string ReadErrorKey(bool rateLimited, string fallbackKey)
        {
            return rateLimited ? ErrorReadRateLimited : fallbackKey;
        }

        /// <summary>The backend's cargo ids (FB12) in the order of <see cref="BackendCargoKeys"/>.</summary>
        public static readonly string[] BackendCargoIds =
        {
            "lc_dev_general_freight_v1",
            "lc_cargo_general_v1",
            "lc_cargo_textiles_v1",
            "lc_cargo_machinery_v1",
            "lc_cargo_building_v1",
            "lc_cargo_furniture_v1",
            "lc_cargo_frozen_food_v1",
            "lc_cargo_fresh_produce_v1",
            "lc_cargo_dairy_v1",
            "lc_cargo_pharma_v1",
            "lc_cargo_dry_food_v1",
        };

        static readonly string[] BackendCargoKeys =
        {
            JobsCargoGeneralFreight,
            JobsCargoGeneral,
            JobsCargoTextiles,
            JobsCargoMachinery,
            JobsCargoBuilding,
            JobsCargoFurniture,
            JobsCargoFrozenFood,
            JobsCargoFreshProduce,
            JobsCargoDairy,
            JobsCargoPharma,
            JobsCargoDryFood,
        };

        /// <summary>The Ops key of a backend cargo id, or empty for an unknown id (the caller shows "Unknown cargo").</summary>
        public static string CargoKey(string cargoId)
        {
            if (string.IsNullOrEmpty(cargoId))
                return "";
            for (var i = 0; i < BackendCargoIds.Length; i++)
            {
                if (string.Equals(BackendCargoIds[i], cargoId, System.StringComparison.Ordinal))
                    return BackendCargoKeys[i];
            }

            return "";
        }

        public static string TitleKey(MapModule module)
        {
            switch (module)
            {
                case Map.MapModule.Jobs:
                    return TitleJobs;
                case Map.MapModule.Warehouses:
                    return TitleWarehouses;
                case Map.MapModule.Road:
                    return TitleRoad;
                default:
                    return TitleFleet;
            }
        }

        public static string BodyKey(MapModule module)
        {
            switch (module)
            {
                case Map.MapModule.Jobs:
                    return BodyJobs;
                case Map.MapModule.Warehouses:
                    return BodyWarehouses;
                case Map.MapModule.Road:
                    return BodyRoad;
                default:
                    return BodyFleet;
            }
        }
    }
}
