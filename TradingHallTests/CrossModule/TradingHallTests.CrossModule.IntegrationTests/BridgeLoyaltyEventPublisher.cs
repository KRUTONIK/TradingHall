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
