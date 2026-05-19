namespace CashDeskServer.Api.Services.ProductCache;

public sealed class OfflineModeOptions
{
    public bool Enabled { get; set; } = true;
    public bool AllowCash { get; set; } = true;
    public bool AllowCard { get; set; } = true;
    public bool AllowCertificate { get; set; }
}
