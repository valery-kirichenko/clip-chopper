using System;

namespace ClipChopper.Domain;

public readonly record struct ContainerRules(VideoExtension Container)
{
    public string MixEncoder => Container == VideoExtension.WebM ? "libopus" : "aac";
    public string MixFormat => Container == VideoExtension.WebM ? "Opus" : "AAC";

    public void CheckEncoder(string encoder)
    {
        if (EncoderError(encoder) is { } error)
        {
            throw new InvalidOperationException(error);
        }
    }

    public string? EncoderError(string encoder)
    {
        var codec = encoder switch
        {
            "libx264" or "h264_nvenc" => "h264",
            "libx265" or "hevc_nvenc" => "hevc",
            "av1_nvenc" => "av1",
            "libvpx-vp9" => "vp9",
            _ => null,
        };
        if (codec == null)
        {
            return $"Unknown encoder {encoder}. Choose an encoder on the Video tab.";
        }

        var choice = Container == VideoExtension.WebM ? "VP9" : "H.264";
        return SupportsVideo(codec) ? null : $"Choose {choice} for {Container.Label} or select another file type.";
    }

    public void CheckVideo(string? codec)
    {
        if (!SupportsVideo(codec))
        {
            throw new InvalidOperationException($"Cannot copy {codec ?? "unknown"} video to {Container.Label}. Choose another trim file type.");
        }
    }

    private bool SupportsVideo(string? codec)
    {
        return codec switch
        {
            "h264" or "hevc" or "mpeg4" or "mpeg2video" or "mjpeg" => Container != VideoExtension.WebM,
            "vp9" or "av1" => Container != VideoExtension.Mov,
            "vp8" => Container == VideoExtension.WebM || Container == VideoExtension.Mkv,
            "prores" or "dnxhd" or "dvvideo" => Container == VideoExtension.Mov || Container == VideoExtension.Mkv,
            "ffv1" or "theora" or "wmv3" => Container == VideoExtension.Mkv,
            _ => false,
        };
    }

    public void CheckAudioCopy(string? codec, bool canMix)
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
            throw new InvalidOperationException($"Cannot copy {codec ?? "unknown"} audio to {Container.Label}. {action}");
        }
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
