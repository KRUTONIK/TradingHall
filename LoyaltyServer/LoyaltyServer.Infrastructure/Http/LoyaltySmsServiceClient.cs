using System.Net.Http.Json;
using LoyaltyServer.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace LoyaltyServer.Infrastructure.Http;

public sealed class LoyaltySmsServiceClient : ILoyaltySmsService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<LoyaltySmsServiceClient> _logger;

    public LoyaltySmsServiceClient(HttpClient httpClient, ILogger<LoyaltySmsServiceClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task SendCodeAsync(string phone, string purpose, string code, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync("/api/messages/send-code", new
        {
            phone,
            purpose,
            code
        }, cancellationToken);

        response.EnsureSuccessStatusCode();
    }

    public async Task SendTextAsync(string phone, string type, string text, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync("/api/messages/send-text", new
        {
            phone,
            type,
            text
        }, cancellationToken);

        response.EnsureSuccessStatusCode();
    }

    public async Task<bool> PingAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.GetAsync("/health/live", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SMS service ping failed.");
            return false;
        }
    }
}
