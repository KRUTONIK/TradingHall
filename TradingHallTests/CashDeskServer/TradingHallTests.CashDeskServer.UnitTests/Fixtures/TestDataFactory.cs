using CashDeskServer.Api.Models.Auth;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Fiscal;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;

internal static class TestDataFactory
{
    public const string CashierLogin = "cashier";
    public const string CashierName = "Тестовый кассир";
    public const string ManagerLogin = "manager";
    public const string ManagerName = "Тестовый менеджер";
    public const string WorkstationCode = "WS-TEST-01";

    public static LoginCashierRequest CreateLoginRequest()
    {
        return new LoginCashierRequest(CashierLogin, "cashier123");
    }

    public static LoginCashierRequest CreateManagerLoginRequest()
    {
        return new LoginCashierRequest(ManagerLogin, "manager123");
    }

    public static CreateDraftReceiptRequest CreateDraftReceiptRequest(
        string? customerPhone = "+79990001122",
        decimal requestedBonuses = 0m)
    {
        return new CreateDraftReceiptRequest(customerPhone, requestedBonuses);
    }

    public static AddReceiptItemRequest CreateAddItemRequest(
        int productId = 1,
        decimal quantity = 1m)
    {
        return new AddReceiptItemRequest(productId, quantity);
    }

    public static AddReceiptItemByBarcodeRequest CreateAddItemByBarcodeRequest(
        string? barcode = "4600000000010",
        decimal quantity = 1m)
    {
        return new AddReceiptItemByBarcodeRequest(barcode, quantity);
    }

    public static UpdateReceiptItemQuantityRequest CreateUpdateItemQuantityRequest(decimal quantity = 2m)
    {
        return new UpdateReceiptItemQuantityRequest(quantity);
    }

    public static CashCalculateRequest CreateCalculateRequest(
        int productId = 1,
        decimal quantity = 2m,
        decimal price = 50m,
        decimal initialAmount = 100m,
        decimal requestedBonuses = 0m)
    {
        return new CashCalculateRequest(
            "POS",
            "+79990000001",
            initialAmount,
            null,
            requestedBonuses,
            new[]
            {
                new CashItemRequest(productId, quantity, price, "Молоко", "460000000001")
            });
    }

    public static PayReceiptRequest CreatePayRequest(
        string localReceiptId,
        string paymentType = "Cash",
        decimal amount = 100m,
        string? certificateCode = null)
    {
        return new PayReceiptRequest(localReceiptId, paymentType, amount, certificateCode);
    }

    public static ConfirmPaidRequest CreateConfirmPaidRequest(string localReceiptId)
    {
        return new ConfirmPaidRequest(localReceiptId);
    }

    public static CalculateReceiptResult CreateCalculateResult(
        int erpReceiptId = 1001,
        decimal finalAmount = 100m)
    {
        return new CalculateReceiptResult(
            erpReceiptId,
            "Calculated",
            finalAmount,
            0m,
            5m,
            0m,
            null,
            null,
            Array.Empty<int>());
    }

    public static WorkflowResult CreateConfirmedWorkflowResult(int erpReceiptId = 1001)
    {
        return new WorkflowResult
        {
            ReceiptId = erpReceiptId,
            Status = "Confirmed",
            Message = "Покупка подтверждена"
        };
    }

    public static LocalReceipt CreateLocalReceipt(
        string status = "ReadyForPayment",
        decimal finalAmount = 100m)
    {
        return new LocalReceipt
        {
            LocalReceiptId = Guid.NewGuid().ToString("N"),
            ShiftId = Guid.NewGuid().ToString("N"),
            CashierLogin = CashierLogin,
            CashierName = CashierName,
            WorkstationCode = WorkstationCode,
            ErpReceiptId = 1001,
            Status = status,
            CustomerPhone = "+79990000001",
            InitialAmount = 100m,
            FinalAmount = finalAmount,
            RequestedBonuses = 0m,
            PaidAmount = status is "Paid" or "Confirmed" or "Fiscalized" ? finalAmount : 0m,
            PaymentType = status is "Paid" or "Confirmed" or "Fiscalized" ? "Cash" : null,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            FiscalStatus = "NotFiscalized",
            Items = new[]
            {
                new CashItemRequest(1, 2m, 50m, "Молоко", "460000000001")
            }
        };
    }

    public static LocalReceipt CreateConfirmedReceipt(decimal finalAmount = 100m)
    {
        return CreateLocalReceipt("Confirmed", finalAmount);
    }

    public static LocalReceipt CreatePaidReceipt(decimal finalAmount = 100m)
    {
        return CreateLocalReceipt("Paid", finalAmount);
    }

    public static LocalReceipt CreateFiscalizedReceipt()
    {
        var receipt = CreateLocalReceipt("Fiscalized");
        receipt.FiscalStatus = "Fiscalized";
        receipt.FiscalNumber = "FN-123456";
        receipt.FiscalDocumentNumber = "FD-123456";
        receipt.FiscalSign = "FP-123456";
        receipt.FiscalizedAt = DateTime.UtcNow;
        return receipt;
    }

    public static FiscalizationResult CreateFiscalizationResult()
    {
        return FiscalizationResult.Success("FN-123456", "FD-123456", "FP-123456", DateTime.UtcNow);
    }
}
