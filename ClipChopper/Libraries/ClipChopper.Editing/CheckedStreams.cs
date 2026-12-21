using FFMpegCore;

namespace ClipChopper.Editing;

internal sealed record CheckedStreams(IMediaAnalysis Media, int[] Trim, ShareInput? Share);
