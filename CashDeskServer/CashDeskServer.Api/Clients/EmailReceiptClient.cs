using System.Net.Http.Json;
using System.Text.Json;
using CashDeskServer.Api.Models.EmailReceipts;

namespace CashDeskServer.Api.Clients;

public sealed class EmailReceiptClient : IEmailReceiptClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;

    public EmailReceiptClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<SendReceiptEmailResponse> SendReceiptAsync(
        SendReceiptEmailRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/api/email-receipts/send",
                request,
                JsonOptions,
                cancellationToken);

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new ExternalApiException(
                    ExtractError(content) ?? "Не получилось отправить электронный чек",
                    (int)response.StatusCode,
                    details: content);
            }

            return JsonSerializer.Deserialize<SendReceiptEmailResponse>(content, JsonOptions)
                ?? throw new ExternalApiException("Не получилось отправить электронный чек", StatusCodes.Status502BadGateway);
        }
        catch (ExternalApiException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new ExternalApiException(
                "Сервис email сейчас недоступен",
                StatusCodes.Status502BadGateway,
                ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExternalApiException(
                "Сервис email сейчас недоступен",
                StatusCodes.Status504GatewayTimeout,
                ex);
        }
    }

    private static string? ExtractError(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String)
            {
                return error.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
