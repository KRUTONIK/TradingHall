using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Services;

public interface IInvoicePdfBuilder
{
    Task<byte[]> BuildInvoicePdfAsync(InvoiceEmailModel invoice, CancellationToken cancellationToken);
}
