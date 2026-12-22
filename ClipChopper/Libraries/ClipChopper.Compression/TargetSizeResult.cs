namespace ClipChopper.Compression;

public sealed record TargetSizeResult(long LimitBytes, long ActualBytes, int Attempt)
{
    public bool ExceedsLimit => ActualBytes > LimitBytes;
}
