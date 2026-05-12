namespace LoyaltySmsService.Api.Models;

public sealed class SendCodeRequest
{
    public string Phone { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}
