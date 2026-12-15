using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Proxy.Features.ForwardRequest;

public class StreamingTests
{
    private static readonly Uri BaseAddress = new("http://localhost:5001");

    [Fact]
    public async Task ForwardAsync_StreamsRequestBodyWithoutBuffering()
    {
        var body = new GatedReadStream("first", "second");
        var handler = new IncrementalContentHandler();
        var forwarder = new ProxyForwarder(new HttpClient(handler), BaseAddress);

        var request = new ProxyRequest
        {
            Method = "POST",
            PathAndQuery = "/echo",
            Headers = new Dictionary<string, string[]>(),
            Body = body
        };

        var forwardTask = forwarder.ForwardAsync(request, CancellationToken.None);

        try
        {
            await handler.FirstChunkRead.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal("first", handler.FirstChunk);

            body.ReleaseRemaining();
            handler.AllowCompletion();

            var response = await forwardTask.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal("firstsecond", handler.ContentText);

            await response.Body.DisposeAsync();
        }
        finally
        {
            body.ReleaseRemaining();
            handler.AllowCompletion();
        }
    }

    [Fact]
    public async Task ForwardAsync_ReturnsBeforeReadingResponseBody()
    {
        var body = new GatedReadStream("first", "second");
        var forwarder = new ProxyForwarder(
            new HttpClient(new StreamResponseHandler(body)),
            BaseAddress);

        var request = new ProxyRequest
        {
            Method = "GET",
            PathAndQuery = "/",
            Headers = new Dictionary<string, string[]>(),
            Body = null
        };

        ProxyResponse? response = null;

        try
        {
            response = await forwarder
                .ForwardAsync(request, CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal(0, body.BytesRead);

            body.ReleaseRemaining();
            await response.Body.CopyToAsync(Stream.Null);

            Assert.Equal(Encoding.UTF8.GetByteCount("firstsecond"), body.BytesRead);
        }
        finally
        {
            body.ReleaseRemaining();

            if (response is not null)
            {
                await response.Body.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task HandleAsync_WritesResponseToClientBeforeUpstreamCompletes()
    {
        var upstreamBody = new GatedReadStream("first", "second");
        var endpoint = new ProxyEndpoint(new FixedResponseForwarder(upstreamBody));
        var clientBody = new SignalWriteStream();

        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/";
        context.Response.Body = clientBody;

        var handleTask = endpoint.HandleAsync(context, CancellationToken.None);

        try
        {
            await clientBody.FirstWrite.WaitAsync(TimeSpan.FromSeconds(2));

            Assert.False(handleTask.IsCompleted);
        }
        finally
        {
            upstreamBody.ReleaseRemaining();
        }

        await handleTask.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal("firstsecond", Encoding.UTF8.GetString(clientBody.ToArray()));
    }

    [Fact]
    public async Task HandleAsync_PreservesChunkedRequestBody()
    {
        var forwarder = new CapturingForwarder();
        var endpoint = new ProxyEndpoint(forwarder);

        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/echo";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("chunked body"));
        context.Request.ContentLength = null;
        context.Request.Headers["Transfer-Encoding"] = "chunked";
        context.Response.Body = new MemoryStream();

        await endpoint.HandleAsync(context, CancellationToken.None);

        Assert.NotNull(forwarder.Captured);
        Assert.NotNull(forwarder.Captured!.Body);

        using var reader = new StreamReader(forwarder.Captured.Body!);
        Assert.Equal("chunked body", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task HandleAsync_PreservesContentLengthRequestBody()
    {
        var forwarder = new CapturingForwarder();
        var endpoint = new ProxyEndpoint(forwarder);
        const string payload = "fixed body";

        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/echo";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(payload));
        context.Request.ContentLength = Encoding.UTF8.GetByteCount(payload);
        context.Response.Body = new MemoryStream();

        await endpoint.HandleAsync(context, CancellationToken.None);

        Assert.NotNull(forwarder.Captured);
        Assert.NotNull(forwarder.Captured!.Body);

        using var reader = new StreamReader(forwarder.Captured.Body!);
        Assert.Equal(payload, await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task HandleAsync_WithoutBodyLeavesBodyNull()
    {
        var forwarder = new CapturingForwarder();
        var endpoint = new ProxyEndpoint(forwarder);

        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/";
        context.Response.Body = new MemoryStream();

        await endpoint.HandleAsync(context, CancellationToken.None);

        Assert.NotNull(forwarder.Captured);
        Assert.Null(forwarder.Captured!.Body);
    }

    [Fact]
    public async Task ForwardAsync_DoesNotCopyFramingHeaders()
    {
        var handler = new CaptureHeadersHandler();
        var forwarder = new ProxyForwarder(new HttpClient(handler), BaseAddress);
        var body = new GatedReadStream("hello", string.Empty);

        var request = new ProxyRequest
        {
            Method = "POST",
            PathAndQuery = "/echo",
            Headers = new Dictionary<string, string[]>
            {
                ["Content-Length"] = ["5"],
                ["Transfer-Encoding"] = ["chunked"],
                ["X-Test"] = ["abc"]
            },
            Body = body
        };

        var response = await forwarder.ForwardAsync(request, CancellationToken.None);

        Assert.False(handler.HasContentLength);
        Assert.False(handler.HasTransferEncoding);
        Assert.True(handler.HasTestHeader);

        await response.Body.DisposeAsync();
    }

    private sealed class IncrementalContentHandler : HttpMessageHandler
    {
        private readonly TaskCompletionSource _firstChunkRead =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _allowCompletion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task FirstChunkRead => _firstChunkRead.Task;

        public string? FirstChunk { get; private set; }

        public string? ContentText { get; private set; }

        public void AllowCompletion() => _allowCompletion.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Content is not null)
            {
                var stream = await request.Content.ReadAsStreamAsync(cancellationToken);
                var buffer = new byte[64];

                var firstCount = await stream.ReadAsync(buffer, cancellationToken);
                FirstChunk = Encoding.UTF8.GetString(buffer, 0, firstCount);
                _firstChunkRead.TrySetResult();

                await _allowCompletion.Task.WaitAsync(cancellationToken);

                using var rest = new MemoryStream();
                await stream.CopyToAsync(rest, cancellationToken);
                ContentText = FirstChunk + Encoding.UTF8.GetString(rest.ToArray());
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"ok\":true}",
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }

    private sealed class CaptureHeadersHandler : HttpMessageHandler
    {
        public bool HasContentLength { get; private set; }

        public bool HasTransferEncoding { get; private set; }

        public bool HasTestHeader { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var contentHeaders = request.Content?.Headers;

            HasContentLength = HasHeader(request.Headers, "Content-Length")
                || contentHeaders is not null
                && HasHeader(contentHeaders, "Content-Length");
            HasTransferEncoding = HasHeader(request.Headers, "Transfer-Encoding")
                || contentHeaders is not null
                && HasHeader(contentHeaders, "Transfer-Encoding");
            HasTestHeader = HasHeader(request.Headers, "X-Test");

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"ok\":true}",
                    Encoding.UTF8,
                    "application/json")
            });
        }

        private static bool HasHeader(
            IEnumerable<KeyValuePair<string, IEnumerable<string>>> headers,
            string name)
        {
            return headers.Any(header =>
                header.Key.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    private sealed class StreamResponseHandler : HttpMessageHandler
    {
        private readonly Stream _body;

        public StreamResponseHandler(Stream body)
        {
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(_body)
            });
        }
    }

    private sealed class FixedResponseForwarder : IProxyForwarder
    {
        private readonly Stream _body;

        public FixedResponseForwarder(Stream body)
        {
            _body = body;
        }

        public Task<ProxyResponse> ForwardAsync(
            ProxyRequest request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new ProxyResponse
            {
                StatusCode = 200,
                Headers = new Dictionary<string, string[]>(),
                Body = _body
            });
        }
    }

    private sealed class CapturingForwarder : IProxyForwarder
    {
        public ProxyRequest? Captured { get; private set; }

        public Task<ProxyResponse> ForwardAsync(
            ProxyRequest request,
            CancellationToken cancellationToken)
        {
            Captured = request;

            return Task.FromResult(new ProxyResponse
            {
                StatusCode = 200,
                Headers = new Dictionary<string, string[]>(),
                Body = new MemoryStream()
            });
        }
    }

    private sealed class GatedReadStream : Stream
    {
        private readonly byte[] _first;
        private readonly byte[] _remaining;
        private readonly TaskCompletionSource _release =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int _firstOffset;
        private int _remainingOffset;

        public GatedReadStream(string first, string remaining)
        {
            _first = Encoding.UTF8.GetBytes(first);
            _remaining = Encoding.UTF8.GetBytes(remaining);
        }

        public int BytesRead { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public void ReleaseRemaining() => _release.TrySetResult();

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadAsync(buffer.AsMemory(offset, count), CancellationToken.None)
                .AsTask()
                .GetAwaiter()
                .GetResult();
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            if (_firstOffset < _first.Length)
            {
                var firstCount = Math.Min(_first.Length - _firstOffset, buffer.Length);
                _first.AsSpan(_firstOffset, firstCount).CopyTo(buffer.Span);
                _firstOffset += firstCount;
                BytesRead += firstCount;
                return firstCount;
            }

            if (!_release.Task.IsCompleted)
            {
                await _release.Task.WaitAsync(cancellationToken);
            }

            if (_remainingOffset >= _remaining.Length)
            {
                return 0;
            }

            var remainingCount = Math.Min(
                _remaining.Length - _remainingOffset,
                buffer.Length);
            _remaining.AsSpan(_remainingOffset, remainingCount).CopyTo(buffer.Span);
            _remainingOffset += remainingCount;
            BytesRead += remainingCount;
            return remainingCount;
        }

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) =>
            throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }

    private sealed class SignalWriteStream : Stream
    {
        private readonly MemoryStream _inner = new();
        private readonly TaskCompletionSource _firstWrite =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task FirstWrite => _firstWrite.Task;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public byte[] ToArray()
        {
            lock (_inner)
            {
                return _inner.ToArray();
            }
        }

        public override void Flush()
        {
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            lock (_inner)
            {
                _inner.Write(buffer, offset, count);
            }

            _firstWrite.TrySetResult();
        }

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            Write(buffer.ToArray(), 0, buffer.Length);
            return ValueTask.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) =>
            throw new NotSupportedException();
    }
}
