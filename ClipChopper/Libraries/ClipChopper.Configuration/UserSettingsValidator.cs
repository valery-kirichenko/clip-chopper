using System.Linq;
using FluentValidation;

namespace ClipChopper.Configuration;

internal sealed class UserSettingsValidator : AbstractValidator<UserSettings>
{
    public UserSettingsValidator()
    {
        RuleFor(user => user.Files).NotNull().SetValidator(new FilesSettingsValidator());
        RuleFor(user => user.Editor).NotNull().SetValidator(new EditorSettingsValidator());
        RuleFor(user => user.Appearance).NotNull().SetValidator(new AppearanceSettingsValidator());
        RuleFor(user => user.Saving).NotNull().SetValidator(new SavingSettingsValidator());
    }

    public UserSettings ApplyDefaults(UserSettingsInput input)
    {
        var defaults = new UserSettings();
        var user = new UserSettings
        {
            Files = input.Files?.Bind() ?? defaults.Files,
            Editor = input.Editor?.Bind(defaults.Editor) ?? defaults.Editor,
            Appearance = input.Appearance?.Bind(defaults.Appearance) ?? defaults.Appearance,
            Saving = input.Saving?.Bind() ?? defaults.Saving,
            Updates = input.Updates?.Bind() ?? defaults.Updates,
        };
        var result = Validate(user);
        if (result.IsValid)
        {
            return user;
        }

        // Child validators report the full path, for example Editor.StartupVolume.
        var invalid = result.Errors.Select(error => error.PropertyName).ToHashSet();
        bool Invalid(string section, string key) => invalid.Contains($"{section}.{key}");

        return new UserSettings
        {
            Files = new FilesSettings
            {
                PreviousPath = Invalid(nameof(user.Files), nameof(user.Files.PreviousPath)) ? null : user.Files.PreviousPath,
                SortAttribute = Invalid(nameof(user.Files), nameof(user.Files.SortAttribute)) ? null : user.Files.SortAttribute,
                SortKind = Invalid(nameof(user.Files), nameof(user.Files.SortKind)) ? null : user.Files.SortKind,
            },
            Editor = new EditorSettings
            {
                FilesPaneWidth = Invalid(nameof(user.Editor), nameof(user.Editor.FilesPaneWidth)) ? defaults.Editor.FilesPaneWidth : user.Editor.FilesPaneWidth,
                PreciseSeeking = Invalid(nameof(user.Editor), nameof(user.Editor.PreciseSeeking)) ? defaults.Editor.PreciseSeeking : user.Editor.PreciseSeeking,
                StartupVolume = Invalid(nameof(user.Editor), nameof(user.Editor.StartupVolume)) ? defaults.Editor.StartupVolume : user.Editor.StartupVolume,
            },
            Appearance = user.Appearance with
            {
                Theme = Invalid(nameof(user.Appearance), nameof(user.Appearance.Theme)) ? defaults.Appearance.Theme : user.Appearance.Theme,
            },
            Saving = user.Saving with
            {
                OutputFolder = Invalid(nameof(user.Saving), nameof(user.Saving.OutputFolder)) ? null : user.Saving.OutputFolder,
            },
            Updates = user.Updates,
        };
    }
}
