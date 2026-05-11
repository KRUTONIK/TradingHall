namespace TradingHallERP.Application.Models;

public sealed record EnsureWorkstationResponse(string WorkstationCode, string QueueName, bool IsReady);
