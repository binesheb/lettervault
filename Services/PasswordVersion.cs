using System.Security.Cryptography;
using System.Text;

namespace LetterVault.Services;

public static class PasswordVersion
{
    public static string ForHash(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));
}
