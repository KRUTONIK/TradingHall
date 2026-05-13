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
