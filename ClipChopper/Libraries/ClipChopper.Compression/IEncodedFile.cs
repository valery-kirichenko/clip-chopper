using System;

namespace ClipChopper.Compression;

/// <summary>A completed file whose measured size stays fixed until disposal.</summary>
public interface IEncodedFile : IDisposable
{
    long SizeBytes { get; }
}
