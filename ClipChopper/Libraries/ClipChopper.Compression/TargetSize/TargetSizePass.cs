namespace ClipChopper.Compression.TargetSize;

public readonly record struct TargetSizePass(int Number, int VideoKbps)
{
    public const int MaxRetries = 2;
}
