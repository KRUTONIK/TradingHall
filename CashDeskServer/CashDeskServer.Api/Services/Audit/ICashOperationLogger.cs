namespace CashDeskServer.Api.Services.Audit;

public interface ICashOperationLogger
{
    Task LogAsync(
        string operationType,
        string description,
        string? shiftId = null,
        string? localReceiptId = null,
        object? details = null,
        CancellationToken cancellationToken = default);
}
