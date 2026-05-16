using System.Text;
using System.Text.Json;
using LoyaltySmsService.Abstractions;

namespace LoyaltySmsService.TextBee;

public sealed class TextBeeSmsProvider : ISmsProvider
{
    private const string DefaultSettingsFileName = "textbee.appsettings.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _deviceId;
    private readonly string _baseUrl;
    private readonly int? _simSubscriptionId;

    public TextBeeSmsProvider(HttpClient httpClient, TextBeeSettings settings)
        : this(httpClient, settings.ApiKey, settings.DeviceId, settings.BaseUrl, settings.SimSubscriptionId)
    {
    }

    public TextBeeSmsProvider(
        HttpClient httpClient,
        string apiKey,
        string deviceId,
        string baseUrl = "https://api.textbee.dev",
        int? simSubscriptionId = null)
    {
        _httpClient = httpClient;
        _apiKey = apiKey;
        _deviceId = deviceId;
        _baseUrl = baseUrl;
        _simSubscriptionId = simSubscriptionId;
    }

    public string Name => "TextBee";

    public static TextBeeSmsProvider FromSettingsFile(HttpClient httpClient)
    {
        return FromSettingsFile(httpClient, DefaultSettingsFileName);
    }

    public static TextBeeSmsProvider FromSettingsFile(HttpClient httpClient, string fileName)
    {
        var path = Path.IsPathRooted(fileName)
            ? fileName
            : Path.Combine(AppContext.BaseDirectory, fileName);

        if (!File.Exists(path))
        {
            return new TextBeeSmsProvider(httpClient, new TextBeeSettings());
        }

        var json = File.ReadAllText(path);
        var settings = JsonSerializer.Deserialize<TextBeeSettings>(json, JsonOptions) ?? new TextBeeSettings();

        return new TextBeeSmsProvider(httpClient, settings);
    }

    public async Task<SmsProviderResult> SendAsync(
        SmsProviderMessage message,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            return SmsProviderResult.Failed(Name, "Не указан API key для TextBee");
        }

        if (string.IsNullOrWhiteSpace(_deviceId))
        {
            return SmsProviderResult.Failed(Name, "Не указан Device ID для TextBee");
        }

        var recipient = NormalizePhone(message.Phone);
        if (recipient is null)
        {
            return SmsProviderResult.Failed(Name, "Номер телефона для TextBee не указан или имеет неверный формат");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUri());
        request.Headers.TryAddWithoutValidation("x-api-key", _apiKey.Trim());
        request.Content = new StringContent(
            JsonSerializer.Serialize(BuildPayload(recipient, message.Text), JsonOptions),
            Encoding.UTF8,
            "application/json");

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = TryExtractError(body) ?? body;
                return SmsProviderResult.Failed(Name, $"TextBee вернул HTTP {(int)response.StatusCode}: {error}");
            }

            return ParseResponse(body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return SmsProviderResult.Failed(Name, ex.Message);
        }
    }

    private Dictionary<string, object?> BuildPayload(string recipient, string text)
    {
        var payload = new Dictionary<string, object?>
        {
            ["recipients"] = new[] { recipient },
            ["message"] = text.Trim()
        };

        if (_simSubscriptionId.HasValue)
        {
            payload["simSubscriptionId"] = _simSubscriptionId.Value;
        }

        return payload;
    }

    private SmsProviderResult ParseResponse(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return SmsProviderResult.Sent(Name, null);
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var success = TryGetBoolean(root, "success") ?? TryGetBoolean(root, "data", "success");
            var successCount = TryGetInt32(root, "successCount") ?? TryGetInt32(root, "data", "successCount");
            var failureCount = TryGetInt32(root, "failureCount") ?? TryGetInt32(root, "data", "failureCount");

            if (success == false || (successCount.HasValue && successCount.Value == 0 && failureCount.GetValueOrDefault() > 0))
            {
                return SmsProviderResult.Failed(Name, TryExtractError(root) ?? "TextBee не принял сообщение");
            }

            return SmsProviderResult.Sent(Name, TryFindProviderMessageId(root));
        }
        catch (JsonException)
        {
            return SmsProviderResult.Sent(Name, null);
        }
    }

    private Uri BuildUri()
    {
        var root = string.IsNullOrWhiteSpace(_baseUrl) ? "https://api.textbee.dev" : _baseUrl.Trim();
        if (!root.EndsWith('/'))
        {
            root += "/";
        }

        var relativePath = $"api/v1/gateway/devices/{Uri.EscapeDataString(_deviceId.Trim())}/send-sms";
        return new Uri(new Uri(root), relativePath);
    }

    private static string? NormalizePhone(string phone)
    {
        var trimmed = phone.Trim();
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());
        if (string.IsNullOrWhiteSpace(digits))
        {
            return null;
        }

        if (digits.Length == 11 && digits[0] == '8')
        {
            digits = "7" + digits[1..];
        }

        return "+" + digits;
    }

    private static string? TryExtractError(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return TryExtractError(document.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? TryExtractError(JsonElement root)
    {
        return TryGetString(root, "error")
            ?? TryGetString(root, "data", "error")
            ?? TryGetString(root, "additionalInfo", "error")
            ?? TryGetString(root, "data", "additionalInfo", "error")
            ?? TryGetString(root, "message")
            ?? TryGetString(root, "data", "message");
    }

    private static string? TryFindProviderMessageId(JsonElement root)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "smsBatchId",
            "smsId",
            "messageId",
            "id",
            "_id"
        };

        return TryFindFirstStringProperty(root, names);
    }

    private static string? TryFindFirstStringProperty(JsonElement element, HashSet<string> propertyNames)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (propertyNames.Contains(property.Name))
                {
                    var value = ConvertToString(property.Value);
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        return value;
                    }
                }

                var nested = TryFindFirstStringProperty(property.Value, propertyNames);
                if (!string.IsNullOrWhiteSpace(nested))
                {
                    return nested;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = TryFindFirstStringProperty(item, propertyNames);
                if (!string.IsNullOrWhiteSpace(nested))
                {
                    return nested;
                }
            }
        }

        return null;
    }

    private static string? TryGetString(JsonElement root, params string[] path)
    {
        if (!TryGetElement(root, path, out var element))
        {
            return null;
        }

        return ConvertToString(element);
    }

    private static bool? TryGetBoolean(JsonElement root, params string[] path)
    {
        if (!TryGetElement(root, path, out var element))
        {
            return null;
        }

        if (element.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return element.GetBoolean();
        }

        var text = ConvertToString(element);
        return bool.TryParse(text, out var value) ? value : null;
    }

    private static int? TryGetInt32(JsonElement root, params string[] path)
    {
        if (!TryGetElement(root, path, out var element))
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
        {
            return number;
        }

        var text = ConvertToString(element);
        return int.TryParse(text, out var value) ? value : null;
    }

    private static bool TryGetElement(JsonElement root, string[] path, out JsonElement element)
    {
        element = root;
        foreach (var segment in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(segment, out var next))
            {
                return false;
            }

            element = next;
        }

        return true;
    }

    private static string? ConvertToString(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }
}
