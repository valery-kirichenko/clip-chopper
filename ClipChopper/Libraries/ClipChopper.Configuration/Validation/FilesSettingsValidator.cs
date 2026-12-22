using FluentValidation;

namespace ClipChopper.Configuration.Validation;

internal sealed class FilesSettingsValidator : AbstractValidator<FilesSettings>
{
    public FilesSettingsValidator()
    {
        RuleFor(files => files.PreviousPath).Must(path => path == null || SettingsPaths.IsAbsoluteFolder(path));
        RuleFor(files => files.SortAttribute).IsEnumName(typeof(SortAttributeEnum));
        RuleFor(files => files.SortKind).IsEnumName(typeof(SortKindEnum));
    }
}
