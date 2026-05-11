using System.Text.Json;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Admin;
using CashDeskServer.Api.State;

namespace CashDeskServer.Api.Services.Audit;

public sealed class CashOperationLogger : ICashOperationLogger
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ILocalCashDeskStorage _storage;
    private readonly CashDeskSessionState _sessionState;
    private readonly ILogger<CashOperationLogger> _logger;

    public CashOperationLogger(
        ILocalCashDeskStorage storage,
        CashDeskSessionState sessionState,
        ILogger<CashOperationLogger> logger)
    {
        _storage = storage;
        _sessionState = sessionState;
        _logger = logger;
    }

    public async Task LogAsync(
        string operationType,
        string description,
        string? shiftId = null,
        string? localReceiptId = null,
        object? details = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var detailsJson = details is null
                ? null
                : JsonSerializer.Serialize(details, JsonOptions);

            var operationLog = new AdminOperationLogDto(
                0,
                Guid.NewGuid().ToString("N"),
                shiftId,
                localReceiptId,
                operationType,
                _sessionState.CashierLogin,
                _sessionState.CashierName,
                _sessionState.CashierRole,
                _sessionState.WorkstationCode,
                description,
                detailsJson,
                DateTime.UtcNow);

            await _storage.AddOperationLogAsync(operationLog, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не получилось записать операцию кассы в журнал");
        }
    }
}

public sealed class NoopCashOperationLogger : ICashOperationLogger
{
    public static readonly NoopCashOperationLogger Instance = new();

    private NoopCashOperationLogger()
    {
    }

    public Task LogAsync(
        string operationType,
        string description,
        string? shiftId = null,
        string? localReceiptId = null,
        object? details = null,
        CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
