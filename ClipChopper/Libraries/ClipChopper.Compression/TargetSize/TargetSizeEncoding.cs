using System;

namespace ClipChopper.Compression.TargetSize;

public sealed class TargetSizeEncoding<TFile> : IDisposable where TFile : class, IEncodedFile
{
    internal TargetSizeEncoding(TFile file, TargetSizeResult size)
    {
        File = file;
        Size = size;
    }

    public TFile File { get; }
    public TargetSizeResult Size { get; }

    public void Dispose() => File.Dispose();
}
