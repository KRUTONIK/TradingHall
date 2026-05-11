using System.Security.Cryptography;
using System.Text;
using TradingHallERP.Application.Abstractions;

namespace TradingHallERP.Infrastructure.Security;

public sealed class Sha256PasswordHasher : IPasswordHasher
{
    public string Hash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }

    public bool Verify(string value, string hash)
    {
        return string.Equals(Hash(value), hash, StringComparison.OrdinalIgnoreCase);
    }
}
