using System.Linq;

namespace ClipChopper.Domain
{
    public sealed record VideoPresets(string Cpu, string Nvenc)
    {
        public string For(string encoder) => VideoSettings.IsNvenc(encoder) ? Nvenc : Cpu;

        public bool IsValid() => VideoSettings.CpuPresets.Contains(Cpu) && VideoSettings.NvencPresets.Contains(Nvenc);
    }
}
