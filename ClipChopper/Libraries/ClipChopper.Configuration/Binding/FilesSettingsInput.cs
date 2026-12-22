namespace ClipChopper.Configuration.Binding;

internal sealed class FilesSettingsInput
{
    public string? PreviousPath { get; set; }
    public string? SortAttribute { get; set; }
    public string? SortKind { get; set; }

    public FilesSettings Bind() => new()
    {
        PreviousPath = PreviousPath,
        SortAttribute = SortAttribute,
        SortKind = SortKind,
    };
}
