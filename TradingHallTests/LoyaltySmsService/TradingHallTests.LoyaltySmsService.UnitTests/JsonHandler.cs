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

    public Uri? LastRequestUri { get; private set; }

    public Dictionary<string, string[]> LastRequestHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequestUri = request.RequestUri;
        LastRequestHeaders.Clear();
        foreach (var header in request.Headers)
        {
            LastRequestHeaders[header.Key] = header.Value.ToArray();
        }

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
