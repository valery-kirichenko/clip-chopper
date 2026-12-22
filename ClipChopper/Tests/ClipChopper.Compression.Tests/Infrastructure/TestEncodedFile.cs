using ClipChopper.Compression.TargetSize;

namespace ClipChopper.Compression.Tests.Infrastructure;

internal sealed class TestEncodedFile(long sizeBytes) : IEncodedFile
{
    public long SizeBytes { get; } = sizeBytes;
    public bool IsDisposed { get; private set; }

    public void Dispose() => IsDisposed = true;
}
