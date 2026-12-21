using System;
using FluentValidation;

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

internal sealed class FilesSettingsValidator : AbstractValidator<FilesSettings>
{
    public FilesSettingsValidator()
    {
        RuleFor(files => files.PreviousPath).Must(path => path == null || SettingsPaths.IsAbsoluteFolder(path));
        RuleFor(files => files.SortAttribute).IsEnumName(typeof(SortAttributeEnum));
        RuleFor(files => files.SortKind).IsEnumName(typeof(SortKindEnum));
    }
}
