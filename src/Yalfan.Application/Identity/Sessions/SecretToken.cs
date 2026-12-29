using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Yalfan.Application.Identity.Sessions;

/// <summary>The secret a login is known by: 256 random bits, of which the database holds only the hash.</summary>
internal static class SecretToken
{
    public static string New() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// SHA-256 without salt is enough here: the token is 256 random bits, so there is nothing to
    /// guess, and the hash only keeps a stolen backup from holding working tokens.
    /// </summary>
    public static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
}
