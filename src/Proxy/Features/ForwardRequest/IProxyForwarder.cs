namespace Proxy.Features.ForwardRequest;

/// <summary>
/// Port for forwarding a request to an upstream.
/// The endpoint depends on this contract, not on the implementation.
/// </summary>
public interface IProxyForwarder
{
    Task<ProxyResponse> ForwardAsync(
        ProxyRequest request,
        CancellationToken cancellationToken);
}
