using System.IO.Ports;
using System.Text;

namespace LoyaltyDesktop.App.Devices;

public sealed class BufferedTerminalDisplayAdapter : ITerminalDisplayAdapter
{
    private const string ModeDisabled = "Disabled";
    private const string ModeLogFile = "LogFile";
    private const string ModeSerial = "Serial";

    private readonly DesktopClientOptions _options;
    private readonly object _sync = new();

    public BufferedTerminalDisplayAdapter()
        : this(new DesktopClientOptions())
    {
    }

    public BufferedTerminalDisplayAdapter(DesktopClientOptions options)
    {
        _options = options;
    }

    public string LastText { get; private set; } = string.Empty;
    public string? LastExternalError { get; private set; }

    public void ShowCustomerSummary(string text) => Publish("CUSTOMER_SUMMARY", text);
    public void ShowPurchasePreview(string text) => Publish("PURCHASE_PREVIEW", text);
    public void ShowSuccessMessage(string text) => Publish("SUCCESS_MESSAGE", text);
    public void Clear() => Publish("CLEAR", string.Empty);

    private void Publish(string command, string text)
    {
        lock (_sync)
        {
            LastText = text;
            LastExternalError = null;

            var mode = NormalizeMode(_options.TerminalDisplayMode);
            if (mode == ModeDisabled)
                return;

            var payload = BuildTerminalPayload(command, text);
            WriteCommandLog(command, text, payload, null);

            if (mode != ModeSerial)
                return;

            try
            {
                WriteSerial(payload);
                WriteCommandLog($"{command}_SENT", text, payload, null);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException or UnauthorizedAccessException or ArgumentException)
            {
                LastExternalError = ex.Message;
                WriteCommandLog($"{command}_ERROR", text, payload, ex.Message);
            }
        }
    }

    private void WriteSerial(string payload)
    {
        if (string.IsNullOrWhiteSpace(_options.TerminalDisplayPortName))
            throw new InvalidOperationException("Не указан COM-порт внешнего дисплея покупателя.");

        using var port = new SerialPort(
            _options.TerminalDisplayPortName.Trim(),
            _options.TerminalDisplayBaudRate,
            ParseParity(_options.TerminalDisplayParity),
            _options.TerminalDisplayDataBits,
            ParseStopBits(_options.TerminalDisplayStopBits))
        {
            Encoding = ResolveEncoding(_options.TerminalDisplayEncoding),
            WriteTimeout = Math.Max(100, _options.TerminalDisplayWriteTimeoutMs),
            NewLine = "\r\n"
        };

        port.Open();
        port.Write(payload);
    }

    private string BuildTerminalPayload(string command, string text)
    {
        if (string.Equals(command, "CLEAR", StringComparison.OrdinalIgnoreCase))
            return "\f";

        var displayText = FormatTextForDisplay(text);

        // \f используется как простая команда очистки экрана в тестовом протоколе.
        // Для реального покупательского дисплея здесь можно заменить payload на команды конкретной модели.
        return "\f" + displayText + "\r\n";
    }

    private string FormatTextForDisplay(string text)
    {
        var normalized = (text ?? string.Empty)
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();

        if (string.IsNullOrWhiteSpace(normalized))
            return string.Empty;

        var width = Math.Max(1, _options.TerminalDisplayLineWidth);
        var maxLines = Math.Max(0, _options.TerminalDisplayMaxLines);
        if (width <= 0)
            return normalized;

        var lines = new List<string>();
        var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var currentLine = new StringBuilder();

        foreach (var sourceWord in words)
        {
            var word = sourceWord;
            while (word.Length > width)
            {
                AddLine(lines, word[..width], maxLines);
                if (HasReachedLimit(lines, maxLines))
                    return string.Join("\r\n", lines);
                word = word[width..];
            }

            if (currentLine.Length == 0)
            {
                currentLine.Append(word);
            }
            else if (currentLine.Length + 1 + word.Length <= width)
            {
                currentLine.Append(' ').Append(word);
            }
            else
            {
                AddLine(lines, currentLine.ToString(), maxLines);
                if (HasReachedLimit(lines, maxLines))
                    return string.Join("\r\n", lines);
                currentLine.Clear().Append(word);
            }
        }

        if (currentLine.Length > 0 && !HasReachedLimit(lines, maxLines))
            AddLine(lines, currentLine.ToString(), maxLines);

        return string.Join("\r\n", lines);
    }

    private static void AddLine(List<string> lines, string line, int maxLines)
    {
        if (maxLines > 0 && lines.Count >= maxLines)
            return;
        lines.Add(line);
    }

    private static bool HasReachedLimit(List<string> lines, int maxLines)
        => maxLines > 0 && lines.Count >= maxLines;

    private void WriteCommandLog(string command, string sourceText, string payload, string? error)
    {
        if (string.IsNullOrWhiteSpace(_options.TerminalDisplayLogPath))
            return;

        try
        {
            var path = ResolveLogPath(_options.TerminalDisplayLogPath);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            var builder = new StringBuilder()
                .AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {command}")
                .AppendLine($"Mode: {NormalizeMode(_options.TerminalDisplayMode)}")
                .AppendLine($"Port: {(string.IsNullOrWhiteSpace(_options.TerminalDisplayPortName) ? "—" : _options.TerminalDisplayPortName)}")
                .AppendLine($"Source: {sourceText}")
                .AppendLine($"Payload: {EscapePayload(payload)}");

            if (!string.IsNullOrWhiteSpace(error))
                builder.AppendLine($"Error: {error}");

            builder.AppendLine(new string('-', 60));
            File.AppendAllText(path, builder.ToString(), Encoding.UTF8);
        }
        catch
        {
            // Лог не должен ломать продажу и расчёт лояльности.
        }
    }

    private static string ResolveLogPath(string path)
        => Path.IsPathRooted(path)
            ? path
            : Path.Combine(AppContext.BaseDirectory, path);

    private static string EscapePayload(string payload)
        => payload
            .Replace("\f", "<FF_CLEAR>")
            .Replace("\r", "<CR>")
            .Replace("\n", "<LF>");

    private static string NormalizeMode(string? mode)
    {
        if (string.Equals(mode, ModeSerial, StringComparison.OrdinalIgnoreCase))
            return ModeSerial;
        if (string.Equals(mode, ModeDisabled, StringComparison.OrdinalIgnoreCase))
            return ModeDisabled;
        return ModeLogFile;
    }

    private static Encoding ResolveEncoding(string? encodingName)
    {
        if (string.IsNullOrWhiteSpace(encodingName))
            return Encoding.UTF8;

        try
        {
            return Encoding.GetEncoding(encodingName.Trim());
        }
        catch
        {
            return Encoding.UTF8;
        }
    }

    private static Parity ParseParity(string? value)
        => Enum.TryParse(value, ignoreCase: true, out Parity parity) ? parity : Parity.None;

    private static StopBits ParseStopBits(string? value)
        => Enum.TryParse(value, ignoreCase: true, out StopBits stopBits) ? stopBits : StopBits.One;
}
