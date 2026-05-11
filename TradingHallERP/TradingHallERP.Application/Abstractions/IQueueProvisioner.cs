namespace TradingHallERP.Application.Abstractions;

public interface IQueueProvisioner
{
    Task EnsureWorkstationQueueAsync(string workstationCode, CancellationToken cancellationToken = default);
    Task EnsureErpEventQueueAsync(CancellationToken cancellationToken = default);
}
