using Microsoft.AspNetCore.Http;

namespace Proxy.Features.ForwardRequest;

/// <summary>
/// Adapter between ASP.NET Core and the forwarding core.
/// It is the only place where <see cref="HttpContext"/> meets the core types.
/// </summary>
public sealed class ProxyEndpoint
{
    // Minimal guard. Full hop-by-hop filtering arrives in Scope 03.
    private static readonly HashSet<string> HopByHopHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Connection",
        "Keep-Alive",
        "Transfer-Encoding",
        "Upgrade"
    };

    private readonly IProxyForwarder _forwarder;

    public ProxyEndpoint(IProxyForwarder forwarder)
    {
        _forwarder = forwarder;
    }

    public async Task HandleAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var request = MapRequest(context.Request);

        var response = await _forwarder.ForwardAsync(request, cancellationToken);

        try
        {
            context.Response.StatusCode = response.StatusCode;

            foreach (var (name, values) in response.Headers)
            {
                if (HopByHopHeaders.Contains(name))
                {
                    continue;
                }

                context.Response.Headers[name] = values;
            }

            await response.Body.CopyToAsync(context.Response.Body, cancellationToken);
        }
        finally
        {
            await response.Body.DisposeAsync();
        }
    }

    private static ProxyRequest MapRequest(HttpRequest request)
    {
        var hasBody = request.ContentLength is > 0
            || request.Headers.ContainsKey("Transfer-Encoding");

        return new ProxyRequest
        {
            Method = request.Method,
            PathAndQuery = $"{request.Path}{request.QueryString}",
            Headers = request.Headers.ToDictionary(
                header => header.Key,
                header => header.Value.Select(value => value ?? string.Empty).ToArray(),
                StringComparer.OrdinalIgnoreCase),
            Body = hasBody ? request.Body : null
        };
    }
}
