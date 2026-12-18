using System.Net;
using System.Text;
using Proxy.Features.ForwardRequest;

public class ResponseLifecycleTests
{
    private static readonly Uri BaseAddress = new("http://localhost:5001");

    [Fact]
    public async Task ForwardAsync_DisposesResponseAfterBodyDisposal()
    {
        var handler = new TrackingResponseHandler();
        var forwarder = new ProxyForwarder(new HttpClient(handler), BaseAddress);

        var response = await forwarder.ForwardAsync(
            CreateRequest(),
            CancellationToken.None);

        Assert.False(handler.Content.Disposed);

        await response.Body.DisposeAsync();

        Assert.True(handler.Content.Disposed);
    }

    [Fact]
    public async Task ForwardAsync_DisposesResponseWhenReadingBodyFails()
    {
        var handler = new FailingContentHandler();
        var forwarder = new ProxyForwarder(new HttpClient(handler), BaseAddress);

        await Assert.ThrowsAsync<IOException>(() =>
            forwarder.ForwardAsync(CreateRequest(), CancellationToken.None));

        Assert.True(handler.Content.Disposed);
    }

    private static ProxyRequest CreateRequest()
    {
        return new ProxyRequest
        {
            Method = "GET",
            PathAndQuery = "/",
            Headers = new Dictionary<string, string[]>(),
            Body = null
        };
    }

    private sealed class TrackingResponseHandler : HttpMessageHandler
    {
        public TrackingStreamContent Content { get; } =
            new(new MemoryStream(Encoding.UTF8.GetBytes("{}")));

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = Content
            });
        }
    }

    private sealed class TrackingStreamContent : StreamContent
    {
        public TrackingStreamContent(Stream stream)
            : base(stream)
        {
        }

        public bool Disposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class FailingContentHandler : HttpMessageHandler
    {
        public FailingContent Content { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = Content
            });
        }
    }

    private sealed class FailingContent : HttpContent
    {
        public bool Disposed { get; private set; }

        protected override Task SerializeToStreamAsync(
            Stream stream,
            TransportContext? context)
        {
            throw new NotSupportedException();
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override Task<Stream> CreateContentReadStreamAsync()
        {
            return Task.FromException<Stream>(new IOException("read failed"));
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
