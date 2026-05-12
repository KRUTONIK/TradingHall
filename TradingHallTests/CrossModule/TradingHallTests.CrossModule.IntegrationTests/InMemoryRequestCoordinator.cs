using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Infrastructure.Persistence;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ErpCalcResult = TradingHallERP.Application.Models.CalculateReceiptResult;
using ErpWorkflowResult = TradingHallERP.Application.Models.WorkflowResult;
using ErpFailedEvent = TradingHallERP.Application.Models.LoyaltyFailedEvent;
using ErpConfirmCommand = TradingHallERP.Application.Models.LoyaltyConfirmCommand;
using ErpRollbackCommand = TradingHallERP.Application.Models.LoyaltyRollbackCommand;
using ErpCalcCommand = TradingHallERP.Application.Models.LoyaltyCalculateCommand;
using LoyaltyFailedEvent = LoyaltyServer.Application.Models.LoyaltyFailedEvent;
using LoyaltyCashierMirrorDto = LoyaltyServer.Application.Models.CashierMirrorDto;
using LoyaltyTradingHallERP = LoyaltyServer.Application.Abstractions.ITradingHallErpClient;
using LoyaltyMessagePublisher = LoyaltyServer.Application.Abstractions.IMessagePublisher;
using LoyaltyLoyaltySmsService = LoyaltyServer.Application.Abstractions.ILoyaltySmsService;

namespace TradingHallTests.CrossModule.IntegrationTests;

public sealed class InMemoryRequestCoordinator : IRequestCoordinator
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<object>> _pending = new();

    public async Task<T> WaitAsync<T>(string correlationId, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var tcs = _pending.GetOrAdd(
            correlationId,
            _ => new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously));

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        var result = await tcs.Task.WaitAsync(timeoutCts.Token);
        return (T)result;
    }

    public void Complete<T>(string correlationId, T payload)
    {
        var tcs = _pending.GetOrAdd(correlationId, _ => new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously));
        tcs.TrySetResult(payload!);
    }

    public void Fail(string correlationId, string errorCode, string errorMessage)
    {
        var tcs = _pending.GetOrAdd(correlationId, _ => new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously));
        tcs.TrySetException(new InvalidOperationException($"{errorCode}:{errorMessage}"));
    }
}
