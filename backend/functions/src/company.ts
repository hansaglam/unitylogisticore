import { createHash } from "node:crypto";
import { DocumentData, FieldValue, Firestore, Timestamp, Transaction } from "firebase-admin/firestore";
import { CommandError, executeCommand, unexpectedReadError } from "./commands";
import { assertIdentityRecord, requireUid, validateIdentityRequest } from "./identity";
import { assertRuntimeEnvironment } from "./runtimeEnvironment";
import { readNameChange } from "./companyName";
import { readCompanyScore } from "./companyScore";
import { readFounder, readFounderGold } from "./founder";
import { readHoldings } from "./storeState";
import { readTeamGift } from "./teamGift";

import { ECONOMY_READY, invalid, validateConfig, validateEconomy, versionId } from "./economyModel";

export const COMPANY_STATUS = "foundation_pending_economy";

export function companyIdForUid(uid: string): string {
  requireUid({ uid });
  return `co_${createHash("sha256").update(uid, "utf8").digest("hex")}`;
}

/** A STORED name (read side): NFC, trim, collapse Unicode space separators; 2–64 code points. Existing companies keep
 * their names, so reads keep this older, wider rule; new names go through validateNewCompanyName. */
export function normalizeCompanyName(value: unknown): string {
  if (typeof value !== "string" || Buffer.byteLength(value, "utf8") > 512 ||
      /[\p{Cc}\p{Cf}\p{Cs}\p{Zl}\p{Zp}]/u.test(value) || /\p{Default_Ignorable_Code_Point}/u.test(value)) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  const name = value.normalize("NFC").replace(/\p{Zs}+/gu, " ").trim();
  if ([...name].length < 2 || [...name].length > 64 || !/[\p{L}\p{N}]/u.test(name)) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  return name;
}

export const COMPANY_NAME_MIN = 3;
export const COMPANY_NAME_MAX = 20;

/**
 * Blocked whole words (COMPANY_CONTRACT "Şirket adı kuralları" step 6), in the folded form of foldNameWord: lower case,
 * dotless ı kept, ß as ss, accents kept. Deliberately short: slurs and the common swear words of tr/en/de. Words that are also
 * ordinary words or names in another of the three languages are left out on purpose (e.g. "dick" is German for thick,
 * "got"/"sık"/"pic"/"as"/"heil" are everyday words), so the filter never blocks a normal name.
 */
export const BLOCKED_NAME_WORDS: ReadonlySet<string> = new Set([
  // tr
  "amk", "aq", "amcık", "amcik", "orospu", "orosbu", "piç", "sik", "sikik", "sikiş", "sikis", "siktir", "sikerim",
  "yarrak", "yarak", "göt", "götveren", "ibne", "kahpe", "pezevenk", "kaltak", "puşt", "oç",
  // en
  "fuck", "fucker", "fucking", "motherfucker", "shit", "bitch", "cunt", "pussy", "whore", "slut", "bastard", "asshole",
  "nigger", "nigga", "faggot", "retard", "rape", "rapist", "nazi", "hitler",
  // de
  "scheisse", "scheiss", "fotze", "wichser", "hurensohn", "arschloch", "schlampe", "nutte", "missgeburt", "spast", "ficken", "fick",
]);

const LEET: Readonly<Record<string, string>> = { "0": "o", "1": "i", "3": "e", "4": "a", "5": "s", "7": "t" };

/** One word as the filter compares it: İ and I to i (ı stays ı), lower case, ß to ss, simple leet digits to letters. */
export function foldNameWord(word: string): string {
  return word.replace(/[İI]/g, "i").toLowerCase().normalize("NFC").replace(/ß/g, "ss").replace(/[013457]/g, d => LEET[d]!);
}

/**
 * A NEW company name (createCompany only; COMPANY_CONTRACT "Şirket adı kuralları"). Steps in order, the first failing one
 * decides the code: not a string; over 512 bytes; NFC + every run of space separators to one ASCII space + trim; only
 * letters, decimal digits and spaces; 3–20 code points; no blocked whole word. Returns the stored form (case kept).
 */
export function validateNewCompanyName(value: unknown): string {
  if (typeof value !== "string") throw new CommandError("INVALID_ARGUMENT");
  if (Buffer.byteLength(value, "utf8") > 512) throw new CommandError("COMPANY_NAME_TOO_LONG");
  const name = value.normalize("NFC").replace(/\p{Zs}+/gu, " ").trim();
  if (!/^[\p{L}\p{Nd} ]*$/u.test(name)) throw new CommandError("COMPANY_NAME_INVALID_CHARACTERS");
  const length = [...name].length;
  if (length < COMPANY_NAME_MIN) throw new CommandError("COMPANY_NAME_TOO_SHORT");
  if (length > COMPANY_NAME_MAX) throw new CommandError("COMPANY_NAME_TOO_LONG");
  if (name.split(" ").some(word => BLOCKED_NAME_WORDS.has(foldNameWord(word)))) throw new CommandError("COMPANY_NAME_BLOCKED");
  return name;
}

export function validateCompanyPayload(payload: unknown): { name: string } {
  if (typeof payload !== "object" || payload === null || Array.isArray(payload) ||
      Object.keys(payload).length !== 1 || !("name" in payload)) {
    throw new CommandError("INVALID_ARGUMENT");
  }
  return { name: validateNewCompanyName(payload.name) };
}

function hasMigrationMarker(data: DocumentData): boolean {
  // No meaning is inferred from true/false/completed legacy marker values.
  return Object.keys(data).some(key => /^migration/i.test(key));
}

/** Fixed direct reads in one consistent snapshot; never follow a client or corrupt mapping path. */
export async function readFoundation(tx: Transaction, db: Firestore, uid: string) {
  const companyId = companyIdForUid(uid);
  const playerRef = db.collection("v2Players").doc(uid);
  const companyRef = db.collection("v2Companies").doc(companyId);
  // The old game's record (users/{uid}) does not stop anyone: those players start afresh (COMPANY_CONTRACT "Eski oyuncu").
  const [player, company, migration] = await tx.getAll(playerRef, companyRef, db.collection("v2MigrationRecords").doc(uid));
  const identity = player!.data();
  try { assertIdentityRecord(identity, uid); }
  catch { throw new CommandError("FAILED_PRECONDITION"); }
  const companyData = company!.data();
  if (migration!.exists || hasMigrationMarker(identity!) ||
      (companyData && hasMigrationMarker(companyData))) throw new CommandError("MIGRATION_REQUIRED");
  const mapped = Object.prototype.hasOwnProperty.call(identity, "companyId");
  if ((mapped && identity!.companyId !== companyId) || mapped !== company!.exists) {
    throw new CommandError("COMPANY_STATE_INVALID");
  }
  if (companyData) {
    let validName = false;
    try { validName = normalizeCompanyName(companyData.name) === companyData.name; } catch { /* reject below */ }
    if (Object.keys(companyData).sort().join(",") !== "bootstrapStatus,createdAt,name,ownerUid,schemaVersion" ||
        companyData.schemaVersion !== 1 || companyData.ownerUid !== uid ||
        ![COMPANY_STATUS, ECONOMY_READY].includes(companyData.bootstrapStatus) || !(companyData.createdAt instanceof Timestamp) || !validName) {
      throw new CommandError("COMPANY_STATE_INVALID");
    }
  }
  const financeRef = companyRef.collection("state").doc("finance");
  const progressionRef = companyRef.collection("state").doc("progression");
  const [finance, progression] = await tx.getAll(financeRef, progressionRef);
  let economy: ReturnType<typeof validateEconomy> | undefined;
  if (companyData?.bootstrapStatus === ECONOMY_READY) {
    const version = versionId(finance!.data()?.configVersion);
    const config = validateConfig((await tx.get(db.collection("v2WorldConfig").doc(version))).data(), version);
    economy = validateEconomy(finance!.data(), progression!.data(), config);
  } else if (finance!.exists || progression!.exists) invalid();
  return { playerRef, companyRef, companyId, companyData, financeRef, progressionRef, economy };
}

export function createCompanyCommand(db: Firestore, auth: { uid: string } | undefined, data: unknown) {
  // Per invocation and transaction attempt: scope validation also protects replay.
  // Replaced by every resolver call, including SDK retries; never cached across requests.
  const snapshots = new WeakMap<Transaction, Awaited<ReturnType<typeof readFoundation>>>();
  return executeCommand(db, auth, data, {
    name: "createCompany", validate: validateCompanyPayload,
    resolveCompany: async (tx, uid) => {
      const state = await readFoundation(tx, db, uid);
      snapshots.set(tx, state);
      return state.companyId;
    },
    apply: async (tx, uid, payload) => {
      const state = snapshots.get(tx);
      if (!state) throw new CommandError("INTERNAL");
      if (state.companyData) throw new CommandError("COMPANY_EXISTS");
      tx.create(state.companyRef, {
        schemaVersion: 1, ownerUid: uid, name: payload.name,
        bootstrapStatus: COMPANY_STATUS, createdAt: FieldValue.serverTimestamp(),
      });
      tx.update(state.playerRef, { companyId: state.companyId });
      return { companyId: state.companyId, name: payload.name, schemaVersion: 1,
        bootstrapStatus: COMPANY_STATUS, economyReady: false };
    },
  });
}

export async function readMyCompanyState(db: Firestore, auth: { uid: string } | undefined, data: unknown, clock: () => number = Date.now) {
  assertRuntimeEnvironment();
  const uid = requireUid(auth);
  validateIdentityRequest(data);
  try {
    const now = clock();
    const { state, companyScore, founder, founderGold, badge, nameChange, teamGift } = await db.runTransaction(async tx => {
      const state = await readFoundation(tx, db, uid);
      // COMPANY_SCORE_CONTRACT §5.3: own company only; absent until the economy exists.
      const founder = await readFounder(tx, state), packs = state.economy ? (await readHoldings(tx, state)).packs : [];
      return { state, companyScore: state.economy ? await readCompanyScore(tx, state, now) : null, founder, nameChange: await readNameChange(tx, state),
        teamGift: await readTeamGift(tx, db, state),
        founderGold: founder ? await readFounderGold(tx, state) : null, badge: packs.find(p => p.def.badgeId !== null) };
    }, { readOnly: true });
    const company = state.companyData;
    return { protocolVersion: 1, serverTime: new Date(now).toISOString(), result: company ? {
      hasCompany: true, companyId: state.companyId, name: company.name as string,
      // COMPANY_CONTRACT foundedAt: the stored server timestamp (readFoundation enforces Timestamp), never a client clock.
      foundedAt: (company.createdAt as Timestamp).toDate().toISOString(),
      schemaVersion: 1, bootstrapStatus: company.bootstrapStatus as string, economyReady: !!state.economy, ...(companyScore ? { companyScore } : {}),
      // COMPANY_CONTRACT founder: only for a company that was given the founder reward.
      ...(founder ? { founder: { grantedAt: founder.grantedAt.toDate().toISOString(), amountMinor: String(founder.amount),
        currency: founder.currency, scale: founder.scale, ...(founderGold === null ? {} : { gold: founderGold }) } } : {}),
      // COMPANY_CONTRACT packBadge: only while the pack with the badge is active; gone after a refund.
      ...(badge ? { packBadge: { badgeId: badge.def.badgeId, grantedAt: badge.entry.grantedAt.toDate().toISOString() } } : {}),
      // COMPANY_CONTRACT nameChange: what the next change of the name costs ("0" while the free one is left).
      ...(nameChange ? { nameChange } : {}),
      // COMPANY_CONTRACT teamGift: whether the second truck and its driver wait to be taken (FLEET_CONTRACT).
      ...(teamGift ? { teamGift } : {}),
    } : { hasCompany: false } };
  } catch (error) {
    if (error instanceof CommandError) throw error;
    throw unexpectedReadError(error, "getMyCompanyState");
  }
}
