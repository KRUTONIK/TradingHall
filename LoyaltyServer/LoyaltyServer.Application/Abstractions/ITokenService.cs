using LoyaltyServer.Application.Models;

namespace LoyaltyServer.Application.Abstractions;

public interface ITokenService
{
    TokenResponse CreateToken(Dictionary<string, string> claims, string role);
}
