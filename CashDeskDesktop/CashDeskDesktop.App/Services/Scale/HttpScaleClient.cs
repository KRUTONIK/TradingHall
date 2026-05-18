using System.Diagnostics;
using System.Net.Http.Json;

namespace CashDeskDesktop.App.Services.Scale;

public sealed class HttpScaleClient : IScaleClient, IDisposable
{
    private readonly ScaleOptions _options;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public HttpScaleClient(ScaleOptions options)
        : this(options, new HttpClient(), ownsHttpClient: true)
    {
    }

    public HttpScaleClient(ScaleOptions options, HttpClient httpClient, bool ownsHttpClient = false)
    {
        _options = options;
        _httpClient = httpClient;
        _ownsHttpClient = ownsHttpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(1, _options.TimeoutSeconds));
    }

    public async Task<ScaleWeightResult> GetWeightAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            throw new ScaleClientException("Весы отключены в настройках");
        }

        var url = BuildUrl("/api/scale/weight");
        Log($"Запрос веса с весов: {url}");

        try
        {
            var response = await _httpClient.GetFromJsonAsync<ScaleWeightResult>(url, cancellationToken)
                ?? throw new ScaleClientException("Не удалось получить вес");

            if (!response.Success || response.Weight <= 0)
            {
                throw new ScaleClientException("Получен некорректный вес");
            }

            Log($"Вес получен: {response.Weight:0.000} {response.Unit}; устройство: {response.DeviceName}");
            return response;
        }
        catch (ScaleClientException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            Log($"Таймаут при запросе веса: {ex.Message}");
            throw new ScaleClientException("Весы недоступны. Проверьте, что запущен scale_simulator.py", ex);
        }
        catch (HttpRequestException ex)
        {
            Log($"Ошибка подключения к весам: {ex.Message}");
            throw new ScaleClientException("Весы недоступны. Проверьте, что запущен scale_simulator.py", ex);
        }
        catch (Exception ex)
        {
            Log($"Не удалось получить вес: {ex.Message}");
            throw new ScaleClientException("Не удалось получить вес", ex);
        }
    }

    public async Task<bool> CheckConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            Log("Проверка весов: весы отключены в настройках");
            return false;
        }

        try
        {
            var url = BuildUrl("/api/scale/status");
            Log($"Проверка весов: {url}");
            var response = await _httpClient.GetFromJsonAsync<ScaleStatusResult>(url, cancellationToken);
            var isReady = response?.Success == true
                && string.Equals(response.Status, "Ready", StringComparison.OrdinalIgnoreCase);
            Log(isReady
                ? $"Весы доступны: {response?.DeviceName}"
                : $"Весы вернули некорректный статус: {response?.Status ?? "-"}");
            return isReady;
        }
        catch (Exception ex)
        {
            Log($"Весы недоступны: {ex.Message}");
            return false;
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private string BuildUrl(string path)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            throw new ScaleClientException("Проверьте адрес весов в настройках");
        }

        return $"{_options.BaseUrl.TrimEnd('/')}{path}";
    }

    private static void Log(string message)
    {
        Debug.WriteLine(message);
        Console.WriteLine(message);
    }
}
