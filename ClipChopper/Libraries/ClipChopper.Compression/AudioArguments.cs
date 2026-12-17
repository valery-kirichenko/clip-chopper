using System;
using System.Linq;

namespace ClipChopper.Compression
{
    public static class AudioArguments
    {
        public static string MixToAac(int trackCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(trackCount);
            if (trackCount == 0)
            {
                return "-an";
            }

            if (trackCount == 1)
            {
                return "-map 0:a:0 -c:a aac";
            }

            var inputs = string.Concat(Enumerable.Range(0, trackCount).Select(index => $"[0:a:{index}]"));
            return $"-filter_complex \"{inputs}amix=inputs={trackCount}:duration=longest[mix]\" -map \"[mix]\" -c:a aac";
        }
    }
}
