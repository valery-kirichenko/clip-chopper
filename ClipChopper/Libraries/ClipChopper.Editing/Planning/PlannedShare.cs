using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Publication;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

internal sealed record PlannedShare(PlannedFile File, ShareInput Input)
{
    public TargetSizePlan? Target { get; private init; }

    public PlannedShare ForTargetSize(decimal megabytes, ExportRequest request, IMediaAnalysis media)
    {
        var duration = request.Range.Stop - request.Range.Start;
        var target = new TargetSizePlan(megabytes, duration, Input.Container, request.Audio, media);
        var input = Input with { AudioOptions = target.AudioOptions(Input.AudioOptions) };
        return this with { Input = input, Target = target };
    }
}
