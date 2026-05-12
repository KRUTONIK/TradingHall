using System.Net;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class JsonHandler : HttpMessageHandler
{
    private readonly string _json;

    public JsonHandler(string json)
    {
        _json = json;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(_json)
        });
    }
}
