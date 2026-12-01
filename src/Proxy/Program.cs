var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => "ProxyLab ok");

app.Run();

public partial class Program { }
