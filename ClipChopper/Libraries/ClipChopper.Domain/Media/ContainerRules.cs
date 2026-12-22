using System;

namespace ClipChopper.Domain.Media;

public readonly record struct ContainerRules(VideoExtension Container)
{
    public string MixEncoder => Container == VideoExtension.WebM ? "libopus" : "aac";
    public string MixFormat => Container == VideoExtension.WebM ? "Opus" : "AAC";

    public void CheckEncoder(VideoEncoder encoder)
    {
        if (EncoderError(encoder) is { } error)
        {
            throw new InvalidOperationException(error);
        }
    }

    public string? EncoderError(VideoEncoder encoder)
    {
        var choice = Container == VideoExtension.WebM ? VideoEncoder.Vp9 : VideoEncoder.X264;
        return SupportsVideo(encoder.Codec) ? null : $"Choose {choice.CodecDisplayName} for {Container.Label} or select another file type.";
    }

    public void CheckVideoCopy(string? codecName)
    {
        if (VideoCopyError(codecName) is { } error)
        {
            throw new InvalidOperationException($"{error} Choose another trim file type.");
        }
    }

    public string? VideoCopyError(string? codecName)
    {
        var codec = codecName switch
        {
            "h264" => VideoCodec.H264,
            "hevc" => VideoCodec.Hevc,
            "mpeg4" => VideoCodec.Mpeg4,
            "mpeg2video" => VideoCodec.Mpeg2Video,
            "mjpeg" => VideoCodec.Mjpeg,
            "vp9" => VideoCodec.Vp9,
            "av1" => VideoCodec.Av1,
            "vp8" => VideoCodec.Vp8,
            "prores" => VideoCodec.ProRes,
            "dnxhd" => VideoCodec.DnxHd,
            "dvvideo" => VideoCodec.DvVideo,
            "ffv1" => VideoCodec.Ffv1,
            "theora" => VideoCodec.Theora,
            "wmv3" => VideoCodec.Wmv3,
            _ => VideoCodec.Unknown,
        };
        return SupportsVideo(codec) ? null : $"Cannot copy {codecName ?? "unknown"} video to {Container.Label}.";
    }

    private bool SupportsVideo(VideoCodec codec)
    {
        return codec switch
        {
            VideoCodec.H264 or VideoCodec.Hevc or VideoCodec.Mpeg4 or VideoCodec.Mpeg2Video or VideoCodec.Mjpeg
                => Container != VideoExtension.WebM,
            VideoCodec.Vp9 or VideoCodec.Av1 => Container != VideoExtension.Mov,
            VideoCodec.Vp8 => Container == VideoExtension.WebM || Container == VideoExtension.Mkv,
            VideoCodec.ProRes or VideoCodec.DnxHd or VideoCodec.DvVideo => Container == VideoExtension.Mov || Container == VideoExtension.Mkv,
            VideoCodec.Ffv1 or VideoCodec.Theora or VideoCodec.Wmv3 => Container == VideoExtension.Mkv,
            _ => false,
        };
    }

    public void CheckAudioCopy(string? codec, bool canMix)
    {
        if (AudioCopyError(codec, canMix) is { } error)
        {
            throw new InvalidOperationException(error);
        }
    }

    public string? AudioCopyError(string? codec, bool canMix)
    {
        var supported = codec switch
        {
            "opus" => Container != VideoExtension.Mov,
            "vorbis" => Container == VideoExtension.WebM || Container == VideoExtension.Mkv,
            "aac" or "mp3" or "ac3" or "eac3" or "alac" => Container != VideoExtension.WebM,
            "flac" or "dts" => Container == VideoExtension.Mkv || Container == VideoExtension.Mp4,
            "pcm_s16le" or "pcm_s24le" or "pcm_s32le" or "pcm_f32le" => Container != VideoExtension.WebM,
            "pcm_s16be" or "pcm_s24be" or "pcm_s32be" => Container == VideoExtension.Mov || Container == VideoExtension.Mkv,
            "wmav2" or "wmav1" or "truehd" => Container == VideoExtension.Mkv,
            _ => false,
        };
        if (!supported)
        {
            var action = canMix
                ? $"Choose another file type or select Mix to convert the audio to {MixFormat}."
                : "Choose another trim file type.";
            return $"Cannot copy {codec ?? "unknown"} audio to {Container.Label}. {action}";
        }
        return null;
    }

    public void CheckSubtitleCopy(string? codec)
    {
        var supported = codec switch
        {
            "mov_text" => Container == VideoExtension.Mp4 || Container == VideoExtension.Mov,
            "webvtt" => Container == VideoExtension.WebM || Container == VideoExtension.Mkv,
            "ass" or "ssa" or "subrip" or "dvd_subtitle" or "hdmv_pgs_subtitle" => Container == VideoExtension.Mkv,
            _ => false,
        };
        if (!supported)
        {
            throw new InvalidOperationException($"Cannot copy {codec ?? "unknown"} subtitles to {Container.Label}. Choose another trim file type.");
        }
    }
}
