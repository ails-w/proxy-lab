namespace Proxy.Features.ForwardRequest;

/// <summary>
/// Incoming request mapped to framework-agnostic data.
/// The adapter owns the body stream. It disposes it when forwarding finishes.
/// </summary>
public sealed record ProxyRequest
{
    public required string Method { get; init; }

    public required string PathAndQuery { get; init; }

    public required IReadOnlyDictionary<string, string[]> Headers { get; init; }

    public Stream? Body { get; init; }
}
