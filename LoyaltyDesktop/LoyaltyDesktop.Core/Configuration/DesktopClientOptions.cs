
namespace LoyaltyDesktop.Core.Configuration;

public sealed class DesktopClientOptions
{
    public string LoyaltyBaseUrl { get; set; } = "http://localhost:8082/";
    public string WorkstationCode { get; set; } = "WS-TEST-01";
    public string MachineName { get; set; } = Environment.MachineName;
    public string RabbitMqHost { get; set; } = "localhost";
    public string RabbitMqUsername { get; set; } = "guest";
    public string RabbitMqPassword { get; set; } = "guest";
    public string PurchaseInboxExchange { get; set; } = "erp.desktop.receipts";
    public string PurchaseInboxQueueName { get; set; } = string.Empty;
    public string PurchaseInboxRoutingKey { get; set; } = string.Empty;
    public string CalculationExchange { get; set; } = "desktop.cashdesk.calculations";
    public string CalculationRoutingKey { get; set; } = string.Empty;
    public string ReceiptPrinterName { get; set; } = string.Empty;
    public string ReceiptPrinterFontName { get; set; } = "Consolas";
    public float ReceiptPrinterFontSize { get; set; } = 10f;

    public string GetPurchaseInboxQueueName()
        => string.IsNullOrWhiteSpace(PurchaseInboxQueueName)
            ? $"desktop.receipts.{WorkstationCode}"
            : PurchaseInboxQueueName;

    public string GetPurchaseInboxRoutingKey()
        => string.IsNullOrWhiteSpace(PurchaseInboxRoutingKey)
            ? $"desktop.{WorkstationCode}"
            : PurchaseInboxRoutingKey;

    public string GetCalculationRoutingKey()
        => string.IsNullOrWhiteSpace(CalculationRoutingKey)
            ? "cashdesk.calculations"
            : CalculationRoutingKey;
}
