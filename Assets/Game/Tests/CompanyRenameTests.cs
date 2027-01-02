using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The change of the company's name (2 Jan 2027, phone notes 1.4; COMPANY_CONTRACT "renameCompany"): the price is the server's,
    /// one command per tap, a try without an answer keeps its key, and the new name shows on the card and the depot's sign.
    /// </summary>
    public sealed class CompanyRenameTests
    {
        readonly List<string> _sent = new List<string>();
        readonly List<string> _keys = new List<string>();
        Action<ClientCommandOutcome> _answer;
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.Turkish));
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            MapCompanySetup.ResetForTests();
            CompanyRename.Reset();
            _sent.Clear();
            _keys.Clear();
            _answer = null;
            CompanyRename.Command = (key, name, done) =>
            {
                _keys.Add(key);
                _sent.Add(name);
                _answer = done;
            };
            _root = new GameObject("RenameRoot", typeof(RectTransform), typeof(Canvas));
        }

        [TearDown]
        public void TearDown()
        {
            CompanyRename.Reset();
            MapCompanySetup.ResetForTests();
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void Source_OffersAChange_OnlyWithTheServersPrice()
        {
            var source = CompanyScoreSource.Live(new ClientReadSession());
            var company = CompanyScoreParserTests.Company();
            Assert.IsTrue(source.ApplyResult(company));
            Assert.IsFalse(source.TryGetNameChange(out _), "an older server cannot change a name");

            company["nameChange"] = new Dictionary<string, object> { { "price", "0" }, { "laterPrice", "1000000" }, { "currency", "LGC" }, { "scale", 2 } };
            Assert.IsTrue(source.ApplyResult(company));
            Assert.IsTrue(source.TryGetNameChange(out var change));
            Assert.IsTrue(change.Free);
            Assert.AreEqual("1000000", change.LaterPrice);

            foreach (var bad in new object[] { "-5", "1.5", "", 7.5, null })
            {
                company["nameChange"] = new Dictionary<string, object> { { "price", bad }, { "currency", "LGC" }, { "scale", 2 } };
                Assert.IsTrue(source.ApplyResult(company), "" + bad);
                Assert.IsFalse(source.TryGetNameChange(out _), "'" + bad + "': no price, no change");
            }

            Assert.IsFalse(CompanyScoreSource.Demo().TryGetNameChange(out _), "the demo has no company to rename");
            Assert.IsNull(CompanyRenameDialog.Open(_root.transform, "Anka", default, null));
        }

        [Test]
        public void TheFirstChange_IsFree_AndSaysWhatTheNextOneCosts()
        {
            var renamed = new List<CompanyRenameResult>();
            var card = CompanyRenameDialog.Open(_root.transform, "Yıldız Lojistik", new ClientNameChange("0", "1000000", "LGC", 2), renamed.Add);
            Assert.AreEqual("Şirketine yeni bir ad", card.TitleText);
            Assert.AreEqual("Yıldız Lojistik", card.Field.text, "the name to change is in the field");
            StringAssert.Contains("10.000 LGC", card.BodyText, "said before the free one is used");
            Assert.AreEqual("Ücretsiz değiştir", card.ChangeText);
            Assert.IsFalse(card.ChangeButton.interactable, "the same name changes nothing");
            card.Field.text = "   ";
            Assert.IsFalse(card.ChangeButton.interactable);

            card.Field.text = " Anka Yolu ";
            Assert.IsTrue(card.ChangeButton.interactable);
            var balanceReads = MapCompanyEconomyRead.RefreshRequests;
            card.ChangeButton.onClick.Invoke();
            card.ChangeButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "Anka Yolu" }, _sent, "one tap, one command, trimmed only");
            Assert.AreEqual("Ad değişiyor…", card.StatusText);
            Assert.IsFalse(card.CancelButton.interactable, "it waits for the answer");

            _answer(Ok("Anka Yolu", "1000000"));
            Assert.IsFalse(CompanyRenameDialog.AnyOpen);
            Assert.AreEqual(1, renamed.Count);
            Assert.AreEqual("Anka Yolu", renamed[0].Name);
            Assert.IsFalse(renamed[0].Next.Free, "the free one is used");
            Assert.AreEqual(balanceReads + 1, MapCompanyEconomyRead.RefreshRequests, "the balance is the server's");

            // Found in play: the button kept "free" from the waiting state while the line above it named the price.
            card = CompanyRenameDialog.Open(_root.transform, renamed[0].Name, renamed[0].Next, renamed.Add);
            StringAssert.Contains("10.000 LGC", card.BodyText);
            Assert.AreEqual("Değiştir", card.ChangeText, "the next one is paid, and the button says so");
        }

        [Test]
        public void APaidChange_ShowsTheServersPrice_AndARefusalKeepsTheText()
        {
            var card = CompanyRenameDialog.Open(_root.transform, "Anka", new ClientNameChange("1000000", "1000000", "LGC", 2), null);
            StringAssert.Contains("10.000 LGC", card.BodyText);
            Assert.AreEqual("Değiştir", card.ChangeText);

            card.Field.text = "Kuzey";
            card.ChangeButton.onClick.Invoke();
            _answer(Refused("INSUFFICIENT_FUNDS"));
            Assert.AreEqual("Bunun için yeterli paran yok.", card.StatusText);
            Assert.AreEqual("Kuzey", card.Field.text);
            card.Field.text = "Kuzey Y";
            Assert.AreEqual("", card.StatusText, "the reason belongs to the sent name");
            card.ChangeButton.onClick.Invoke();
            _answer(Refused("COMPANY_NAME_BLOCKED"));
            Assert.AreEqual("Bu ad kullanılamaz.", card.StatusText);
            Assert.AreNotEqual(_keys[0], _keys[1], "a refusal is an answer: the next try is a new one");
            card.CancelButton.onClick.Invoke();
            Assert.IsFalse(CompanyRenameDialog.AnyOpen);
            Assert.AreEqual(2, _sent.Count);
        }

        [Test]
        public void WithoutAnAnswer_TheSameNameKeepsItsKey_AndNothingIsSentByItself()
        {
            var card = CompanyRenameDialog.Open(_root.transform, "Anka", new ClientNameChange("1000000", "1000000", "LGC", 2), null);
            card.Field.text = "Kuzey";
            card.ChangeButton.onClick.Invoke();
            _answer(new ClientCommandOutcome(ClientCallableFault.Timeout, default, "", 1));
            Assert.AreEqual("Ad değişmedi. Tekrar dene.", card.StatusText);
            Assert.AreEqual(1, _sent.Count, "never by itself");
            card.ChangeButton.onClick.Invoke();
            Assert.AreEqual(_keys[0], _keys[1], "the server answers the change it may have made; it is not paid twice");
            _answer(new ClientCommandOutcome(ClientCallableFault.Timeout, default, "", 1));
            card.Field.text = "Güney";
            card.ChangeButton.onClick.Invoke();
            Assert.AreNotEqual(_keys[1], _keys[2], "another name is another change");
        }

        [Test]
        public void AnAnswerItCannotRead_ChangesNothing()
        {
            Assert.IsFalse(CompanyRename.TryParse(null, out _));
            Assert.IsFalse(CompanyRename.TryParse(new Dictionary<string, object> { { "name", "" }, { "nextPrice", "0" }, { "currency", "LGC" }, { "scale", 2 } }, out _));
            Assert.IsFalse(CompanyRename.TryParse(new Dictionary<string, object> { { "name", "A" }, { "nextPrice", "x" }, { "currency", "LGC" }, { "scale", 2 } }, out _));
            Assert.AreEqual(OpsContent.RenameFailed, CompanyRename.Reason("SOMETHING_NEW"), "never a raw code");
        }

        static ClientCommandOutcome Ok(string name, string next)
        {
            return new ClientCommandOutcome(ClientCallableFault.None, new ClientEnvelope(1, "2027-01-02T10:00:00.000Z", new Dictionary<string, object>
            {
                { "companyId", "co_1" }, { "name", name }, { "price", "0" }, { "nextPrice", next }, { "balance", "1500000" }, { "currency", "LGC" }, { "scale", 2 }
            }), "", 1);
        }

        static ClientCommandOutcome Refused(string code) => new ClientCommandOutcome(ClientCallableErrors.FromDetailsCode(code), default, code, 1);
    }
}
