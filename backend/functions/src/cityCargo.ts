// City character (CONTRACT_CONTRACT "Şehir karakteri eki", owner decision 24 Dec): each city's typical dry and cold cargo, drawn
// more often in the jobs that leave it. The one source of the table: lc_dev_contract_v10 pins it as cargoDraw.cityCargo and
// getMyCityState reports it (typicalCargoIds). Why each city has these: docs/design/sehir-karakteri-plani.md.
const GENERAL = "lc_cargo_general_v1", TEXTILES = "lc_cargo_textiles_v1", MACHINERY = "lc_cargo_machinery_v1", BUILDING = "lc_cargo_building_v1",
  FURNITURE = "lc_cargo_furniture_v1", DRY_FOOD = "lc_cargo_dry_food_v1";
const FROZEN = "lc_cargo_frozen_food_v1", PRODUCE = "lc_cargo_fresh_produce_v1", DAIRY = "lc_cargo_dairy_v1", PHARMA = "lc_cargo_pharma_v1";

export type CityCargo = { cityId: string; dryCargoId: string; coldCargoId: string };

/** The typical cargo's share of the draw, in basis points (50 %). */
export const TYPICAL_CARGO_SHARE_BPS = 5000;

/** [city, typical dry cargo, typical cold cargo], the 81 cities in id order. */
const TABLE: readonly (readonly [string, string, string])[] = [
  ["tr-01-adana", TEXTILES, PRODUCE],
  ["tr-02-adiyaman", TEXTILES, PRODUCE],
  ["tr-03-afyonkarahisar", BUILDING, FROZEN],
  ["tr-04-agri", GENERAL, DAIRY],
  ["tr-05-amasya", BUILDING, PRODUCE],
  ["tr-06-ankara", MACHINERY, PHARMA],
  ["tr-07-antalya", BUILDING, PRODUCE],
  ["tr-08-artvin", FURNITURE, FROZEN],
  ["tr-09-aydin", DRY_FOOD, DAIRY],
  ["tr-10-balikesir", DRY_FOOD, FROZEN],
  ["tr-11-bilecik", BUILDING, PRODUCE],
  ["tr-12-bingol", TEXTILES, DAIRY],
  ["tr-13-bitlis", BUILDING, DAIRY],
  ["tr-14-bolu", FURNITURE, FROZEN],
  ["tr-15-burdur", BUILDING, DAIRY],
  ["tr-16-bursa", MACHINERY, FROZEN],
  ["tr-17-canakkale", BUILDING, DAIRY],
  ["tr-18-cankiri", MACHINERY, DAIRY],
  ["tr-19-corum", DRY_FOOD, DAIRY],
  ["tr-20-denizli", TEXTILES, PRODUCE],
  ["tr-21-diyarbakir", BUILDING, PRODUCE],
  ["tr-22-edirne", DRY_FOOD, DAIRY],
  ["tr-23-elazig", BUILDING, FROZEN],
  ["tr-24-erzincan", GENERAL, DAIRY],
  ["tr-25-erzurum", GENERAL, DAIRY],
  ["tr-26-eskisehir", MACHINERY, DAIRY],
  ["tr-27-gaziantep", TEXTILES, FROZEN],
  ["tr-28-giresun", DRY_FOOD, FROZEN],
  ["tr-29-gumushane", DRY_FOOD, DAIRY],
  ["tr-30-hakkari", GENERAL, DAIRY],
  ["tr-31-hatay", BUILDING, PRODUCE],
  ["tr-32-isparta", FURNITURE, PRODUCE],
  ["tr-33-mersin", DRY_FOOD, PRODUCE],
  ["tr-34-istanbul", TEXTILES, PHARMA],
  ["tr-35-izmir", GENERAL, DAIRY],
  ["tr-36-kars", GENERAL, DAIRY],
  ["tr-37-kastamonu", FURNITURE, DAIRY],
  ["tr-38-kayseri", FURNITURE, FROZEN],
  ["tr-39-kirklareli", BUILDING, PHARMA],
  ["tr-40-kirsehir", MACHINERY, DAIRY],
  ["tr-41-kocaeli", MACHINERY, PHARMA],
  ["tr-42-konya", DRY_FOOD, DAIRY],
  ["tr-43-kutahya", BUILDING, DAIRY],
  ["tr-44-malatya", DRY_FOOD, PRODUCE],
  ["tr-45-manisa", MACHINERY, FROZEN],
  ["tr-46-kahramanmaras", TEXTILES, FROZEN],
  ["tr-47-mardin", DRY_FOOD, DAIRY],
  ["tr-48-mugla", BUILDING, FROZEN],
  ["tr-49-mus", DRY_FOOD, DAIRY],
  ["tr-50-nevsehir", BUILDING, PRODUCE],
  ["tr-51-nigde", TEXTILES, PRODUCE],
  ["tr-52-ordu", DRY_FOOD, PRODUCE],
  ["tr-53-rize", DRY_FOOD, FROZEN],
  ["tr-54-sakarya", MACHINERY, PRODUCE],
  ["tr-55-samsun", MACHINERY, PRODUCE],
  ["tr-56-siirt", DRY_FOOD, DAIRY],
  ["tr-57-sinop", FURNITURE, FROZEN],
  ["tr-58-sivas", MACHINERY, DAIRY],
  ["tr-59-tekirdag", TEXTILES, PHARMA],
  ["tr-60-tokat", TEXTILES, PRODUCE],
  ["tr-61-trabzon", DRY_FOOD, FROZEN],
  ["tr-62-tunceli", DRY_FOOD, DAIRY],
  ["tr-63-sanliurfa", TEXTILES, PRODUCE],
  ["tr-64-usak", TEXTILES, DAIRY],
  ["tr-65-van", GENERAL, DAIRY],
  ["tr-66-yozgat", DRY_FOOD, DAIRY],
  ["tr-67-zonguldak", BUILDING, FROZEN],
  ["tr-68-aksaray", MACHINERY, DAIRY],
  ["tr-69-bayburt", BUILDING, DAIRY],
  ["tr-70-karaman", DRY_FOOD, PRODUCE],
  ["tr-71-kirikkale", MACHINERY, DAIRY],
  ["tr-72-batman", TEXTILES, PRODUCE],
  ["tr-73-sirnak", GENERAL, DAIRY],
  ["tr-74-bartin", FURNITURE, PRODUCE],
  ["tr-75-ardahan", GENERAL, DAIRY],
  ["tr-76-igdir", GENERAL, PRODUCE],
  ["tr-77-yalova", MACHINERY, PRODUCE],
  ["tr-78-karabuk", BUILDING, DAIRY],
  ["tr-79-kilis", DRY_FOOD, PRODUCE],
  ["tr-80-osmaniye", BUILDING, PRODUCE],
  ["tr-81-duzce", FURNITURE, FROZEN],
];
export const CITY_CARGO_V1: readonly CityCargo[] = TABLE.map(([cityId, dryCargoId, coldCargoId]) => ({ cityId, dryCargoId, coldCargoId }));

const BY_CITY = new Map(CITY_CARGO_V1.map(c => [c.cityId, c]));
/** getMyCityState's typicalCargoIds (CITY_UNLOCK_CONTRACT §7): the dry cargo, then the cold one. */
export function typicalCargoIds(cityId: string): [string, string] {
  const c = BY_CITY.get(cityId);
  if (!c) throw new Error("city without typical cargo");
  return [c.dryCargoId, c.coldCargoId];
}
