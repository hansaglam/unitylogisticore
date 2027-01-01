using System.Collections.Generic;
using System.IO;
using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>GAME_DOOR_CONTRACT §1: the live server has one function, so every call of the game goes through it.</summary>
    public sealed class ClientGameDoorTests
    {
        [Test]
        public void ACall_IsItsNameAndItsOwnRequest_NothingElse()
        {
            var request = ClientValue.CommandRequest("key_1", ClientValue.AcceptContractPayload("contract_1", ""));
            var sent = ClientGameDoor.Request("acceptContract", request);
            Assert.AreEqual(2, sent.Count);
            Assert.AreEqual("acceptContract", sent["call"]);
            Assert.AreSame(request, sent["data"], "as it is");
            Assert.AreEqual("game", ClientGameDoor.Function);
            Assert.AreEqual("wake", ClientGameDoor.Wake);
        }

        /// <summary>Owner, 1 Jan 2027: the live server stands in Europe beside its database; the local one keeps its address.</summary>
        [Test]
        public void TheLiveDoor_IsInEurope_TheLocalOneStaysWhereItWas()
        {
            foreach (ClientConnectionDecision decision in System.Enum.GetValues(typeof(ClientConnectionDecision)))
                Assert.AreEqual(decision == ClientConnectionDecision.ConnectToProduction ? "europe-west1" : "us-central1", ClientProtocol.RegionFor(decision), decision.ToString());
        }

        /// <summary>A region of its own on one side only, and the whole game finds no server.</summary>
        [Test]
        public void TheGameAndTheServer_NameTheSameRegions()
        {
            var source = File.ReadAllText(Path.Combine(Application.dataPath, "../backend/functions/src/callables.ts"));
            StringAssert.Contains("const LIVE_REGION = \"" + ClientProtocol.LiveFunctionsRegion + "\";", source);
            StringAssert.Contains("const LOCAL_OPTIONS: CallableOptions = { region: \"" + ClientProtocol.FunctionsRegion + "\",", source);
            StringAssert.Contains("ClientProtocol.RegionFor(FirebaseClient.Current.Decision)", File.ReadAllText(Path.Combine(Application.dataPath, "Game/Backend/ClientGameDoor.cs")));
        }

        [Test]
        public void NoCall_GoesAroundTheDoor()
        {
            var around = new List<string>();
            foreach (var file in Directory.GetFiles(Path.Combine(Application.dataPath, "Game"), "*.cs", SearchOption.AllDirectories))
            {
                var path = file.Replace('\\', '/');
                if (path.Contains("/Game/Tests/") || path.Contains("/Game/Editor/") || path.EndsWith("/ClientGameDoor.cs"))
                    continue;
                if (File.ReadAllText(file).Contains("GetHttpsCallable"))
                    around.Add(Path.GetFileName(file));
            }

            CollectionAssert.IsEmpty(around, "a call of its own finds no function on the live server");
        }
    }
}
