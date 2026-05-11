using System.Text.Json;

namespace CashDeskDesktop.App;

public sealed class ClientConfig
{
    public CashDeskApiOptions CashDeskApi { get; set; } = new();
    public WorkstationOptions Workstation { get; set; } = new();

    public static ClientConfig Load()
    {
        const string fileName = "appsettings.json";
        if (!File.Exists(fileName))
        {
            return new ClientConfig();
        }

        try
        {
            var json = File.ReadAllText(fileName);
            return JsonSerializer.Deserialize<ClientConfig>(
                json,
                new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new ClientConfig();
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
}

public sealed class CashDeskApiOptions
{
    public string BaseUrl { get; set; } = "http://localhost:8083";
}

public sealed class WorkstationOptions
{
    public string WorkstationCode { get; set; } = "WS-TEST-01";
}
