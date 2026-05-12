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
