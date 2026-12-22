using ClipChopper.Compression.TargetSize;

namespace ClipChopper.Editing.Publication;

internal sealed class ProtectedOutput(PendingOutput output) : IEncodedFile
{
    public long SizeBytes { get; } = output.ProtectContents();

    public string Publish() => output.Publish();

    public void Dispose() => output.Dispose();
}
