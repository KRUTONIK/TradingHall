using System.Text.Json.Serialization;

namespace LoyaltySmsService.SmsRu;

internal sealed class SmsRuSendResponse
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("status_code")]
    public int StatusCode { get; set; }

    [JsonPropertyName("status_text")]
    public string? StatusText { get; set; }

    [JsonPropertyName("sms")]
    public Dictionary<string, SmsRuMessageResponse>? Sms { get; set; }
}
