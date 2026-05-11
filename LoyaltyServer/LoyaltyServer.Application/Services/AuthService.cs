using System.Security.Cryptography;
using System.Text.Json;
using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Common.Validation;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LoyaltyServer.Application.Services;

public sealed class AuthService
{
    private readonly ILoyaltyDbContext _dbContext;
    private readonly ITokenService _tokenService;
    private readonly ITradingHallErpClient _erpGateway;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILoyaltySmsService _smsGateway;

    public AuthService(
        ILoyaltyDbContext dbContext,
        ITokenService tokenService,
        ITradingHallErpClient erpGateway,
        IPasswordHasher passwordHasher,
        ILoyaltySmsService smsGateway)
    {
        _dbContext = dbContext;
        _tokenService = tokenService;
        _erpGateway = erpGateway;
        _passwordHasher = passwordHasher;
        _smsGateway = smsGateway;
    }

    public async Task<object> RequestCustomerLoginCodeAsync(CustomerLoginRequest request, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == request.Phone && !x.IsDeleted, cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        _dbContext.SmsChallenges.Add(new SmsChallenge
        {
            Id = Guid.NewGuid(),
            Phone = customer.Phone,
            Purpose = "customer-login",
            Code = code,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            CreatedAt = DateTime.UtcNow
        });

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Customer",
            EntityId = customer.Id.ToString(),
            Action = "LoginCodeRequested",
            PerformedBy = customer.Phone,
            PerformedRole = "Anonymous",
            DetailsJson = JsonSerializer.Serialize(new { customer.Phone }),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _smsGateway.SendCodeAsync(customer.Phone, "customer-login", code, cancellationToken);

        return new { status = "code_sent", phone = customer.Phone, expiresInSeconds = 300 };
    }

    public async Task<TokenResponse> CustomerLoginByCodeAsync(ConfirmCustomerLoginRequest request, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == request.Phone && !x.IsDeleted, cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        var challenge = await _dbContext.SmsChallenges
            .Where(x => x.Phone == request.Phone && x.Purpose == "customer-login" && !x.IsUsed)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (challenge is null || challenge.Code != request.Code || challenge.ExpiresAt < DateTime.UtcNow)
        {
            throw new UnauthorizedExceptionEx("Неверный или просроченный SMS-код.");
        }

        challenge.IsUsed = true;
        challenge.ConfirmedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Customer",
            EntityId = customer.Id.ToString(),
            Action = "LoginSucceeded",
            PerformedBy = customer.Phone,
            PerformedRole = AppRoles.Client,
            DetailsJson = JsonSerializer.Serialize(new { customer.Phone }),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        return _tokenService.CreateToken(
            new Dictionary<string, string>
            {
                ["customer_id"] = customer.Id.ToString(),
                ["phone"] = customer.Phone,
                ["name"] = customer.Name
            },
            AppRoles.Client);
    }

    public async Task<TokenResponse> CashierLoginAsync(CashierLoginRequest request, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        var cashier = await _erpGateway.CashierLoginAsync(request.Login, request.Password, cancellationToken);
        if (!string.Equals(cashier.Role, AppRoles.Cashier, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(cashier.Role, AppRoles.Manager, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedExceptionEx("Недопустимая роль пользователя кассы.");
        }

        var existing = await _dbContext.Cashiers.FirstOrDefaultAsync(x => x.Id == cashier.CashierId, cancellationToken);

        if (existing is null)
        {
            _dbContext.Cashiers.Add(new Cashier
            {
                Id = cashier.CashierId,
                Name = cashier.CashierName,
                Login = request.Login,
                PasswordHash = _passwordHasher.Hash(request.Password),
                Role = cashier.Role,
                CreatedAt = DateTime.UtcNow
            });

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        else
        {
            existing.Name = cashier.CashierName;
            existing.Login = request.Login;
            existing.Role = cashier.Role;
            existing.PasswordHash = _passwordHasher.Hash(request.Password);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return _tokenService.CreateToken(
            new Dictionary<string, string>
            {
                ["cashier_id"] = cashier.CashierId.ToString(),
                ["login"] = request.Login,
                ["name"] = cashier.CashierName
            },
            cashier.Role);
    }
}
