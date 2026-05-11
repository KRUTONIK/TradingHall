using LoyaltyServer.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace LoyaltyServer.Infrastructure.Health;

public sealed class LoyaltyReadinessService
{
    private readonly Persistence.LoyaltyDbContext _dbContext;
    private readonly Messaging.RabbitMqSettings _rabbitMqSettings;
    private readonly ITradingHallErpClient _erpGateway;
    private readonly ILoyaltySmsService _smsGateway;

    public LoyaltyReadinessService(
        Persistence.LoyaltyDbContext dbContext,
        Messaging.RabbitMqSettings rabbitMqSettings,
        ITradingHallErpClient erpGateway,
        ILoyaltySmsService smsGateway)
    {
        _dbContext = dbContext;
        _rabbitMqSettings = rabbitMqSettings;
        _erpGateway = erpGateway;
        _smsGateway = smsGateway;
    }

    public async Task<object> CheckAsync(CancellationToken cancellationToken)
    {
        var db = await _dbContext.Database.CanConnectAsync(cancellationToken);
        var erp = await _erpGateway.PingAsync(cancellationToken);
        var sms = await _smsGateway.PingAsync(cancellationToken);

        var rabbit = await Task.Run(() =>
        {
            try
            {
                var factory = new RabbitMQ.Client.ConnectionFactory
                {
                    HostName = _rabbitMqSettings.Host,
                    UserName = _rabbitMqSettings.Username,
                    Password = _rabbitMqSettings.Password
                };

                using var connection = factory.CreateConnection();
                return connection.IsOpen;
            }
            catch
            {
                return false;
            }
        }, cancellationToken);

        return new
        {
            status = db && rabbit && erp && sms ? "Ready" : "Degraded",
            database = db,
            rabbitMq = rabbit,
            erp,
            sms
        };
    }
}
