using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Compression.TargetSize;

namespace ClipChopper.Compression.Tests.Infrastructure;

internal sealed class RecordingPassEncoder(params TestEncodedFile[] files) : ITargetSizePassEncoder<TestEncodedFile>
{
    public List<TargetSizePass> Passes { get; } = [];
    public CancellationTokenSource? CancelOnLastFile { get; init; }

    public Task<TestEncodedFile> EncodeAsync(TargetSizePass pass, CancellationToken cancellationToken = default)
    {
        Passes.Add(pass);
        if (Passes.Count > files.Length)
        {
            throw new IOException("The encoder failed to produce another file.");
        }
        if (Passes.Count == files.Length)
        {
            CancelOnLastFile?.Cancel();
        }
        return Task.FromResult(files[Passes.Count - 1]);
    }
}
