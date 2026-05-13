using System.ComponentModel;
using RabbitMQ.Client;

namespace LoyaltyDesktop.App.Forms.Purchases.Models;

public sealed class PurchasePublishOptions
{
    public string HostName { get; set; } = "localhost";
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string Exchange { get; set; } = "erp.desktop.receipts";
    public string RoutingKey { get; set; } = "desktop.WS-TEST-01";
    public string ErpOnlyExchange { get; set; } = "erp.desktop.receipts";
    public string ErpOnlyRoutingKey { get; set; } = "desktop.WS-TEST-01";
    public string WorkstationCode { get; set; } = "WS-TEST-01";
    public string DeviceCode { get; set; } = "DESKTOP-WINFORMS";
}
