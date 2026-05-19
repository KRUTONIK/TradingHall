namespace CashDeskDesktop.App.Services.Scale;

public interface IScaleClient
{
    Task<ScaleWeightResult> GetWeightAsync(CancellationToken cancellationToken = default);
    Task<bool> CheckConnectionAsync(CancellationToken cancellationToken = default);
}
