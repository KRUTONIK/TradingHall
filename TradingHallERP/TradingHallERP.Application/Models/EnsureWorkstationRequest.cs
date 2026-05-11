namespace TradingHallERP.Application.Models;

public sealed record EnsureWorkstationRequest(string WorkstationCode, string MachineName, string ClientType);
