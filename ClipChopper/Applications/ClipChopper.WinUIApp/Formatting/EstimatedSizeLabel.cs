using ClipChopper.Compression.TargetSize;

namespace ClipChopper.WinUIApp.Formatting;

internal static class EstimatedSizeLabel
{
    public static string OverLimit(TargetSizeResult result)
    {
        var saved = (decimal)result.ActualBytes / TargetSizeBudget.BytesPerMegabyte;
        var limit = (decimal)result.LimitBytes / TargetSizeBudget.BytesPerMegabyte;
        return $"Saved {saved:0.######} MB · Limit {limit:0.######} MB";
    }

    public static string Format(long? bytes) => bytes switch
    {
        null => "Size unknown",
        < TargetSizeBudget.BytesPerMegabyte => $"≈ {bytes / 1000.0:0.#} kB",
        _ => $"≈ {(decimal)bytes / TargetSizeBudget.BytesPerMegabyte:0.#} MB",
    };
}
