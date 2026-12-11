using System.Text;
using Microsoft.AspNetCore.Http;
using Proxy.Features.ForwardRequest;

public class ProxyEndpointTests
{
    [Fact]
    public async Task HandleAsync_MapsRequestToCore()
    {
        var forwarder = new FakeForwarder();
        var endpoint = new ProxyEndpoint(forwarder);

        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/pedidos";
        context.Request.QueryString = new QueryString("?page=2");
        context.Request.Headers["X-Test"] = "abc";
        context.Request.Body = Stream.Null;

        await endpoint.HandleAsync(context, CancellationToken.None);

        Assert.NotNull(forwarder.Captured);
        Assert.Equal("GET", forwarder.Captured!.Method);
        Assert.Equal("/api/pedidos?page=2", forwarder.Captured.PathAndQuery);
        Assert.Equal("abc", forwarder.Captured.Headers["x-test"].Single());
    }

    [Fact]
    public async Task HandleAsync_WritesResponseToContext()
    {
        var forwarder = new FakeForwarder();
        var endpoint = new ProxyEndpoint(forwarder);

        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/";
        context.Response.Body = new MemoryStream();

        await endpoint.HandleAsync(context, CancellationToken.None);

        Assert.Equal(201, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.Headers.ContentType.ToString());

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        Assert.Equal("{\"ok\":true}", body);
    }

    private sealed class FakeForwarder : IProxyForwarder
    {
        public ProxyRequest? Captured { get; private set; }

        public Task<ProxyResponse> ForwardAsync(
            ProxyRequest request,
            CancellationToken cancellationToken)
        {
            Captured = request;

            return Task.FromResult(new ProxyResponse
            {
                StatusCode = 201,
                Headers = new Dictionary<string, string[]>
                {
                    ["Content-Type"] = ["application/json"]
                },
                Body = new MemoryStream(Encoding.UTF8.GetBytes("{\"ok\":true}"))
            });
        }
    }
}
