using System;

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

public sealed record FilesSettings
{
    public string? PreviousPath { get; init; }
    public string? SortAttribute { get; init; }
    public string? SortKind { get; init; }

    public SortAttributeEnum SortBy => Enum.Parse<SortAttributeEnum>(SortAttribute ?? nameof(SortAttributeEnum.Name));
    public SortKindEnum Order => Enum.Parse<SortKindEnum>(SortKind ?? nameof(SortKindEnum.Ascending));
}
