using System.Security.Cryptography;
using System.Text;

namespace ClinicManager.Helpers;

public static class PasswordHelper
{
    /// <summary>
    /// SHA-256 от строки в UTF-16LE — совпадает с HASHBYTES('SHA2_256', N'...') в SQL Server.
    /// </summary>
    public static byte[] Hash(string password)
        => SHA256.HashData(Encoding.Unicode.GetBytes(password));

    public static bool Verify(string password, byte[] hash)
        => hash != null && Hash(password).SequenceEqual(hash);
}
