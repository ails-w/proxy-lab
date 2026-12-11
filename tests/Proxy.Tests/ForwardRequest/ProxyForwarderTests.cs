using System.Net;
using System.Text;
using Proxy.Features.ForwardRequest;

public class ProxyForwarderTests
{
    private static readonly Uri BaseAddress = new("http://localhost:5001");

    [Fact]
    public async Task ForwardAsync_PreservesMethodAndPath()
    {
        var handler = new RecordingHandler();
        var forwarder = new ProxyForwarder(new HttpClient(handler), BaseAddress);

        var request = new ProxyRequest
        {
            Method = "GET",
            PathAndQuery = "/api/pedidos?page=2",
            Headers = new Dictionary<string, string[]>(),
            Body = null
        };

        await forwarder.ForwardAsync(request, CancellationToken.None);

        Assert.Equal("GET", handler.CapturedMethod);
        Assert.Equal(
            "http://localhost:5001/api/pedidos?page=2",
            handler.CapturedUri?.ToString());
    }

    [Fact]
    public async Task ForwardAsync_ReturnsStatusAndBody()
    {
        var handler = new RecordingHandler();
        var forwarder = new ProxyForwarder(new HttpClient(handler), BaseAddress);

        var request = new ProxyRequest
        {
            Method = "GET",
            PathAndQuery = "/",
            Headers = new Dictionary<string, string[]>(),
            Body = null
        };

        var response = await forwarder.ForwardAsync(request, CancellationToken.None);

        Assert.Equal(200, response.StatusCode);

        using var reader = new StreamReader(response.Body);
        var body = await reader.ReadToEndAsync();
        Assert.Contains("\"upstream\":\"echo\"", body);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public string? CapturedMethod { get; private set; }
        public Uri? CapturedUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CapturedMethod = request.Method.Method;
            CapturedUri = request.RequestUri;

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"upstream\":\"echo\"}",
                    Encoding.UTF8,
                    "application/json")
            };

            return Task.FromResult(response);
        }
    }
}
