using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class FileTokenStore : ITokenStore
{
    private readonly string _path;

    public FileTokenStore(string? path = null)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TradingHallLoyaltyDesktop");
        Directory.CreateDirectory(folder);
        _path = path ?? Path.Combine(folder, "session.json");
    }

    public async Task SaveAsync(SessionToken token, CancellationToken cancellationToken)
        => await File.WriteAllTextAsync(_path, JsonSerializer.Serialize(token), cancellationToken);

    public async Task<SessionToken?> LoadAsync(CancellationToken cancellationToken)
        => File.Exists(_path) ? JsonSerializer.Deserialize<SessionToken>(await File.ReadAllTextAsync(_path, cancellationToken)) : null;

    public Task ClearAsync(CancellationToken cancellationToken)
    {
        if (File.Exists(_path))
            File.Delete(_path);
        return Task.CompletedTask;
    }
}
