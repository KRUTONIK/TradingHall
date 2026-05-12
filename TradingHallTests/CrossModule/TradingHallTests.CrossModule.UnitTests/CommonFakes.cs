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

public sealed class FakeLoyaltySmsService : LoyaltyLoyaltySmsService
{
    public List<(string Phone, string Type, string Text)> SentTexts { get; } = new();
    public List<(string Phone, string Purpose, string Code)> SentCodes { get; } = new();

    public Task SendCodeAsync(string phone, string purpose, string code, CancellationToken cancellationToken)
    {
        SentCodes.Add((phone, purpose, code));
        return Task.CompletedTask;
    }

    public Task SendTextAsync(string phone, string type, string text, CancellationToken cancellationToken)
    {
        SentTexts.Add((phone, type, text));
        return Task.CompletedTask;
    }

    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
}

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

public sealed class FakeLoyaltyPublisher : LoyaltyMessagePublisher
{
    public List<(string MessageType, string CorrelationId, string PayloadJson)> Messages { get; } = new();

    public Task PublishAsync(string exchange, string routingKey, string messageType, string correlationId, string workstationCode, string payloadJson, CancellationToken cancellationToken = default)
    {
        Messages.Add((messageType, correlationId, payloadJson));
        return Task.CompletedTask;
    }
}

public sealed class FakeQueueProvisioner : IQueueProvisioner
{
    public Task EnsureErpEventQueueAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task EnsureWorkstationQueueAsync(string workstationCode, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public sealed class FakeErpMessagePublisher : IMessagePublisher
{
    public List<(string Exchange, string MessageType, string CorrelationId, string RoutingKey, string PayloadJson)> Messages { get; } = new();

    public Task PublishAsync(string exchange, string routingKey, string messageType, string correlationId, string workstationCode, string payloadJson, CancellationToken cancellationToken = default)
    {
        Messages.Add((exchange, messageType, correlationId, routingKey, payloadJson));
        return Task.CompletedTask;
    }
}

public sealed class ImmediateRequestCoordinator : IRequestCoordinator
{
    private readonly object _payload;

    public ImmediateRequestCoordinator(object payload)
    {
        _payload = payload;
    }

    public Task<T> WaitAsync<T>(string correlationId, TimeSpan timeout, CancellationToken cancellationToken = default)
        => Task.FromResult((T)_payload);

    public void Complete<T>(string correlationId, T payload)
    {
    }

    public void Fail(string correlationId, string errorCode, string errorMessage)
    {
    }
}

public sealed class TimeoutRequestCoordinator : IRequestCoordinator
{
    public Task<T> WaitAsync<T>(string correlationId, TimeSpan timeout, CancellationToken cancellationToken = default)
        => Task.FromException<T>(new TimeoutException("simulated timeout"));

    public void Complete<T>(string correlationId, T payload)
    {
    }

    public void Fail(string correlationId, string errorCode, string errorMessage)
    {
    }
}

public static class UnitTestContexts
{
    public static LoyaltyDbContext CreateLoyaltyDb(string? name = null)
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<LoyaltyDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString())
            .Options;

        return new LoyaltyDbContext(options);
    }

    public static ErpDbContext CreateErpDb(string? name = null)
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<ErpDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString())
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

    public static ClaimsPrincipal CreateAnonymousPrincipal() => new(new ClaimsIdentity());
}
