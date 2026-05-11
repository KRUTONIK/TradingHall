using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Validation;
using LoyaltyServer.Application.Models;
using Microsoft.EntityFrameworkCore;

namespace LoyaltyServer.Application.Services;

public sealed class TerminalService
{
    private readonly ILoyaltyDbContext _dbContext;

    public TerminalService(ILoyaltyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TerminalInfoDto> GetTerminalInfoAsync(string phone, CancellationToken cancellationToken)
    {
        PhoneValidator.EnsureValid(phone);
        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == phone && !x.IsDeleted, cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        return new TerminalInfoDto(customer.Name, customer.Phone, customer.BonusBalance, "Информация для клиентского дисплея.");
    }
}
