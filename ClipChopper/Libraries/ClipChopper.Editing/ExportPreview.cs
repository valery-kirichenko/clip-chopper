using System.Collections.Generic;
using ClipChopper.Domain;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Editing;

public sealed record ExportPreview(
    SaveMode Mode, EncodingRange Range, VideoSettings Video, AudioSelection Audio, CropRegion? Crop,
    string? TrimPath, string? SharePath, long? TrimBytes, long? ShareBytes,
    bool UsedCreationTime, string Commands, string? Warning, string? MixFormat,
    IReadOnlyList<int> TrimAudioTracks, IReadOnlyList<int> ShareAudioTracks);
