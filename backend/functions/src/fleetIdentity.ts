import { createHash } from "node:crypto";
import { canonicalJson } from "./commands";
import { invalid } from "./economyModel";

/**
 * FLEET_CONTRACT "Plaka ve sürücü adı eki" (13 Dec 2026). Fictional truck plates and driver names for display.
 * Plate `06 LX NNN`: Ankara code 06, letter group LX (X is not in the Turkish alphabet, so no real plate matches).
 * Frozen lists: changing them renames every derived value.
 */
export const PLATE_PREFIX = "06 LX ";
export const MAX_PLATE_NUMBER = 999;
/** Same id as fleet.ts STARTER_TRUCK; kept here to avoid an import cycle with logisticsModel. */
const STARTER_TRUCK_ID = "starter_truck";
const PLATE_PATTERN = /^06 LX ([0-9]{3})$/;
export const DRIVER_GIVEN_NAMES = [
  "Murat", "Ahmet", "Mehmet", "Emre", "Burak", "Hakan", "Serkan", "Oğuz", "Kerem", "Volkan",
  "Ayşe", "Fatma", "Zeynep", "Elif", "Selin", "Merve", "Ece", "Deniz", "Can", "Gökhan",
] as const;
export const DRIVER_SURNAME_INITIALS = ["A", "B", "C", "D", "E", "G", "H", "K", "M", "O", "S", "T", "Y", "Ç", "Ş"] as const;

function seed(companyId: string, assetId: string): number {
  return createHash("sha256").update(canonicalJson({ companyId, assetId })).digest().readUInt32BE(0);
}
export function formatPlate(n: number): string {
  if (!Number.isSafeInteger(n) || n < 1 || n > MAX_PLATE_NUMBER) invalid();
  return PLATE_PREFIX + String(n).padStart(3, "0");
}
/** Number of a well-formed plate, or null. */
export function plateNumber(value: unknown): number | null {
  if (typeof value !== "string") return null;
  const match = PLATE_PATTERN.exec(value);
  const n = match ? Number(match[1]) : 0;
  return n >= 1 && n <= MAX_PLATE_NUMBER ? n : null;
}
/**
 * What the player reads (FLEET_CONTRACT "Plaka ve sürücü adı eki", 27 Dec): the stored number under the province code of the
 * company's headquarters. A headquarters is chosen once, so a plate never changes afterwards; documents keep `06 LX NNN`.
 */
export function shownPlate(stored: string, headquartersCityId: string | null): string {
  const code = headquartersCityId === null ? null : /^tr-([0-9]{2})-/.exec(headquartersCityId)?.[1];
  return code ? code + stored.slice(2) : stored;
}
/** Second letter of the shown plate, one for every 99 trucks; frozen like the other lists. */
const PLATE_SERIES = "CDEFGHJKLMN";
/**
 * The plate in the game (FLEET_CONTRACT "Görünen plaka", 2 Jan 2027): province, two letters, two digits. A real Turkish plate with two
 * letters has three or four digits, so this one belongs to nobody. Made from the stored number on reading; documents do not change.
 */
export function plateText(stored: string, headquartersCityId: string | null): string {
  const n = (plateNumber(stored) ?? invalid()) - 1;
  return `${shownPlate(stored, headquartersCityId).slice(0, 2)} L${PLATE_SERIES[Math.floor(n / 99)]!} ${String(n % 99 + 1).padStart(2, "0")}`;
}
/** The country on the plate's blue band: the headquarters', from its city id. Everybody starts in Türkiye until a headquarters is chosen. */
export function plateCountry(headquartersCityId: string | null): string {
  return (/^([a-z]{2})-/.exec(headquartersCityId ?? "tr-")?.[1] ?? invalid()).toUpperCase();
}
/** Backfill-free plate for a truck document written before plates existed (old emulator data only). */
export function legacyPlate(companyId: string, assetId: string): string {
  return formatPlate(assetId === STARTER_TRUCK_ID ? 1 : 500 + (seed(companyId, assetId) % 500));
}
/** Stored plate if present, else the legacy derivation. Caller validates the document. */
export function effectivePlate(companyId: string, assetId: string, stored: unknown): string {
  return stored === undefined ? legacyPlate(companyId, assetId) : formatPlate(plateNumber(stored) ?? 0);
}
/** Smallest free number; deterministic for the same set of existing plates. */
export function nextPlate(used: Iterable<string>): string {
  const taken = new Set<number>();
  for (const plate of used) { const n = plateNumber(plate); if (n !== null) taken.add(n); }
  for (let n = 1; n <= MAX_PLATE_NUMBER; n++) if (!taken.has(n)) return formatPlate(n);
  return invalid();
}
/** Fictional display name, deterministic per company and driver id; never stored. */
export function driverName(companyId: string, assetId: string): string {
  const h = seed(companyId, assetId);
  const given = DRIVER_GIVEN_NAMES[h % DRIVER_GIVEN_NAMES.length]!;
  const initial = DRIVER_SURNAME_INITIALS[Math.floor(h / DRIVER_GIVEN_NAMES.length) % DRIVER_SURNAME_INITIALS.length]!;
  return `${given} ${initial}.`;
}
