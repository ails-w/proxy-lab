using Upstream.Echo;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/health", () => Results.Ok());

app.MapPost("/echo", async (HttpContext context) =>
{
    var digest = await EchoStreaming.ReadDigestAsync(
        context.Request.Body,
        context.RequestAborted);

    return Results.Json(new
    {
        upstream = "echo",
        length = digest.Length,
        sha256 = digest.Sha256
    });
});

app.MapGet("/download", async (HttpContext context, long? bytes) =>
{
    if (bytes is null or < 0)
    {
        return Results.BadRequest(new
        {
            error = "bytes must be a non-negative integer"
        });
    }

    context.Response.ContentType = "application/octet-stream";
    context.Response.ContentLength = bytes.Value;

    await EchoStreaming.WritePatternAsync(
        context.Response.Body,
        bytes.Value,
        context.RequestAborted);

    return Results.Empty;
});

app.MapFallback((HttpContext context) => new
{
    upstream = "echo",
    method = context.Request.Method,
    path = context.Request.Path.Value
});

app.Run();

public partial class Program { }
