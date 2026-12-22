using LogistiCore.Backend;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 22 Dec (item 1): "Continue as guest" opens an anonymous Firebase session. The iOS simulator run at 6154137
    /// had none: every read reached the Functions emulator without auth and the client fell back to the demo.
    /// </summary>
    public sealed class AccountGuestSessionTests
    {
        [Test]
        public void Guest_SignsInAnonymouslyOnlyWithFirebaseAndNoUser()
        {
            Assert.AreEqual(FirebaseAccountAuthenticator.GuestStep.SignInAnonymously, FirebaseAccountAuthenticator.GuestStepFor(true, false));
            Assert.AreEqual(FirebaseAccountAuthenticator.GuestStep.KeepSession, FirebaseAccountAuthenticator.GuestStepFor(true, true),
                "a guest from an earlier run or a linked player: never a second user");
            Assert.AreEqual(FirebaseAccountAuthenticator.GuestStep.Unavailable, FirebaseAccountAuthenticator.GuestStepFor(false, false),
                "no Firebase app (demo, or an environment this build may not use): nothing is sent");
            Assert.AreEqual(FirebaseAccountAuthenticator.GuestStep.Unavailable, FirebaseAccountAuthenticator.GuestStepFor(false, true));
        }

        [Test]
        public void Guest_WithoutFirebase_AnswersUnavailableAtOnce()
        {
            var authenticator = new FirebaseAccountAuthenticator(() => null);
            AccountSignInResult? result = null;
            authenticator.SignInAsGuest(r => result = r);
            Assert.IsTrue(result.HasValue);
            Assert.AreEqual(AccountSignInOutcome.Unavailable, result.Value.Outcome);
            Assert.AreEqual("", result.Value.Uid);
        }
    }
}
