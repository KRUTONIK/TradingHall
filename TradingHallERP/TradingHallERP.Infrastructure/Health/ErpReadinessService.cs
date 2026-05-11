using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Infrastructure.Health;

public sealed class ErpReadinessService
{
    private readonly Persistence.ErpDbContext _dbContext;
    private readonly Messaging.RabbitMqSettings _settings;

    public ErpReadinessService(Persistence.ErpDbContext dbContext, Messaging.RabbitMqSettings settings)
    {
        _dbContext = dbContext;
        _settings = settings;
    }

    public async Task<object> CheckAsync(CancellationToken cancellationToken)
    {
        var db = await _dbContext.Database.CanConnectAsync(cancellationToken);
        var rabbit = await Task.Run(() =>
        {
            try
            {
                var factory = new RabbitMQ.Client.ConnectionFactory
                {
                    HostName = _settings.Host,
                    UserName = _settings.Username,
                    Password = _settings.Password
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
            status = db && rabbit ? "Ready" : "Degraded",
            database = db,
            rabbitMq = rabbit
        };
    }
}
