using System.Security.Cryptography;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Fiscal;

namespace CashDeskServer.Api.Services.Fiscal;

public sealed class FiscalPrinterStubService : IFiscalPrinterService
{
    public Task<FiscalizationResult> FiscalizeAsync(LocalReceipt receipt, CancellationToken cancellationToken)
    {
        if (receipt.Status != "Confirmed")
        {
            return Task.FromResult(FiscalizationResult.Failed("Фискализировать можно только подтверждённый чек"));
        }

        if (receipt.FinalAmount <= 0)
        {
            return Task.FromResult(FiscalizationResult.Failed("Сумма чека должна быть больше нуля"));
        }

        var result = FiscalizationResult.Success(
            GenerateFiscalValue("FN"),
            GenerateFiscalValue("FD"),
            GenerateFiscalValue("FP"),
            DateTime.UtcNow);

        return Task.FromResult(result);
    }

    private static string GenerateFiscalValue(string prefix)
    {
        return $"{prefix}-{RandomNumberGenerator.GetInt32(100000, 999999)}";
    }
}
