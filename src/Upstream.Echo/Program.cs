var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/health", () => Results.Ok());

app.MapFallback((HttpContext context) => new
{
    upstream = "echo",
    method = context.Request.Method,
    path = context.Request.Path.Value
});

app.Run();
