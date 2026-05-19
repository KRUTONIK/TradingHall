namespace CashDeskDesktop.App.Services.Barcode;

public sealed class BarcodeRecognizeResult
{
    public bool Success { get; set; }
    public string? Barcode { get; set; }
    public string? Format { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class BarcodeScannerStatusResult
{
    public bool Success { get; set; }
    public string Status { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
}

public sealed class BarcodeScannerException : Exception
{
    public BarcodeScannerException(string message)
        : base(message)
    {
    }

    public BarcodeScannerException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
