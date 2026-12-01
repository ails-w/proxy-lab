var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => new
{
    upstream = "echo",
    status = "alive"
});

app.MapGet("/health", () => Results.Ok());

app.Run();
