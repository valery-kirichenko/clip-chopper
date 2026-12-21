using System.Linq;

namespace ClipChopper.Domain;

public sealed record VideoPresets(string Cpu, string Nvenc)
{
    public string For(string encoder) => encoder == "libvpx-vp9"
        ? "4"
        : VideoSettings.IsNvenc(encoder) ? Nvenc : Cpu;

    public bool IsValid() => VideoSettings.CpuPresets.Contains(Cpu) && VideoSettings.NvencPresets.Contains(Nvenc);
}
