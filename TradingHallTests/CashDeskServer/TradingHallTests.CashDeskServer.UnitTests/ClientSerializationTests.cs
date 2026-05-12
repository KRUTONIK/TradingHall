using System.Net;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Models.Auth;
using CashDeskServer.Api.Models.Workstation;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests;

public sealed class ClientSerializationTests
{
    [Fact]
    public async Task ErpClient_ensure_should_send_bearer_and_payload()
    {
        HttpMethod? capturedMethod = null;
        string? capturedAuthorization = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            capturedMethod = request.Method;
            capturedAuthorization = request.Headers.Authorization?.ToString();
            capturedBody = request.Content is null ? null : await request.Content.ReadAsStringAsync();

            return StubHttpMessageHandler.Json(
                HttpStatusCode.OK,
                "{\"workstationCode\":\"WS-01\",\"queueName\":\"desktop.receipts.WS-01\",\"isReady\":true}");
        });

        var client = new ErpClient(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8081") });

        await client.EnsureWorkstationAsync(
            new EnsureWorkstationRequest("WS-01", "PC-01", "cashdesk"),
            "token-77",
            CancellationToken.None);

        Assert.Equal(HttpMethod.Post, capturedMethod);
        Assert.Equal("Bearer token-77", capturedAuthorization);
        Assert.NotNull(capturedBody);
        Assert.Contains("WS-01", capturedBody);
        Assert.Contains("cashdesk", capturedBody);
    }

    [Fact]
    public async Task ErpClient_login_should_post_credentials()
    {
        HttpMethod? capturedMethod = null;
        string? capturedPath = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async (request, _) =>
        {
            capturedMethod = request.Method;
            capturedPath = request.RequestUri?.AbsolutePath;
            capturedBody = request.Content is null ? null : await request.Content.ReadAsStringAsync();

            return StubHttpMessageHandler.Json(
                HttpStatusCode.OK,
                "{\"accessToken\":\"abc\",\"expiresAt\":\"2030-01-01T00:00:00Z\",\"role\":\"Cashier\"}");
        });

        var client = new ErpClient(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8081") });

        await client.LoginCashierAsync(
            new LoginCashierRequest("cashier", "cashier123"),
            CancellationToken.None);

        Assert.Equal(HttpMethod.Post, capturedMethod);
        Assert.Equal("/api/auth/cashier-login", capturedPath);
        Assert.NotNull(capturedBody);
        Assert.Contains("cashier", capturedBody);
        Assert.Contains("cashier123", capturedBody);
    }
}
