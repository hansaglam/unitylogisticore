using LogistiCore.Backend;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 22 Dec (item 4): a guest who later signs in with Apple or Google keeps the UID and the company: the
    /// credential is linked to the anonymous user (IDENTITY_CONTRACT), never a separate sign-in.
    /// </summary>
    public sealed class AccountGuestLinkTests
    {
        [Test]
        public void ProviderSignIn_LinksOnlyToAGuest()
        {
            Assert.IsTrue(FirebaseAccountAuthenticator.LinksToCurrentUser(true, true), "the guest's anonymous user: linked");
            Assert.IsFalse(FirebaseAccountAuthenticator.LinksToCurrentUser(true, false), "a linked player: a plain sign-in");
            Assert.IsFalse(FirebaseAccountAuthenticator.LinksToCurrentUser(false, false), "no user: a plain sign-in");
        }
    }
}
