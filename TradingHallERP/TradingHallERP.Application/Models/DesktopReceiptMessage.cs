namespace TradingHallERP.Application.Models;

public sealed record DesktopReceiptMessage(
    int ReceiptId,
    string? LocalReceiptId,
    string CorrelationId,
    string DeviceCode,
    string WorkstationCode,
    decimal InitialAmount,
    IReadOnlyCollection<DesktopReceiptItemDto> Items,
    DateTime CreatedAt);

public sealed record DesktopReceiptItemDto(
    int ProductId,
    decimal Quantity,
    decimal Price,
    int? CategoryId,
    string? ProductName = null,
    string? Barcode = null);

