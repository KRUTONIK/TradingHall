namespace TradingHallERP.Application.Models;

public sealed record RabbitEnvelope<TPayload>(
    string MessageId,
    string CorrelationId,
    string MessageType,
    string WorkstationCode,
    DateTime CreatedAt,
    TPayload Payload);
