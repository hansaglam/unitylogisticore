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
