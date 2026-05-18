using System.Text.Json;

namespace CashDeskDesktop.App;

public sealed class ClientConfig
{
    public CashDeskApiOptions CashDeskApi { get; set; } = new();
    public WorkstationOptions Workstation { get; set; } = new();
    public ScaleOptions Scale { get; set; } = new();
    public BarcodeScannerOptions BarcodeScanner { get; set; } = new();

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

        if (TryGetProperty(root, "Scale", out var scale))
        {
            if (TryGetBool(scale, "Enabled", out var scaleEnabled))
            {
                config.Scale.Enabled = scaleEnabled;
            }

            if (TryGetString(scale, "BaseUrl", out var scaleBaseUrl))
            {
                config.Scale.BaseUrl = scaleBaseUrl;
            }

            if (TryGetInt(scale, "TimeoutSeconds", out var timeoutSeconds))
            {
                config.Scale.TimeoutSeconds = timeoutSeconds;
            }
        }

        if (TryGetProperty(root, "BarcodeScanner", out var barcodeScanner))
        {
            if (TryGetBool(barcodeScanner, "Enabled", out var scannerEnabled))
            {
                config.BarcodeScanner.Enabled = scannerEnabled;
            }

            if (TryGetString(barcodeScanner, "BaseUrl", out var scannerBaseUrl))
            {
                config.BarcodeScanner.BaseUrl = scannerBaseUrl;
            }

            if (TryGetInt(barcodeScanner, "TimeoutSeconds", out var scannerTimeoutSeconds))
            {
                config.BarcodeScanner.TimeoutSeconds = scannerTimeoutSeconds;
            }
        }
    }

    private static void ApplyEnvironment(ClientConfig config)
    {
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_CASHDESK_API_BASE_URL"),
            value => config.CashDeskApi.BaseUrl = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_WORKSTATION_CODE"),
            value => config.Workstation.WorkstationCode = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_SCALE_BASE_URL"),
            value => config.Scale.BaseUrl = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_SCALE_ENABLED"),
            value =>
            {
                if (bool.TryParse(value, out var enabled))
                {
                    config.Scale.Enabled = enabled;
                }
            });
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_SCALE_TIMEOUT_SECONDS"),
            value =>
            {
                if (int.TryParse(value, out var timeoutSeconds))
                {
                    config.Scale.TimeoutSeconds = timeoutSeconds;
                }
            });
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_BARCODE_SCANNER_BASE_URL"),
            value => config.BarcodeScanner.BaseUrl = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_BARCODE_SCANNER_ENABLED"),
            value =>
            {
                if (bool.TryParse(value, out var enabled))
                {
                    config.BarcodeScanner.Enabled = enabled;
                }
            });
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_BARCODE_SCANNER_TIMEOUT_SECONDS"),
            value =>
            {
                if (int.TryParse(value, out var timeoutSeconds))
                {
                    config.BarcodeScanner.TimeoutSeconds = timeoutSeconds;
                }
            });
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

    private static bool TryGetBool(JsonElement element, string propertyName, out bool value)
    {
        if (TryGetProperty(element, propertyName, out var property)
            && property.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = property.GetBoolean();
            return true;
        }

        value = false;
        return false;
    }

    private static bool TryGetInt(JsonElement element, string propertyName, out int value)
    {
        if (TryGetProperty(element, propertyName, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out value))
        {
            return true;
        }

        value = 0;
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

public sealed class ScaleOptions
{
    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "http://localhost:8090";
    public int TimeoutSeconds { get; set; } = 5;
}

public sealed class BarcodeScannerOptions
{
    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "http://localhost:8091";
    public int TimeoutSeconds { get; set; } = 10;
}
