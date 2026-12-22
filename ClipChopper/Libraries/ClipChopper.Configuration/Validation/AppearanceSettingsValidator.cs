using FluentValidation;

namespace ClipChopper.Configuration.Validation;

internal sealed class AppearanceSettingsValidator : AbstractValidator<AppearanceSettings>
{
    public AppearanceSettingsValidator()
    {
        RuleFor(appearance => appearance.Theme).IsInEnum();
    }
}
