using ClipChopper.Domain;

namespace ClipChopper.Configuration;

public enum SortAttributeEnum
{
    Name,
    Date,
    Size,
}

public enum SortKindEnum
{
    Ascending,
    Descending,
}

internal sealed class UserSettingsInput
{
    public string? OutputExtension { get; set; }
    public string? OutputFolder { get; set; }
    public string? SaveHistoryEnabled { get; set; }
    public string? FilesPaneWidth { get; set; }
    public string? PreciseSeeking { get; set; }
    public string? StartupVolume { get; set; }
    public string? PreviousPath { get; set; }
    public string? SortAttribute { get; set; }
    public string? SortKind { get; set; }
}

public sealed record UserSettings
{
    public VideoExtension? OutputExtension { get; init; }
    public string? OutputFolder { get; init; }
    public bool SaveHistoryEnabled { get; init; }
    public EditorSettings Editor { get; init; } = new();
    public string? PreviousPath { get; init; }
    public string? SortAttribute { get; init; }
    public string? SortKind { get; init; }

    public SortAttributeEnum SortBy => System.Enum.Parse<SortAttributeEnum>(SortAttribute ?? nameof(SortAttributeEnum.Name));
    public SortKindEnum Order => System.Enum.Parse<SortKindEnum>(SortKind ?? nameof(SortKindEnum.Ascending));
}
