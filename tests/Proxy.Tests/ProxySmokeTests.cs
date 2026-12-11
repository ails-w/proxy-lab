using System.Net;

public class ProxySmokeTests : IClassFixture<ProxyFactory>
{
    private readonly HttpClient _client;

    public ProxySmokeTests(ProxyFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Root_ReturnsOk()
    {
        var response = await _client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
