/**
 * İ10 road place names (ROUTE_CHOICE_CONTRACT "İ10 eki"): an optional display-name key per lc_tr_roads_v1 edge, first the mountain
 * passes and well-known spots. The keys live outside the network data that feeds the network hash (trGeoData / roadNetwork), so
 * naming a place needs no new network version, and they are not a road event rule (no policy hash). The server sends keys only;
 * the client names them from its Map tables (en/tr/de). Edges without a key are labelled by the client from their end cities.
 */
export const ROAD_PLACE_KEYS: Readonly<Record<string, string>> = Object.freeze({
  "e-81-14": "place.tr.bolu_dagi",
  "e-37-18": "place.tr.ilgaz",
  "e-42-07": "place.tr.alacabel",
  "e-70-33": "place.tr.sertavul",
  "e-pozanti-01": "place.tr.gulek",
  "e-08-75": "place.tr.sahara",
  "e-04-25": "place.tr.tahir",
  "e-61-29": "place.tr.zigana",
  "e-69-25": "place.tr.kop",
  "e-29-24": "place.tr.sipikor",
  "e-28-58": "place.tr.egribel",
  "e-65-30": "place.tr.guzeldere",
  "e-34-gebze": "place.tr.istanbul_bridges",
});

/** The place key of an edge, or undefined when the edge has no name. */
export function placeKeyForEdge(edgeId: string): string | undefined {
  return Object.hasOwn(ROAD_PLACE_KEYS, edgeId) ? ROAD_PLACE_KEYS[edgeId] : undefined;
}
