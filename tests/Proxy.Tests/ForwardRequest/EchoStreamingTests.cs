extern alias EchoApp;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

public class EchoStreamingTests : IClassFixture<EchoFactory>
{
    private readonly HttpClient _client;

    public EchoStreamingTests(EchoFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PostEcho_ReturnsLengthAndSha256()
    {
        var payload = new byte[256 * 1024];
        for (var i = 0; i < payload.Length; i++)
        {
            payload[i] = (byte)(i % 256);
        }

        var expectedHash = Convert
            .ToHexString(SHA256.HashData(payload))
            .ToLowerInvariant();

        using var content = new StreamContent(new NonSeekableStream(payload));

        var response = await _client.PostAsync("/echo", content);

        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            payload.Length,
            document.RootElement.GetProperty("length").GetInt64());
        Assert.Equal(
            expectedHash,
            document.RootElement.GetProperty("sha256").GetString());
    }

    [Fact]
    public async Task GetDownload_ReturnsRequestedBytes()
    {
        const int count = 100_000;

        var response = await _client.GetAsync(
            $"/download?bytes={count}",
            HttpCompletionOption.ResponseHeadersRead);

        response.EnsureSuccessStatusCode();

        Assert.Equal(
            "application/octet-stream",
            response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(count, response.Content.Headers.ContentLength);

        await using var stream = await response.Content.ReadAsStreamAsync();
        var buffer = new byte[8192];
        long total = 0;

        while (true)
        {
            var read = await stream.ReadAsync(buffer);
            if (read == 0)
            {
                break;
            }

            for (var i = 0; i < read; i++)
            {
                Assert.Equal((byte)((total + i) % 256), buffer[i]);
            }

            total += read;
        }

        Assert.Equal(count, total);
    }

    [Fact]
    public async Task GetDownload_RejectsNegativeBytes()
    {
        var response = await _client.GetAsync("/download?bytes=-1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class NonSeekableStream : Stream
    {
        private readonly MemoryStream _inner;

        public NonSeekableStream(byte[] data)
        {
            _inner = new MemoryStream(data, writable: false);
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return _inner.Read(buffer, offset, count);
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            return _inner.ReadAsync(buffer, cancellationToken);
        }

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) =>
            throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}

public sealed class EchoFactory : WebApplicationFactory<EchoApp::Program>
{
}
