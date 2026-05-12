using System.Net;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class JsonHandler : HttpMessageHandler
{
    private readonly string _json;

    public JsonHandler(string json)
    {
        _json = json;
    }

    public string? LastRequestBody { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is not null)
        {
            LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(_json)
        };
    }
}
