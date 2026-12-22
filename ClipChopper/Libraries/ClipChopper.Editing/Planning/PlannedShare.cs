using System.Linq;
using ClipChopper.Compression.TargetSize;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Publication;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

internal sealed record PlannedShare(PlannedFile File, ShareInput Input)
{
    public TargetSizeBudget? Budget { get; private init; }

    public PlannedShare ForTargetSize(decimal megabytes, ExportRequest request, IMediaAnalysis media)
    {
        var audio = request.Audio;
        var tracks = media.AudioStreams.Where(track => audio.Includes(track.Index)).ToArray();
        var input = Input;
        long?[] rates;
        if (audio.Mode == AudioMode.Mix && tracks.Length > 0)
        {
            // Reserve exactly the rate requested for the single output mix.
            const int mixBitsPerSecond = 128_000;
            input = input with { AudioOptions = $"{input.AudioOptions} -b:a {mixBitsPerSecond}" };
            rates = [mixBitsPerSecond];
        }
        else
        {
            rates = tracks.Select(track => track.BitRate).ToArray();
        }

        var duration = request.Range.Stop - request.Range.Start;
        var budget = TargetSizeBudget.Calculate(megabytes, duration, input.Container, rates);
        return this with { Input = input, Budget = budget };
    }
}
