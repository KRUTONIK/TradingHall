using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Fiscal;

namespace CashDeskServer.Api.Services.Fiscal;

public interface IFiscalPrinterService
{
    Task<FiscalizationResult> FiscalizeAsync(LocalReceipt receipt, CancellationToken cancellationToken);
}
