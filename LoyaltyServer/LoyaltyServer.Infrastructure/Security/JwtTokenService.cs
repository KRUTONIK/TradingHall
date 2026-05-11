using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace LoyaltyServer.Infrastructure.Security;

public sealed class JwtTokenService : ITokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public TokenResponse CreateToken(Dictionary<string, string> claims, string role)
    {
        var expiresAt = DateTime.UtcNow.AddHours(8);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:SigningKey"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var jwtClaims = claims.Select(x => new Claim(x.Key, x.Value)).ToList();
        jwtClaims.Add(new Claim(ClaimTypes.Role, role));
        jwtClaims.Add(new Claim("role", role));

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: jwtClaims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new TokenResponse(new JwtSecurityTokenHandler().WriteToken(token), expiresAt, role)
        {
            ActorId = claims.TryGetValue("cashier_id", out var cashierId)
                ? cashierId
                : claims.TryGetValue("customer_id", out var customerId)
                    ? customerId
                    : claims.TryGetValue("phone", out var phone) ? phone : null,
            DisplayName = claims.TryGetValue("name", out var name)
                ? name
                : claims.TryGetValue("login", out var login)
                    ? login
                    : claims.TryGetValue("phone", out var displayPhone) ? displayPhone : null
        };
    }
}
