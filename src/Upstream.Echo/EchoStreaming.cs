using System.Security.Cryptography;

namespace Upstream.Echo;

public sealed record EchoDigest(long Length, string Sha256);

public static class EchoStreaming
{
    private const int BufferSize = 64 * 1024;

    public static async Task<EchoDigest> ReadDigestAsync(
        Stream body,
        CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        long length = 0;
        int read;

        while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            length += read;
        }

        var digest = hash.GetHashAndReset();

        return new EchoDigest(
            length,
            Convert.ToHexString(digest).ToLowerInvariant());
    }

    public static async Task WritePatternAsync(
        Stream output,
        long byteCount,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[BufferSize];

        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i] = (byte)(i % 256);
        }

        var remaining = byteCount;

        while (remaining > 0)
        {
            var count = (int)Math.Min(buffer.Length, remaining);

            await output.WriteAsync(
                buffer.AsMemory(0, count),
                cancellationToken);

            remaining -= count;
        }
    }
}
