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

public sealed class FakeLoyaltySmsService : LoyaltyLoyaltySmsService
{
    public List<(string Phone, string Type, string Text)> Texts { get; } = new();
    public List<(string Phone, string Purpose, string Code)> Codes { get; } = new();

    public Task SendCodeAsync(string phone, string purpose, string code, CancellationToken cancellationToken)
    {
        Codes.Add((phone, purpose, code));
        return Task.CompletedTask;
    }

    public Task SendTextAsync(string phone, string type, string text, CancellationToken cancellationToken)
    {
        Texts.Add((phone, type, text));
        return Task.CompletedTask;
    }

    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
}

public sealed class FakeTradingHallERP : LoyaltyTradingHallERP
{
    public Task<LoyaltyServer.Application.Models.EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken)
        => Task.FromResult(new LoyaltyServer.Application.Models.EnsureWorkstationResponse(workstationCode, $"desktop.receipts.{workstationCode}", true));

    public Task<LoyaltyCashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken)
        => Task.FromResult(new LoyaltyCashierMirrorDto(login == "manager" ? 2 : 1, login, login == "manager" ? "Manager" : "Cashier"));

    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
}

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

public sealed class BridgeLoyaltyEventPublisher : LoyaltyMessagePublisher
{
    private readonly ErpDbContext _erpDb;
    private readonly InMemoryRequestCoordinator _requestCoordinator;

    public BridgeLoyaltyEventPublisher(ErpDbContext erpDb, InMemoryRequestCoordinator requestCoordinator)
    {
        _erpDb = erpDb;
        _requestCoordinator = requestCoordinator;
    }

    public async Task PublishAsync(string exchange, string routingKey, string messageType, string correlationId, string workstationCode, string payloadJson, CancellationToken cancellationToken = default)
    {
        switch (messageType)
        {
            case "LoyaltyCalculatedEvent":
                var calculated = JsonSerializer.Deserialize<ErpCalcResult>(payloadJson)!;
                var receipt = await _erpDb.Receipts.FirstAsync(x => x.Id == calculated.ReceiptId, cancellationToken);
                receipt.Status = calculated.Status;
                receipt.FinalAmount = calculated.FinalAmount;
                receipt.TerminalInfoJson = JsonSerializer.Serialize(calculated.TerminalInfo);
                receipt.CouponPrintJson = JsonSerializer.Serialize(calculated.CouponPrint);
                receipt.UpdatedAt = DateTime.UtcNow;
                var calcWorkflow = await _erpDb.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == calculated.ReceiptId, cancellationToken);
                calcWorkflow.State = calculated.Status;
                calcWorkflow.LastError = null;
                calcWorkflow.UpdatedAt = DateTime.UtcNow;
                await _erpDb.SaveChangesAsync(cancellationToken);
                _requestCoordinator.Complete(correlationId, calculated);
                break;

            case "ReceiptConfirmedEvent":
                var confirmed = JsonSerializer.Deserialize<ErpWorkflowResult>(payloadJson)!;
                var confirmedReceipt = await _erpDb.Receipts.FirstAsync(x => x.Id == confirmed.ReceiptId, cancellationToken);
                confirmedReceipt.Status = confirmed.Status;
                confirmedReceipt.CouponPrintJson = JsonSerializer.Serialize(confirmed.CouponsToPrint);
                confirmedReceipt.UpdatedAt = DateTime.UtcNow;
                var confirmWorkflow = await _erpDb.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == confirmed.ReceiptId, cancellationToken);
                confirmWorkflow.State = confirmed.Status;
                confirmWorkflow.LastError = null;
                confirmWorkflow.UpdatedAt = DateTime.UtcNow;
                await _erpDb.SaveChangesAsync(cancellationToken);
                _requestCoordinator.Complete(correlationId, confirmed);
                break;

            case "ReceiptRolledBackEvent":
                var rolled = JsonSerializer.Deserialize<ErpWorkflowResult>(payloadJson)!;
                var rolledReceipt = await _erpDb.Receipts.FirstAsync(x => x.Id == rolled.ReceiptId, cancellationToken);
                rolledReceipt.Status = rolled.Status;
                rolledReceipt.FinalAmount = rolledReceipt.InitialAmount;
                rolledReceipt.RequestedBonuses = 0m;
                rolledReceipt.TerminalInfoJson = null;
                rolledReceipt.CouponPrintJson = null;
                rolledReceipt.UpdatedAt = DateTime.UtcNow;
                var rollbackWorkflow = await _erpDb.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == rolled.ReceiptId, cancellationToken);
                rollbackWorkflow.State = rolled.Status;
                rollbackWorkflow.LastError = null;
                rollbackWorkflow.UpdatedAt = DateTime.UtcNow;
                await _erpDb.SaveChangesAsync(cancellationToken);
                _requestCoordinator.Complete(correlationId, rolled);
                break;

            case "LoyaltyFailedEvent":
                var failed = JsonSerializer.Deserialize<ErpFailedEvent>(payloadJson)!;
                var failedReceipt = await _erpDb.Receipts.FirstAsync(x => x.Id == failed.ReceiptId, cancellationToken);
                failedReceipt.Status = "Failed";
                failedReceipt.UpdatedAt = DateTime.UtcNow;
                var failedWorkflow = await _erpDb.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == failed.ReceiptId, cancellationToken);
                failedWorkflow.State = "Failed";
                failedWorkflow.LastError = failed.ErrorMessage;
                failedWorkflow.UpdatedAt = DateTime.UtcNow;
                await _erpDb.SaveChangesAsync(cancellationToken);
                _requestCoordinator.Fail(correlationId, failed.ErrorCode, failed.ErrorMessage);
                break;
        }
    }
}

public sealed class BridgeErpCommandPublisher : TradingHallERP.Application.Abstractions.IMessagePublisher
{
    private readonly LoyaltyWorkflowService _workflowService;

    public BridgeErpCommandPublisher(LoyaltyWorkflowService workflowService)
    {
        _workflowService = workflowService;
    }

    public async Task PublishAsync(string exchange, string routingKey, string messageType, string correlationId, string workstationCode, string payloadJson, CancellationToken cancellationToken = default)
    {
        switch (messageType)
        {
            case "CalculateLoyaltyCommand":
                await _workflowService.HandleCalculateAsync(correlationId, JsonSerializer.Deserialize<LoyaltyServer.Application.Models.CalculateLoyaltyCommand>(payloadJson)!, cancellationToken);
                break;
            case "ConfirmReceiptCommand":
                var confirm = JsonSerializer.Deserialize<ErpConfirmCommand>(payloadJson)!;
                await _workflowService.HandleConfirmAsync(correlationId, new LoyaltyServer.Application.Models.ConfirmReceiptCommand(confirm.ReceiptId, confirm.WorkstationCode), cancellationToken);
                break;
            case "RollbackReceiptCommand":
                var rollback = JsonSerializer.Deserialize<ErpRollbackCommand>(payloadJson)!;
                await _workflowService.HandleRollbackAsync(correlationId, new LoyaltyServer.Application.Models.RollbackReceiptCommand(rollback.ReceiptId, rollback.WorkstationCode, rollback.Reason), cancellationToken);
                break;
        }
    }
}

public sealed class FakeQueueProvisioner : IQueueProvisioner
{
    public Task EnsureErpEventQueueAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task EnsureWorkstationQueueAsync(string workstationCode, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public static class TestContexts
{
    public static LoyaltyDbContext CreateLoyaltyDb(string name)
    {
        var options = new DbContextOptionsBuilder<LoyaltyDbContext>()
            .UseInMemoryDatabase($"{name}-loyalty")
            .Options;
        return new LoyaltyDbContext(options);
    }

    public static ErpDbContext CreateErpDb(string name)
    {
        var options = new DbContextOptionsBuilder<ErpDbContext>()
            .UseInMemoryDatabase($"{name}-erp")
            .Options;
        return new ErpDbContext(options);
    }

    public static ClaimsPrincipal CreateCashierPrincipal(int cashierId = 1, string role = "Cashier", string login = "cashier")
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("cashier_id", cashierId.ToString()),
            new Claim("login", login),
            new Claim(ClaimTypes.Role, role),
            new Claim("role", role)
        }, "Test");
        return new ClaimsPrincipal(identity);
    }
}
