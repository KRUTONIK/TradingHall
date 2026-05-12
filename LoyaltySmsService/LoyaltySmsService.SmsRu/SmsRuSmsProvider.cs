using System.Text.Json;
using LoyaltySmsService.Abstractions;

namespace LoyaltySmsService.SmsRu;

public sealed class SmsRuSmsProvider : ISmsProvider
{
    private const string DefaultSettingsFileName = "smsru.appsettings.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly string _apiId;
    private readonly bool _testMode;
    private readonly string _baseUrl;
    private readonly string? _sender;

    public SmsRuSmsProvider(HttpClient httpClient, SmsRuSettings settings)
        : this(httpClient, settings.ApiId, settings.TestMode, settings.BaseUrl, settings.Sender)
    {
    }

    public SmsRuSmsProvider(
        HttpClient httpClient,
        string apiId,
        bool testMode = true,
        string baseUrl = "https://sms.ru",
        string? sender = null)
    {
        _httpClient = httpClient;
        _apiId = apiId;
        _testMode = testMode;
        _baseUrl = baseUrl;
        _sender = sender;
    }

    public string Name => "SmsRu";

    public static SmsRuSmsProvider FromSettingsFile(HttpClient httpClient)
    {
        return FromSettingsFile(httpClient, DefaultSettingsFileName);
    }

    public static SmsRuSmsProvider FromSettingsFile(HttpClient httpClient, string fileName)
    {
        var path = Path.IsPathRooted(fileName)
            ? fileName
            : Path.Combine(AppContext.BaseDirectory, fileName);

        if (!File.Exists(path))
        {
            return new SmsRuSmsProvider(httpClient, new SmsRuSettings());
        }

        var json = File.ReadAllText(path);
        var settings = JsonSerializer.Deserialize<SmsRuSettings>(json, JsonOptions) ?? new SmsRuSettings();

        return new SmsRuSmsProvider(httpClient, settings);
    }

    public async Task<SmsProviderResult> SendAsync(
        SmsProviderMessage message,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_apiId))
        {
            return SmsProviderResult.Failed(Name, "Не указан api_id для SMS.ru");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUri("sms/send"));
        request.Content = new FormUrlEncodedContent(BuildForm(message));

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return SmsProviderResult.Failed(Name, $"SMS.ru вернул HTTP {(int)response.StatusCode}: {body}");
            }

            return ParseResponse(message.Phone, body);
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

    private SmsProviderResult ParseResponse(string phone, string body)
    {
        var payload = JsonSerializer.Deserialize<SmsRuSendResponse>(body, JsonOptions);
        if (payload is null)
        {
            return SmsProviderResult.Failed(Name, "SMS.ru вернул пустой ответ");
        }

        if (payload.Status != "OK" || payload.StatusCode != 100)
        {
            return SmsProviderResult.Failed(Name, payload.StatusText ?? $"SMS.ru вернул код {payload.StatusCode}");
        }

        var normalizedPhone = NormalizePhone(phone);
        var sms = payload.Sms?.GetValueOrDefault(normalizedPhone) ?? payload.Sms?.Values.FirstOrDefault();
        if (sms is null)
        {
            return SmsProviderResult.Sent(Name, null);
        }

        if (sms.Status == "OK" && sms.StatusCode == 100)
        {
            return SmsProviderResult.Sent(Name, sms.SmsId);
        }

        return SmsProviderResult.Failed(Name, sms.StatusText ?? $"SMS.ru не принял сообщение, код {sms.StatusCode}");
    }

    private List<KeyValuePair<string, string>> BuildForm(SmsProviderMessage message)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("api_id", _apiId),
            new("to", NormalizePhone(message.Phone)),
            new("msg", message.Text),
            new("json", "1")
        };

        if (!string.IsNullOrWhiteSpace(_sender))
        {
            form.Add(new KeyValuePair<string, string>("from", _sender));
        }

        if (_testMode)
        {
            form.Add(new KeyValuePair<string, string>("test", "1"));
        }

        return form;
    }

    private Uri BuildUri(string relativePath)
    {
        var root = string.IsNullOrWhiteSpace(_baseUrl) ? "https://sms.ru" : _baseUrl.Trim();
        if (!root.EndsWith('/'))
        {
            root += "/";
        }

        return new Uri(new Uri(root), relativePath);
    }

    private static string NormalizePhone(string phone)
    {
        return new string(phone.Where(char.IsDigit).ToArray());
    }
}
