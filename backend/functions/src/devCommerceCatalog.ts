import { configHash, EconomyConfig } from "./economyModel";
import { digest, LogisticsCatalog } from "./logisticsModel";
import { catalogApproval } from "./runtimeEnvironment";

/** İ6b (owner APPROVED 12 Dec 2026): the first dev commerce catalog (COMMERCE_CONTRACT "İ6b eki"). Never overwrite it. */
export const LOCAL_DEV_COMMERCE_VERSION = "lc_dev_commerce_v1";
/** 22 Dec 2026 (owner APPROVED): truck + driver packages for the shop (COMMERCE_CONTRACT "Mağaza eki"). v1 stays unchanged. */
export const LOCAL_DEV_COMMERCE_V2 = "lc_dev_commerce_v2";
/** Driver hire (economy table §4 / ECONOMY-00 candidate), minor units. */
export const DEV_DRIVER_PRICE = 500000;
/** Approved truck + driver totals for the 2nd, 3rd and 4th truck (80,000 / 120,000 / 170,000 LGC), minor units. */
export const DEV_TRUCK_WITH_DRIVER_PRICES = [8000000, 12000000, 17000000] as const;
/** Vehicle purchases open at level 3 (economy table §8, İ6 simulation). */
export const DEV_FLEET_REQUIRED_LEVEL = 3;

/** Prices only: which item a company is offered (by its truck count) is the future offer publisher's decision. */
export function devCommerceCatalogDocument(economy: EconomyConfig, logistics: LogisticsCatalog): Record<string, unknown> {
  return {
    schemaVersion: 1, version: LOCAL_DEV_COMMERCE_VERSION, approval: catalogApproval(),
    economyVersion: economy.version, economyHash: configHash(economy), rulesVersion: economy.rulesVersion,
    logisticsVersion: logistics.version, logisticsHash: digest(logistics),
    items: [
      ...DEV_TRUCK_WITH_DRIVER_PRICES.map((total, i) => ({ id: `lc_dev_truck_${i + 2}`, kind: "buyVehicle", catalogId: "lc_starter_truck",
        price: total - DEV_DRIVER_PRICE, requiredLevel: DEV_FLEET_REQUIRED_LEVEL, expectedLevel: 0 })),
      { id: "lc_dev_driver", kind: "hireDriver", catalogId: "lc_starter_driver", price: DEV_DRIVER_PRICE, requiredLevel: DEV_FLEET_REQUIRED_LEVEL, expectedLevel: 0 },
    ],
  };
}

/** Trucks are sold only with their driver; the item says which truck of the company it is (the 2nd, 3rd or 4th). */
export function devCommerceCatalogV2Document(economy: EconomyConfig, logistics: LogisticsCatalog): Record<string, unknown> {
  const v1 = devCommerceCatalogDocument(economy, logistics);
  return {
    ...v1, version: LOCAL_DEV_COMMERCE_V2,
    items: [
      ...DEV_TRUCK_WITH_DRIVER_PRICES.map((total, i) => ({ id: `lc_dev_truck_driver_${i + 2}`, kind: "buyTruckWithDriver", catalogId: "lc_starter_truck",
        driverCatalogId: "lc_starter_driver", price: total, truckPrice: total - DEV_DRIVER_PRICE, truckNumber: i + 2,
        requiredLevel: DEV_FLEET_REQUIRED_LEVEL, expectedLevel: 0 })),
      { id: "lc_dev_driver", kind: "hireDriver", catalogId: "lc_starter_driver", price: DEV_DRIVER_PRICE, requiredLevel: DEV_FLEET_REQUIRED_LEVEL, expectedLevel: 0 },
    ],
  };
}
