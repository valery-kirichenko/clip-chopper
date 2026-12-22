using FluentValidation;

namespace ClipChopper.Configuration;

internal sealed class AppearanceSettingsValidator : AbstractValidator<AppearanceSettings>
{
    public AppearanceSettingsValidator()
    {
        RuleFor(appearance => appearance.Theme).IsInEnum();
    }
}
