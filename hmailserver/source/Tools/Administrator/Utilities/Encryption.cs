// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace hMailServer.Administrator.Utilities
{
    /// <summary>
    ///    Protects the saved passwords with the key which Windows keeps for the current user.
    ///    They can't be read by other users, or on another computer.
    /// </summary>
    internal class Encryption
    {
        private const string ProtectedPrefix = "DPAPI:";

        public static string Encrypt(string plainText)
        {
            byte[] data = ProtectedData.Protect(Encoding.Unicode.GetBytes(plainText), null, DataProtectionScope.CurrentUser);

            return ProtectedPrefix + Convert.ToBase64String(data);
        }

        /// <summary>
        ///    Returns an empty string if the password can't be read, for example since the settings
        ///    were copied from another computer.
        /// </summary>
        public static string Decrypt(string encryptedText)
        {
            try
            {
                if (IsLegacy(encryptedText))
                    return DecryptLegacy(encryptedText);

                byte[] data = Convert.FromBase64String(encryptedText.Substring(ProtectedPrefix.Length));

                return Encoding.Unicode.GetString(ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser));
            }
            catch (CryptographicException)
            {
                return "";
            }
            catch (FormatException)
            {
                return "";
            }
        }

        public static bool IsLegacy(string encryptedText)
        {
            return !encryptedText.StartsWith(ProtectedPrefix, StringComparison.Ordinal);
        }

        /// <summary>
        ///    Reads a password saved by an earlier version, which used a key that isn't secret.
        /// </summary>
        private static string DecryptLegacy(string encryptedText)
        {
            byte[] cipherBytes = Convert.FromBase64String(encryptedText);

            using (var derivedBytes = new PasswordDeriveBytes("THIS_KEY_IS_NOT_SECRET",
                new byte[] { 0x49, 0x76, 0x61, 0x6e, 0x20, 0x4d, 0x65, 0x64, 0x76, 0x65, 0x64, 0x65, 0x76 }))
            using (var algorithm = Rijndael.Create())
            {
                algorithm.Key = derivedBytes.GetBytes(32);
                algorithm.IV = derivedBytes.GetBytes(16);

                using (var memoryStream = new MemoryStream())
                {
                    using (var cryptoStream = new CryptoStream(memoryStream, algorithm.CreateDecryptor(), CryptoStreamMode.Write))
                        cryptoStream.Write(cipherBytes, 0, cipherBytes.Length);

                    return Encoding.Unicode.GetString(memoryStream.ToArray());
                }
            }
        }
    }
}
