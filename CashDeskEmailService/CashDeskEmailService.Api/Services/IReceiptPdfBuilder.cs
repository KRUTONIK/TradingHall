using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Services;

public interface IReceiptPdfBuilder
{
    Task<byte[]> BuildReceiptPdfAsync(ReceiptEmailModel receipt, CancellationToken cancellationToken);
}
