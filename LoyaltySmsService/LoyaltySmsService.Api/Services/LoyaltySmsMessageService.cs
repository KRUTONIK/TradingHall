using LoyaltySmsService.Abstractions;
using LoyaltySmsService.Api.Models;
using LoyaltySmsService.Api.Storage;

namespace LoyaltySmsService.Api.Services;

public sealed class LoyaltySmsMessageService
{
    private readonly ISmsProvider _smsProvider;
    private readonly InMemorySmsMessageStore _store;

    public LoyaltySmsMessageService(ISmsProvider smsProvider, InMemorySmsMessageStore store)
    {
        _smsProvider = smsProvider;
        _store = store;
    }

    public Task<IReadOnlyCollection<SmsMessage>> GetHistoryAsync(CancellationToken cancellationToken)
    {
        return _store.GetAllAsync(cancellationToken);
    }

    public Task ClearHistoryAsync(CancellationToken cancellationToken)
    {
        return _store.ClearAsync(cancellationToken);
    }

    public Task<SendSmsResponse> SendCodeAsync(SendCodeRequest request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim();
        var text = $"[{request.Purpose.Trim()}] код {code}";
        return SendAsync(request.Phone, "code", text, code, cancellationToken);
    }

    public Task<SendSmsResponse> SendTextAsync(SendTextRequest request, CancellationToken cancellationToken)
    {
        return SendAsync(request.Phone, request.Type, request.Text, null, cancellationToken);
    }

    private async Task<SendSmsResponse> SendAsync(
        string phone,
        string type,
        string text,
        string? code,
        CancellationToken cancellationToken)
    {
        var normalizedPhone = phone.Trim();
        var normalizedType = string.IsNullOrWhiteSpace(type) ? "text" : type.Trim();
        var normalizedText = text.Trim();

        var result = await _smsProvider.SendAsync(
            new SmsProviderMessage(normalizedPhone, normalizedType, normalizedText),
            cancellationToken);

        var status = result.Success ? "sent" : "failed";
        await _store.AddAsync(
            new SmsMessage(
                DateTime.UtcNow,
                normalizedPhone,
                normalizedType,
                normalizedText,
                code,
                result.Provider,
                status,
                result.ProviderMessageId,
                result.ErrorMessage),
            cancellationToken);

        return new SendSmsResponse(
            status,
            normalizedPhone,
            normalizedType,
            result.Provider,
            result.ProviderMessageId,
            result.ErrorMessage);
    }
}
