using System.Collections.Generic;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

internal sealed record ExportPlan(
    ExportRequest Request,
    IMediaAnalysis Media,
    IReadOnlyList<int> TrimStreams,
    PlannedShare? Share
);
