using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Services.Printing;

public sealed class ReceiptPrintModel
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public int ErpReceiptId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CashierName { get; set; }
    public string WorkstationCode { get; set; } = string.Empty;
    public List<ReceiptPrintItemModel> Items { get; set; } = new();
    public decimal InitialAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public List<ReceiptPrintPaymentModel> Payments { get; set; } = new();
    public string? FiscalNumber { get; set; }
    public string? FiscalDocumentNumber { get; set; }
    public string? FiscalSign { get; set; }
    public string FooterMessage { get; set; } = "Спасибо за покупку!";
}

public sealed class ReceiptPrintItemModel
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class ReceiptPrintPaymentModel
{
    public string PaymentType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal? ReceivedAmount { get; set; }
    public decimal? ChangeAmount { get; set; }
    public string? CertificateCode { get; set; }
}

public sealed class InvoicePrintModel
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceText { get; set; } = string.Empty;
}

public static class ReceiptPrintModelFactory
{
    public static ReceiptPrintModel FromReceipt(LocalReceiptDto receipt)
    {
        return new ReceiptPrintModel
        {
            LocalReceiptId = receipt.LocalReceiptId,
            ErpReceiptId = receipt.ErpReceiptId,
            CreatedAt = receipt.CreatedAt,
            CashierName = receipt.CashierName ?? receipt.CashierLogin,
            WorkstationCode = receipt.WorkstationCode,
            InitialAmount = receipt.InitialAmount,
            DiscountAmount = Math.Max(0m, receipt.InitialAmount - receipt.FinalAmount),
            FinalAmount = receipt.FinalAmount,
            FiscalNumber = receipt.FiscalNumber,
            FiscalDocumentNumber = receipt.FiscalDocumentNumber,
            FiscalSign = receipt.FiscalSign,
            Items = receipt.Items
                .Select(x => new ReceiptPrintItemModel
                {
                    ProductId = x.ProductId,
                    ProductName = string.IsNullOrWhiteSpace(x.ProductName)
                        ? $"Товар {x.ProductId}"
                        : x.ProductName,
                    Quantity = x.Quantity,
                    Price = x.Price,
                    LineTotal = x.LineTotal
                })
                .ToList(),
            Payments = receipt.Payments
                .Select(x => new ReceiptPrintPaymentModel
                {
                    PaymentType = x.PaymentType,
                    Amount = x.Amount,
                    ReceivedAmount = x.ReceivedAmount,
                    ChangeAmount = x.ChangeAmount,
                    CertificateCode = x.CertificateCode
                })
                .ToList()
        };
    }
}
