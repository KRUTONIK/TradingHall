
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
    public string TerminalDisplayMode { get; set; } = "LogFile";
    public string TerminalDisplayPortName { get; set; } = string.Empty;
    public int TerminalDisplayBaudRate { get; set; } = 9600;
    public int TerminalDisplayDataBits { get; set; } = 8;
    public string TerminalDisplayParity { get; set; } = "None";
    public string TerminalDisplayStopBits { get; set; } = "One";
    public string TerminalDisplayEncoding { get; set; } = "utf-8";
    public int TerminalDisplayWriteTimeoutMs { get; set; } = 1000;
    public string TerminalDisplayLogPath { get; set; } = "logs/terminal-display.log";
    public int TerminalDisplayLineWidth { get; set; } = 20;
    public int TerminalDisplayMaxLines { get; set; } = 2;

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
