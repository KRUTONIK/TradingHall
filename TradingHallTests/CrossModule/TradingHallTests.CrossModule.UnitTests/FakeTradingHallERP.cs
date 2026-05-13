using System.Collections.Concurrent;
using System.Security.Claims;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Models;
using TradingHallERP.Infrastructure.Persistence;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using LoyaltyTradingHallERP = LoyaltyServer.Application.Abstractions.ITradingHallErpClient;
using LoyaltyMessagePublisher = LoyaltyServer.Application.Abstractions.IMessagePublisher;
using LoyaltyLoyaltySmsService = LoyaltyServer.Application.Abstractions.ILoyaltySmsService;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class FakeTradingHallERP : LoyaltyTradingHallERP
{
    public List<LoyaltyServer.Application.Models.ProductReferenceDto> Products { get; } = new();
    public List<LoyaltyServer.Application.Models.CategoryReferenceDto> Categories { get; } = new();
    public List<string> ForwardedTokens { get; } = new();
    public LoyaltyServer.Application.Models.EnsureWorkstationResponse WorkstationResponse { get; set; } = new("WS-01", "desktop.receipts.WS-01", true);
    public LoyaltyServer.Application.Models.CalculateReceiptResult CalculateResponse { get; set; } = new(100, "Calculated", 90m, 0m, 1m, 10m, null, null, Array.Empty<int>());
    public LoyaltyServer.Application.Models.WorkflowResult ConfirmResponse { get; set; } = new(100, "Confirmed", "Чек подтверждён.");
    public LoyaltyServer.Application.Models.WorkflowResult RollbackResponse { get; set; } = new(100, "RolledBack", "Чек отменён.");
    public LoyaltyServer.Application.Models.ReceiptStatusDto? ReceiptResponse { get; set; } = new(100, "Calculated", "POS-1", 100m, 90m, 0m, null, null, null);

    public Task<LoyaltyServer.Application.Models.EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken)
        => Task.FromResult(new LoyaltyServer.Application.Models.EnsureWorkstationResponse(workstationCode, $"desktop.receipts.{workstationCode}", true));

    public Task<CashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken)
        => Task.FromResult(new CashierMirrorDto(1, "Cashier One", login == "manager" ? "Manager" : "Cashier"));

    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);

    public Task<IReadOnlyCollection<LoyaltyServer.Application.Models.ProductReferenceDto>> GetProductsAsync(string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult<IReadOnlyCollection<LoyaltyServer.Application.Models.ProductReferenceDto>>(Products);
    }

    public Task<IReadOnlyCollection<LoyaltyServer.Application.Models.CategoryReferenceDto>> GetCategoriesAsync(string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult<IReadOnlyCollection<LoyaltyServer.Application.Models.CategoryReferenceDto>>(Categories);
    }

    public Task<LoyaltyServer.Application.Models.EnsureWorkstationResponse> EnsureWorkstationAsync(LoyaltyServer.Application.Models.EnsureWorkstationRequest request, string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult(WorkstationResponse);
    }

    public Task<LoyaltyServer.Application.Models.CalculateReceiptResult> CalculateReceiptAsync(LoyaltyServer.Application.Models.DesktopCalculateReceiptRequest request, string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult(CalculateResponse);
    }

    public Task<LoyaltyServer.Application.Models.WorkflowResult> ConfirmReceiptAsync(LoyaltyServer.Application.Models.DesktopConfirmReceiptRequest request, string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult(ConfirmResponse);
    }

    public Task<LoyaltyServer.Application.Models.WorkflowResult> RollbackReceiptAsync(LoyaltyServer.Application.Models.DesktopRollbackReceiptRequest request, string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult(RollbackResponse);
    }

    public Task<LoyaltyServer.Application.Models.ReceiptStatusDto?> GetReceiptAsync(int receiptId, string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult(ReceiptResponse);
    }
}
