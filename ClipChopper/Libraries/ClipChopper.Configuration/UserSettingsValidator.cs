using System.IO;
using System.Linq;
using ClipChopper.Domain;
using FluentValidation;

namespace ClipChopper.Configuration;

internal sealed class UserSettingsValidator : AbstractValidator<UserSettingsInput>
{
    public UserSettingsValidator()
    {
        RuleFor(user => user.OutputFolder).Must(path => path == null || Path.IsPathFullyQualified(path));
        RuleFor(user => user.PreviousPath).Must(path => path == null || Path.IsPathFullyQualified(path));
        RuleFor(user => user.SortAttribute).IsEnumName(typeof(SortAttributeEnum));
        RuleFor(user => user.SortKind).IsEnumName(typeof(SortKindEnum));
    }

    public UserSettings ApplyDefaults(UserSettingsInput user)
    {
        var invalid = Validate(user).Errors.Select(error => error.PropertyName).ToHashSet();
        return new UserSettings
        {
            OutputExtension = VideoExtension.FromSuffix(user.OutputExtension),
            OutputFolder = invalid.Contains(nameof(UserSettings.OutputFolder)) ? null : user.OutputFolder,
            SaveHistoryEnabled = bool.TryParse(user.SaveHistoryEnabled, out var enabled) && enabled,
            Editor = new EditorSettings
            {
                FilesPaneWidth = int.TryParse(user.FilesPaneWidth, out var width) && EditorSettings.PaneWidths.Contains(width)
                    ? width : EditorSettings.DefaultWidth,
                PreciseSeeking = user.PreciseSeeking == nameof(SeekingMode.Always) ? SeekingMode.Always : SeekingMode.Auto,
                StartupVolume = int.TryParse(user.StartupVolume, out var volume) && volume is >= 0 and <= EditorSettings.MaximumVolume
                    ? volume : EditorSettings.MaximumVolume,
            },
            PreviousPath = invalid.Contains(nameof(UserSettings.PreviousPath)) ? null : user.PreviousPath,
            SortAttribute = invalid.Contains(nameof(UserSettings.SortAttribute)) ? null : user.SortAttribute,
            SortKind = invalid.Contains(nameof(UserSettings.SortKind)) ? null : user.SortKind,
        };
    }
}
