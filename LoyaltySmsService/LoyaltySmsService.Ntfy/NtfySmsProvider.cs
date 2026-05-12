using System.Globalization;
using System.Text;
using System.Text.Json;
using LoyaltySmsService.Abstractions;

namespace LoyaltySmsService.Ntfy;

public sealed class NtfySmsProvider : ISmsProvider
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _topic;
    private readonly bool _dryRun;

    public NtfySmsProvider(
        HttpClient httpClient,
        string topic,
        bool dryRun = true,
        string baseUrl = "https://ntfy.sh")
    {
        _httpClient = httpClient;
        _topic = topic;
        _dryRun = dryRun;
        _baseUrl = baseUrl;
    }

    public string Name => "Ntfy";

    public async Task<SmsProviderResult> SendAsync(
        SmsProviderMessage message,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_topic))
        {
            return SmsProviderResult.Failed(Name, "Не указан topic для ntfy");
        }

        if (_dryRun)
        {
            return SmsProviderResult.Sent(Name, $"ntfy-dry-run-{Guid.NewGuid():N}");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, BuildTopicUri());
        request.Content = new StringContent(
            $"{message.Text}{Environment.NewLine}Получатель: {message.Phone}",
            Encoding.UTF8,
            "text/plain");
        request.Headers.TryAddWithoutValidation("Title", "TradingHall Loyalty");
        request.Headers.TryAddWithoutValidation("Priority", 3.ToString(CultureInfo.InvariantCulture));
        request.Headers.TryAddWithoutValidation("Tags", message.Type == "code" ? "key" : "bell");

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return SmsProviderResult.Failed(Name, $"ntfy вернул HTTP {(int)response.StatusCode}: {body}");
            }

            return SmsProviderResult.Sent(Name, TryReadMessageId(body));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return SmsProviderResult.Failed(Name, ex.Message);
        }
    }

    private Uri BuildTopicUri()
    {
        var root = string.IsNullOrWhiteSpace(_baseUrl) ? "https://ntfy.sh" : _baseUrl.Trim();
        if (!root.EndsWith('/'))
        {
            root += "/";
        }

        return new Uri(new Uri(root), Uri.EscapeDataString(_topic.Trim()));
    }

    private static string? TryReadMessageId(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
