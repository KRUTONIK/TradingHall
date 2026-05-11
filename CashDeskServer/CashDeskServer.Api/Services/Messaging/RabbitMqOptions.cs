namespace CashDeskServer.Api.Services.Messaging;

public sealed class RabbitMqOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = "localhost";
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string ReceiptUpdatesExchange { get; set; } = "erp.cashdesk.receipts";
    public string ReceiptUpdatesRoutingKey { get; set; } = "receipt.updated";
    public string? ReceiptUpdatesQueue { get; set; }
}
