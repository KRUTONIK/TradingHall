using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class CapturingHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
    public List<string> Paths { get; } = new();
    public List<HttpRequestMessage> Requests { get; } = new();

    public CapturingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        _respond = respond;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Paths.Add(request.RequestUri!.AbsolutePath);
        Requests.Add(request);
        return Task.FromResult(_respond(request));
    }
}
