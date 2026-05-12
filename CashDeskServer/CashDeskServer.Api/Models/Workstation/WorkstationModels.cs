namespace CashDeskServer.Api.Models.Workstation;

public sealed record EnsureWorkstationRequest(
    string WorkstationCode,
    string MachineName,
    string ClientType = "cashdesk");

public sealed record EnsureWorkstationResponse(
    string WorkstationCode,
    string QueueName,
    bool IsReady);

public sealed record CurrentWorkstationResponse(
    string WorkstationCode,
    string MachineName,
    string? Cached,
    bool IsBound);
