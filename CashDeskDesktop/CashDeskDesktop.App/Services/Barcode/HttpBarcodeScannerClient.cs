using System.Diagnostics;
using System.Net.Http.Json;

namespace CashDeskDesktop.App.Services.Barcode;

public sealed class HttpBarcodeScannerClient : IBarcodeScannerClient, IDisposable
{
    private readonly BarcodeScannerOptions _options;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public HttpBarcodeScannerClient(BarcodeScannerOptions options)
        : this(options, new HttpClient(), ownsHttpClient: true)
    {
    }

    public HttpBarcodeScannerClient(
        BarcodeScannerOptions options,
        HttpClient httpClient,
        bool ownsHttpClient = false)
    {
        _options = options;
        _httpClient = httpClient;
        _ownsHttpClient = ownsHttpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(1, _options.TimeoutSeconds));
    }

    public async Task<BarcodeRecognizeResult> RecognizeFromImageAsync(
        string imagePath,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            throw new BarcodeScannerException("Сервис распознавания штрихкодов отключён в настройках");
        }

        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            throw new BarcodeScannerException("Файл изображения не выбран");
        }

        var url = BuildUrl("/api/barcode/recognize");
        Log($"Распознавание штрихкода: url={url}, file={imagePath}");

        try
        {
            await using var fileStream = File.OpenRead(imagePath);
            using var content = new MultipartFormDataContent();
            using var fileContent = new StreamContent(fileStream);
            content.Add(fileContent, "file", Path.GetFileName(imagePath));

            using var response = await _httpClient.PostAsync(url, content, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<BarcodeRecognizeResult>(cancellationToken: cancellationToken)
                ?? throw new BarcodeScannerException("Не удалось прочитать ответ сервиса штрихкодов");

            if (!response.IsSuccessStatusCode)
            {
                throw new BarcodeScannerException(
                    string.IsNullOrWhiteSpace(result.Message)
                        ? "Сервис распознавания штрихкодов вернул ошибку"
                        : result.Message);
            }

            if (!result.Success || string.IsNullOrWhiteSpace(result.Barcode))
            {
                throw new BarcodeScannerException(
                    string.IsNullOrWhiteSpace(result.Message)
                        ? "Штрихкод не найден на изображении"
                        : result.Message);
            }

            Log($"Штрихкод распознан: {result.Barcode}, format={result.Format ?? "-"}");
            return result;
        }
        catch (BarcodeScannerException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            Log($"Таймаут распознавания штрихкода: {ex.Message}");
            throw new BarcodeScannerException("Сервис распознавания штрихкодов недоступен", ex);
        }
        catch (HttpRequestException ex)
        {
            Log($"Ошибка подключения к barcode-scanner: {ex.Message}");
            throw new BarcodeScannerException("Сервис распознавания штрихкодов недоступен", ex);
        }
        catch (Exception ex)
        {
            Log($"Не удалось распознать штрихкод: {ex.Message}");
            throw new BarcodeScannerException("Не удалось распознать штрихкод", ex);
        }
    }

    public async Task<bool> CheckConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            return false;
        }

        try
        {
            var url = BuildUrl("/api/barcode/status");
            Log($"Проверка barcode-scanner: {url}");
            var result = await _httpClient.GetFromJsonAsync<BarcodeScannerStatusResult>(url, cancellationToken);
            return result?.Success == true
                && string.Equals(result.Status, "Ready", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Log($"Barcode-scanner недоступен: {ex.Message}");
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
            throw new BarcodeScannerException("Проверьте адрес сервиса штрихкодов в настройках");
        }

        return $"{_options.BaseUrl.TrimEnd('/')}{path}";
    }

    private static void Log(string message)
    {
        Debug.WriteLine(message);
        Console.WriteLine(message);
    }
}
