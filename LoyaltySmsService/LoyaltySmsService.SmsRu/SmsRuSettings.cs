namespace LoyaltySmsService.SmsRu;

public sealed class SmsRuSettings
{
    public string ApiId { get; set; } = string.Empty;

    public bool TestMode { get; set; } = true;

    public string BaseUrl { get; set; } = "https://sms.ru";

    public string? Sender { get; set; }
}
