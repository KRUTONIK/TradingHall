namespace LoyaltySmsService.TextBee;

public sealed class TextBeeSettings
{
    public string ApiKey { get; set; } = string.Empty;

    public string DeviceId { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.textbee.dev";

    public int? SimSubscriptionId { get; set; }
}
