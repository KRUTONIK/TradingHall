namespace CashDeskDesktop.App.Services.Scale;

public sealed class FakeScaleService : IScaleService
{
    private readonly Random _random = new();

    public bool CheckConnection()
    {
        return true;
    }

    public Task<decimal> ReadWeightAsync(CancellationToken cancellationToken = default)
    {
        var grams = _random.Next(100, 5001);
        var weight = grams / 1000m;
        return Task.FromResult(Math.Round(weight, 3));
    }
}
