using System.Collections.Generic;

namespace ClipChopper.Configuration
{
    public static class EditorDefaults
    {
        public static IReadOnlyList<string> FileTypes { get; } = [".mp4", ".mkv", ".webm", ".mov"];

        public const int WindowWidth = 1280;
        public const int WindowHeight = 720;
        public const int MinimumWindowWidth = 320;
        public const int MinimumWindowHeight = 200;
        public const int StandardDpi = 96;
        public const int AdvancedSaveWidth = 520;
        public const int AdvancedSaveHeight = 600;
        public const int AudioTrackPadding = 32;
        public const int InitialVolume = 100;
        public const int WheelDeltaPerVolumeStep = 24;
        public const int ShortClipSeconds = 60;
        public const int DropRefreshDelayMs = 200;
        public const int PreviousFrameKey = 188;
        public const int NextFrameKey = 190;
        public const string CopyCodec = "copy";
        public const string CropEncoder = "h264_nvenc";
        public const string CropPreset = "p7";
        public const int CropBitrateKbps = 20_000;
        public const string ToneMapFormat = "nv12";
    }
}
