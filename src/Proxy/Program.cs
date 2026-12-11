using Proxy.Features.ForwardRequest;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<HttpClient>();
builder.Services.AddSingleton<IProxyForwarder>(sp =>
    new ProxyForwarder(
        sp.GetRequiredService<HttpClient>(),
        new Uri(builder.Configuration["Upstream:BaseUrl"]!)));
builder.Services.AddSingleton<ProxyEndpoint>();

var app = builder.Build();

app.UseRouting();

var proxyEndpoint = app.Services.GetRequiredService<ProxyEndpoint>();
app.MapFallback(context =>
    proxyEndpoint.HandleAsync(context, context.RequestAborted));

app.Run();

public partial class Program { }
