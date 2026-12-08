using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Player copy for the backend's newer error messageKeys (errors.&lt;code&gt;), stored verbatim in the
    /// Ops table, in English, Turkish and German.
    /// </summary>
    public sealed class BackendErrorCopyTests
    {
        static readonly string[] Codes =
        {
            "FACILITY_NOT_READY",
            "FACILITY_LOCKED",
            "FACILITY_LIMIT_REACHED",
            "FACILITY_PLACEMENT_INVALID",
            "FACILITY_CELL_OCCUPIED",
            "FACILITY_QUEUE_BUSY",
            "FACILITY_STALE",
            "CONSTRUCTION_NOT_ACTIVE",
            "CONSTRUCTION_NOT_FINISHED",
            "OFFLINE_EARNINGS_NOT_READY",
            "OFFLINE_EARNINGS_STALE",
            "AD_VERIFICATION_UNAVAILABLE",
            "AD_REFUND_LIMIT_REACHED",
            "STAFF_NOT_READY",
            "STAFF_STALE",
            "STAFF_LOCKED",
            "STAFF_LIMIT_REACHED",
            "STAFF_NOT_FOUND",
            "INSUFFICIENT_FUNDS"
        };

        static readonly string[] Keys =
        {
            OpsContent.ErrorFacilityNotReady,
            OpsContent.ErrorFacilityLocked,
            OpsContent.ErrorFacilityLimitReached,
            OpsContent.ErrorFacilityPlacementInvalid,
            OpsContent.ErrorFacilityCellOccupied,
            OpsContent.ErrorFacilityQueueBusy,
            OpsContent.ErrorFacilityStale,
            OpsContent.ErrorConstructionNotActive,
            OpsContent.ErrorConstructionNotFinished,
            OpsContent.ErrorOfflineEarningsNotReady,
            OpsContent.ErrorOfflineEarningsStale,
            OpsContent.ErrorAdVerificationUnavailable,
            OpsContent.ErrorAdRefundLimitReached,
            OpsContent.ErrorStaffNotReady,
            OpsContent.ErrorStaffStale,
            OpsContent.ErrorStaffLocked,
            OpsContent.ErrorStaffLimitReached,
            OpsContent.ErrorStaffNotFound,
            OpsContent.ErrorInsufficientFunds
        };

        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        [Test]
        public void ErrorKeys_MatchTheBackendMessageKeys()
        {
            Assert.AreEqual(Codes.Length, Keys.Length);
            for (var i = 0; i < Codes.Length; i++)
            {
                Assert.AreEqual(ClientCallableErrors.MessageKey(Codes[i]), Keys[i], Codes[i]);
                StringAssert.StartsWith("errors.", Keys[i]);
                CollectionAssert.Contains(OpsContent.Keys, Keys[i]);
            }
        }

        [Test]
        public void ErrorKeys_ExistInEnglishTurkishAndGerman()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            for (var k = 0; k < Keys.Length; k++)
            {
                for (var l = 0; l < Locales.Length; l++)
                {
                    var value = Value(collection, Locales[l], Keys[k]);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), Keys[k] + " " + Locales[l]);
                    Assert.AreNotEqual(Keys[k], value, Keys[k] + " " + Locales[l]);
                }

                Assert.AreNotEqual(
                    Value(collection, LocaleCodes.English, Keys[k]),
                    Value(collection, LocaleCodes.Turkish, Keys[k]),
                    Keys[k] + " has its own Turkish copy");
            }

            Assert.AreEqual("Bu alan zaten dolu.", Value(collection, LocaleCodes.Turkish, OpsContent.ErrorFacilityCellOccupied));
            Assert.AreEqual("Die Werbeprüfung ist gerade nicht verfügbar.", Value(collection, LocaleCodes.German, OpsContent.ErrorAdVerificationUnavailable));
            Assert.AreEqual("Bugünkü reklamlı iade hakkını kullandın.", Value(collection, LocaleCodes.Turkish, OpsContent.ErrorAdRefundLimitReached));
            Assert.AreEqual("Personel sınırına ulaştın.", Value(collection, LocaleCodes.Turkish, OpsContent.ErrorStaffLimitReached));
            Assert.AreEqual("Bu çalışan bulunamadı.", Value(collection, LocaleCodes.Turkish, OpsContent.ErrorStaffNotFound));
            Assert.AreEqual("Bunun için yeterli paran yok.", Value(collection, LocaleCodes.Turkish, OpsContent.ErrorInsufficientFunds));
            Assert.AreEqual(OpsContent.ErrorInsufficientFunds, FacilityBuildResult.Failure("INSUFFICIENT_FUNDS").MessageKey);
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != code)
                    continue;

                var entry = table.GetEntry(key);
                return entry != null ? entry.Value : null;
            }

            Assert.Fail(code);
            return null;
        }
    }
}
