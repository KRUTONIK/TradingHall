using System.Globalization;
using System.Text;
using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Validation;
using LoyaltyServer.Application.Models;
using Microsoft.EntityFrameworkCore;

namespace LoyaltyServer.Application.Services;

public sealed class ReportsService
{
    private readonly ILoyaltyDbContext _dbContext;

    public ReportsService(ILoyaltyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyCollection<BuyerActivityReportRowDto>> GetCustomerActivityAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        ValidationRules.DateRange(fromUtc, toUtc, "Дата окончания отчётного периода должна быть позже даты начала.");

        var customers = await _dbContext.Customers
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

        var purchasesQuery = _dbContext.Purchases.Where(p => !p.IsDeleted);
        if (fromUtc.HasValue)
        {
            purchasesQuery = purchasesQuery.Where(p => p.CreatedAt >= DateTime.SpecifyKind(fromUtc.Value, DateTimeKind.Utc));
        }

        if (toUtc.HasValue)
        {
            purchasesQuery = purchasesQuery.Where(p => p.CreatedAt < DateTime.SpecifyKind(toUtc.Value, DateTimeKind.Utc));
        }

        var purchases = await purchasesQuery.ToListAsync(cancellationToken);

        var rows = customers
            .Select(customer =>
            {
                var customerPurchases = purchases.Where(p => p.CustomerId == customer.Id).ToList();
                return new BuyerActivityReportRowDto(
                    customer.Id,
                    customer.Name,
                    customer.Phone,
                    customer.BonusBalance,
                    customerPurchases.Count,
                    customerPurchases.Sum(p => p.EarnedBonuses),
                    customerPurchases.Sum(p => p.SpentBonuses));
            })
            .OrderByDescending(x => x.PurchasesCount)
            .ThenBy(x => x.Name)
            .ToList();

        return rows;
    }

    public async Task<string> ExportCustomerActivityCsvAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var rows = await GetCustomerActivityAsync(fromUtc, toUtc, cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine("Id;Имя;Телефон;Баланс бонусов;Количество покупок;Начислено бонусов;Списано бонусов");
        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(';',
                row.Id,
                Escape(row.Name),
                Escape(row.Phone),
                row.BonusBalance.ToString(CultureInfo.InvariantCulture),
                row.PurchasesCount,
                row.EarnedBonuses.ToString(CultureInfo.InvariantCulture),
                row.SpentBonuses.ToString(CultureInfo.InvariantCulture)));
        }

        return sb.ToString();
    }

    private static string Escape(string value) => value.Contains(';') || value.Contains('"')
        ? $"\"{value.Replace("\"", "\"\"")}\""
        : value;
}
