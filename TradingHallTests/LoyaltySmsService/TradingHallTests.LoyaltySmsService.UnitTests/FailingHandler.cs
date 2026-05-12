namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class FailingHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("HTTP call was not expected");
    }
}
