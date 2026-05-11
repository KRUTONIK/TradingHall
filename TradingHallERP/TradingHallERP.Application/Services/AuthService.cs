using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Application.Services;

public sealed class AuthService
{
    private readonly IErpDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;

    public AuthService(IErpDbContext dbContext, IPasswordHasher passwordHasher)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
    }

    public async Task<CashierAuthResult> LoginAsync(CashierLoginRequest request, CancellationToken cancellationToken)
    {
        var cashier = await _dbContext.Cashiers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Login == request.Login && !x.IsDeleted, cancellationToken);

        if (cashier is null || !_passwordHasher.Verify(request.Password, cashier.PasswordHash))
        {
            throw new UnauthorizedExceptionEx("invalid_credentials", "Неверный логин или пароль кассира.");
        }

        return new CashierAuthResult(cashier.Id, cashier.Name, cashier.Role);
    }
}
