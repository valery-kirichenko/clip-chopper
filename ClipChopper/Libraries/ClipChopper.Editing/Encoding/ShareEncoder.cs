using System;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Compression.TargetSize;
using ClipChopper.Editing.Planning;
using ClipChopper.Editing.Publication;

namespace ClipChopper.Editing.Encoding;

internal sealed class ShareEncoder
{
    private readonly ShareFileEncoder _fileEncoder;
    private readonly TargetSizeEncoder<ProtectedOutput>? _sizeEncoder;

    public ShareEncoder(ExportRequest request, PlannedShare share, IProgress<ExportProgress>? progress)
    {
        _fileEncoder = new ShareFileEncoder(request, share, progress);
        if (share.Budget is { } budget)
        {
            _sizeEncoder = new TargetSizeEncoder<ProtectedOutput>(budget, _fileEncoder);
        }
    }

    public async Task<PublishedShare> PublishAsync(CancellationToken cancellationToken)
    {
        if (_sizeEncoder == null)
        {
            using var output = await _fileEncoder.EncodeAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new PublishedShare(output.Publish(), null);
        }

        using var encoded = await _sizeEncoder.EncodeAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new PublishedShare(encoded.File.Publish(), encoded.Size);
    }
}
