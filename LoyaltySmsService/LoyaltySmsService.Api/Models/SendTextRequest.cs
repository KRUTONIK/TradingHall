namespace LoyaltySmsService.Api.Models;

public sealed class SendTextRequest
{
    public string Phone { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}
