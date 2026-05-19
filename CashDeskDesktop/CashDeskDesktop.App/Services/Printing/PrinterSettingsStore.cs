using System.Text.Json;

namespace CashDeskDesktop.App.Services.Printing;

public sealed class PrinterSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string _filePath;

    public PrinterSettingsStore()
        : this(Path.Combine(AppContext.BaseDirectory, "printer-settings.json"))
    {
    }

    public PrinterSettingsStore(string filePath)
    {
        _filePath = filePath;
    }

    public string FilePath => _filePath;

    public PrinterSettingsOptions Load()
    {
        if (!File.Exists(_filePath))
        {
            return new PrinterSettingsOptions();
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<PrinterSettingsOptions>(json, JsonOptions)
                ?? new PrinterSettingsOptions();
        }
        catch
        {
            return new PrinterSettingsOptions();
        }
    }

    public void Save(PrinterSettingsOptions options)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_filePath, JsonSerializer.Serialize(options, JsonOptions));
    }
}
