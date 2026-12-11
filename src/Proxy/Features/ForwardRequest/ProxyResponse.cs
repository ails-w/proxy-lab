namespace Proxy.Features.ForwardRequest;

/// <summary>
/// Outgoing response produced by the core.
/// The adapter copies the body stream and disposes it after copying.
/// </summary>
public sealed record ProxyResponse
{
    public required int StatusCode { get; init; }

    public required IReadOnlyDictionary<string, string[]> Headers { get; init; }

    public required Stream Body { get; init; }
}
