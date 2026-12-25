import type { DocumentSnapshot, QuerySnapshot } from "firebase-admin/firestore";

/** Sorts before every sha256 document id: the cursor of a first page that is full of open records. */
export const WALK_START = "0";

/** The page the game reads (no `after`, no `limit`): CONTRACT_CONTRACT "Açık kayıtlar ilk sayfada". */
export const isGamePage = (data: unknown) =>
  typeof data === "object" && data !== null && !Object.hasOwn(data, "limit") && !Object.hasOwn(data, "after");

/**
 * Document ids are hashes, so an id-ordered page of a long history is a random sample of it. The page the game reads
 * holds the open records first and fills up with the id walk; `walked` is the first `limit + 1` documents of that walk.
 * nextCursor continues the walk, so later pages can repeat an open record but never skip one.
 */
export function openFirstPage<T extends DocumentSnapshot>(open: T[], walked: QuerySnapshot, limit: number): { docs: T[]; nextCursor: string | null } {
  const shown = new Map<string, T>();
  for (const doc of open) if (shown.size < limit) shown.set(doc.id, doc);
  let cursor = WALK_START, more = walked.size > limit;
  for (const doc of walked.docs as unknown as T[]) {
    if (!shown.has(doc.id)) {
      if (shown.size >= limit) { more = true; break; }
      shown.set(doc.id, doc);
    }
    cursor = doc.id;
  }
  return { docs: [...shown.values()].sort((a, b) => a.id < b.id ? -1 : 1), nextCursor: more ? cursor : null };
}
