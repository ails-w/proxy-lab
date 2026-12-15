using System.Net;

public class ForwardingTests : IClassFixture<ProxyFactory>
{
    private readonly ProxyFactory _factory;
    private readonly HttpClient _client;

    public ForwardingTests(ProxyFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Get_ReturnsUpstreamBody()
    {
        var response = await _client.GetAsync("/api/pedidos");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"upstream\":\"echo\"", body);
    }

    [Fact]
    public async Task Get_PreservesPathAndQuery()
    {
        await _client.GetAsync("/api/pedidos?page=2");

        Assert.Equal(
            "http://localhost:5001/api/pedidos?page=2",
            _factory.LastUpstreamUri?.ToString());
    }
}
