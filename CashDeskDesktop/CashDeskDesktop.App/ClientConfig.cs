using System.Text.Json;

namespace CashDeskDesktop.App;

public sealed class ClientConfig
{
    public CashDeskApiOptions CashDeskApi { get; set; } = new();
    public WorkstationOptions Workstation { get; set; } = new();

    public static ClientConfig Load()
    {
        try
        {
            var config = new ClientConfig();
            ApplyFromFile(config, "appsettings.json");
            ApplyFromFile(config, "appsettings.local.json");
            ApplyEnvironment(config);

            return config;
        }
        catch
        {
            MessageBox.Show(
                "Не получилось прочитать настройки клиента. Будут использованы настройки по умолчанию.",
                "Настройки",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return new ClientConfig();
        }
    }

    private static void ApplyFromFile(ClientConfig config, string fileName)
    {
        if (!File.Exists(fileName))
        {
            return;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(fileName));
        var root = document.RootElement;

        if (TryGetProperty(root, "CashDeskApi", out var cashDeskApi)
            && TryGetString(cashDeskApi, "BaseUrl", out var baseUrl))
        {
            config.CashDeskApi.BaseUrl = baseUrl;
        }

        if (TryGetProperty(root, "Workstation", out var workstation)
            && TryGetString(workstation, "WorkstationCode", out var workstationCode))
        {
            config.Workstation.WorkstationCode = workstationCode;
        }
    }

    private static void ApplyEnvironment(ClientConfig config)
    {
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_CASHDESK_API_BASE_URL"),
            value => config.CashDeskApi.BaseUrl = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_WORKSTATION_CODE"),
            value => config.Workstation.WorkstationCode = value);
    }

    private static bool TryGetProperty(JsonElement element, string propertyName, out JsonElement property)
    {
        foreach (var current in element.EnumerateObject())
        {
            if (string.Equals(current.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                property = current.Value;
                return true;
            }
        }

        property = default;
        return false;
    }

    private static bool TryGetString(JsonElement element, string propertyName, out string value)
    {
        if (TryGetProperty(element, propertyName, out var property)
            && property.ValueKind == JsonValueKind.String)
        {
            value = property.GetString() ?? string.Empty;
            return !string.IsNullOrWhiteSpace(value);
        }

        value = string.Empty;
        return false;
    }

    private static void ApplyIfPresent(string? value, Action<string> apply)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            apply(value);
        }
    }
}

public sealed class CashDeskApiOptions
{
    public string BaseUrl { get; set; } = "http://localhost:8083";
}

public sealed class WorkstationOptions
{
    public string WorkstationCode { get; set; } = "WS-TEST-01";
}
