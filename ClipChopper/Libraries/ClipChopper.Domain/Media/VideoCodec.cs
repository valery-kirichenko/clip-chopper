namespace ClipChopper.Domain.Media;

/// <summary>A video format, independent of the encoder or hardware that produced it.</summary>
public enum VideoCodec
{
    Unknown,
    H264,
    Hevc,
    Mpeg4,
    Mpeg2Video,
    Mjpeg,
    Vp9,
    Av1,
    Vp8,
    ProRes,
    DnxHd,
    DvVideo,
    Ffv1,
    Theora,
    Wmv3,
}
