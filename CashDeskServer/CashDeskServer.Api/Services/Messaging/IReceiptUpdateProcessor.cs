using CashDeskServer.Api.Models.Messaging;

namespace CashDeskServer.Api.Services.Messaging;

public interface IReceiptUpdateProcessor
{
    Task<ReceiptUpdateProcessingResult> ProcessAsync(
        ErpReceiptUpdatedEvent receiptEvent,
        CancellationToken cancellationToken);
}
