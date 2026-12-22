namespace ClipChopper.Compression.TargetSize;

public sealed record TargetSizeResult(long LimitBytes, long ActualBytes, int Attempt)
{
    public bool ExceedsLimit => ActualBytes > LimitBytes;
}
