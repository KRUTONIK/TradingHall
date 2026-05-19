namespace CashDeskDesktop.App.Services.Scale;

public sealed class ScaleWeightResult
{
    public bool Success { get; set; }
    public decimal Weight { get; set; }
    public string Unit { get; set; } = "kg";
    public string DeviceName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public sealed class ScaleStatusResult
{
    public bool Success { get; set; }
    public string Status { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
}

public sealed class ScaleClientException : Exception
{
    public ScaleClientException(string message)
        : base(message)
    {
    }

    public ScaleClientException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
