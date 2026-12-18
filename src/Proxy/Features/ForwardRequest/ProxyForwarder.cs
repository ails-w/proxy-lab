namespace Proxy.Features.ForwardRequest;

/// <summary>
/// Sends a <see cref="ProxyRequest"/> to a fixed upstream and maps the answer.
/// The response body stream owns the upstream response. Disposing it releases both.
/// </summary>
public sealed class ProxyForwarder : IProxyForwarder
{
    // Framing headers belong to each connection. HttpClient builds them for the upstream.
    private static readonly HashSet<string> FramingHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Content-Length",
        "Transfer-Encoding"
    };

    private readonly HttpClient _httpClient;
    private readonly Uri _upstreamBaseAddress;

    public ProxyForwarder(HttpClient httpClient, Uri upstreamBaseAddress)
    {
        _httpClient = httpClient;
        _upstreamBaseAddress = upstreamBaseAddress;
    }

    public async Task<ProxyResponse> ForwardAsync(
        ProxyRequest request,
        CancellationToken cancellationToken)
    {
        var targetUri = new Uri(_upstreamBaseAddress, request.PathAndQuery);

        using var message = new HttpRequestMessage(
            new HttpMethod(request.Method),
            targetUri);

        if (request.Body is not null)
        {
            message.Content = new StreamContent(request.Body);
        }

        foreach (var (name, values) in request.Headers)
        {
            if (FramingHeaders.Contains(name))
            {
                continue;
            }

            if (!message.Headers.TryAddWithoutValidation(name, values))
            {
                message.Content?.Headers.TryAddWithoutValidation(name, values);
            }
        }

        HttpResponseMessage? response = null;

        try
        {
            // ResponseHeadersRead returns before the body is downloaded.
            response = await _httpClient.SendAsync(
                message,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            var responseBody = await response.Content.ReadAsStreamAsync(cancellationToken);

            var headers = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in response.Headers)
            {
                headers[header.Key] = header.Value.ToArray();
            }

            foreach (var header in response.Content.Headers)
            {
                headers[header.Key] = header.Value.ToArray();
            }

            return new ProxyResponse
            {
                StatusCode = (int)response.StatusCode,
                Headers = headers,
                Body = new ResponseOwnedStream(responseBody, response)
            };
        }
        catch
        {
            response?.Dispose();
            throw;
        }
    }
}
