// A pre-v2 player's starter fleet, as stored before the logistics catalog repin (lc_dev_fleet_v1) and before the plate
// field (FLEET_CONTRACT "Plaka ve sürücü adı eki", 13 Dec): provisioning/starterFleet plus the two starter assets, no
// provisioning/logisticsCatalogRepin. The only computed values are the catalog hash (digest of the v1 catalog document)
// and the timestamps; `assignmentId` lets a test put the truck on an old delivery.
import { Timestamp } from 'firebase-admin/firestore';

export const PRE_V2_FLEET_VERSION = 'lc_dev_fleet_v1';
export const PRE_V2_ACQUIRED_AT = Timestamp.fromMillis(Date.parse('2026-12-09T10:00:00Z'));

/** [path, data] pairs under v2Companies/{companyId}. */
export function preV2StarterFleet({ companyId, catalogHash, truckAssignmentId = null }) {
  const root = `v2Companies/${companyId}`;
  const asset = (assetId, kind, catalogId, assignmentId) => ({ schemaVersion: 1, assetId, kind, companyId, catalogId,
    catalogVersion: PRE_V2_FLEET_VERSION, catalogHash, status: 'operational', assignmentId, acquiredAt: PRE_V2_ACQUIRED_AT });
  return [
    [`${root}/provisioning/starterFleet`, { schemaVersion: 1, companyId, packageVersion: 'lc_starter_pkg_v1', catalogVersion: PRE_V2_FLEET_VERSION,
      catalogHash, truckId: 'starter_truck', driverId: 'starter_driver', committedAt: PRE_V2_ACQUIRED_AT }],
    [`${root}/assets/starter_truck`, asset('starter_truck', 'truck', 'lc_starter_truck', truckAssignmentId)],
    [`${root}/assets/starter_driver`, asset('starter_driver', 'driver', 'lc_starter_driver', null)],
  ];
}
