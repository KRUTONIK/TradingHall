namespace CashDeskDesktop.App.Services.Barcode;

public interface IBarcodeScannerClient
{
    Task<BarcodeRecognizeResult> RecognizeFromImageAsync(
        string imagePath,
        CancellationToken cancellationToken = default);

    Task<bool> CheckConnectionAsync(CancellationToken cancellationToken = default);
}
