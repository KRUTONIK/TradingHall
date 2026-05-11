using CashDeskServer.Api.Models.Cash;

namespace CashDeskServer.Api.Models.Fiscal;

public sealed record FiscalizationResult(
    bool IsSuccess,
    string? ErrorMessage,
    string? FiscalNumber,
    string? FiscalDocumentNumber,
    string? FiscalSign,
    DateTime? FiscalizedAt)
{
    public static FiscalizationResult Success(
        string fiscalNumber,
        string fiscalDocumentNumber,
        string fiscalSign,
        DateTime fiscalizedAt)
    {
        return new FiscalizationResult(true, null, fiscalNumber, fiscalDocumentNumber, fiscalSign, fiscalizedAt);
    }

    public static FiscalizationResult Failed(string errorMessage)
    {
        return new FiscalizationResult(false, errorMessage, null, null, null, null);
    }
}

public sealed record FiscalizeReceiptResponse(
    LocalReceipt Receipt,
    string Message,
    string? FiscalNumber,
    string? FiscalDocumentNumber,
    string? FiscalSign,
    DateTime? FiscalizedAt);

public sealed record PrintReceiptResponse(string ReceiptText);
