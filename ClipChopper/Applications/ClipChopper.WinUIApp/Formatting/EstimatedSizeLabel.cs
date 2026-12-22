namespace ClipChopper.WinUIApp.Formatting;

internal static class EstimatedSizeLabel
{
    public static string Format(long? bytes) => bytes switch
    {
        null => "Size unknown",
        < 1_000_000 => $"≈ {bytes / 1000.0:0.#} kB",
        _ => $"≈ {bytes / 1_000_000.0:0.#} MB",
    };
}
