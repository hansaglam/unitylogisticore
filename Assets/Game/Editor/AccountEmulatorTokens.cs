#if UNITY_EDITOR
using System;
using System.Security.Cryptography;
using System.Text;
using LogistiCore.Backend;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Editor-only provider token source for the Firebase Auth emulator. The emulator accepts a literal JSON string
    /// in place of a Google or Apple ID token ("use a literal JSON string in place of the token for
    /// signInWithCredential", firebase.google.com/docs/emulator-suite/connect_auth); production rejects such unsigned
    /// tokens. The subject is fixed per provider so the same synthetic user comes back each time. Never compiled into
    /// a player and never used unless the client is connected to the local emulator.
    /// </summary>
    internal sealed class AccountEmulatorTokenSource : IProviderTokenSource
    {
        internal const string GoogleSubject = "logisticore-editor-google";
        internal const string AppleSubject = "logisticore-editor-apple";

        readonly Func<bool> _emulatorReady;

        public AccountEmulatorTokenSource(AccountProvider provider, Func<bool> emulatorReady)
        {
            Provider = provider;
            _emulatorReady = emulatorReady;
        }

        public AccountProvider Provider { get; }

        public void RequestToken(Action<ProviderToken> done)
        {
            if (done == null)
                return;
            if (_emulatorReady == null || !_emulatorReady())
            {
                done(default);
                return;
            }

            var subject = Provider == AccountProvider.Apple ? AppleSubject : GoogleSubject;
            if (Provider == AccountProvider.Google)
            {
                done(new ProviderToken(Json(subject, ""), "", ""));
                return;
            }

            var rawNonce = Guid.NewGuid().ToString("N");
            done(new ProviderToken(Json(subject, Sha256Hex(rawNonce)), rawNonce, ""));
        }

        /// <summary>The emulator token: subject, a synthetic e-mail, verified, and Apple's hashed nonce when given.</summary>
        internal static string Json(string subject, string hashedNonce)
        {
            var text = new StringBuilder();
            text.Append("{\"sub\":\"").Append(subject).Append("\",\"email\":\"").Append(subject)
                .Append("@example.test\",\"email_verified\":true");
            if (!string.IsNullOrEmpty(hashedNonce))
                text.Append(",\"nonce\":\"").Append(hashedNonce).Append('"');
            return text.Append('}').ToString();
        }

        internal static string Sha256Hex(string value)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""));
                var hex = new StringBuilder(bytes.Length * 2);
                for (var i = 0; i < bytes.Length; i++)
                    hex.Append(bytes[i].ToString("x2"));
                return hex.ToString();
            }
        }
    }
}
#endif
