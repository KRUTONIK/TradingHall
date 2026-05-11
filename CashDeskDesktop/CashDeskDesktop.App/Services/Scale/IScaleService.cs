namespace CashDeskDesktop.App.Services.Scale;

public interface IScaleService
{
    bool CheckConnection();
    Task<decimal> ReadWeightAsync(CancellationToken cancellationToken = default);
}
